[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$OutputDirectory,
    [string]$InnoCompiler = 'ISCC.exe',
    [string]$Python = 'python'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$compiler = (Get-Command -Name $InnoCompiler -CommandType Application -ErrorAction Stop).Source
$version = & $Python (Join-Path $repo 'scripts/version/bump.py') --check
if ($LASTEXITCODE -ne 0 -or !$version) { throw 'Could not verify the product version.' }
$fileVersion = ($version -split '[-+]', 2)[0] + '.0'

$asset = "SkyModelViewer-$version-win-x64"
$output = (New-Item -Path $OutputDirectory -ItemType Directory -Force).FullName
$stage = (New-Item -Path (Join-Path $output ".stage-$([guid]::NewGuid())") -ItemType Directory).FullName
$publish = Join-Path $stage 'publish'
$zip = Join-Path $stage "$asset.zip"
$setup = Join-Path $stage "$asset-setup.exe"

try {
    dotnet publish (Join-Path $repo 'SkyModel.Viewer/SkyModel.Viewer.csproj') `
        -c Release -p:Platform=x64 -r win-x64 --self-contained true `
        --artifacts-path (Join-Path $stage 'dotnet') -o $publish
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)." }

    $required = @(
        'SkyModel.Viewer.exe', 'SkyModel.Viewer.dll', 'SkyModel.Viewer.pri',
        'Assets/Brand/SkyModelViewer.64.png', 'Assets/Brand/SkyModelViewer.ico',
        'Fonts/LXGWWenKai-Regular.ttf', 'Fonts/LXGWWenKai-OFL.txt'
    )
    foreach ($file in $required) {
        if (!(Test-Path -LiteralPath (Join-Path $publish $file) -PathType Leaf)) {
            throw "Missing required publish file: $file"
        }
    }
    foreach ($file in @('settings.yaml', 'SkyModelViewer.log')) {
        if (Test-Path -LiteralPath (Join-Path $publish $file)) {
            throw "Publish output must not include local user data: $file"
        }
    }

    tar.exe -a -cf $zip -C $publish .
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $zip -PathType Leaf)) {
        throw "ZIP packaging failed ($LASTEXITCODE)."
    }
    & $compiler '/Q' "/DProductVersion=$version" "/DProductFileVersion=$fileVersion" "/DPublishDirectory=$publish" `
        "/DArtifactDirectory=$stage" (Join-Path $PSScriptRoot 'winui-installer.iss')
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $setup -PathType Leaf)) {
        throw "Inno Setup compilation failed ($LASTEXITCODE)."
    }

    foreach ($file in @($zip, $setup)) {
        $leaf = Split-Path -Leaf $file
        $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
        # The release job verifies these files with sha256sum on Linux.
        [System.IO.File]::WriteAllText("$file.sha256", "$hash  $leaf`n", [System.Text.Encoding]::ASCII)
        Write-Host "SHA256 ($leaf) = $hash"
    }
    foreach ($file in @($zip, $setup, "$zip.sha256", "$setup.sha256")) {
        Move-Item -LiteralPath $file -Destination (Join-Path $output (Split-Path -Leaf $file)) -Force
    }
}
finally {
    $item = Get-Item -LiteralPath $stage
    if ($item.Parent.FullName -ne $output -or $item.Name -notmatch '^\.stage-[0-9a-f-]{36}$' -or
        ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint)) {
        throw "Refusing to remove an unexpected packaging directory: $stage"
    }
    Remove-Item -LiteralPath $item.FullName -Recurse -Force
}

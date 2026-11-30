#ifndef ProductVersion
  #error ProductVersion is required
#endif
#ifndef ProductFileVersion
  #error ProductFileVersion is required
#endif
#ifndef PublishDirectory
  #error PublishDirectory is required
#endif
#ifndef ArtifactDirectory
  #error ArtifactDirectory is required
#endif

[Setup]
AppId={{A0E80E47-54C7-4DBC-8897-BD3BB1A99A7B}
AppName=Sky Model Viewer
AppVersion={#ProductVersion}
VersionInfoVersion={#ProductFileVersion}
VersionInfoProductTextVersion={#ProductVersion}
DefaultDirName={localappdata}\Programs\SkyModelViewer
UsePreviousAppDir=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir={#ArtifactDirectory}
OutputBaseFilename=SkyModelViewer-{#ProductVersion}-win-x64-setup
SetupIconFile={#PublishDirectory}\Assets\Brand\SkyModelViewer.ico
UninstallDisplayIcon={app}\Assets\Brand\SkyModelViewer.ico
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
DisableProgramGroupPage=yes
CloseApplications=yes
CloseApplicationsFilter=SkyModel.Viewer.exe,SkyModel.Viewer.dll
RestartApplications=no

[Files]
Source: "{#PublishDirectory}\*"; DestDir: "{app}"; Excludes: "\settings.yaml,\SkyModelViewer.log"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\Sky Model Viewer"; Filename: "{app}\SkyModel.Viewer.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Assets\Brand\SkyModelViewer.ico"

[Code]
const
  DesktopShortcutDescription = 'Launch Sky Model Viewer (shortcut created by Setup)';

var
  PreviousDirectory: String;
  PreviousVersion: String;
  DesktopShortcutOption: TNewCheckBox;

function TakePart(var Remaining: String; Separator: String): String;
var
  I: Integer;
begin
  I := Pos(Separator, Remaining);
  if I = 0 then begin
    Result := Remaining;
    Remaining := '';
  end else begin
    Result := Copy(Remaining, 1, I - 1);
    Delete(Remaining, 1, I + Length(Separator) - 1);
  end;
end;

function IsNumeric(const S: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  if S = '' then Exit;
  for I := 1 to Length(S) do
    if (S[I] < '0') or (S[I] > '9') then Exit;
  Result := True;
end;

function CompareIdentifier(const Left, Right: String): Integer;
var
  LNum, RNum: Boolean;
begin
  LNum := IsNumeric(Left);
  RNum := IsNumeric(Right);
  if LNum and RNum and (Length(Left) <> Length(Right)) then
    Result := Length(Left) - Length(Right)
  else if LNum <> RNum then begin
    if LNum then Result := -1 else Result := 1;
  end else if Left = Right then Result := 0
  else if Left < Right then Result := -1
  else Result := 1;
end;

// Inputs are the SemVer values verified by bump.py at package time.
function CompareProductVersions(Left, Right: String): Integer;
var
  LCore, RCore, LPart, RPart: String;
  I: Integer;
begin
  LCore := TakePart(Left, '+');
  RCore := TakePart(Right, '+');
  Left := LCore;
  Right := RCore;
  LCore := TakePart(Left, '-');
  RCore := TakePart(Right, '-');
  for I := 1 to 3 do begin
    LPart := TakePart(LCore, '.');
    RPart := TakePart(RCore, '.');
    Result := CompareIdentifier(LPart, RPart);
    if Result <> 0 then Exit;
  end;
  if Left = '' then begin
    if Right = '' then Result := 0 else Result := 1;
    Exit;
  end;
  if Right = '' then begin
    Result := -1;
    Exit;
  end;
  while (Left <> '') and (Right <> '') do begin
    LPart := TakePart(Left, '.');
    RPart := TakePart(Right, '.');
    Result := CompareIdentifier(LPart, RPart);
    if Result <> 0 then Exit;
  end;
  if Left <> '' then Result := 1
  else if Right <> '' then Result := -1
  else Result := 0;
end;

procedure InitializeWizard;
begin
  PreviousDirectory := GetPreviousData('InstallDirectory', '');
  PreviousVersion := GetPreviousData('ProductVersion', '');
  DesktopShortcutOption := TNewCheckBox.Create(WizardForm);
  DesktopShortcutOption.Parent := WizardForm.FinishedPage;
  DesktopShortcutOption.Caption := 'Create a desktop shortcut';
  DesktopShortcutOption.SetBounds(WizardForm.FinishedLabel.Left,
    WizardForm.FinishedLabel.Top + WizardForm.FinishedLabel.Height + ScaleY(12),
    WizardForm.FinishedLabel.Width, ScaleY(24));
  DesktopShortcutOption.Visible := False;
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'InstallDirectory', ExpandConstant('{app}'));
  SetPreviousData(PreviousDataKey, 'ProductVersion', '{#ProductVersion}');
end;

function NormalizeDirectory(const Path: String): String;
begin
  Result := RemoveBackslashUnlessRoot(ExpandFileName(Path));
end;

function DesktopShortcutPath: String;
begin
  Result := ExpandConstant('{userdesktop}\Sky Model Viewer.lnk');
end;

function IsOurDesktopShortcut(const Path: String): Boolean;
var
  Shell, Link: Variant;
begin
  Result := False;
  if not FileExists(Path) then Exit;
  try
    Shell := CreateOleObject('WScript.Shell');
    Link := Shell.CreateShortcut(Path);
    Result := (CompareText(Link.TargetPath, ExpandConstant('{app}\SkyModel.Viewer.exe')) = 0) and
      (Link.Description = DesktopShortcutDescription);
  except
    Log('Could not inspect desktop shortcut: ' + Path);
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and not WizardSilent then begin
    DesktopShortcutOption.Top := WizardForm.FinishedLabel.Top + WizardForm.FinishedLabel.Height + ScaleY(12);
    DesktopShortcutOption.Visible := not WizardForm.YesRadio.Visible and not FileExists(DesktopShortcutPath);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Path: String;
begin
  if CurUninstallStep <> usUninstall then Exit;
  Path := DesktopShortcutPath;
  if IsOurDesktopShortcut(Path) then DeleteFile(Path);
end;

function DirectoryHasEntries(const Path: String): Boolean;
var
  Entry: TFindRec;
begin
  Result := False;
  if not FindFirst(AddBackslash(Path) + '*', Entry) then Exit;
  try
    repeat
      if (Entry.Name <> '.') and (Entry.Name <> '..') then begin
        Result := True;
        Exit;
      end;
    until not FindNext(Entry);
  finally
    FindClose(Entry);
  end;
end;

function ValidateInstallDirectory(const Path: String): String;
var
  Target, Parent, NextParent, Probe: String;
begin
  Result := '';
  Target := NormalizeDirectory(Path);
  if CompareText(Target, ExtractFileDrive(Target) + '\') = 0 then begin
    Result := 'Choose a folder rather than the root of a drive.';
    Exit;
  end;
  if PreviousDirectory <> '' then begin
    if CompareText(Target, NormalizeDirectory(PreviousDirectory)) <> 0 then
      Result := 'An installation already exists at ' + PreviousDirectory +
        '. Upgrade it in place, or uninstall it before choosing a different folder.';
  end else if DirExists(Target) and DirectoryHasEntries(Target) then
    Result := 'Choose a new or empty folder. Setup does not overwrite extracted ZIP copies or unrelated files.';
  if Result <> '' then Exit;

  Parent := Target;
  while not DirExists(Parent) do begin
    NextParent := ExtractFileDir(Parent);
    if FileExists(Parent) or (NextParent = '') or (NextParent = Parent) then begin
      Result := 'The installation folder cannot be created: ' + Target;
      Exit;
    end;
    Parent := NextParent;
  end;
  Probe := AddBackslash(Parent) + '.SkyModelViewer-write-test-' + IntToStr(Random(1000000000));
  if not CreateDir(Probe) then
    Result := 'The installation folder is not writable: ' + Target;
  if Result = '' then RemoveDir(Probe);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Problem, Path: String;
  Shell, Link: Variant;
begin
  Result := True;
  if WizardSilent then Exit;
  if CurPageID = wpSelectDir then begin
    Problem := ValidateInstallDirectory(WizardForm.DirEdit.Text);
    if Problem <> '' then begin
      MsgBox(Problem, mbError, MB_OK);
      Result := False;
    end;
  end else if (CurPageID = wpFinished) and DesktopShortcutOption.Visible and DesktopShortcutOption.Checked then begin
    Path := DesktopShortcutPath;
    if FileExists(Path) then Exit;
    try
      Shell := CreateOleObject('WScript.Shell');
      Link := Shell.CreateShortcut(Path);
      Link.TargetPath := ExpandConstant('{app}\SkyModel.Viewer.exe');
      Link.WorkingDirectory := ExpandConstant('{app}');
      Link.IconLocation := ExpandConstant('{app}\Assets\Brand\SkyModelViewer.ico,0');
      Link.Description := DesktopShortcutDescription;
      Link.Save;
    except
      MsgBox('Could not create the desktop shortcut. Sky Model Viewer was installed successfully.', mbError, MB_OK);
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Comparison: Integer;
begin
  if PreviousVersion <> '' then begin
    Comparison := CompareProductVersions('{#ProductVersion}', PreviousVersion);
    Log('Version check: {#ProductVersion} versus installed ' + PreviousVersion + ': ' + IntToStr(Comparison));
    if Comparison < 0 then begin
      Result := 'A newer version (' + PreviousVersion + ') is already installed. Setup will not downgrade it.';
      Exit;
    end;
  end;
  Result := ValidateInstallDirectory(WizardDirValue);
end;

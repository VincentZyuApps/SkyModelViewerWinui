struct VertexInput
{
    float3 Position : POSITION;
    float3 Normal : NORMAL;
    float2 Uv : TEXCOORD0;
};

struct PixelInput
{
    float4 Position : SV_POSITION;
    float3 Normal : NORMAL;
    float2 Uv : TEXCOORD0;
    float3 FieldPosition : TEXCOORD1;
};

cbuffer SceneConstants : register(b0)
{
    float4x4 WorldViewProjection;
    float4 BaseColor;
    float4 LightDirectionAndTexture;
    float4 TextureOptions;
    float4 PreviewLighting;
    float4 PreviewLightTints;
    float4 ClothField;
    float4 ClothViewAndAmount;
    float4 ClothRegion; // slot (-1 if unavailable), max UV0.v, flip mask V, transmission
    float4 sceneAmbient, sceneKey, sceneEdge, sceneDirection;
    float4 InverseModelScale;
};

Texture2D<float4> DiffuseTexture : register(t0);
SamplerState DiffuseSampler : register(s0);
Texture2D<float4> RegionTexture : register(t1);
SamplerState RegionSampler : register(s1);

PixelInput VSMain(VertexInput input)
{
    PixelInput output;
    output.Position = mul(WorldViewProjection, float4(input.Position, 1.0f));
    output.Normal = input.Normal * InverseModelScale.xyz;
    output.Uv = input.Uv;
    output.FieldPosition = (input.Position - ClothField.xyz) * ClothField.w;
    return output;
}

float3 LinearToSrgb(float3 value)
{
    value = saturate(value);
    float3 lower = value * 12.92f;
    float3 upper = 1.055f * pow(value, 1.0f / 2.4f) - 0.055f;
    return lerp(upper, lower, step(value, 0.0031308f));
}

float3 Tint(float warmth) { return float3(1.0f + warmth, 1.0f, 1.0f - warmth); }

// ReadShaderSource resolves this include from the assembly, not the filesystem.
#define vec3 float3
#define mix lerp
#include "cloth-preview.glsl"
#undef mix
#undef vec3

float4 PSMain(PixelInput input) : SV_TARGET
{
    float2 uv = input.Uv;
    if (TextureOptions.x > 0.5f) uv.y = 1.0f - uv.y;

    float3 baseColor = BaseColor.rgb;
    if (LightDirectionAndTexture.w > 0.5f)
    {
        float4 sampleColor = DiffuseTexture.Sample(DiffuseSampler, uv);
        baseColor = TextureOptions.y > 0.5f ? sampleColor.rrr : sampleColor.rgb;
    }

    float3 normal = normalize(input.Normal);
    float diffuse = saturate(dot(normal, normalize(-LightDirectionAndTexture.xyz)));
    float3 lit = baseColor * (0.58f + diffuse * 0.42f);
    if (LightDirectionAndTexture.w > 0.5f)
    {
        if (TextureOptions.w > 0.5f) lit = baseColor;
        else if (ClothViewAndAmount.w >= 0.0f)
        {
            float amount = 0.0f;
            if (ClothRegion.w > 0.0f && ClothRegion.x >= 0.0f)
            {
                float2 maskUv = input.Uv;
                if (ClothRegion.z > 0.5f) maskUv.y = 1.0f - maskUv.y;
                amount = ClothRegion.w * clothRegionWeight(RegionTexture.SampleLevel(RegionSampler, maskUv, 0).rgb,
                    ClothRegion.x, input.Uv.y, ClothRegion.y);
            }
            lit = sceneAmbient.w > 0.5f ? shadeScene(baseColor, input.Normal, ClothViewAndAmount.xyz, input.FieldPosition, ClothViewAndAmount.w, PreviewLighting.z, amount) : shadeCloth(baseColor, input.Normal, ClothViewAndAmount.xyz, input.FieldPosition, ClothViewAndAmount.w, PreviewLighting.z, amount);
        }
        else
        {
            float3 illumination = PreviewLighting.x * Tint(PreviewLightTints.x)
                + (diffuse * PreviewLighting.y) * Tint(PreviewLightTints.y);
            lit = baseColor * illumination * exp2(PreviewLighting.z) * Tint(PreviewLighting.w);
        }
    }
    if (TextureOptions.z > 0.5f)
    {
        lit = baseColor;
    }
    return float4(LinearToSrgb(lit), 1.0f);
}

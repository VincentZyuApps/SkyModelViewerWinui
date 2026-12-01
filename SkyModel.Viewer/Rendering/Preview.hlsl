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
};

cbuffer SceneConstants : register(b0)
{
    float4x4 WorldViewProjection;
    float4 BaseColor;
    float4 LightDirectionAndTexture;
    float4 TextureOptions;
    float4 PreviewLighting;
    float4 PreviewLightTints;
};

Texture2D<float4> DiffuseTexture : register(t0);
SamplerState DiffuseSampler : register(s0);

PixelInput VSMain(VertexInput input)
{
    PixelInput output;
    output.Position = mul(WorldViewProjection, float4(input.Position, 1.0f));
    output.Normal = input.Normal;
    output.Uv = input.Uv;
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
        // Same linear-light preview math as WebUI's render-preview.ts.
        float3 illumination = PreviewLighting.x * Tint(PreviewLightTints.x)
            + (diffuse * PreviewLighting.y) * Tint(PreviewLightTints.y);
        lit = TextureOptions.w > 0.5f ? baseColor : baseColor
            * illumination * exp2(PreviewLighting.z) * Tint(PreviewLighting.w);
    }
    if (TextureOptions.z > 0.5f)
    {
        lit = baseColor;
    }
    return float4(LinearToSrgb(lit), 1.0f);
}

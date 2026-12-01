// Shared with WinUI's Preview.hlsl (vec3 = float3, mix = lerp).
// Linear RGB throughout; the caller performs the single output conversion to sRGB.
float clothLuma(vec3 c) { return dot(c, vec3(0.2126, 0.7152, 0.0722)); }
vec3 clothUnit(vec3 v) { return v / max(length(v), 0.000001); }
float clothWrapped(vec3 n, vec3 dir) { return clamp((dot(n, dir) + 0.42) / 1.42, 0.0, 1.0); }

float clothBounce(vec3 n, vec3 pos, vec3 spot) {
    vec3 toLight = spot - pos;
    return (0.45 + 0.55 * clothWrapped(n, clothUnit(toLight))) / (0.8 + dot(toLight, toLight));
}

// Calibrated on Ivory Overalls; no texture masks, garment IDs or pose changes.
// amount = 0: two-tone light only (A); amount = 1: full fabric approximation (B).
vec3 shadeCloth(vec3 albedo, vec3 objectNormal, vec3 viewDir, vec3 fieldPos, float amount, float exposure) {
    vec3 n = clothUnit(objectNormal);
    if (dot(n, viewDir) < 0.0) n = -n;
    vec3 keyDir = normalize(vec3(-0.48, 0.48, 1.0));
    vec3 fillDir = normalize(vec3(0.75, 0.08, 0.68));
    vec3 irradiance = mix(vec3(0.29, 0.20, 0.10), vec3(0.36, 0.268, 0.155), 0.5 + 0.5 * n.y)
        + vec3(0.95, 0.32, 0.05) * clothWrapped(n, keyDir)
        + vec3(0.055, 0.145, 0.13) * clothWrapped(n, fillDir);
    vec3 lit = albedo * irradiance;
    if (amount > 0.0) {
        float shadow = 1.0 - smoothstep(0.055, 0.34, clothLuma(albedo));
        float gray = clothLuma(lit);
        vec3 scattered = mix(lit, vec3(gray, gray, gray), shadow * 0.20);
        scattered += shadow * (vec3(0.078, 0.094, 0.082)
            + vec3(0.195, 0.163, 0.023) * clothBounce(n, fieldPos, vec3(-1.18, 0.61, 0.86))
            + vec3(0.092, 0.190, 0.350) * clothBounce(n, fieldPos, vec3(1.10, 0.48, 0.82)));
        float sheen = pow(max(dot(n, clothUnit(keyDir + viewDir)), 0.0), 8.0);
        scattered += vec3(1.0, 0.87, 0.65) * (sheen * 0.032);
        lit = mix(lit, scattered, amount);
    }
    lit *= exp2(exposure);
    return lit / (1.0 + 0.25 * clothLuma(lit));
}

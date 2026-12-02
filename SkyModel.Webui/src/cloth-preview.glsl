// Shared with WinUI's Preview.hlsl (vec3 = float3, mix = lerp).
// Linear RGB throughout; the caller performs the single output conversion to sRGB.
float clothLuma(vec3 c) { return dot(c, vec3(0.2126, 0.7152, 0.0722)); }
vec3 clothUnit(vec3 v) { return v / max(length(v), 0.000001); }
float clothWrapped(vec3 n, vec3 dir) { return clamp((dot(n, dir) + 0.42) / 1.42, 0.0, 1.0); }

float clothBounce(vec3 n, vec3 pos, vec3 spot) {
    vec3 toLight = spot - pos;
    return (0.45 + 0.55 * clothWrapped(n, clothUnit(toLight))) / (0.8 + dot(toLight, toLight));
}

// A mask slot selects a *verified region*, not thickness. Ivory's printed eyes share
// its green slot, but occupy a different UV0 ramp band from its sleeves and hems.
float clothRegionWeight(vec3 mask, float slot, float uvV, float maxUvV) {
    if (uvV < 0.0 || uvV > maxUvV) return 0.0;
    float selected = slot < 0.5 ? mask.r : (slot < 1.5 ? mask.g : mask.b);
    return smoothstep(0.55, 0.90, 2.0 * selected - (mask.r + mask.g + mask.b));
}

// The lamp is fixed in the mesh's normalized space, not to the camera or screen edge.
vec3 clothBacklight(vec3 lit, vec3 albedo, vec3 n, vec3 viewDir, vec3 fieldPos, float transmission) {
    vec3 delta = vec3(-1.03, 0.45, -0.62) - fieldPos;
    vec3 dir = clothUnit(delta);
    float back = smoothstep(0.0, 0.72, -dot(n, dir));
    float forward = smoothstep(0.0, 0.70, -dot(viewDir, dir));
    float grazing = 1.0 - clamp(dot(n, viewDir), 0.0, 1.0);
    float weight = transmission * back * forward * (0.50 + 0.50 * grazing) / (0.50 + dot(delta, delta));
    vec3 through = vec3(0.95, 0.80, 0.62) * (0.40 + sqrt(albedo));
    // Trade a little reflected light for diffuse transmission before exposure/shoulder.
    return lit + weight * max(through - 0.35 * lit, vec3(0.0, 0.0, 0.0));
}

// amount = 0: two-tone light only (A); amount = 1: full fabric approximation (B).
vec3 shadeCloth(vec3 albedo, vec3 objectNormal, vec3 viewDir, vec3 fieldPos, float amount, float exposure, float transmission) {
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
    if (transmission > 0.0) lit = clothBacklight(lit, albedo, n, viewDir, fieldPos, transmission);
    lit *= exp2(exposure);
    return lit / (1.0 + 0.25 * clothLuma(lit));
}

// Camera-relative light rigs shared by WebGL and Direct3D.
vec3 shadeScene(vec3 a, vec3 normal, vec3 viewDir, vec3 position, float softness, float exposure, float through) {
    vec3 v = normalize(viewDir);
    vec3 right = normalize(cross(abs(v.y) < 0.999 ? vec3(0,1,0) : vec3(0,0,1), v));
    vec3 worldN = normalize(normal);
    if (dot(worldN,v) < 0.0) worldN = -worldN;
    vec3 n = vec3(dot(worldN,right), dot(worldN,cross(v,right)), dot(worldN,v));
    vec3 d = normalize(sceneDirection.xyz);
    float wrap = clamp((dot(n,d)+0.23)/1.23,0.0,1.0);
    float rim = pow(1.0-clamp(n.z,0.0,1.0),2.0) * clamp(dot(n.xy,normalize(d.xy))+0.12,0.0,1.0);
    vec3 lit = a * ((0.82+0.18*n.y)*sceneAmbient.rgb + wrap*sceneKey.rgb);
    lit += softness * (0.04+0.40*sqrt(a))*rim*sceneEdge.rgb;
    lit += sceneEdge.w * (0.7*a+0.2*sqrt(a))*clamp(0.30-0.65*n.x+0.24*n.y,0.0,1.0)*vec3(0.93,0.48,0.16);
    if (through > 0.0) lit = clothBacklight(lit,a,worldN,v,position,through);
    return lit * exp2(exposure);
}

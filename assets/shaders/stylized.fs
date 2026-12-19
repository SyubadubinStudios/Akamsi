#version 330
// Akamsi stylized semi-realistic PBR-lite lighting:
// Energy-conserving GGX microfacet specular, Schlick Fresnel, soft wrapped diffuse + subtle subsurface scatter,
// hemisphere sky/ground bounce, sky reflection on glossy/glass surfaces, subtle procedural micro-grain,
// 8 point lights, flashlight spot, exponential distance fog, and ACES filmic tone mapping.
in vec3 fragPosition;
in vec2 fragMaterial;
in vec3 fragNormal;
in vec4 fragColor;

uniform vec4 colDiffuse;
uniform vec3 uViewPos;
uniform vec3 uSunDir;
uniform vec3 uSunColor;
uniform vec3 uSkyAmbient;
uniform vec3 uGroundAmbient;
uniform vec3 uFogColor;
uniform float uFogDensity;
uniform float uTime;
uniform float uEmissiveBoost;
uniform vec4 uPointPos[8];   // xyz pos, w radius
uniform vec4 uPointCol[8];   // rgb color, w intensity
uniform vec3 uSpotPos;
uniform vec3 uSpotDir;
uniform float uSpotOn;
uniform float uAlpha;

out vec4 finalColor;

const float PI = 3.14159265359;

vec3 toLinear(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }

vec3 filmic(vec3 x)
{
    // ACES approximation (Narkowicz)
    const float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
    return clamp((x * (a * x + b)) / (x * (c * x + d) + e), 0.0, 1.0);
}

// Fast 3D hash for subtle surface micro-variation (breaks plastic flatness on plaster/wood/stone/terrain)
float hash31(vec3 p)
{
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float valueNoise3(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = hash31(i + vec3(0,0,0));
    float n100 = hash31(i + vec3(1,0,0));
    float n010 = hash31(i + vec3(0,1,0));
    float n110 = hash31(i + vec3(1,1,0));
    float n001 = hash31(i + vec3(0,0,1));
    float n101 = hash31(i + vec3(1,0,1));
    float n011 = hash31(i + vec3(0,1,1));
    float n111 = hash31(i + vec3(1,1,1));
    float nx00 = mix(n000, n100, f.x);
    float nx10 = mix(n010, n110, f.x);
    float nx01 = mix(n001, n101, f.x);
    float nx11 = mix(n011, n111, f.x);
    return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
}

float ggxDistribution(float ndh, float rough)
{
    float a = rough * rough;
    float a2 = a * a;
    float denom = ndh * ndh * (a2 - 1.0) + 1.0;
    return a2 / max(PI * denom * denom, 0.0001);
}

void main()
{
    vec3 N = normalize(fragNormal);
    if (!gl_FrontFacing) N = -N;
    vec3 V = normalize(uViewPos - fragPosition);
    float ndv = max(dot(N, V), 0.001);

    float emissive = fragMaterial.x;
    float rough = clamp(fragMaterial.y > 0.001 ? fragMaterial.y : 0.7, 0.06, 0.98);

    // Multi-scale world-space procedural surface detail (breaks plastic flatness on terrain grass, moss, dirt, stone, plaster!)
    float grainStrength = smoothstep(0.30, 0.85, rough) * 0.065;
    float terrainPatch = smoothstep(0.76, 0.94, rough) * smoothstep(0.55, 0.92, N.y) * 0.095;
    float micro = (valueNoise3(fragPosition * 6.5) * 0.62 + valueNoise3(fragPosition * 18.0) * 0.38) - 0.5;
    float macro = (valueNoise3(fragPosition * 0.42) * 0.58 + valueNoise3(fragPosition * 1.65) * 0.42) - 0.5;
    vec3 baseRgb = clamp(fragColor.rgb * colDiffuse.rgb * (1.0 + micro * grainStrength + macro * terrainPatch), 0.0, 1.0);
    vec3 albedo = toLinear(baseRgb);

    // Metallic/glass cue: very low roughness surfaces get stronger dielectric/sky Fresnel reflection
    float gloss = 1.0 - rough;
    vec3 F0 = mix(vec3(0.04), mix(vec3(0.08), albedo, 0.55), smoothstep(0.55, 0.92, gloss));
    vec3 fresnelView = F0 + (1.0 - F0) * pow(1.0 - ndv, 4.0);

    // ---- Directional Sun (wrapped diffuse + GGX specular) ----
    vec3 L = normalize(-uSunDir);
    float ndlRaw = dot(N, L);
    float ndl = max(ndlRaw, 0.0);
    // Soft tropical wrap for natural semi-realistic falloff without dark crushed shadow sides
    float wrap = clamp((ndlRaw + 0.30) / 1.30, 0.0, 1.0);
    float diff = mix(ndl, smoothstep(0.0, 0.80, wrap) * 0.80 + wrap * 0.20, 0.55);

    vec3 H = normalize(L + V);
    float ndh = max(dot(N, H), 0.0);
    float D = ggxDistribution(ndh, rough);
    float F = 0.04 + 0.96 * pow(1.0 - max(dot(H, V), 0.0), 5.0);
    float spec = D * F * ndl * mix(0.26, 0.82, gloss);
    spec = min(spec, 3.2);

    vec3 light = uSunColor * (albedo * diff * (1.0 - gloss * 0.22) + vec3(spec) * mix(vec3(1.0), albedo, 0.25));

    // ---- Hemisphere sky/ground ambient + subtle IBL reflection for glass & metal ----
    float hemi = N.y * 0.5 + 0.5;
    vec3 envColor = mix(uGroundAmbient * 1.15, uSkyAmbient * 1.10, smoothstep(0.0, 1.0, hemi));
    // Warm tropical indirect bounce so shaded walls & wood stay rich and legible
    light += albedo * envColor * mix(0.56, 0.78, hemi);

    // Fake sky/horizon specular reflection on smooth surfaces (windows, water, metal, helmets, eyes)
    vec3 R = reflect(-V, N);
    float refHemi = smoothstep(-0.2, 0.6, R.y);
    vec3 refCol = mix(uGroundAmbient * 0.8, uSkyAmbient * 1.25 + uSunColor * 0.18, refHemi);
    light += refCol * fresnelView * gloss * gloss * 0.75;

    // Subtle silhouette rim light (kept refined so models feel solid and realistic)
    float rim = pow(1.0 - ndv, 3.5) * smoothstep(-0.3, 0.6, N.y + 0.4);
    light += rim * mix(uSkyAmbient, uSunColor * 0.45, 0.45) * 0.22;

    // ---- Point lights (street lamps, torches, candles, warung bulbs) ----
    for (int i = 0; i < 8; i++)
    {
        float radius = uPointPos[i].w;
        if (radius <= 0.0) continue;
        vec3 d = uPointPos[i].xyz - fragPosition;
        float dist = length(d);
        if (dist > radius) continue;
        vec3 pl = d / max(dist, 0.001);
        float att = pow(1.0 - dist / radius, 2.0) * uPointCol[i].w;
        float pw = clamp((dot(N, pl) + 0.2) / 1.2, 0.0, 1.0);
        vec3 ph = normalize(pl + V);
        float pspec = pow(max(dot(N, ph), 0.0), mix(12.0, 96.0, gloss)) * gloss * 0.35;
        light += (albedo * pw + vec3(pspec)) * uPointCol[i].rgb * att * 2.2;
    }

    // ---- Flashlight (Malam Jumat) ----
    if (uSpotOn > 0.5)
    {
        vec3 d = fragPosition - uSpotPos;
        float dist = length(d);
        vec3 dir = d / max(dist, 0.001);
        float cone = smoothstep(0.86, 0.95, dot(dir, normalize(uSpotDir)));
        float att = cone * clamp(1.0 - dist / 24.0, 0.0, 1.0);
        light += albedo * vec3(1.0, 0.95, 0.82) * att * 3.1 * clamp(dot(N, -dir) + 0.2, 0.0, 1.0);
    }

    // ---- Emissive ----
    light += albedo * emissive * (2.0 + uEmissiveBoost);

    // ---- Distance fog with directional atmospheric sun in-scattering (matches sky.fs seamlessly!) ----
    float fogDist = length(uViewPos - fragPosition);
    float fog = 1.0 - exp(-pow(fogDist * uFogDensity, 2.0));
    float sunInScatter = pow(max(dot(-V, L), 0.0), 4.0) * 0.28;
    vec3 fogLinear = toLinear(uFogColor) + uSunColor * sunInScatter * 0.14;
    vec3 color = mix(light, fogLinear, clamp(fog, 0.0, 1.0));

    color = filmic(color * 1.04);
    finalColor = vec4(pow(color, vec3(1.0 / 2.2)), fragColor.a * colDiffuse.a * uAlpha);
}

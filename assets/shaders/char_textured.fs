#version 330
// Akamsi Textured Rodin 3D Character Fragment Shader:
// Samples full painted PBR albedo texture from Rodin GLB and lights it identically to stylized.fs
// (wrapped sun diffuse, soft Pixar skin/cloth GGX specular, hemisphere bounce, 8 point lights,
// flashlight spot, directional sun-scattered distance fog, and ACES filmic tone mapping).
in vec3 fragPosition;
in vec2 fragTexCoord;
in vec3 fragNormal;
in vec4 fragColor;

uniform sampler2D texture0;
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
uniform vec4 uPointPos[8];
uniform vec4 uPointCol[8];
uniform vec3 uSpotPos;
uniform vec3 uSpotDir;
uniform float uSpotOn;
uniform float uAlpha;

out vec4 finalColor;

const float PI = 3.14159265359;

vec3 toLinear(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }

vec3 filmic(vec3 x)
{
    const float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
    return clamp((x * (a * x + b)) / (x * (c * x + d) + e), 0.0, 1.0);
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

    vec4 texel = texture(texture0, fragTexCoord);
    vec3 baseRgb = clamp(texel.rgb * colDiffuse.rgb, 0.0, 1.0);
    vec3 albedo = toLinear(baseRgb);

    // Warm plush Pixar-style cloth & skin roughness (avoids shiny plastic highlights)
    float rough = 0.72;
    float gloss = 1.0 - rough;

    // Directional Sun (soft wrapped diffuse + subtle GGX highlight)
    vec3 L = normalize(-uSunDir);
    float ndlRaw = dot(N, L);
    float ndl = max(ndlRaw, 0.0);
    float wrap = clamp((ndlRaw + 0.34) / 1.34, 0.0, 1.0);
    float diff = mix(ndl, smoothstep(0.0, 0.82, wrap) * 0.80 + wrap * 0.20, 0.60);

    vec3 H = normalize(L + V);
    float ndh = max(dot(N, H), 0.0);
    float D = ggxDistribution(ndh, rough);
    float F = 0.04 + 0.96 * pow(1.0 - max(dot(H, V), 0.0), 5.0);
    float spec = min(D * F * ndl * 0.28, 1.6);

    vec3 light = uSunColor * (albedo * diff + vec3(spec) * mix(vec3(1.0), albedo, 0.30));

    // Hemisphere sky/ground ambient bounce
    float hemi = N.y * 0.5 + 0.5;
    vec3 envColor = mix(uGroundAmbient * 1.18, uSkyAmbient * 1.12, hemi);
    light += albedo * envColor * mix(0.58, 0.82, hemi);

    // Subtle soft silhouette rim light
    float rim = pow(1.0 - ndv, 3.4) * smoothstep(-0.25, 0.65, N.y + 0.4);
    light += rim * mix(uSkyAmbient, uSunColor * 0.45, 0.45) * 0.24;

    // 8 dynamic Point Lights (lanterns, street lamps, campfires, night market bulbs)
    for (int i = 0; i < 8; i++)
    {
        float radius = uPointPos[i].w;
        if (radius <= 0.0) continue;
        vec3 d = uPointPos[i].xyz - fragPosition;
        float dist = length(d);
        if (dist > radius) continue;
        vec3 pl = d / max(dist, 0.001);
        float att = pow(1.0 - dist / radius, 2.0) * uPointCol[i].w;
        float pw = clamp((dot(N, pl) + 0.25) / 1.25, 0.0, 1.0);
        light += albedo * pw * uPointCol[i].rgb * att * 2.2;
    }

    // Flashlight spotlight (Malam Jumat)
    if (uSpotOn > 0.5)
    {
        vec3 d = fragPosition - uSpotPos;
        float dist = length(d);
        vec3 dir = d / max(dist, 0.001);
        float cone = smoothstep(0.86, 0.95, dot(dir, normalize(uSpotDir)));
        float att = cone * clamp(1.0 - dist / 24.0, 0.0, 1.0);
        light += albedo * vec3(1.0, 0.95, 0.82) * att * 3.1 * clamp(dot(N, -dir) + 0.2, 0.0, 1.0);
    }

    // Distance fog matching stylized.fs & sky.fs seamlessly
    float fogDist = length(uViewPos - fragPosition);
    float fog = 1.0 - exp(-pow(fogDist * uFogDensity, 2.0));
    float sunInScatter = pow(max(dot(-V, L), 0.0), 4.0) * 0.28;
    vec3 fogLinear = toLinear(uFogColor) + uSunColor * sunInScatter * 0.14;
    vec3 color = mix(light, fogLinear, clamp(fog, 0.0, 1.0));

    color = filmic(color * 1.04);
    finalColor = vec4(pow(color, vec3(1.0 / 2.2)), texel.a * colDiffuse.a * uAlpha);
}

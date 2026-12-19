#version 330
// Akamsi Living Water & Celestial Cloud Sea Shader (100% procedural & offline)
// Mode 0 (uCloudSea < 0.5): Dual-layer animated rippling tropical river/coastal ocean with
//   Schlick Fresnel sky reflection, sunlit wave sparkles, and soft exponential horizon mist.
// Mode 1 (uCloudSea > 0.5): Luminous sunlit rolling Sea of Clouds beneath Kerajaan Langit's
//   floating islands, with billowing pearl-white crests, powder-blue valleys & golden sun sheen!
in vec3 fragPosition;
in vec2 fragMaterial;
in vec3 fragNormal;
in vec4 fragColor;

uniform vec3 uViewPos;
uniform vec3 uSunDir;
uniform vec3 uSunColor;
uniform vec3 uSkyTop;
uniform vec3 uSkyHorizon;
uniform vec3 uFogColor;
uniform float uFogDensity;
uniform float uTime;
uniform float uDaylight;
uniform float uCloudSea;

out vec4 finalColor;

const mat2 ROT = mat2(0.80, 0.60, -0.60, 0.80);

vec3 toLinear(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }

vec3 filmic(vec3 x)
{
    const float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
    return clamp((x * (a * x + b)) / (x * (c * x + d) + e), 0.0, 1.0);
}

float hash21(vec2 p)
{
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float vnoise2(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(
        mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
        mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
        u.y
    );
}

float fbm(vec2 p)
{
    float v = 0.0;
    float a = 0.52;
    for (int i = 0; i < 4; i++)
    {
        v += a * vnoise2(p);
        p = ROT * p * 2.04 + vec2(17.3, -11.7);
        a *= 0.48;
    }
    return v;
}

void main()
{
    vec3 V = normalize(uViewPos - fragPosition);
    vec3 L = normalize(-uSunDir);
    float fogDist = length(uViewPos - fragPosition);
    float fog = 1.0 - exp(-pow(fogDist * uFogDensity, 2.0));
    vec3 fogLinear = toLinear(uFogColor);

    if (uCloudSea > 0.5)
    {
        // ---- Kerajaan Langit: Rolling Luminous Sea of Clouds! ----
        vec2 uv = fragPosition.xz * 0.028;
        vec2 drift1 = vec2(uTime * 0.045, uTime * 0.018);
        vec2 drift2 = vec2(-uTime * 0.022, uTime * 0.035);
        float c1 = fbm(uv + drift1);
        float c2 = fbm(uv * 2.15 + drift2 + vec2(c1 * 0.65, -c1 * 0.45));
        float billow = smoothstep(0.24, 0.78, c1 * 0.62 + c2 * 0.38);

        // Directional puff highlight toward sun
        float eps = 0.25;
        float cSun = fbm((fragPosition.xz + L.xz * eps * 8.0) * 0.028 + drift1);
        float ridgeLit = clamp((c1 - cSun) * 3.8 + 0.55, 0.0, 1.0);

        vec3 cloudShadow = mix(vec3(0.08, 0.14, 0.28), vec3(0.46, 0.62, 0.84), uDaylight);
        vec3 cloudCrest  = mix(vec3(0.26, 0.34, 0.50), vec3(1.12, 1.08, 1.00), uDaylight);
        vec3 col = mix(cloudShadow, cloudCrest, billow * (0.45 + 0.55 * ridgeLit));
        // Golden sunlit scatter across the cloud ocean
        float sunSheen = pow(max(dot(-V, L), 0.0), 5.0) * 0.32 * uDaylight;
        col += uSunColor * sunSheen * (0.35 + 0.65 * billow);

        // Blend gracefully into distant sky horizon
        col = mix(col, fogLinear, clamp(fog * 0.92 + smoothstep(60.0, 180.0, fogDist) * 0.35, 0.0, 1.0));
        col = filmic(col * 1.04);
        finalColor = vec4(pow(col, vec3(1.0 / 2.2)), 0.96);
        return;
    }

    // ---- Animated Rippling Tropical River / Coastal Ocean ----
    vec2 p = fragPosition.xz;
    vec2 w1 = p * 0.36 + vec2(uTime * 0.42, uTime * 0.24);
    vec2 w2 = p * 0.68 + vec2(-uTime * 0.31, uTime * 0.48);
    float e = 0.08;
    float h0 = vnoise2(w1) * 0.60 + vnoise2(w2) * 0.40;
    float hx = vnoise2(w1 + vec2(e, 0.0)) * 0.60 + vnoise2(w2 + vec2(e, 0.0)) * 0.40;
    float hz = vnoise2(w1 + vec2(0.0, e)) * 0.60 + vnoise2(w2 + vec2(0.0, e)) * 0.40;
    vec3 N = normalize(vec3((h0 - hx) * 1.15, 1.0, (h0 - hz) * 1.15));

    float ndv = max(dot(N, V), 0.001);
    float fresnel = 0.04 + 0.96 * pow(1.0 - ndv, 4.2);

    vec3 deepCol    = mix(vec3(0.015, 0.055, 0.095), vec3(0.045, 0.21, 0.28), uDaylight);
    vec3 shallowCol = mix(vec3(0.030, 0.095, 0.130), vec3(0.11, 0.38, 0.40), uDaylight);
    vec3 waterBody = mix(deepCol, shallowCol, smoothstep(0.25, 0.85, h0));

    // Sky reflection + subtle sunlit wave shimmer
    vec3 R = reflect(-V, N);
    vec3 skyRef = mix(toLinear(uSkyHorizon), toLinear(uSkyTop), smoothstep(0.0, 0.55, max(R.y, 0.0)));
    vec3 col = mix(waterBody, skyRef * 1.15, clamp(fresnel * 0.88 + 0.10, 0.0, 0.94));

    vec3 H = normalize(L + V);
    float sparkle = pow(max(dot(N, H), 0.0), 140.0) * 1.85 + pow(max(dot(N, H), 0.0), 24.0) * 0.22;
    col += uSunColor * sparkle * (0.30 + 0.70 * uDaylight);

    // Subtle animated foam crests on wave peaks
    float foam = smoothstep(0.76, 0.92, h0) * 0.18 * (0.3 + 0.7 * uDaylight);
    col += vec3(0.85, 0.92, 0.95) * foam;

    float sunInScatter = pow(max(dot(-V, L), 0.0), 4.0) * 0.24;
    col = mix(col, fogLinear + uSunColor * sunInScatter * 0.12, clamp(fog, 0.0, 1.0));
    col = filmic(col * 1.04);
    finalColor = vec4(pow(col, vec3(1.0 / 2.2)), mix(0.82, 0.96, fresnel));
}

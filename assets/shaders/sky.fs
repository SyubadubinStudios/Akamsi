#version 330
// Akamsi Cinematic Procedural Sky, Sun, Living Volumetric-Style Clouds, Cratered Moon & Starfield
// 100% GPU-accelerated & offline. Physically-inspired Rayleigh + Mie scattering, billow-sculpted
// 3D light-marched cumulus clouds + wispy cirrus on a curved planetary dome, glowing sun corona,
// textured moon, twinkling multi-color starfield, and desert Milky Way.
in vec2 fragTexCoord;
in vec4 fragColor;

uniform vec3 uCamFwd;
uniform vec3 uCamRight;
uniform vec3 uCamUp;
uniform float uAspect;
uniform float uTanHalfFov;
uniform float uTime;

uniform vec3 uSunVec;       // unit vector FROM viewer TO true Sun
uniform vec3 uMoonVec;      // unit vector FROM viewer TO Moon
uniform vec3 uSkyTop;       // sRGB zenith hint from EnvironmentState
uniform vec3 uSkyHorizon;   // sRGB horizon hint from EnvironmentState
uniform vec3 uSunColor;     // linear sun color
uniform float uDaylight;    // 0 night .. 1 bright day
uniform float uRain;        // 0 clear .. 1 storm
uniform float uDesert;      // 0 tropical Indonesia .. 1 Hejaz Makkah/Arafah
uniform float uQuality;     // 0 Low, 1 Medium, 2 High

out vec4 finalColor;

const float PI = 3.14159265359;
const mat2 ROT = mat2(0.80, 0.60, -0.60, 0.80);

vec3 toLinear(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }

vec3 filmic(vec3 x)
{
    const float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
    return clamp((x * (a * x + b)) / (x * (c * x + d) + e), 0.0, 1.0);
}

// ---- Fast artifact-free hashes & rotated fBm ----
float hash21(vec2 p)
{
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float hash31(vec3 p)
{
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

vec3 hash33(vec3 p)
{
    p = fract(p * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return fract((p.xxy + p.yxx) * p.zyx);
}

float vnoise2(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float vnoise3(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    vec3 u = f * f * (3.0 - 2.0 * f);
    float n000 = hash31(i + vec3(0,0,0));
    float n100 = hash31(i + vec3(1,0,0));
    float n010 = hash31(i + vec3(0,1,0));
    float n110 = hash31(i + vec3(1,1,0));
    float n001 = hash31(i + vec3(0,0,1));
    float n101 = hash31(i + vec3(1,0,1));
    float n011 = hash31(i + vec3(0,1,1));
    float n111 = hash31(i + vec3(1,1,1));
    return mix(
        mix(mix(n000, n100, u.x), mix(n010, n110, u.x), u.y),
        mix(mix(n001, n101, u.x), mix(n011, n111, u.x), u.y),
        u.z
    );
}

// Smooth + billowy cumulus fBm (cauliflower puffed silhouettes, normalized cleanly to ~0..1)
float fbmCumulus(vec2 p, int octaves)
{
    float v = 0.0;
    float a = 0.54;
    float norm = 0.0;
    for (int i = 0; i < 5; i++)
    {
        if (i >= octaves) break;
        float n = vnoise2(p);
        // Subtle puffy billow shaping on larger octaves creates realistic rounded cumulus turrets
        float billow = 1.0 - abs(n * 2.0 - 1.0);
        float s = (i < 2) ? mix(n, billow * billow, 0.35) : n;
        v += a * s;
        norm += a;
        p = ROT * p * 2.06 + vec2(19.7, -13.4);
        a *= 0.49;
    }
    return v / max(norm, 0.001);
}

float fbmSmooth(vec2 p, int octaves)
{
    float v = 0.0;
    float a = 0.52;
    float norm = 0.0;
    for (int i = 0; i < 4; i++)
    {
        if (i >= octaves) break;
        v += a * vnoise2(p);
        norm += a;
        p = ROT * p * 2.03 + vec2(13.1, -9.7);
        a *= 0.50;
    }
    return v / max(norm, 0.001);
}

float hgPhase(float cosTheta, float g)
{
    float g2 = g * g;
    return (1.0 - g2) / (4.0 * PI * pow(max(1.0 + g2 - 2.0 * g * cosTheta, 0.001), 1.5));
}

// Curved planetary sky shell (real Earth perspective: clouds shrink & curve gracefully to horizon!)
float shellDist(float rdy, float altMeters)
{
    const float R = 6371000.0;
    float b = R * max(rdy, 0.0001);
    return sqrt(b * b + 2.0 * R * altMeters + altMeters * altMeters) - b;
}

// Sculpted billowing cumulus density field (calibrated onto true fBm dynamic range [0.24..0.76])
float cumulusField(vec2 xz, float coverage, int octaves)
{
    vec2 wind = vec2(uTime * 0.015, uTime * 0.006);
    vec2 p = xz * 0.00034 + wind;
    vec2 warp = vec2(
        vnoise2(p * 1.15 + vec2(4.2, 8.1) + uTime * 0.0035),
        vnoise2(p * 1.15 + vec2(-6.3, 3.7) - uTime * 0.0028)
    ) - 0.5;
    float raw = fbmCumulus(p + warp * 0.36, octaves);
    // Stretch contrast cleanly from [0.26..0.74] -> [0..1] so coverage directly controls sky fraction!
    float n = smoothstep(0.25, 0.75, raw);
    // Crisp billowing turret detail along cloud edges
    float edgeDetail = vnoise2(p * 4.4 - wind * 1.5) - 0.5;
    float threshold = 1.0 - coverage;
    float d = smoothstep(threshold, threshold + 0.34, n + edgeDetail * 0.16);
    return clamp(d * (0.75 + 0.35 * d), 0.0, 1.0);
}

// High-altitude wispy cirrus ice-crystal streaks
float cirrusField(vec2 xz)
{
    vec2 wind = vec2(uTime * 0.007, -uTime * 0.003);
    vec2 p = xz * 0.00011 + wind;
    vec2 q = vec2(p.x * 2.5 + p.y * 0.75, p.y * 0.80 - p.x * 0.38);
    float w = vnoise2(q * 1.6) - 0.5;
    float c = fbmSmooth(q + vec2(w * 0.85, w * 0.35), 4);
    return smoothstep(0.56, 0.80, c);
}

// Multi-scale crisp twinkling stars with stellar colors & sweeping Arabian Milky Way
vec3 renderStars(vec3 rd, float nightVis)
{
    if (nightVis <= 0.01 || rd.y < 0.005) return vec3(0.0);
    float horizonExt = smoothstep(0.005, 0.13, rd.y);
    vec3 col = vec3(0.0);

    // Sweeping Milky Way ribbon with dark cosmic dust rifts
    vec3 galAxis = normalize(vec3(0.38, 0.42, -0.82));
    float galPlane = exp(-pow(dot(rd, galAxis) * 4.2, 2.0));
    float galCore = smoothstep(-0.15, 0.85, dot(rd, normalize(vec3(-0.55, 0.48, 0.68))));
    float mwCloud = vnoise3(rd * 6.5) * 0.62 + vnoise3(rd * 16.0) * 0.38;
    float dustRift = smoothstep(0.38, 0.72, vnoise3(rd * 10.5 + vec3(2.4, -1.7, 5.1)));
    vec3 mwTint = mix(vec3(0.16, 0.24, 0.48), vec3(0.42, 0.36, 0.32), galCore * 0.52);
    col += mwTint * galPlane * mwCloud * (1.0 - dustRift * 0.62) * (0.48 + uDesert * 0.28);

    // Layer 0: Bright hero stars (crisp pinpoint + soft glow)
    // Layer 1: Dense medium starfield
    // Layer 2: Fine sparkling background star dust
    for (int layer = 0; layer < 3; layer++)
    {
        float scale = (layer == 0) ? 72.0 : ((layer == 1) ? 148.0 : 250.0);
        vec3 p = rd * scale;
        vec3 cell = floor(p);
        vec3 rnd = hash33(cell + float(layer) * 97.3);
        vec3 starPos = cell + 0.20 + rnd * 0.60;
        float dist = length(p - starPos);
        float thresh = (layer == 0) ? 0.945 : ((layer == 1) ? 0.935 : 0.925);
        if (rnd.z > thresh)
        {
            float rank = (rnd.z - thresh) / (1.0 - thresh);
            float radius = (layer == 0) ? mix(0.11, 0.22, rank) : ((layer == 1) ? 0.14 : 0.11);
            float core = smoothstep(radius, 0.0, dist);
            core = core * core;
            float halo = (layer == 0) ? exp(-dist * 7.5) * 0.32 * rank : 0.0;
            // Realistic atmospheric twinkle
            float tw = 0.74 + 0.26 * sin(uTime * (2.0 + rnd.x * 4.8) + rnd.y * 62.8);
            // Stellar color temperature: blue-white Sirius/Rigel, pure white, warm gold Aldebaran
            vec3 tint = mix(vec3(0.68, 0.84, 1.0), vec3(1.0, 0.84, 0.58), rnd.x);
            float mag = (layer == 0) ? (2.4 + rank * 1.4) : ((layer == 1) ? 1.15 : 0.58);
            col += tint * (core + halo) * tw * mag;
        }
    }
    return col * nightVis * horizonExt;
}

void main()
{
    // Reconstruct exact 3D world view ray matching BeginMode3D camera
    vec2 ndc = vec2(fragTexCoord.x * 2.0 - 1.0, 1.0 - fragTexCoord.y * 2.0);
    vec3 rd = normalize(uCamFwd + uCamRight * (ndc.x * uAspect * uTanHalfFov) + uCamUp * (ndc.y * uTanHalfFov));

    vec3 sunDir = normalize(uSunVec);
    vec3 moonDir = normalize(uMoonVec);
    float sunEl = sunDir.y;
    float sunDot = dot(rd, sunDir);
    float moonDot = dot(rd, moonDir);

    // ---- 1. Vivid Physically-Inspired Rayleigh + Mie Atmospheric Sky Dome ----
    float elev = max(rd.y, 0.0);
    // Steep realistic atmospheric dome curve so rich sky blue appears gracefully above buildings/trees
    float rayleighT = pow(1.0 - clamp(elev * 1.40, 0.0, 1.0), 3.6);
    float zenithT = smoothstep(0.06, 0.58, elev);

    vec3 envTop = toLinear(uSkyTop);
    vec3 envHor = toLinear(uSkyHorizon);

    // Radiant daytime sky colors: crisp tropical Indonesian azure vs luminous sunlit Arabian sky
    vec3 dayZenith  = mix(vec3(0.025, 0.135, 0.52), vec3(0.022, 0.125, 0.48), uDesert);
    vec3 dayMid     = mix(vec3(0.115, 0.340, 0.76), vec3(0.135, 0.335, 0.72), uDesert);
    vec3 dayHorizon = mix(vec3(0.56, 0.75, 0.90),   vec3(0.76, 0.70, 0.58),   uDesert * 0.75);

    vec3 clearSky = mix(dayMid, dayZenith, zenithT);
    clearSky = mix(clearSky, dayHorizon, rayleighT);

    // Blend with EnvironmentState (handles rain & twilight smoothly)
    vec3 envSky = mix(envTop, envHor, rayleighT);
    float clearDay = clamp(uDaylight * (1.0 - uRain * 0.85), 0.0, 1.0);
    vec3 sky = mix(envSky, clearSky, clearDay * 0.82);

    // Velvet star-lit night sky (Muzdalifah & Malam Jumat)
    float nightFactor = clamp(1.0 - uDaylight * 2.1, 0.0, 1.0);
    vec3 nightZenith  = vec3(0.005, 0.012, 0.042);
    vec3 nightMid     = vec3(0.014, 0.028, 0.078);
    vec3 nightHorizon = mix(vec3(0.040, 0.056, 0.115), vec3(0.068, 0.060, 0.088), uDesert * 0.65);
    vec3 nightSky = mix(mix(nightMid, nightZenith, zenithT), nightHorizon, rayleighT);
    sky = mix(sky, nightSky, nightFactor * (1.0 - uRain * 0.45));

    // Golden Hour / Sunrise / Sunset / Twilight glow (05:30-07:45 & 16:30-18:45!)
    float golden = clamp(1.0 - abs(sunEl - 0.10) * 2.45, 0.0, 1.0) * smoothstep(-0.20, 0.03, sunEl) * (1.0 - uRain * 0.82);
    float sunSide = smoothstep(-0.30, 0.95, sunDot);
    float horizonBand = exp(-elev * 6.2);
    vec3 sunsetGold = vec3(1.75, 0.54, 0.14);
    vec3 sunsetRose = vec3(0.62, 0.24, 0.36);
    sky += mix(sunsetRose * 0.42, sunsetGold, sunSide) * golden * horizonBand * 0.95;

    // Subtle sunlit horizon mist that matches stylized.fs distance fog cleanly
    float horizonMist = exp(-elev * 14.0);
    vec3 mistCol = mix(mix(nightHorizon, dayHorizon, uDaylight), envHor, 0.35) * (1.0 + golden * 0.35 * sunSide);
    sky = mix(sky, mistCol, horizonMist * 0.48);

    // ---- 2. Living Sun: Photosphere Disc, Solar Corona & Mie Atmospheric Glow ----
    float sunVis = smoothstep(-0.08, 0.05, sunEl) * (1.0 - uRain * 0.86);
    if (sunVis > 0.001)
    {
        vec3 sunTint = mix(vec3(1.65, 0.62, 0.20), vec3(1.22, 1.10, 0.90), smoothstep(0.0, 0.38, sunEl));
        // Wide atmospheric Mie bloom + luminous inner corona + subtle animated shimmer
        float mieWide = pow(max(sunDot, 0.0), 4.5) * 0.26;
        float mieMid  = pow(max(sunDot, 0.0), 28.0) * 0.62;
        float mieCore = pow(max(sunDot, 0.0), 220.0) * 1.65;
        // Subtle radial crepuscular diffraction rays around sun corona
        vec3 sRight = normalize(cross(vec3(0.0, 1.0, 0.0), sunDir));
        vec3 sUp = cross(sunDir, sRight);
        float ang = atan(dot(rd, sUp), dot(rd, sRight));
        float rays = 0.82 + 0.18 * sin(ang * 7.0 + uTime * 0.25) * cos(ang * 11.0 - uTime * 0.18);
        sky += sunTint * (mieWide * (0.65 + golden * 1.1) + mieMid * rays + mieCore) * sunVis;

        // Blazing limb-darkened solar disc
        float cosDisc = 0.99930; // crisp visible solar disc (~2.1 deg artistic size)
        float disc = smoothstep(cosDisc - 0.00045, cosDisc + 0.00020, sunDot);
        float horizonClip = smoothstep(-0.015, 0.012, rd.y);
        sky += sunTint * vec3(5.5, 5.0, 4.0) * disc * horizonClip * sunVis;
    }

    // ---- 3. Night Sky: Sparkling Stars, Milky Way & Textured Cratered Moon ----
    float starVis = clamp((1.0 - uDaylight * 2.2) * (1.0 - uRain * 0.92), 0.0, 1.0);
    sky += renderStars(rd, starVis);

    float moonVis = smoothstep(-0.05, 0.10, moonDir.y) * clamp(1.0 - uDaylight * 1.35, 0.0, 1.0) * (1.0 - uRain * 0.85);
    if (moonVis > 0.001)
    {
        vec3 moonHalo = vec3(0.45, 0.60, 0.92);
        sky += moonHalo * (pow(max(moonDot, 0.0), 14.0) * 0.18 + pow(max(moonDot, 0.0), 140.0) * 0.55) * moonVis;

        const float moonRad = 0.036;
        float cosM = cos(moonRad);
        if (moonDot > cosM - 0.002)
        {
            vec3 mRight = normalize(cross(vec3(0.0, 1.0, 0.0), moonDir));
            vec3 mUp = cross(moonDir, mRight);
            vec2 mUv = vec2(dot(rd, mRight), dot(rd, mUp)) / moonRad;
            float r2 = dot(mUv, mUv);
            if (r2 < 1.04)
            {
                float edge = smoothstep(1.02, 0.90, r2);
                float mz = sqrt(max(0.0, 1.0 - min(r2, 1.0)));
                vec3 mNorm = normalize(vec3(mUv, mz));
                float maria = vnoise3(mNorm * 3.6 + vec3(1.2, 4.1, -2.0)) * 0.64
                            + vnoise3(mNorm * 9.8 + vec3(-3.1, 0.8, 2.7)) * 0.36;
                float craters = smoothstep(0.30, 0.70, maria);
                float albedoM = mix(0.54, 1.08, craters);
                vec3 moonSunL = normalize(vec3(0.42, 0.22, 0.88));
                float phase = smoothstep(-0.20, 0.35, dot(mNorm, moonSunL));
                vec3 moonLit = vec3(1.00, 0.98, 0.92) * albedoM * (0.16 + 0.84 * phase) * 1.75;
                sky = mix(sky, moonLit, edge * moonVis * smoothstep(-0.01, 0.02, rd.y));
            }
        }
    }

    // ---- 4. Multi-Layer Living Volumetric-Style Clouds ----
    if (rd.y > 0.002)
    {
        float cloudFade = smoothstep(0.004, 0.090, rd.y);
        vec3 lightDir = (sunEl > -0.05) ? sunDir : moonDir;
        float cosLight = dot(rd, lightDir);

        // Layer A: High-altitude wispy cirrus ice streaks
        if (uQuality > 0.5 && uRain < 0.85)
        {
            float dCirrus = shellDist(rd.y, 5600.0);
            vec2 xzC = rd.xz * dCirrus;
            float cir = cirrusField(xzC) * (0.42 + uDesert * 0.16) * (1.0 - uRain * 0.75);
            if (cir > 0.005)
            {
                vec3 cirDay = mix(vec3(1.08, 1.12, 1.18), vec3(1.65, 0.82, 0.44), golden * (0.45 + 0.55 * sunSide));
                vec3 cirCol = mix(vec3(0.08, 0.12, 0.24), cirDay, clamp(uDaylight * 1.25 + golden * 0.65, 0.0, 1.0));
                cirCol += vec3(0.45, 0.34, 0.22) * pow(max(sunDot, 0.0), 7.0) * sunVis;
                sky = mix(sky, cirCol, cir * cloudFade * 0.55);
            }
        }

        // Layer B: Sculpted 3D-Lit Cumulus Deck with Beer-Lambert Self-Shadowing & Silver Lining!
        float dCum = shellDist(rd.y, 1450.0);
        vec2 xz = rd.xz * dCum;
        // Vivid cerulean sky with distinct sculptural white cumulus clouds over Indonesia; crisp scattered desert clouds over Hejaz
        float baseCover = mix(0.45, 0.34, uDesert);
        float coverage = mix(baseCover, 0.88, uRain);
        int octaves = (uQuality > 1.5) ? 5 : ((uQuality > 0.5) ? 4 : 3);
        float dens = cumulusField(xz, coverage, octaves);

        if (dens > 0.004)
        {
            // 3-step light march toward sun/moon for volumetric 3D tops & shadowed bellies
            vec2 lStep = normalize(lightDir.xz + vec2(0.0001)) * mix(145.0, 240.0, clamp(1.0 - lightDir.y, 0.0, 1.0));
            float shadowAcc = 0.0;
            if (uQuality > 0.5)
            {
                shadowAcc += cumulusField(xz + lStep * 0.75, coverage, octaves - 1) * 0.52;
                shadowAcc += cumulusField(xz + lStep * 1.75, coverage, octaves - 1) * 0.38;
                shadowAcc += cumulusField(xz + lStep * 3.10, coverage, max(2, octaves - 2)) * 0.24;
            }
            else
            {
                shadowAcc = cumulusField(xz + lStep * 1.3, coverage, 2) * 0.90;
            }

            // Beer-Lambert transmittance + powder effect (bright fluffy sunlit rims, sculpted shaded cores)
            float beer = exp(-shadowAcc * mix(1.65, 2.55, uRain));
            float powder = 1.0 - exp(-dens * 3.8);
            float directLight = beer * (0.36 + 0.64 * powder);

            // Henyey-Greenstein forward scattering for radiant golden/silver-lining cloud rims!
            float phase = mix(hgPhase(cosLight, 0.66), hgPhase(cosLight, -0.22), 0.30);
            float silverLining = clamp(phase * 2.2, 0.0, 2.6) * (1.0 - dens * 0.50);

            // Vivid photographic cloud illumination palette
            vec3 sunLitCol = mix(vec3(1.68, 1.64, 1.56), vec3(2.05, 0.92, 0.42), golden * 0.92);
            vec3 moonLitCol = vec3(0.24, 0.33, 0.52) * (0.55 + 0.45 * moonVis);
            vec3 directCol = mix(moonLitCol, sunLitCol, clamp(uDaylight * 1.3 + golden * 0.7, 0.0, 1.0));
            directCol *= (1.0 - uRain * 0.72);

            vec3 shadowDay = mix(vec3(0.26, 0.38, 0.60), vec3(0.52, 0.34, 0.46), golden * 0.78);
            vec3 shadowNight = vec3(0.025, 0.042, 0.095);
            vec3 shadowRain = vec3(0.12, 0.14, 0.19) * (0.28 + 0.72 * uDaylight);
            vec3 ambCloud = mix(mix(shadowNight, shadowDay, uDaylight), shadowRain, uRain * 0.88);

            vec3 cloudCol = ambCloud * (0.72 + 0.34 * (1.0 - dens * 0.45))
                          + directCol * (directLight * 0.96 + silverLining * 0.58);

            // Graceful aerial perspective into distant horizon haze
            float aerial = smoothstep(0.005, 0.22, rd.y);
            cloudCol = mix(mistCol, cloudCol, 0.34 + 0.66 * aerial);

            // Keep night clouds slightly more wispy so stars & moon peek through dramatically
            float nightOpacity = mix(0.62, 0.94, uDaylight);
            float alpha = clamp(dens * cloudFade * mix(nightOpacity, 0.98, uRain), 0.0, 1.0);
            sky = mix(sky, cloudCol, alpha);
        }
    }
    else
    {
        float below = clamp(-rd.y * 5.0, 0.0, 1.0);
        sky = mix(mistCol, mistCol * 0.72, below);
    }

    // Exact same ACES filmic tone mapping & gamma curve as stylized.fs for seamless horizon blending!
    sky = filmic(sky * 1.04);
    finalColor = vec4(pow(sky, vec3(1.0 / 2.2)), 1.0);
}

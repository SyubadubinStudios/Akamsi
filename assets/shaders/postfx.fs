#version 330
// Final pass: warm tropical grade, soft vignette and a whisper of chromatic softness at the edges.
in vec2 fragTexCoord;
in vec4 fragColor;
uniform sampler2D texture0;
uniform vec2 uResolution;
uniform float uVignette;
uniform float uWarmth;
uniform float uSaturation;
out vec4 finalColor;

void main()
{
    vec2 uv = fragTexCoord;
    vec3 c = texture(texture0, uv).rgb;
    // FXAA-lite: blend with neighbours where luminance contrast is high
    vec2 px = 1.0 / uResolution;
    vec3 n = texture(texture0, uv + vec2(0.0, px.y)).rgb;
    vec3 s = texture(texture0, uv - vec2(0.0, px.y)).rgb;
    vec3 e = texture(texture0, uv + vec2(px.x, 0.0)).rgb;
    vec3 w = texture(texture0, uv - vec2(px.x, 0.0)).rgb;
    float lc = dot(c, vec3(0.299, 0.587, 0.114));
    float edge = abs(dot(n + s + e + w, vec3(0.299, 0.587, 0.114)) * 0.25 - lc);
    c = mix(c, (n + s + e + w + c) * 0.2, clamp(edge * 4.0, 0.0, 0.6));

    float l = dot(c, vec3(0.299, 0.587, 0.114));
    c = mix(vec3(l), c, uSaturation);
    c *= mix(vec3(1.0), vec3(1.05, 1.0, 0.93), uWarmth);
    vec2 q = uv - 0.5;
    float vig = 1.0 - dot(q, q) * uVignette * 1.6;
    finalColor = vec4(c * vig, 1.0);
}

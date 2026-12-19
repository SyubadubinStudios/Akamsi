#version 330
// Akamsi stylized shading — instanced path (raylib DrawMeshInstanced): vegetation, props, buildings
in vec3 vertexPosition;
in vec2 vertexTexCoord;
in vec3 vertexNormal;
in vec4 vertexColor;
in mat4 instanceTransform;

uniform mat4 mvp;
uniform float uTime;
uniform float uWind;

out vec3 fragPosition;
out vec2 fragMaterial;
out vec3 fragNormal;
out vec4 fragColor;

void main()
{
    vec4 world = instanceTransform * vec4(vertexPosition, 1.0);
    // gentle wind sway for tall things (scaled by local height)
    float sway = uWind * max(vertexPosition.y - 1.5, 0.0) * 0.025;
    world.x += sin(uTime * 1.3 + world.z * 0.25) * sway;
    world.z += cos(uTime * 1.1 + world.x * 0.25) * sway * 0.6;
    fragPosition = world.xyz;
    fragMaterial = vertexTexCoord;
    fragNormal = normalize(mat3(instanceTransform) * vertexNormal);
    fragColor = vertexColor;
    gl_Position = mvp * world;
}

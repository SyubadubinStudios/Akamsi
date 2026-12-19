#version 330
// Akamsi stylized semi-realistic shading — per-object path (raylib DrawMesh)
in vec3 vertexPosition;
in vec2 vertexTexCoord;   // x = emissive, y = roughness (prefab meshes carry material data here)
in vec3 vertexNormal;
in vec4 vertexColor;

uniform mat4 mvp;
uniform mat4 matModel;
uniform mat4 matNormal;

out vec3 fragPosition;
out vec2 fragMaterial;
out vec3 fragNormal;
out vec4 fragColor;

void main()
{
    vec4 world = matModel * vec4(vertexPosition, 1.0);
    fragPosition = world.xyz;
    fragMaterial = vertexTexCoord;
    fragNormal = normalize(mat3(matNormal) * vertexNormal);
    fragColor = vertexColor;
    gl_Position = mvp * vec4(vertexPosition, 1.0);
}

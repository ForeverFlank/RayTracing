#version 430 core

layout (location = 0) in vec3 aPos;
	
out vec2 vTexCoord;
	
void main()
{
    vTexCoord = vec2(0.5) + 0.5 * aPos.xy;
    gl_Position = vec4(aPos, 1.0);
}
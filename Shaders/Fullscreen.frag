#version 430 core

in vec2 vTexCoord;
out vec4 fFragColor;
	
layout (location = 2) uniform sampler2D uTexture;
	
void main()
{             
    vec3 color = texture(uTexture, vTexCoord).rgb;      
    fFragColor = vec4(color, 1.0);
}
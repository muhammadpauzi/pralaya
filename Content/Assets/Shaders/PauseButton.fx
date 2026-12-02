// PauseButton.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
// Centered triangular hover gradient and animated specular sweep along bottom border.

float Time;
float Hovered;

Texture2D SpriteTexture : register(t0);
SamplerState SpriteTextureSampler : register(s0)
{
    AddressU = Clamp;
    AddressV = Clamp;
    Filter = Linear;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    // Sample SpriteTexture so MonoGame binds the SpriteBatch texture slot cleanly
    float4 texSample = SpriteTexture.Sample(SpriteTextureSampler, input.TextureCoordinates);

    float2 uv = input.TextureCoordinates;
    float4 baseBg = float4(0.07, 0.11, 0.095, 0.88);
    float4 hoverTint = float4(0.16, 0.42, 0.30, 0.94);

    float centerDist = abs(uv.x - 0.5) * 2.0;
    float triGrad = saturate(1.0 - centerDist) * Hovered;

    float sweepPos = frac(Time * 0.65);
    float bottomBand = smoothstep(0.84, 0.98, uv.y);
    float sweepBeam = exp(-pow((uv.x - sweepPos) * 7.0, 2.0)) * bottomBand * Hovered;

    float4 col = lerp(baseBg, hoverTint, triGrad * 0.85);
    col.rgb += float3(0.35, 0.95, 0.68) * sweepBeam * 0.65;

    return col * input.Color * texSample.a;
}

technique PauseButton
{
    pass P0
    {
        PixelShader = compile ps_6_0 MainPS();
    }
}

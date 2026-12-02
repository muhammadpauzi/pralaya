// AsciiCrt.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
// Subtle horizontal CRT scanlines and phosphor glow for the ASCII Tactical Terminal UI.

float ScreenHeight;
float ScanlineIntensity;
float GlowStrength;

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
    float4 baseCol = SpriteTexture.Sample(SpriteTextureSampler, input.TextureCoordinates) * input.Color;

    float height = ScreenHeight > 1.0 ? ScreenHeight : 720.0;
    float scan = sin(input.TextureCoordinates.y * height * 3.14159265) * 0.5 + 0.5;
    float scanFactor = 1.0 - (scan * ScanlineIntensity);

    float luma = dot(baseCol.rgb, float3(0.299, 0.587, 0.114));
    float3 glow = baseCol.rgb * (luma * GlowStrength);

    return float4((baseCol.rgb * scanFactor) + glow, baseCol.a);
}

technique AsciiCrt
{
    pass P0
    {
        PixelShader = compile ps_6_0 MainPS();
    }
}

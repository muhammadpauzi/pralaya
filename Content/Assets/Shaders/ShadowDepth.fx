/**
 * ShadowDepth.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
 * Menggambar model dari sudut pandang cahaya (matahari atau lampu) dan menyimpan jarak tiap pixel ke titik asal
 * cahaya, dibagi jangkauannya (0..1), ke shadow map (render target Single). Dibaca kembali oleh Lighting.fxh.
 * Pasangannya di C#: Pralaya.Engine/Rendering/ShadowDepthEffect.cs dan ShadowRenderer.cs.
 */

matrix World;
matrix ShadowViewProjection;
float3 ShadowOrigin;
float ShadowRange;

// Hanya posisi yang dibutuhkan; elemen ModelVertex lain (normal, warna, UV) diabaikan.
struct VertexShaderInput
{
    float4 Position : POSITION0;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
};

VertexShaderOutput MainVS(VertexShaderInput input)
{
    VertexShaderOutput output;
    float4 worldPosition = mul(input.Position, World);
    output.Position = mul(worldPosition, ShadowViewProjection);
    output.WorldPosition = worldPosition.xyz;
    return output;
}

float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    return float4(length(input.WorldPosition - ShadowOrigin) / ShadowRange, 0.0, 0.0, 1.0);
}

technique ShadowDepth
{
    pass P0
    {
        VertexShader = compile vs_6_0 MainVS();
        PixelShader = compile ps_6_0 MainPS();
    }
}

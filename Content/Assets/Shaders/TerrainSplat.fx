// TerrainSplat.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
// 4-channel VertexColor splatting (R=Grass, G=Dirt, B=Sand, A=Asphalt) + world-space UV + procedural noise.

matrix World;
matrix View;
matrix Projection;

float TileScale;
float NoiseStrength;

Texture2D GrassTexture : register(t0);
SamplerState GrassSampler : register(s0)
{
    AddressU = Wrap;
    AddressV = Wrap;
    Filter = Linear;
};

Texture2D DirtTexture : register(t1);
SamplerState DirtSampler : register(s1)
{
    AddressU = Wrap;
    AddressV = Wrap;
    Filter = Linear;
};

Texture2D SandTexture : register(t2);
SamplerState SandSampler : register(s2)
{
    AddressU = Wrap;
    AddressV = Wrap;
    Filter = Linear;
};

Texture2D AsphaltTexture : register(t3);
SamplerState AsphaltSampler : register(s3)
{
    AddressU = Wrap;
    AddressV = Wrap;
    Filter = Linear;
};

struct VertexShaderInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 SplatWeights : COLOR0;
    float2 WorldXZ : TEXCOORD0;
};

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);

    float a = Hash21(i);
    float b = Hash21(i + float2(1.0, 0.0));
    float c = Hash21(i + float2(0.0, 1.0));
    float d = Hash21(i + float2(1.0, 1.0));

    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

VertexShaderOutput MainVS(VertexShaderInput input)
{
    VertexShaderOutput output;
    float4 worldPos = mul(input.Position, World);
    float4 viewPos = mul(worldPos, View);
    output.Position = mul(viewPos, Projection);
    output.SplatWeights = input.Color;
    output.WorldXZ = worldPos.xz;
    return output;
}

float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    float scale = TileScale > 0.0001 ? TileScale : 0.25;
    float2 uv = input.WorldXZ * scale;

    float4 grass = GrassTexture.Sample(GrassSampler, uv);
    float4 dirt = DirtTexture.Sample(DirtSampler, uv);
    float4 sand = SandTexture.Sample(SandSampler, uv);
    float4 asphalt = AsphaltTexture.Sample(AsphaltSampler, uv);

    float n = (ValueNoise(input.WorldXZ * 1.75) - 0.5) * NoiseStrength;
    float4 w = max(input.SplatWeights + float4(n, -n, n * 0.5, -n * 0.5), 0.0001);
    w /= (w.r + w.g + w.b + w.a);

    float4 finalColor = grass * w.r + dirt * w.g + sand * w.b + asphalt * w.a;
    return float4(finalColor.rgb, 1.0);
}

technique TerrainSplat
{
    pass P0
    {
        VertexShader = compile vs_6_0 MainVS();
        PixelShader = compile ps_6_0 MainPS();
    }
}

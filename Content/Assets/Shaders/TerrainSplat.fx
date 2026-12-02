// TerrainSplat.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
// 4-channel VertexColor splatting (R=Grass, G=Dirt, B=Sand, A=Asphalt) + world-space UV + procedural noise.
//
// Konsep "texture splatting": setiap vertex terrain menyimpan 4 bobot material di VertexColor RGBA.
// GPU menginterpolasi bobot itu antar vertex, lalu pixel shader mencampur 4 tekstur sesuai bobotnya.
// Inilah kenapa terrain tampil MERAH saat digambar dengan BasicEffect biasa: R = bobot rumput.

// Matriks transformasi standar: lokal -> dunia -> kamera -> layar
matrix World;
matrix View;
matrix Projection;

float TileScale;     // berapa kali tekstur diulang per meter dunia
float NoiseStrength; // seberapa kuat noise mengacak batas antar material

// Satu pasang tekstur + sampler per material, masing-masing dengan register eksplisit t#/s#
// (wajib di DesktopVK). Wrap = tekstur diulang tanpa batas (tiling).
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

// Data per vertex dari VertexPositionColorTexture di TerrainChunkMesh.cs
struct VertexShaderInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;     // bobot splat RGBA
    float2 TexCoord : TEXCOORD0;
};

// Data yang diteruskan (dan diinterpolasi otomatis) dari vertex shader ke pixel shader
struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 SplatWeights : COLOR0;
    float2 WorldXZ : TEXCOORD0; // posisi dunia di bidang datar, dipakai sebagai UV
};

// Hash murah: mengubah koordinat 2D menjadi angka pseudo-acak 0..1 (selalu sama untuk input sama)
float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

// Value noise: hash di 4 sudut sel grid lalu diinterpolasi halus -> noise yang mulus, bukan bintik
float ValueNoise(float2 p)
{
    float2 i = floor(p); // indeks sel grid
    float2 f = frac(p);  // posisi di dalam sel (0..1)
    float2 u = f * f * (3.0 - 2.0 * f); // kurva smoothstep agar transisi antar sel tidak patah

    float a = Hash21(i);
    float b = Hash21(i + float2(1.0, 0.0));
    float c = Hash21(i + float2(0.0, 1.0));
    float d = Hash21(i + float2(1.0, 1.0));

    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

VertexShaderOutput MainVS(VertexShaderInput input)
{
    VertexShaderOutput output;
    // mul(vektor, matriks): urutan baris-vektor yang dipakai MonoGame/XNA
    float4 worldPos = mul(input.Position, World);
    float4 viewPos = mul(worldPos, View);
    output.Position = mul(viewPos, Projection);
    output.SplatWeights = input.Color;
    output.WorldXZ = worldPos.xz;
    return output;
}

float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    // UV dari posisi dunia (bukan UV mesh) agar tekstur menyambung mulus antar chunk
    float scale = TileScale > 0.0001 ? TileScale : 0.25;
    float2 uv = input.WorldXZ * scale;

    float4 grass = GrassTexture.Sample(GrassSampler, uv);
    float4 dirt = DirtTexture.Sample(DirtSampler, uv);
    float4 sand = SandTexture.Sample(SandSampler, uv);
    float4 asphalt = AsphaltTexture.Sample(AsphaltSampler, uv);

    // Noise menggeser bobot sedikit agar batas material terlihat organik, bukan garis lurus antar vertex
    float n = (ValueNoise(input.WorldXZ * 1.75) - 0.5) * NoiseStrength;
    float4 w = max(input.SplatWeights + float4(n, -n, n * 0.5, -n * 0.5), 0.0001);
    // Normalisasi: total bobot = 1 agar hasil campuran tidak lebih terang/gelap dari aslinya
    w /= (w.r + w.g + w.b + w.a);

    float4 finalColor = grass * w.r + dirt * w.g + sand * w.b + asphalt * w.a;
    return float4(finalColor.rgb, 1.0); // terrain selalu opaque
}

technique TerrainSplat
{
    pass P0
    {
        VertexShader = compile vs_6_0 MainVS();
        PixelShader = compile ps_6_0 MainPS();
    }
}

/**
 * TerrainSplat.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
 * Mencampur 4 tekstur tanah (R=Rumput, G=Tanah, B=Pasir, A=Aspal) memakai warna vertex,
 * koordinat dunia agar gambar tidak putus antar petak, dan pola acak agar perbatasannya alami.
 *
 * Konsep pencampuran tekstur (texture splatting): setiap sudut tanah (vertex) menyimpan 4 takaran bahan
 * di dalam warna RGBA-nya. GPU mencampur takaran itu secara halus di antara sudut-sudut, lalu pixel shader
 * menggabungkan 4 tekstur sesuai takaran tersebut. Itulah sebabnya tanah tampak MERAH jika digambar dengan efek biasa.
 */

// Matriks standar untuk mengubah posisi 3D: posisi lokal -> dunia 3D -> kamera -> layar 2D.
matrix World;
matrix View;
matrix Projection;

float TileScale;     // Seberapa rapat tekstur diulang per meter di dunia game.
float NoiseStrength; // Seberapa kuat pola acak mengaburkan batas lurus antar jenis tanah.

/**
 * Satu pasang tekstur dan pengaturnya untuk setiap jenis tanah, masing-masing memakai nomor slot t#/s#
 * yang wajib ditulis di DesktopVK. Mode Wrap membuat tekstur diulang terus tanpa batas.
 */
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

// Data setiap sudut tanah (vertex) yang dikirim dari TerrainChunkMesh.cs.
struct VertexShaderInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;     // Takaran campuran 4 tekstur (RGBA).
    float2 TexCoord : TEXCOORD0;
};

// Data yang diteruskan dan dicampur otomatis oleh GPU dari vertex shader ke pixel shader.
struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 SplatWeights : COLOR0;
    float2 WorldXZ : TEXCOORD0; // Posisi mendatar di dunia game, dipakai sebagai koordinat tekstur.
};

// Fungsi acak ringan: mengubah koordinat 2D menjadi angka acak 0..1 yang selalu sama untuk posisi yang sama.
float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

// Menghasilkan pola acak yang halus (bukan bintik kasar) dengan mencampur nilai acak di 4 sudut kotak.
float ValueNoise(float2 p)
{
    float2 i = floor(p); // Indeks kotak kisi-kisi.
    float2 f = frac(p);  // Posisi di dalam kotak (0..1).
    float2 u = f * f * (3.0 - 2.0 * f); // Kurva penghalus agar transisi antar kotak tidak patah.

    float a = Hash21(i);
    float b = Hash21(i + float2(1.0, 0.0));
    float c = Hash21(i + float2(0.0, 1.0));
    float d = Hash21(i + float2(1.0, 1.0));

    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

VertexShaderOutput MainVS(VertexShaderInput input)
{
    VertexShaderOutput output;
    // Urutan perkalian mul(vektor, matriks) yang digunakan oleh MonoGame/XNA.
    float4 worldPos = mul(input.Position, World);
    float4 viewPos = mul(worldPos, View);
    output.Position = mul(viewPos, Projection);
    output.SplatWeights = input.Color;
    output.WorldXZ = worldPos.xz;
    return output;
}

float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    // Koordinat tekstur diambil dari posisi dunia agar sambungan tekstur antar petak tanah (chunk) tidak terputus.
    float scale = TileScale > 0.0001 ? TileScale : 0.25;
    float2 uv = input.WorldXZ * scale;

    float4 grass = GrassTexture.Sample(GrassSampler, uv);
    float4 dirt = DirtTexture.Sample(DirtSampler, uv);
    float4 sand = SandTexture.Sample(SandSampler, uv);
    float4 asphalt = AsphaltTexture.Sample(AsphaltSampler, uv);

    // Pola acak menggeser takaran sedikit supaya perbatasan tanah tampak alami, bukan garis lurus kaku.
    float n = (ValueNoise(input.WorldXZ * 1.75) - 0.5) * NoiseStrength;
    float4 w = max(input.SplatWeights + float4(n, -n, n * 0.5, -n * 0.5), 0.0001);
    // Pastikan jumlah seluruh takaran = 1 agar warna hasil campuran tidak menjadi terlalu terang atau gelap.
    w /= (w.r + w.g + w.b + w.a);

    float4 finalColor = grass * w.r + dirt * w.g + sand * w.b + asphalt * w.a;
    return float4(finalColor.rgb, 1.0); // Permukaan tanah selalu padat dan tidak tembus pandang.
}

technique TerrainSplat
{
    pass P0
    {
        VertexShader = compile vs_6_0 MainVS();
        PixelShader = compile ps_6_0 MainPS();
    }
}

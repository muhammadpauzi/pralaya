/**
 * TerrainSplat.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
 * Mencampur 4 tekstur tanah (R=Rumput, G=Tanah, B=Pasir, A=Aspal) memakai warna vertex, ditambah tekstur ke-5
 * (kerikil sungai) di bagian tanah yang lebih rendah dari permukaan (dasar sungai/kolam).
 * Cahaya siang-malam dan kabut dinamis dari Atmosphere.fxh, bayangan dan lampu dari Lighting.fxh (sama dengan LitModel.fx).
 *
 * Kenapa dipisah dari LitModel.fx: tanah tidak memakai satu warna solid, melainkan 5 tekstur berulang berbasis koordinat dunia XZ.
 * Konteks: dipakai oleh `TerrainSplatEffect.cs` dan `TerrainChunkMesh.cs` saat menggambar petak tanah (terrain chunk) setiap frame.
 * Konsep pencampuran tekstur (texture splatting): setiap sudut tanah (vertex) menyimpan 4 takaran bahan
 * di dalam warna RGBA-nya. GPU mencampur takaran itu secara halus di antara sudut-sudut, lalu pixel shader
 * menggabungkan 4 tekstur sesuai takaran tersebut. Itulah sebabnya tanah tampak MERAH jika digambar dengan efek biasa.
 * Contoh: vertex dengan `Color = (1, 0, 0, 0)` menampilkan 100% rumput, sedangkan `(0.5, 0.5, 0, 0)` mencampur rumput dan tanah.
 */

/**
 * Matriks standar untuk mengubah posisi 3D: posisi lokal -> dunia 3D -> kamera -> layar 2D.
 * - World: Identity, karena titik tanah sudah di posisi dunia.
 * - View & Projection: kamera isometrik yang mengikuti pemain.
 */
matrix World;
matrix View;
matrix Projection;

// Cahaya siang-malam, kabut dinamis, dan ValueNoise bersama; lalu bayangan matahari dan lampu.
#include "Atmosphere.fxh"
#include "Lighting.fxh"

/**
 * Parameter yang diatur dari C# (TerrainSplatEffect) tanpa perlu mengompilasi ulang shader.
 * Tanpa nilai awal di sini agar DXC tidak memberi peringatan $Globals.
 */
float TileScale;        // Pengulangan tekstur per meter (0.25 = satu gambar penuh tiap 4 meter).
float NoiseStrength;    // Seberapa kuat pola acak + "tinggi" tekstur mengacak batas antar jenis tanah.
float BlendSharpness;   // Lebar zona campuran di batas tanah (kecil = batas tegas seperti tanah sungguhan).
float RiverBedDepth;    // Kedalaman dasar sungai (meter, positif); kerikil penuh di kedalaman ini.
float VariationScale;   // Frekuensi variasi terang-gelap skala besar per meter (menyamarkan pola tekstur yang berulang).

/**
 * Satu pasang tekstur dan pengaturnya untuk setiap jenis tanah, masing-masing memakai nomor slot t#/s#
 * yang wajib ditulis di DesktopVK. Wrap = tekstur diulang terus; Anisotropic = tetap tajam dilihat miring (kamera isometrik).
 */
Texture2D GrassTexture : register(t0);
SamplerState GrassSampler : register(s0)
{
    AddressU = Wrap;
    AddressV = Wrap;
    Filter = Anisotropic;
    MaxAnisotropy = 8;
};

Texture2D DirtTexture : register(t1);
SamplerState DirtSampler : register(s1)
{
    AddressU = Wrap;
    AddressV = Wrap;
    Filter = Anisotropic;
    MaxAnisotropy = 8;
};

Texture2D SandTexture : register(t2);
SamplerState SandSampler : register(s2)
{
    AddressU = Wrap;
    AddressV = Wrap;
    Filter = Anisotropic;
    MaxAnisotropy = 8;
};

Texture2D AsphaltTexture : register(t3);
SamplerState AsphaltSampler : register(s3)
{
    AddressU = Wrap;
    AddressV = Wrap;
    Filter = Anisotropic;
    MaxAnisotropy = 8;
};

Texture2D PebblesTexture : register(t4);
SamplerState PebblesSampler : register(s4)
{
    AddressU = Wrap;
    AddressV = Wrap;
    Filter = Anisotropic;
    MaxAnisotropy = 8;
};

/**
 * Ambient occlusion tanah (GroundOcclusion.cs di Core, dipanggang sekali): R = seberapa tertutup tanah di titik itu
 * (dekat kaki dinding, furnitur, peti). Linear agar 4 titik per meter tercampur halus.
 */
Texture2D GroundOcclusionMap : register(t5);
SamplerState GroundOcclusionSampler : register(s5)
{
    AddressU = Clamp;
    AddressV = Clamp;
    Filter = Linear;
};
float2 GroundOcclusionOrigin;     // Pojok dunia (X, Z) tekstur occlusion.
float GroundOcclusionInverseSize; // 1 / lebar dunia yang dicakup tekstur (meter).
float GroundOcclusionStrength;    // 0 = mati, 1 = sudut tertutup penuh menjadi hitam.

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
    float3 WorldPosition : TEXCOORD0; // Posisi dunia: XZ untuk koordinat tekstur, Y untuk kedalaman sungai.
};

// Kecerahan (luminance) warna; dipakai sebagai perkiraan "tinggi" butiran tekstur (batu terang menonjol, celah gelap).
float Luminance(float3 color)
{
    return dot(color, float3(0.299, 0.587, 0.114));
}

VertexShaderOutput MainVS(VertexShaderInput input)
{
    VertexShaderOutput output;
    // Urutan perkalian mul(vektor, matriks) yang digunakan oleh MonoGame/XNA.
    float4 worldPos = mul(input.Position, World);
    float4 viewPos = mul(worldPos, View);
    output.Position = mul(viewPos, Projection);
    output.SplatWeights = input.Color;
    output.WorldPosition = worldPos.xyz;
    return output;
}

float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    // Koordinat tekstur diambil dari posisi dunia agar sambungan tekstur antar petak tanah (chunk) tidak terputus.
    float2 worldXZ = input.WorldPosition.xz;
    float2 uv = worldXZ * TileScale;

    float4 grass = GrassTexture.Sample(GrassSampler, uv);
    float4 dirt = DirtTexture.Sample(DirtSampler, uv);
    float4 sand = SandTexture.Sample(SandSampler, uv);
    float4 asphalt = AsphaltTexture.Sample(AsphaltSampler, uv);

    /**
     * Height blend: tiap jenis tanah mendapat "tinggi" = takaran + (butiran tekstur + pola acak) x NoiseStrength.
     * Hanya jenis yang tingginya dekat dengan yang tertinggi (selisih < BlendSharpness) yang ikut tampil.
     * Hasilnya batas tanah berliku mengikuti butiran (rumput menyela di antara batu) dan tidak ada bintik
     * di area satu jenis saja (takaran 0 tidak pernah bisa menyusul takaran 1).
     */
    float noiseA = ValueNoise(worldXZ * 1.3);
    float noiseB = ValueNoise(worldXZ * 1.3 + 17.0);
    float4 grain = float4(Luminance(grass.rgb), Luminance(dirt.rgb), Luminance(sand.rgb), Luminance(asphalt.rgb));
    float4 heights = input.SplatWeights + (grain * 0.5 + float4(noiseA, noiseB, 1.0 - noiseA, 1.0 - noiseB) * 0.5) * NoiseStrength;
    float highest = max(max(heights.r, heights.g), max(heights.b, heights.a));
    float4 w = max(heights - (highest - BlendSharpness), 0.0);
    // Pastikan jumlah seluruh takaran = 1 agar warna hasil campuran tidak menjadi terlalu terang atau gelap.
    w /= (w.r + w.g + w.b + w.a);

    float3 finalColor = grass.rgb * w.r + dirt.rgb * w.g + sand.rgb * w.b + asphalt.rgb * w.a;

    // Dasar sungai/kolam (lebih rendah dari tanah): kerikil makin penuh mendekati RiverBedDepth, dengan pola acak di tepinya.
    float depth = saturate(-input.WorldPosition.y / RiverBedDepth);
    float pebbleAmount = smoothstep(0.25, 0.75, depth + (noiseA - 0.5) * 0.4);
    // Diulang 2.5x lebih rapat dari tanah lain: butiran kerikil ~8 cm, sebanding dengan tinggi karakter 1.75 m.
    float3 pebbles = PebblesTexture.Sample(PebblesSampler, uv * 2.5).rgb;
    finalColor = lerp(finalColor, pebbles, pebbleAmount);

    // Variasi terang-gelap skala besar (bercak 10-20 m) agar pengulangan tekstur tiap beberapa meter tidak terlihat sebagai pola.
    float variation = ValueNoise(worldXZ * VariationScale) * 0.6 + ValueNoise(worldXZ * VariationScale * 2.7 + 5.0) * 0.4;
    finalColor *= lerp(0.86, 1.08, variation);

    // Cahaya: tanah datar menghadap ke atas, jadi sinar langsung = SunColor x tingginya matahari, dikali bayangan.
    float3 up = float3(0.0, 1.0, 0.0);
    float3 sunLight = SunColor * saturate(-SunDirection.y) * SunShadow(input.WorldPosition, up);
    /**
     * Ambient occlusion: tanah di kaki benda lebih gelap, sedikit diacak noise agar terlihat seperti kotoran/lumut,
     * bukan gradasi rata. Cahaya langit (ambient) paling terpengaruh; sinar langsung hanya separuhnya.
     */
    float2 occlusionUv = (worldXZ - GroundOcclusionOrigin) * GroundOcclusionInverseSize;
    float occlusion = GroundOcclusionMap.Sample(GroundOcclusionSampler, occlusionUv).r * lerp(0.75, 1.15, noiseB);
    float ambientOcclusion = 1.0 - saturate(occlusion) * GroundOcclusionStrength;
    float directOcclusion = lerp(1.0, ambientOcclusion, 0.5);
    finalColor *= AmbientColor * ambientOcclusion + (sunLight + LampLighting(input.WorldPosition, up)) * directOcclusion;
    finalColor = ApplyFog(finalColor, input.WorldPosition);

    return float4(finalColor, 1.0); // Permukaan tanah selalu padat dan tidak tembus pandang.
}

/**
 * Blok technique/pass adalah format wajib Effect MonoGame agar DXC tahu fungsi mana
 * yang menjadi titik masuk Vertex Shader dan Pixel Shader versi Shader Model 6.0 (vs_6_0 / ps_6_0).
 */
technique TerrainSplat
{
    pass P0
    {
        VertexShader = compile vs_6_0 MainVS();
        PixelShader = compile ps_6_0 MainPS();
    }
}

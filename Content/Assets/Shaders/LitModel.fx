/**
 * LitModel.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
 * Shader model .glb tanpa tekstur: warna dasar material (warna vertex) x Tint per entitas, diterangi matahari/bulan
 * ditambah cahaya sekitar (ambient), supaya mesh polos tetap terlihat 3D (sisi yang membelakangi cahaya lebih gelap).
 * Cahaya siang-malam dan kabut dinamis dari Atmosphere.fxh, bayangan dan lampu dari Lighting.fxh (sama dengan TerrainSplat.fx).
 *
 * Kenapa dipisah dari TerrainSplat.fx: model 3D (.glb) memakai warna vertex + normal 3D per muka (bukan 5 tekstur tanah datar),
 * sehingga perlu `World` transformasi entitas dan pencahayaan Lambert terhadap normal permukaan.
 * Konteks: dipakai oleh `LitModelEffect.cs` dan `ModelVertex.cs` untuk menggambar karakter, pohon, dinding modular, dan prop.
 * Contoh: `Tint = (1.0, 0.85, 0.2, 1.0)` mewarnai dummy pemain menjadi emas; saat `SunDirection = (0, -1, 0)`,
 * sisi atap dengan `normal = (0, 1, 0)` mendapat `diffuse = 1.0`, sedangkan sisi samping mendapat `diffuse = 0.0` (hanya ambient).
 */

/**
 * World: posisi & putaran entitas (tanpa skala tidak rata, karena skala node .glb sudah dibakar ke titik saat dimuat),
 * jadi normal cukup diputar dengan bagian 3x3 World. View & Projection: kamera isometrik.
 * Semua nilai dikirim dari C# (tanpa nilai awal di sini agar DXC tidak memberi peringatan $Globals).
 */
matrix World;
matrix View;
matrix Projection;

float4 Tint; // Pengali warna per entitas (mis. emas untuk pemain).
float Glow;  // Cahaya yang dipancarkan sendiri (0 = tidak ada), mis. lampu yang sedang menyala.
/**
 * Potong dinding (WallCutaway di Core): pixel di atas CutHeight (meter dunia) dibuang. Model biasa dikirim 1000 (tidak dipotong).
 * CameraPosition dipakai mengenali sisi dalam dinding yang terlihat lewat bukaan potongan, lalu diwarnai sebagai tutup datar.
 */
float CutHeight;
float3 CameraPosition;

#include "Atmosphere.fxh"
#include "Lighting.fxh"

// Data tiap titik, urutan dan semantiknya sama dengan ModelVertex.Declaration.
struct VertexShaderInput
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float3 WorldNormal : TEXCOORD0;
    float3 WorldPosition : TEXCOORD1;
};

VertexShaderOutput MainVS(VertexShaderInput input)
{
    VertexShaderOutput output;
    // Urutan perkalian mul(vektor, matriks) yang digunakan oleh MonoGame/XNA.
    float4 worldPosition = mul(input.Position, World);
    float4 viewPosition = mul(worldPosition, View);
    output.Position = mul(viewPosition, Projection);
    output.Color = input.Color * Tint;
    output.WorldNormal = mul(input.Normal, (float3x3)World);
    output.WorldPosition = worldPosition.xyz;
    return output;
}

float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    clip(CutHeight - input.WorldPosition.y);
    // Normal dinormalkan ulang per pixel karena GPU mencampur (interpolasi) normal antar titik dan panjangnya jadi < 1.
    float3 normal = normalize(input.WorldNormal);
    /**
     * Mesh terpotong digambar dua sisi (CullNone). Muka yang menghadap menjauhi kamera hanya terlihat lewat lubang potongan,
     * jadi diwarnai sebagai tutup datar menghadap atas yang lebih gelap, seperti penampang dinding di Project Zomboid.
     */
    bool isCutCap = CutHeight < 100.0 && dot(normal, input.WorldPosition - CameraPosition) > 0.0;
    float capShade = isCutCap ? 0.55 : 1.0;
    normal = isCutCap ? float3(0.0, 1.0, 0.0) : normal;
    // Lambert: makin tegak lurus permukaan terhadap sinar, makin terang. saturate memotong nilai negatif (sisi belakang = 0).
    float diffuse = saturate(dot(normal, -SunDirection));
    // Ambient sedikit lebih terang di sisi atas (langit) daripada sisi bawah (tanah) supaya bentuk tetap terbaca di sisi gelap.
    float3 ambient = AmbientColor * lerp(0.75, 1.0, normal.y * 0.5 + 0.5);
    float3 sunLight = SunColor * diffuse * SunShadow(input.WorldPosition, normal);
    /**
     * Ambient occlusion murah berdasarkan tinggi: bagian bawah model (kaki dinding, kaki kursi) lebih gelap, memudar
     * sampai 0.6 m, supaya sambungan dengan tanah yang juga digelapkan (GroundOcclusion) tidak terlihat kontras.
     */
    float contactOcclusion = lerp(0.4, 1.0, smoothstep(0.0, 0.6, input.WorldPosition.y));
    float3 light = ambient * contactOcclusion + (sunLight + LampLighting(input.WorldPosition, normal)) * lerp(1.0, contactOcclusion, 0.5);
    float3 color = input.Color.rgb * (light + Glow) * capShade;
    return float4(ApplyFog(color, input.WorldPosition), input.Color.a);
}

/**
 * Blok technique/pass adalah format wajib Effect MonoGame agar DXC tahu fungsi mana
 * yang menjadi titik masuk Vertex Shader dan Pixel Shader versi Shader Model 6.0 (vs_6_0 / ps_6_0).
 */
technique LitModel
{
    pass P0
    {
        VertexShader = compile vs_6_0 MainVS();
        PixelShader = compile ps_6_0 MainPS();
    }
}

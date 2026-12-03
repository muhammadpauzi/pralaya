/**
 * Atmosphere.fxh — potongan shader bersama (di-#include oleh TerrainSplat.fx dan LitModel.fx), bukan shader sendiri.
 * Berisi cahaya siang-malam dan kabut dinamis supaya tanah dan model selalu memakai rumus yang sama persis.
 * Nilainya diisi tiap frame dari C# (Pralaya.Engine/Rendering/AtmosphereParameters.cs) berdasarkan jam dunia.
 * Tanpa nilai awal di sini agar DXC tidak memberi peringatan $Globals.
 */

float3 SunDirection;  // Arah sinar DARI matahari/bulan KE permukaan (panjang 1).
float3 SunColor;      // Warna x kekuatan cahaya langsung.
float3 AmbientColor;  // Warna x kekuatan cahaya sekitar (sisi yang tidak terkena sinar).
float3 FogColor;      // Warna kabut (sama dengan warna langit).
float FogDensity;     // Kepekatan kabut per meter.
float2 FogCenter;     // Posisi pemain di bidang tanah (X, Z): kabut makin tebal menjauhi pemain.
float FogTime;        // Detik simulasi, untuk menggeser gumpalan kabut seperti tertiup angin.

/**
 * Fungsi acak ringan (tanpa tekstur noise tambahan): menghemat slot tekstur dan memori GPU.
 * Mengubah koordinat 2D menjadi angka acak 0..1 yang selalu sama untuk posisi yang sama.
 */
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

/**
 * Banyaknya kabut (0..1) di satu titik dunia. Kamera isometrik melihat semua benda dari jarak yang hampir sama,
 * jadi kabut dihitung dari jarak MENDATAR ke pemain (bukan ke kamera): sekitar pemain jelas, kejauhan memudar.
 * - Dua lapis noise yang bergeser pelan berlawanan arah = gumpalan kabut yang bergerak (kabut dinamis).
 * - Lebih tebal dekat tanah (embun pagi menempel di rumput), menipis ke atas.
 * - Rumus eksponensial (1 - e^-x) agar kabut bertambah halus dan tidak pernah "terpotong" di satu jarak.
 */
float FogAmount(float3 worldPosition)
{
    // +4 m dasar: kabut tipis tetap terlihat di dekat pemain saat kabut tebal.
    float distance = length(worldPosition.xz - FogCenter) + 4.0;
    float drift = ValueNoise((worldPosition.xz + FogTime * float2(0.35, 0.15)) * 0.12) * 0.65 +
                  ValueNoise((worldPosition.xz - FogTime * float2(0.20, 0.30)) * 0.31) * 0.35;
    float density = FogDensity * lerp(0.45, 1.55, drift);
    float heightFactor = lerp(0.55, 1.0, exp(-max(worldPosition.y, 0.0) * 0.8));
    return saturate(1.0 - exp(-density * distance * heightFactor));
}

float3 ApplyFog(float3 color, float3 worldPosition)
{
    return lerp(color, FogColor, FogAmount(worldPosition));
}

/**
 * Lighting.fxh — potongan shader bersama (di-#include oleh TerrainSplat.fx dan LitModel.fx SETELAH Atmosphere.fxh).
 * Berisi bayangan matahari/bulan (shadow map) dan cahaya lampu (maksimal 2) beserta bayangannya.
 * Nilainya diisi tiap frame dari C# (Pralaya.Engine/Rendering/LightingParameters.cs, dihitung ShadowRenderer.cs).
 *
 * Konsep shadow map: dunia digambar dulu dari sudut pandang cahaya, dan tiap pixel menyimpan jarak benda terdekat
 * ke cahaya (ShadowDepth.fx). Saat menggambar layar, jarak pixel ke cahaya dibandingkan dengan jarak tersimpan:
 * jika lebih jauh, ada benda lain yang menghalangi, berarti pixel ini dalam bayangan.
 * Jarak disimpan sebagai jarak lurus ke titik asal cahaya dibagi jangkauannya (0..1), sama untuk matahari dan lampu.
 * Tanpa nilai awal di sini agar DXC tidak memberi peringatan $Globals.
 */

// Matahari/bulan: proyeksi ortografis (sinar sejajar) di sekitar pemain.
matrix SunShadowViewProjection;
float3 SunShadowOrigin;        // Titik asal kamera bayangan (jauh di arah datangnya sinar).
float SunShadowRange;          // Jangkauan jarak (meter) untuk menormalkan jarak ke 0..1.
float SunShadowBias;           // Toleransi jarak (0..1) agar permukaan tidak membayangi dirinya sendiri (shadow acne).
float SunShadowTexelSize;      // Ukuran 1 pixel shadow map dalam UV (1 / resolusi).
float SunShadowNormalOffset;   // Titik uji digeser sedikit keluar permukaan (meter), mengurangi acne di permukaan miring.

/**
 * Lampu: xyz = posisi, w = jangkauan (meter, 0 = mati). Warna sudah dikali kekuatan lampu saat ini.
 * Proyeksi perspektif lebar dari lampu ke arah depan-bawah; di luar kerucut itu lampu tidak menerangi (sconce berkap).
 */
float4 LampPositions[2];
float4 LampColors[2];
matrix LampShadowViewProjections[2];
float LampShadowBias;
float LampShadowTexelSize;
float LampShadowNormalOffset;

// Filter Point: yang dibandingkan adalah angka jarak, jadi tidak boleh dicampur antar pixel sebelum dibandingkan.
Texture2D SunShadowMap : register(t6);
SamplerState SunShadowSampler : register(s6)
{
    AddressU = Clamp;
    AddressV = Clamp;
    Filter = Point;
};

Texture2D LampShadowMap0 : register(t7);
SamplerState LampShadowSampler0 : register(s7)
{
    AddressU = Clamp;
    AddressV = Clamp;
    Filter = Point;
};

Texture2D LampShadowMap1 : register(t8);
SamplerState LampShadowSampler1 : register(s8)
{
    AddressU = Clamp;
    AddressV = Clamp;
    Filter = Point;
};

// Bobot kolom/baris ke-index (0..5) jendela PCF 5x5: kolom paling luar diberi bobot sesuai posisi pecahan titik di dalam piksel.
float ShadowFilterWeight(int index, float fraction)
{
    return index == 0 ? 1.0 - fraction : ( index == 5 ? fraction : 1.0 );
}

/**
 * PCF (percentage-closer filtering) 5x5 yang dicampur bilinear: 6x6 piksel di sekitar titik dibandingkan satu per satu.
 * Kenapa selebar 5 piksel: kamera matahari berputar sedikit tiap frame (jam berjalan) dan ukuran pikselnya berubah saat zoom,
 * sehingga tepi benda tergambar sedikit berbeda di shadow map tiap frame. Dengan filter sempit, perbedaan 1 piksel itu
 * terlihat sebagai tepi bergerigi yang berkedip; dengan 25 piksel, perubahannya hanya ~1/5 tingkat terang, jadi tepi bergeser mulus.
 * GatherRed mengambil 4 piksel bertetangga sekaligus (urutan w = kiri atas, z = kanan atas, x = kiri bawah, y = kanan bawah),
 * jadi 36 piksel cukup 9 kali baca tekstur. Dipanggil di percabangan, dan Gather memang tidak memakai mipmap/turunan layar.
 */
float ShadowCompare(Texture2D map, SamplerState shadowSampler, float2 uv, float depth, float texelSize)
{
    float2 texelPosition = uv / texelSize - 0.5;
    float2 fraction = texelPosition - floor(texelPosition);
    float2 baseTexel = floor(texelPosition) - 2.0;
    float lit = 0.0;
    [unroll]
    for ( int row = 0; row < 3; row++ )
    {
        float topWeight = ShadowFilterWeight(row * 2, fraction.y);
        float bottomWeight = ShadowFilterWeight(row * 2 + 1, fraction.y);
        [unroll]
        for ( int column = 0; column < 3; column++ )
        {
            float leftWeight = ShadowFilterWeight(column * 2, fraction.x);
            float rightWeight = ShadowFilterWeight(column * 2 + 1, fraction.x);
            // Titik sudut di antara 2x2 piksel (baseTexel + 2 * kolom/baris) .. (+1).
            float2 cornerUv = ( baseTexel + float2(column * 2 + 1, row * 2 + 1) ) * texelSize;
            float4 passed = step(depth, map.GatherRed(shadowSampler, cornerUv));
            lit += passed.w * leftWeight * topWeight + passed.z * rightWeight * topWeight
                 + passed.x * leftWeight * bottomWeight + passed.y * rightWeight * bottomWeight;
        }
    }

    // Jumlah bobot = 5 x 5.
    return lit / 25.0;
}

// Posisi dunia -> UV shadow map. False jika titik di belakang kamera cahaya atau di luar gambarnya.
bool ShadowUv(matrix viewProjection, float3 worldPosition, out float2 uv)
{
    float4 clip = mul(float4(worldPosition, 1.0), viewProjection);
    float inverseW = 1.0 / max(clip.w, 1e-5);
    // NDC Y ke atas, sedangkan V tekstur ke bawah.
    uv = clip.xy * inverseW * float2(0.5, -0.5) + 0.5;
    return clip.w > 1e-5 && all(uv >= 0.0) && all(uv <= 1.0);
}

// 1 = terkena sinar matahari, 0 = penuh dalam bayangan. Di luar area shadow map dianggap terang (memudar di tepinya).
float SunShadow(float3 worldPosition, float3 normal)
{
    float3 testPosition = worldPosition + normal * SunShadowNormalOffset;
    float2 uv;
    if ( !ShadowUv(SunShadowViewProjection, testPosition, uv) )
    {
        return 1.0;
    }

    float depth = length(testPosition - SunShadowOrigin) / SunShadowRange - SunShadowBias;
    float lit = ShadowCompare(SunShadowMap, SunShadowSampler, uv, depth, SunShadowTexelSize);
    float2 edge = abs(uv - 0.5) * 2.0;
    return lerp(lit, 1.0, smoothstep(0.9, 1.0, max(edge.x, edge.y)));
}

/**
 * Cahaya semua lampu di satu titik: Lambert x redup halus sampai 0 di jangkauan lampu x bayangan lampu.
 * Titik di luar kerucut lampu tidak diterangi, supaya cahaya tidak bocor ke balik dinding tempat lampu menempel.
 */
float3 LampLighting(float3 worldPosition, float3 normal)
{
    float3 total = 0.0;
    [unroll]
    for ( int lampIndex = 0; lampIndex < 2; lampIndex++ )
    {
        float radius = LampPositions[lampIndex].w;
        if ( radius <= 0.0 )
        {
            continue;
        }

        float3 toLamp = LampPositions[lampIndex].xyz - worldPosition;
        float distance = length(toLamp);
        float falloff = saturate(1.0 - distance / radius);
        float diffuse = saturate(dot(normal, toLamp / max(distance, 1e-4)));
        float3 testPosition = worldPosition + normal * LampShadowNormalOffset;
        float2 uv;
        float lit = 0.0;
        if ( falloff > 0.0 && ShadowUv(LampShadowViewProjections[lampIndex], testPosition, uv) )
        {
            float depth = length(testPosition - LampPositions[lampIndex].xyz) / radius - LampShadowBias;
            lit = lampIndex == 0
                ? ShadowCompare(LampShadowMap0, LampShadowSampler0, uv, depth, LampShadowTexelSize)
                : ShadowCompare(LampShadowMap1, LampShadowSampler1, uv, depth, LampShadowTexelSize);
            // Kerucut cahaya bulat yang memudar ke tepinya, bukan potongan lurus tepi kotak shadow map.
            lit *= 1.0 - smoothstep(0.55, 1.0, length(uv - 0.5) * 2.0);
        }

        total += LampColors[lampIndex].rgb * diffuse * falloff * falloff * lit;
    }

    return total;
}

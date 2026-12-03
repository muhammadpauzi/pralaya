/**
 * Vision.fxh — potongan shader bersama (di-#include oleh TerrainSplat.fx, LitModel.fx, dan Water.fx).
 * Garis pandang pemain gaya Project Zomboid: area yang tidak bisa dilihat karakter (di balik dinding, di belakang punggung)
 * digelapkan dan dibuat pudar warnanya.
 *
 * VisionMap adalah tekstur 1 baris berisi jarak (meter) dari mata pemain ke dinding pertama, satu piksel per sudut
 * (LineOfSight.cs di Core, diunggah oleh VisionMap.cs). U = sudut / 360 derajat dari +X menuju +Z, jadi pixel dunia cukup
 * dibandingkan jaraknya dengan jarak dinding di sudut yang sama. Format float 32-bit (sama dengan shadow map) dibaca Point,
 * lalu 2 piksel bertetangga dicampur manual (WallDistanceAt), karena filter Linear untuk float 32-bit tidak selalu didukung GPU.
 * Tanpa nilai awal di sini agar DXC tidak memberi peringatan $Globals.
 */
Texture2D VisionMap : register(t9);
SamplerState VisionSampler : register(s9)
{
    AddressU = Wrap;
    AddressV = Clamp;
    Filter = Point;
};

float3 VisionEye;              // Posisi kaki pemain (X, tinggi kaki, Z).
float2 VisionForward;          // Arah hadap pemain (X, Z), panjang 1.
float VisionCosHalfAngle;      // cos(setengah sudut pandang depan).
float VisionConeRounding;      // Seberapa tumpul ujung kerucut pandang (meter), lihat LineOfSight.ConeRoundingMeters.
float VisionBodyRadius;        // Badan karakter sendiri (di atas tanah) tidak digelapkan.
float VisionStrength;          // 0 = mati (semua terlihat), 1 = area tak terlihat digelapkan penuh.
float VisionRayCount;          // Lebar VisionMap (jumlah sinar).

// Jarak dinding di sudut (0..1 = 0..360 derajat), dicampur linear antar 2 sinar terdekat; Wrap menyambung 359 ke 0 derajat.
float WallDistanceAt(float turn)
{
    float position = turn * VisionRayCount - 0.5;
    float first = floor(position);
    float left = VisionMap.SampleLevel(VisionSampler, float2(( first + 0.5 ) / VisionRayCount, 0.5), 0).r;
    float right = VisionMap.SampleLevel(VisionSampler, float2(( first + 1.5 ) / VisionRayCount, 0.5), 0).r;
    return lerp(left, right, position - first);
}

// 1 = terlihat jelas, 0 = tidak terlihat. Tepinya dibuat lembut agar batas pandang tidak bergerigi.
float Visibility(float3 worldPosition)
{
    float2 offset = worldPosition.xz - VisionEye.xz;
    float distance = length(offset);
    float wallDistance = WallDistanceAt(atan2(offset.y, offset.x) / 6.28318530718);
    // Permukaan dinding sendiri (tebal 15 cm) tetap terlihat; yang di baliknya memudar dalam ~25 cm.
    float unblocked = 1.0 - smoothstep(wallDistance + 0.05, wallDistance + 0.3, distance);
    // Cos sudut yang "dibulatkan": jauh dari pemain = cos sudut biasa, dekat pemain mengecil sehingga ujung kerucut melengkung.
    float roundedCosine = dot(offset, VisionForward) / sqrt(distance * distance + VisionConeRounding * VisionConeRounding);
    float inFront = smoothstep(VisionCosHalfAngle - 0.15, VisionCosHalfAngle + 0.05, roundedCosine);
    // Model karakter sendiri: titik di dalam badannya dan di atas tanah (tanah di bawah kaki tetap ikut kerucut, jadi tidak ada lingkaran).
    float isBody = distance < VisionBodyRadius && worldPosition.y > VisionEye.y + 0.05 ? 1.0 : 0.0;
    return max(unblocked * inFront, isBody);
}

// Area tak terlihat: lebih gelap, warnanya hampir abu kebiruan (seperti ingatan, bukan penglihatan langsung).
float3 ApplyVision(float3 color, float3 worldPosition)
{
    float hidden = ( 1.0 - Visibility(worldPosition) ) * VisionStrength;
    float gray = dot(color, float3(0.299, 0.587, 0.114));
    float3 remembered = lerp(color, gray.xxx * float3(0.9, 0.95, 1.1), 0.8) * 0.35;
    return lerp(color, remembered, hidden);
}

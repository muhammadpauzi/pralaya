/**
 * Water.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
 * Permukaan air kolam peta: riak bergerak (normal dari noise), warna dangkal -> dalam, pantulan langit (fresnel),
 * kilau matahari, buih di garis pantai, dan tepi yang memudar halus (bukan potongan tajam per kotak grid).
 * Cahaya siang-malam dan kabut dari Atmosphere.fxh, sama dengan tanah dan model.
 *
 * Kenapa dipisah dari TerrainSplat.fx: air bersifat transparan (alpha blending), beranimasi mengikuti `FogTime`,
 * dan menghitung pantulan Fresnel dari `CameraPosition` serta kedalaman kolam.
 * Konteks: dipakai oleh `WaterEffect.cs` dan `WaterMesh.cs` pada pass transparan setelah tanah & model padat digambar.
 * Kedalaman air (meter) per titik dihitung di CPU dari tinggi dasar kolam dan dititipkan di TEXCOORD0.x.
 * GPU mencampurnya halus antar titik, jadi tepi air mengikuti lereng dasar kolam tanpa perlu membaca depth buffer.
 * Contoh: di garis pantai `TEXCOORD0.x = 0.0` menghasilkan buih dan alpha memudar ke 0; di tengah kolam
 * dengan `TEXCOORD0.x = 0.6` dan `MaxDepth = 0.6`, `depthAmount = 1.0` memakai `DeepColor` penuh.
 */

matrix View;
matrix Projection;
float3 CameraPosition;

// Diatur sekali dari C# (WaterEffect), tanpa nilai awal agar DXC tidak memberi peringatan $Globals.
float3 ShallowColor;  // Warna air dangkal (dasar pasir masih terlihat).
float3 DeepColor;     // Warna air di bagian terdalam.
float MaxDepth;       // Kedalaman air penuh (meter): permukaan air dikurangi dasar terdalam.

#include "Atmosphere.fxh"
#include "Vision.fxh"

struct VertexShaderInput
{
    float4 Position : POSITION0;
    float2 Data : TEXCOORD0; // x = kedalaman air (meter), negatif = di atas garis air.
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float Depth : TEXCOORD1;
};

VertexShaderOutput MainVS(VertexShaderInput input)
{
    VertexShaderOutput output;
    // Titik air sudah di posisi dunia (World = Identity), jadi langsung ke kamera.
    float4 viewPosition = mul(input.Position, View);
    output.Position = mul(viewPosition, Projection);
    output.WorldPosition = input.Position.xyz;
    output.Depth = input.Data.x;
    return output;
}

// Tinggi riak: dua lapis noise bergeser berlawanan arah (angin), FogTime = detik simulasi (ikut berhenti saat pause).
float WaveHeight(float2 position)
{
    return ValueNoise(position * 1.7 + FogTime * float2(0.45, 0.20)) * 0.6 +
           ValueNoise(position * 4.3 - FogTime * float2(0.30, 0.55)) * 0.4;
}

float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    float2 position = input.WorldPosition.xz;

    // Normal permukaan dari kemiringan riak (selisih tinggi di dua titik berdekatan).
    const float step = 0.04;
    const float waveSlope = 0.06;
    float height = WaveHeight(position);
    float slopeX = (WaveHeight(position + float2(step, 0.0)) - height) / step;
    float slopeZ = (WaveHeight(position + float2(0.0, step)) - height) / step;
    float3 normal = normalize(float3(-slopeX * waveSlope, 1.0, -slopeZ * waveSlope));

    float3 toCamera = normalize(CameraPosition - input.WorldPosition);
    float facing = saturate(dot(normal, toCamera));
    // Fresnel: makin miring dilihat, makin banyak langit yang terpantul. Dasar 0.15 karena kamera isometrik cukup curam.
    float fresnel = lerp(0.15, 1.0, pow(1.0 - facing, 3.0));

    // Badan air: dangkal -> dalam, diterangi ambient + sebagian cahaya matahari (air menyerap cahaya).
    float depthAmount = saturate(input.Depth / MaxDepth);
    float diffuse = saturate(dot(normal, -SunDirection));
    float3 body = lerp(ShallowColor, DeepColor, depthAmount) * (AmbientColor + SunColor * diffuse * 0.6);

    // Pantulan langit (warna kabut = warna langit) dan kilau matahari (Blinn-Phong, sangat tajam).
    float3 halfVector = normalize(-SunDirection + toCamera);
    float3 specular = SunColor * pow(saturate(dot(normal, halfVector)), 180.0) * 2.0;
    float3 color = lerp(body, FogColor, fresnel * 0.6) + specular;

    // Garis pantai berliku sedikit oleh noise agar tidak lurus mengikuti segitiga mesh 1 m.
    float shoreNoise = ValueNoise(position * 3.0 + FogTime * 0.15) - 0.5;
    float shoreDepth = input.Depth + shoreNoise * 0.02;
    // Buih tipis di air paling dangkal, berdenyut mengikuti noise yang bergerak.
    float shore = 1.0 - smoothstep(0.0, 0.035, shoreDepth);
    float foamPattern = ValueNoise(position * 7.0 - FogTime * float2(0.25, 0.4));
    float foam = shore * smoothstep(0.35, 0.7, foamPattern + shore * 0.35);
    color = lerp(color, float3(0.9, 0.92, 0.9) * (AmbientColor + SunColor), foam * 0.55);

    // Transparansi: dangkal tembus pandang (pasir terlihat), dalam lebih pekat; memudar ke 0 tepat di garis air.
    float alpha = lerp(0.35, 0.88, depthAmount) + fresnel * 0.15 + foam * 0.3;
    alpha *= smoothstep(0.0, 0.015, shoreDepth);

    return float4(ApplyFog(ApplyVision(color, input.WorldPosition), input.WorldPosition), saturate(alpha));
}

technique Water
{
    pass P0
    {
        VertexShader = compile vs_6_0 MainVS();
        PixelShader = compile ps_6_0 MainPS();
    }
}

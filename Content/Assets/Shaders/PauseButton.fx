// PauseButton.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
// Centered triangular hover gradient and animated specular sweep along bottom border.
//
// Konsep: tombol digambar dari tekstur 1x1 putih yang di-stretch, lalu SELURUH tampilannya
// (warna dasar, gradasi hover, kilau berjalan) dihitung matematis di sini, tanpa PNG.

float Time;    // detik sejak game mulai, dikirim dari C# untuk animasi
float Hovered; // 0 = normal, 1 = disorot mouse/keyboard (bisa juga nilai antara untuk transisi)

// register eksplisit wajib di DesktopVK (lihat AGENTS.md), slot 0 = tekstur dari SpriteBatch
Texture2D SpriteTexture : register(t0);
SamplerState SpriteTextureSampler : register(s0)
{
    AddressU = Clamp;
    AddressV = Clamp;
    Filter = Linear;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0; // UV 0..1: (0,0) kiri-atas tombol, (1,1) kanan-bawah
};

float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    // Tekstur tetap di-sample walau isinya putih: kalau tidak dipakai, compiler membuang slot-nya
    // dan MonoGame gagal mengikat tekstur SpriteBatch
    float4 texSample = SpriteTexture.Sample(SpriteTextureSampler, input.TextureCoordinates);

    float2 uv = input.TextureCoordinates;
    float4 baseBg = float4(0.07, 0.11, 0.095, 0.88);    // warna dasar gelap kehijauan
    float4 hoverTint = float4(0.16, 0.42, 0.30, 0.94);  // warna saat disorot

    // Jarak dari tengah horizontal: 0 di tengah, 1 di tepi -> dibalik jadi gradasi segitiga
    float centerDist = abs(uv.x - 0.5) * 2.0;
    float triGrad = saturate(1.0 - centerDist) * Hovered; // saturate = clamp ke 0..1

    // frac(Time * kecepatan) berulang 0..1 -> posisi X kilau yang terus berjalan ke kanan
    float sweepPos = frac(Time * 0.65);
    // smoothstep membuat pita halus hanya di ~15% bagian bawah tombol
    float bottomBand = smoothstep(0.84, 0.98, uv.y);
    // Kurva Gaussian exp(-x^2): paling terang tepat di sweepPos, memudar ke samping
    float sweepBeam = exp(-pow((uv.x - sweepPos) * 7.0, 2.0)) * bottomBand * Hovered;

    // lerp = campur dua warna berdasarkan bobot 0..1
    float4 col = lerp(baseBg, hoverTint, triGrad * 0.85);
    col.rgb += float3(0.35, 0.95, 0.68) * sweepBeam * 0.65;

    return col * input.Color * texSample.a;
}

technique PauseButton
{
    pass P0
    {
        PixelShader = compile ps_6_0 MainPS();
    }
}

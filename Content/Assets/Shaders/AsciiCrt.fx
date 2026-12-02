// AsciiCrt.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
// Subtle horizontal CRT scanlines and phosphor glow for the ASCII Tactical Terminal UI.
//
// Konsep: ini pixel shader untuk SpriteBatch. SpriteBatch sudah menyediakan vertex shader bawaan,
// jadi kita cukup menulis pixel shader (dijalankan sekali untuk SETIAP pixel yang digambar).

// Uniform: nilai yang dikirim dari C# lewat effect.Parameters["Nama"].SetValue(...)
float ScreenHeight;      // tinggi layar (px), untuk menentukan jumlah garis scanline
float ScanlineIntensity; // 0 = tanpa scanline, 1 = garis gelap penuh
float GlowStrength;      // kekuatan pendar fosfor pada pixel terang

// register(t0)/(s0) WAJIB eksplisit: DesktopVK menggeser slot +32, tanpa ini slot jadi -31 dan crash.
// t0 = slot tekstur pertama, yaitu tekstur yang dikirim spriteBatch.Draw(...)
Texture2D SpriteTexture : register(t0);
SamplerState SpriteTextureSampler : register(s0)
{
    AddressU = Clamp;   // UV di luar 0..1 dijepit ke tepi (tidak diulang)
    AddressV = Clamp;
    Filter = Linear;    // interpolasi bilinear antar texel
};

// Struktur ini harus cocok dengan output vertex shader bawaan SpriteBatch
struct VertexShaderOutput
{
    float4 Position : SV_POSITION;        // posisi pixel di layar
    float4 Color : COLOR0;                // warna tint dari parameter color di spriteBatch.Draw
    float2 TextureCoordinates : TEXCOORD0; // UV 0..1 di dalam tekstur
};

// SV_TARGET = nilai yang dikembalikan ditulis sebagai warna akhir pixel
float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    // Ambil warna tekstur lalu kalikan dengan tint SpriteBatch (perilaku default SpriteBatch)
    float4 baseCol = SpriteTexture.Sample(SpriteTextureSampler, input.TextureCoordinates) * input.Color;

    // Fallback 720 jika C# lupa mengirim ScreenHeight (uniform tanpa nilai = 0)
    float height = ScreenHeight > 1.0 ? ScreenHeight : 720.0;

    // sin() berosilasi sepanjang sumbu Y: 1 periode per 2 pixel -> pola garis terang/gelap
    // "* 0.5 + 0.5" mengubah rentang sin dari -1..1 menjadi 0..1
    float scan = sin(input.TextureCoordinates.y * height * 3.14159265) * 0.5 + 0.5;
    float scanFactor = 1.0 - (scan * ScanlineIntensity);

    // Luma = kecerahan yang dirasakan mata (hijau paling dominan). Pixel terang mendapat glow lebih.
    float luma = dot(baseCol.rgb, float3(0.299, 0.587, 0.114));
    float3 glow = baseCol.rgb * (luma * GlowStrength);

    // Alpha dipertahankan agar transparansi sprite tetap benar
    return float4((baseCol.rgb * scanFactor) + glow, baseCol.a);
}

// technique/pass: cara MonoGame memilih shader mana yang dipakai. ps_6_0 = Shader Model 6.0 via DXC.
technique AsciiCrt
{
    pass P0
    {
        PixelShader = compile ps_6_0 MainPS();
    }
}

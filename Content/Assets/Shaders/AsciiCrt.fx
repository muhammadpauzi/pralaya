/**
 * AsciiCrt.fx — Shader Model 6.0 (Vulkan DXC & DirectX)
 * Efek garis layar CRT tipis dan pendar fosfor untuk tampilan Terminal Taktis ASCII.
 *
 * Ini adalah pixel shader untuk SpriteBatch: SpriteBatch sudah mengurus posisi sudut gambar,
 * jadi kita cukup menulis program yang menghitung warna untuk SETIAP pixel di layar.
 */

// Nilai kiriman dari kode C# lewat effect.Parameters["Nama"].SetValue(...)
float ScreenHeight;      // Tinggi layar dalam pixel, untuk mengatur kerapatan garis scanline.
float ScanlineIntensity; // Kekuatan garis gelap (0 = tanpa garis, 1 = garis gelap penuh).
float GlowStrength;      // Kekuatan efek pendar cahaya pada bagian layar yang terang.

/**
 * ": register(t0)" dan ": register(s0)" WAJIB ditulis di DesktopVK agar slot tekstur tidak salah alamat dan crash.
 * t0 adalah slot tekstur pertama yang dikirim saat memanggil spriteBatch.Draw(...).
 */
Texture2D SpriteTexture : register(t0);
SamplerState SpriteTextureSampler : register(s0)
{
    AddressU = Clamp;   // Koordinat di luar 0..1 dijepit ke tepi gambar agar tidak diulang.
    AddressV = Clamp;
    Filter = Linear;    // Penghalusan warna secara lembut di antara titik-titik gambar.
};

// Bentuk data yang dikirim dari tahap posisi (vertex shader) bawaan SpriteBatch ke pixel shader.
struct VertexShaderOutput
{
    float4 Position : SV_POSITION;         // Posisi pixel di layar.
    float4 Color : COLOR0;                 // Warna tambahan dari parameter warna di spriteBatch.Draw.
    float2 TextureCoordinates : TEXCOORD0; // Koordinat 0..1 pada gambar tekstur.
};

// SV_TARGET menandakan hasil fungsi ini langsung menjadi warna akhir pixel di layar.
float4 MainPS(VertexShaderOutput input) : SV_TARGET
{
    // Ambil warna asli tekstur lalu kalikan dengan warna tint dari SpriteBatch.
    float4 baseCol = SpriteTexture.Sample(SpriteTextureSampler, input.TextureCoordinates) * input.Color;

    // Jika C# belum sempat mengirim ScreenHeight (bernilai 0), gunakan nilai bawaan 720.
    float height = ScreenHeight > 1.0 ? ScreenHeight : 720.0;

    /**
     * Fungsi sin() membuat gelombang naik-turun di sepanjang sumbu Y untuk membentuk pola garis terang-gelap.
     * "* 0.5 + 0.5" mengubah rentang gelombang dari -1..1 menjadi 0..1.
     */
    float scan = sin(input.TextureCoordinates.y * height * 3.14159265) * 0.5 + 0.5;
    float scanFactor = 1.0 - (scan * ScanlineIntensity);

    // Menghitung tingkat kecerahan warna (mata manusia paling peka pada warna hijau) untuk memberi pendar pada pixel terang.
    float luma = dot(baseCol.rgb, float3(0.299, 0.587, 0.114));
    float3 glow = baseCol.rgb * (luma * GlowStrength);

    // Pertahankan nilai alpha asli agar bagian gambar yang transparan tetap tembus pandang.
    return float4((baseCol.rgb * scanFactor) + glow, baseCol.a);
}

// Menentukan versi shader yang dipakai MonoGame (ps_6_0 = Shader Model 6.0 lewat compiler DXC).
technique AsciiCrt
{
    pass P0
    {
        PixelShader = compile ps_6_0 MainPS();
    }
}

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Theme;

/**
 * Pembuat tekstur UI langsung dari kode (tanpa file PNG), sesuai aturan proyek "zero external PNG".
 * Tekstur dibuat SEKALI lalu dipakai ulang tiap frame; jangan memanggil fungsi ini di dalam Draw setiap frame
 * karena membuat Texture2D baru itu mahal (memesan memori GPU dan menyalin data pixel).
 */
public static class UITextures
{
    /**
     * Membuat persegi panjang bersudut bulat dengan gradasi warna vertikal (topColor di atas -> bottomColor di bawah).
     * Ukuran tekstur harus sama dengan ukuran gambarnya di layar: kalau diregangkan, lengkung sudutnya ikut gepeng.
     */
    public static Texture2D CreateRoundedGradient(
        GraphicsDevice graphicsDevice,
        int width,
        int height,
        float cornerRadius,
        Color topColor,
        Color bottomColor)
    {
        var pixels = new Color[width * height];
        // Setengah ukuran kotak dan jari-jari sudut, dipakai rumus jarak di bawah.
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;

        for (int pixelY = 0; pixelY < height; pixelY++)
        {
            // Posisi gradasi 0 (baris paling atas) sampai 1 (baris paling bawah).
            float gradientAmount = height > 1 ? pixelY / (float)(height - 1) : 0f;
            Color rowColor = Color.Lerp(topColor, bottomColor, gradientAmount);

            for (int pixelX = 0; pixelX < width; pixelX++)
            {
                /**
                 * Rumus jarak ke tepi kotak bersudut bulat (signed distance): ukur dari titik tengah pixel (+0.5),
                 * lipat ke satu kuadran (Abs), lalu hitung seberapa jauh titik keluar dari kotak dalam yang
                 * sudah diperkecil sebesar jari-jari. Hasil negatif = di dalam, positif = di luar bentuk.
                 */
                float offsetX = MathF.Max(MathF.Abs(pixelX + 0.5f - halfWidth) - (halfWidth - cornerRadius), 0f);
                float offsetY = MathF.Max(MathF.Abs(pixelY + 0.5f - halfHeight) - (halfHeight - cornerRadius), 0f);
                float distance = MathF.Sqrt((offsetX * offsetX) + (offsetY * offsetY)) - cornerRadius;

                /**
                 * Anti-aliasing: pixel yang terpotong tepi lengkung diberi transparansi sebagian (0..1),
                 * jadi sudut terlihat halus, tidak bergerigi. Color * float ikut mengalikan alpha, menghasilkan
                 * warna "premultiplied alpha" yang memang diharapkan BlendState.AlphaBlend di MonoGame.
                 */
                float coverage = Math.Clamp(0.5f - distance, 0f, 1f);
                pixels[(pixelY * width) + pixelX] = rowColor * coverage;
            }
        }

        var texture = new Texture2D(graphicsDevice, width, height);
        texture.SetData(pixels);
        return texture;
    }

    /**
     * Membuat bingkai bersudut bulat (hanya garis tepi, bagian dalamnya transparan penuh).
     * Caranya: cakupan bentuk luar dikurangi cakupan bentuk dalam yang sudah diperkecil sebesar ketebalan garis.
     * Ukuran tekstur harus sama dengan ukuran gambarnya di layar agar lengkung dan tebal garis tidak melar.
     */
    public static Texture2D CreateRoundedBorder(
        GraphicsDevice graphicsDevice,
        int width,
        int height,
        float cornerRadius,
        float thickness,
        Color color)
    {
        var pixels = new Color[width * height];
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        // Bentuk dalam lebih kecil di tiap sisi, jadi jari-jarinya ikut berkurang agar garis tebalnya merata di sudut.
        float innerRadius = MathF.Max(cornerRadius - thickness, 0f);

        for (int pixelY = 0; pixelY < height; pixelY++)
        {
            for (int pixelX = 0; pixelX < width; pixelX++)
            {
                float pointX = MathF.Abs(pixelX + 0.5f - halfWidth);
                float pointY = MathF.Abs(pixelY + 0.5f - halfHeight);

                // Jarak bertanda ke bentuk luar dan ke bentuk dalam (rumus sama seperti CreateRoundedGradient).
                float outerDistance = RoundedBoxDistance(pointX, pointY, halfWidth, halfHeight, cornerRadius);
                float innerDistance = RoundedBoxDistance(pointX, pointY, halfWidth - thickness, halfHeight - thickness, innerRadius);

                // Garis = ada di bentuk luar tapi tidak di bentuk dalam; Math.Clamp menjaga alpha tetap 0..1.
                float outerCoverage = Math.Clamp(0.5f - outerDistance, 0f, 1f);
                float innerCoverage = Math.Clamp(0.5f - innerDistance, 0f, 1f);
                pixels[(pixelY * width) + pixelX] = color * Math.Clamp(outerCoverage - innerCoverage, 0f, 1f);
            }
        }

        var texture = new Texture2D(graphicsDevice, width, height);
        texture.SetData(pixels);
        return texture;
    }

    // Jarak bertanda dari titik (sudah dilipat ke kuadran kanan-bawah) ke kotak bersudut bulat: negatif di dalam, positif di luar.
    private static float RoundedBoxDistance(float pointX, float pointY, float halfWidth, float halfHeight, float radius)
    {
        float offsetX = MathF.Max(pointX - (halfWidth - radius), 0f);
        float offsetY = MathF.Max(pointY - (halfHeight - radius), 0f);
        return MathF.Sqrt((offsetX * offsetX) + (offsetY * offsetY)) - radius;
    }
}

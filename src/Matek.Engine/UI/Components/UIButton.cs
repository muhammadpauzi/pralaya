using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Komponen tombol yang bisa dipakai di layar mana pun: permukaan emas bersudut bulat dengan gradasi
 * emas terang (atas) ke emas gelap (bawah), dan label huruf besar Roboto Condensed tepat di tengah.
 * Tombol terpilih tampil emas penuh dengan teks gelap; tombol tidak aktif hanya berupa garis tepi emas
 * (tanpa isi) dengan teks emas redup.
 * Komponen ini hanya menggambar; posisi (bounds) dan status terpilih ditentukan oleh pemanggil.
 */
public sealed class UIButton
{
    // Ukuran bawaan tombol menu (pixel), dipakai MenuButtonList agar semua tombol seragam.
    public const int DefaultWidth = 300;
    public const int DefaultHeight = 56;
    // Jari-jari lengkung sudut tombol (pixel).
    private const float CornerRadiusPx = 2f;

    // Tebal garis tepi tombol tidak aktif (pixel).
    private const float BorderThicknessPx = 1.5f;

    /**
     * Tekstur tombol dibuat saat pertama kali digambar (butuh GraphicsDevice), lalu dipakai ulang:
     * permukaan emas gradasi (terpilih) dan bingkai garis tepi (tidak aktif).
     * Dibuat ulang hanya jika ukuran tombol berubah, karena tekstur harus seukuran tombol agar sudutnya tidak gepeng.
     */
    private Texture2D? _surfaceTexture;
    private Texture2D? _borderTexture;

    /**
     * Menggambar satu tombol di dalam kotak bounds. Harus dipanggil di antara spriteBatch.Begin dan End.
     * Label digambar apa adanya, jadi tulis label dalam huruf besar (mis. "START NEW GAME").
     */
    public void Draw(SpriteBatch spriteBatch, SpriteFont font, string label, Rectangle bounds, bool isSelected)
    {
        EnsureSurfaceTexture(spriteBatch.GraphicsDevice, bounds.Width, bounds.Height);

        // Latar digambar SEBELUM teks karena urutan panggilan menentukan lapisan (belakang ke depan).
        spriteBatch.Draw(isSelected ? _surfaceTexture : _borderTexture, bounds, Color.White);

        /**
         * Teks dipusatkan horizontal dan vertikal: sisi atas tombol + (tinggi tombol - tinggi baris font) / 2.
         * Warna teks: gelap di atas emas (terpilih), atau emas redup di atas latar gelap.
         */
        UITheme.DrawCenteredText(
            spriteBatch,
            font,
            label,
            bounds.X + (bounds.Width * 0.5f),
            bounds.Y + ((bounds.Height - font.LineSpacing) * 0.5f),
            isSelected ? UITheme.TextOnGold : UITheme.GoldMuted
        );
    }

    // Membuat (atau membuat ulang jika ukuran berubah) tekstur gradasi emas dan bingkai bersudut bulat seukuran tombol.
    private void EnsureSurfaceTexture(GraphicsDevice graphicsDevice, int width, int height)
    {
        if (_surfaceTexture is not null && _borderTexture is not null && _surfaceTexture.Width == width && _surfaceTexture.Height == height)
        {
            return;
        }

        // Lepas tekstur lama dari memori GPU sebelum diganti; pembersih memori .NET tidak mengurus memori GPU.
        _surfaceTexture?.Dispose();
        _borderTexture?.Dispose();
        _surfaceTexture = UITextures.CreateRoundedGradient(
            graphicsDevice,
            width,
            height,
            CornerRadiusPx,
            UITheme.GoldLight,
            UITheme.GoldDark
        );
        _borderTexture = UITextures.CreateRoundedBorder(graphicsDevice, width, height, CornerRadiusPx, BorderThicknessPx, UITheme.GoldMuted);
    }
}

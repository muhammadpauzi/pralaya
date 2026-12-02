using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/**
 * Komponen tombol yang bisa dipakai di layar mana pun: permukaan emas bersudut bulat dengan gradasi
 * emas terang (atas) ke emas gelap (bawah), dan label huruf besar Barlow tepat di tengah.
 * Tombol terpilih tampil emas penuh dengan teks gelap; tombol lain memakai permukaan yang sama
 * tetapi digelapkan, dengan teks emas redup.
 * Komponen ini hanya menggambar; posisi (bounds) dan status terpilih ditentukan oleh pemanggil.
 */
public sealed class UiButton
{
    // Ukuran bawaan tombol menu (pixel), dipakai MenuButtonList agar semua tombol seragam.
    public const int DefaultWidth = 300;
    public const int DefaultHeight = 46;
    // Jari-jari lengkung sudut tombol (pixel).
    private const float CornerRadiusPx = 6f;

    /**
     * Pengali warna untuk tombol yang tidak dipilih. SpriteBatch mengalikan warna tekstur dengan warna ini,
     * jadi gradasi emas berubah menjadi gradasi cokelat gelap tanpa perlu membuat tekstur kedua.
     */
    private static readonly Color IdleTint = new(70, 58, 40);

    /**
     * Tekstur permukaan tombol dibuat saat pertama kali digambar (butuh GraphicsDevice), lalu dipakai ulang.
     * Dibuat ulang hanya jika ukuran tombol berubah, karena tekstur harus seukuran tombol agar sudutnya tidak gepeng.
     */
    private Texture2D? _surfaceTexture;

    /**
     * Menggambar satu tombol di dalam kotak bounds. Harus dipanggil di antara spriteBatch.Begin dan End.
     * Label digambar apa adanya, jadi tulis label dalam huruf besar (mis. "START NEW GAME").
     */
    public void Draw(SpriteBatch spriteBatch, SpriteFont font, string label, Rectangle bounds, bool isSelected)
    {
        EnsureSurfaceTexture(spriteBatch.GraphicsDevice, bounds.Width, bounds.Height);

        // Permukaan tombol digambar SEBELUM teks karena urutan panggilan menentukan lapisan (belakang ke depan).
        spriteBatch.Draw(_surfaceTexture, bounds, isSelected ? Color.White : IdleTint);

        /**
         * Teks dipusatkan horizontal dan vertikal: sisi atas tombol + (tinggi tombol - tinggi baris font) / 2.
         * Warna teks: gelap di atas emas (terpilih), atau emas redup di atas permukaan gelap.
         */
        UiTheme.DrawCenteredText(
            spriteBatch,
            font,
            label,
            bounds.X + (bounds.Width * 0.5f),
            bounds.Y + ((bounds.Height - font.LineSpacing) * 0.5f),
            isSelected ? UiTheme.TextOnGold : UiTheme.GoldMuted
        );
    }

    // Membuat (atau membuat ulang jika ukuran berubah) tekstur gradasi emas bersudut bulat seukuran tombol.
    private void EnsureSurfaceTexture(GraphicsDevice graphicsDevice, int width, int height)
    {
        if (_surfaceTexture is not null && _surfaceTexture.Width == width && _surfaceTexture.Height == height)
        {
            return;
        }

        // Lepas tekstur lama dari memori GPU sebelum diganti; pembersih memori .NET tidak mengurus memori GPU.
        _surfaceTexture?.Dispose();
        _surfaceTexture = UiTextures.CreateRoundedGradient(
            graphicsDevice,
            width,
            height,
            CornerRadiusPx,
            UiTheme.GoldLight,
            UiTheme.GoldDark
        );
    }
}

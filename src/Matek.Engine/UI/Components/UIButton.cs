using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Komponen tombol yang bisa dipakai di layar mana pun: permukaan emas bersudut bulat dengan gradasi
 * emas terang (atas) ke emas gelap (bawah), dan label huruf besar Roboto Condensed tepat di tengah.
 * Tombol terpilih tampil emas penuh dengan teks gelap; tombol tidak aktif hanya berupa garis tepi emas
 * (tanpa isi) dengan teks emas redup. Perpindahan di antara keduanya dianimasikan (lihat hoverAmount).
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
    // Tekstur putih 1x1 untuk strip kilau; diregangkan ke ukuran strip saat digambar.
    private Texture2D? _pixelTexture;

    /**
     * Menggambar satu tombol di dalam kotak bounds. Harus dipanggil di antara spriteBatch.Begin dan End.
     * hoverAmount 0..1 (dari UIHoverAnimator) mengatur perubahan halus dari tombol diam ke tombol terpilih:
     * isi emas memudar masuk, tombol melebar sedikit, cahaya (glow) muncul, dan kilau menyapu dari kiri ke kanan.
     * Label digambar apa adanya, jadi tulis label dalam huruf besar (mis. "START NEW GAME").
     */
    public void Draw(SpriteBatch spriteBatch, SpriteFont font, string label, Rectangle bounds, float hoverAmount, float totalSeconds)
    {
        EnsureSurfaceTexture(spriteBatch.GraphicsDevice, bounds.Width, bounds.Height);

        // Tombol terpilih melebar 6 px ke tiap sisi dan 2 px ke atas/bawah; Rectangle.Inflate mengubah salinan, bukan aslinya.
        var drawBounds = bounds;
        drawBounds.Inflate(( int )MathF.Round(6f * hoverAmount), ( int )MathF.Round(2f * hoverAmount));

        /**
         * Urutan gambar dari belakang ke depan (lapisan yang digambar belakangan menutupi yang sebelumnya):
         * 1) glow: tekstur emas yang lebih besar dan sangat transparan, tampak seperti pendar di sekeliling tombol;
         * 2) garis tepi: selalu ada sebagai kerangka;
         * 3) isi emas: kepekatannya mengikuti hoverAmount sehingga masuk dan keluar dengan mulus.
         */
        if ( hoverAmount > 0.01f )
        {
            var glowBounds = drawBounds;
            glowBounds.Inflate(( int )MathF.Round(8f * hoverAmount), ( int )MathF.Round(6f * hoverAmount));
            spriteBatch.Draw(_surfaceTexture, glowBounds, UITheme.GoldLight * ( 0.12f * hoverAmount ));
        }

        spriteBatch.Draw(_borderTexture, drawBounds, Color.White);
        spriteBatch.Draw(_surfaceTexture, drawBounds, Color.White * hoverAmount);

        if ( hoverAmount > 0.5f )
        {
            DrawShine(spriteBatch, drawBounds, totalSeconds, hoverAmount);
        }

        /**
         * Teks dipusatkan horizontal dan vertikal: sisi atas tombol + (tinggi tombol - tinggi baris font) / 2.
         * Warna teks meluncur dari emas redup (diam) ke gelap (terpilih) agar tetap terbaca di atas isi emas.
         */
        UITheme.DrawCenteredText(
            spriteBatch,
            font,
            label,
            bounds.X + ( bounds.Width * 0.5f ),
            bounds.Y + ( ( bounds.Height - font.LineSpacing ) * 0.5f ),
            Color.Lerp(UITheme.GoldMuted, UITheme.TextOnGold, hoverAmount)
        );
    }

    /**
     * Kilau cahaya: pita putih tipis yang menyapu kiri ke kanan selama 0.7 detik, lalu diam sampai siklus 2.4 detik berikutnya.
     * Pita dibuat dari 3 strip (pinggir redup, tengah terang) supaya tepinya lembut, dan dipotong mengikuti kotak tombol.
     */
    private void DrawShine(SpriteBatch spriteBatch, Rectangle bounds, float totalSeconds, float hoverAmount)
    {
        var progress = ( totalSeconds % 2.4f ) / 0.7f;
        if ( progress >= 1f )
        {
            return;
        }

        // Posisi strip kiri: mulai sedikit di luar kiri tombol dan berakhir di luar kanan (lebar pita = 3 * 8 px).
        const int StripWidth = 8;
        var shineLeft = bounds.X - ( 3 * StripWidth ) + ( progress * ( bounds.Width + ( 3 * StripWidth ) ) );
        ReadOnlySpan<float> stripOpacity = [0.10f, 0.22f, 0.10f];

        for ( var stripIndex = 0; stripIndex < 3; stripIndex++ )
        {
            // Potong strip agar tidak keluar dari kotak tombol (kiri dan kanan).
            var stripLeft = Math.Max(bounds.X, ( int )shineLeft + ( stripIndex * StripWidth ));
            var stripRight = Math.Min(bounds.Right, ( int )shineLeft + ( ( stripIndex + 1 ) * StripWidth ));
            if ( stripRight > stripLeft )
            {
                spriteBatch.Draw(
                    _pixelTexture,
                    new Rectangle(stripLeft, bounds.Y + 1, stripRight - stripLeft, bounds.Height - 2),
                    Color.White * ( stripOpacity[stripIndex] * hoverAmount )
                );
            }
        }
    }

    // Membuat (atau membuat ulang jika ukuran berubah) tekstur gradasi emas dan bingkai bersudut bulat seukuran tombol.
    private void EnsureSurfaceTexture(GraphicsDevice graphicsDevice, int width, int height)
    {
        if ( _surfaceTexture is not null && _borderTexture is not null && _surfaceTexture.Width == width && _surfaceTexture.Height == height )
        {
            return;
        }

        // Lepas tekstur lama dari memori GPU sebelum diganti; pembersih memori .NET tidak mengurus memori GPU.
        if ( _pixelTexture is null )
        {
            _pixelTexture = new Texture2D(graphicsDevice, 1, 1);
            _pixelTexture.SetData([Color.White]);
        }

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

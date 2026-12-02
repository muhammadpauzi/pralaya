using Matek.Core.UI;
using Matek.Engine.Input;
using Matek.Engine.UI.Layout;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Deretan tab teks horizontal rata tengah (mis. GRAPHICS | AUDIO | CONTROLS), bergaya tab sungguhan, bukan tombol:
 * tab aktif berteks emas terang dengan garis bawah emas yang MELUNCUR ke tab baru saat tab berganti,
 * tab yang ditunjuk mouse mendapat latar tipis. Lebar tiap tab mengikuti panjang teksnya + padding dari UISize.
 * Urutan pemakaian tiap frame: Layout -> FindPointerSelection -> Draw. Tab aktif disimpan oleh pemanggil.
 */
public sealed class UITabBar
{
    // Jarak antar tab (pixel) dan tebal garis bawah tab aktif.
    private const int TabGapPx = 4;
    private const int UnderlineHeightPx = 2;
    // Kecepatan luncur garis bawah (makin besar makin cepat).
    private const float UnderlineSpeed = 14f;
    // Lebar perkiraan tiap tab sebelum font dimuat (Update bisa berjalan sebelum Draw pertama).
    private const int FallbackTabWidthPx = 120;

    private readonly UISize _size;
    // Kotak tiap tab, dipakai bersama untuk gambar dan deteksi mouse.
    private readonly RectI[] _tabRects;
    // Animasi warna teks tab aktif dan latar tab yang ditunjuk mouse (0..1).
    private readonly UIHoverAnimator _activeAnimator;
    private readonly UIHoverAnimator _hoverAnimator;
    // Tab yang sedang berada di bawah kursor mouse (-1 jika tidak ada).
    private int _hoveredIndex = -1;
    // Posisi dan lebar garis bawah saat ini (meluncur menuju tab aktif); NaN = belum pernah digambar.
    private float _underlineX = float.NaN;
    private float _underlineWidth;
    private float _lastSeconds = -1f;

    public UITabBar(int tabCount, UISize size = UISize.Medium)
    {
        _size = size;
        _tabRects = new RectI[tabCount];
        _activeAnimator = new UIHoverAnimator(tabCount);
        _hoverAnimator = new UIHoverAnimator(tabCount);
    }

    // Tinggi deretan tab (pixel) sesuai UISize.
    public int Height => UISizes.Height(_size);

    /**
     * Menyusun posisi tab rata tengah terhadap centerX dengan sisi atas di top.
     * Lebar tiap tab = lebar teks + padding kiri-kanan; jika font belum ada, pakai lebar perkiraan.
     */
    public void Layout(float centerX, float top, SpriteFont? font, string[] labels)
    {
        var paddingX = UISizes.PaddingX(_size);
        // Pertama hitung lebar total semua tab untuk menentukan posisi kiri agar deretan tepat di tengah.
        var totalWidth = TabGapPx * ( _tabRects.Length - 1 );
        for ( var tabIndex = 0; tabIndex < _tabRects.Length; tabIndex++ )
        {
            totalWidth += TabWidth(font, labels[tabIndex], paddingX);
        }

        var cursorX = ( int )MathF.Round(centerX - ( totalWidth * 0.5f ));
        var tabTop = ( int )MathF.Round(top);
        for ( var tabIndex = 0; tabIndex < _tabRects.Length; tabIndex++ )
        {
            var tabWidth = TabWidth(font, labels[tabIndex], paddingX);
            _tabRects[tabIndex] = new RectI(cursorX, tabTop, tabWidth, Height);
            cursorX += tabWidth + TabGapPx;
        }
    }

    /**
     * Mencatat tab yang ditunjuk mouse (untuk efek hover) dan mengembalikan tab yang diklik/ditunjuk saat mouse bergerak,
     * atau -1. Pemanggil biasanya hanya berpindah tab saat diklik.
     */
    public int FindPointerSelection(InputRouter inputRouter)
    {
        _hoveredIndex = UILayout.FindContainingIndex(_tabRects, inputRouter.MousePosition);
        return UILayout.FindPointerIndex(_tabRects, inputRouter);
    }

    // Menggambar semua tab dan garis bawah. Harus dipanggil di antara spriteBatch.Begin dan End setelah Layout().
    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, string[] labels, int selectedIndex, float totalSeconds)
    {
        _activeAnimator.Update(totalSeconds, selectedIndex);
        _hoverAnimator.Update(totalSeconds, _hoveredIndex);

        for ( var tabIndex = 0; tabIndex < labels.Length; tabIndex++ )
        {
            var tabRect = _tabRects[tabIndex];
            var bounds = new Rectangle(tabRect.X, tabRect.Y, tabRect.Width, tabRect.Height);
            var activeAmount = _activeAnimator[tabIndex];
            var hoverAmount = _hoverAnimator[tabIndex];

            // Latar tipis saat ditunjuk mouse (maks 8% emas), digambar di belakang teks.
            if ( hoverAmount > 0.01f )
            {
                spriteBatch.Draw(pixelTexture, bounds, UITheme.GoldLight * ( 0.08f * hoverAmount ));
            }

            // Warna teks: emas redup -> emas terang mengikuti status aktif (penuh) atau hover (sebagian).
            var emphasis = MathF.Max(activeAmount, hoverAmount * 0.6f);
            UITheme.DrawCenteredText(
                spriteBatch,
                font,
                labels[tabIndex],
                bounds.X + ( bounds.Width * 0.5f ),
                bounds.Y + ( ( bounds.Height - font.LineSpacing ) * 0.5f ),
                Color.Lerp(UITheme.GoldMuted, UITheme.GoldLight, emphasis)
            );
        }

        DrawUnderline(spriteBatch, pixelTexture, selectedIndex, totalSeconds);
    }

    /**
     * Garis bawah tab aktif meluncur (easing eksponensial) dari posisi lama ke tab baru,
     * ditambah pendar tipis di atasnya agar terlihat menyala.
     */
    private void DrawUnderline(SpriteBatch spriteBatch, Texture2D pixelTexture, int selectedIndex, float totalSeconds)
    {
        if ( ( uint )selectedIndex >= ( uint )_tabRects.Length )
        {
            return;
        }

        var target = _tabRects[selectedIndex];
        // Frame pertama: langsung di tempat tujuan. Frame berikutnya: bergerak sebagian jarak sesuai waktu frame.
        if ( float.IsNaN(_underlineX) )
        {
            _underlineX = target.X;
            _underlineWidth = target.Width;
        }
        else
        {
            var stepSeconds = _lastSeconds < 0f ? 0f : Math.Clamp(totalSeconds - _lastSeconds, 0f, 0.1f);
            var blend = 1f - MathF.Exp(-UnderlineSpeed * stepSeconds);
            _underlineX += ( target.X - _underlineX ) * blend;
            _underlineWidth += ( target.Width - _underlineWidth ) * blend;
        }

        _lastSeconds = totalSeconds;
        var underlineY = target.Y + target.Height - UnderlineHeightPx;
        var x = ( int )MathF.Round(_underlineX);
        var width = ( int )MathF.Round(_underlineWidth);
        // Pendar: kotak emas transparan setinggi 8 pixel tepat di atas garis.
        spriteBatch.Draw(pixelTexture, new Rectangle(x, underlineY - 8, width, 8), UITheme.GoldLight * 0.06f);
        spriteBatch.Draw(pixelTexture, new Rectangle(x, underlineY, width, UnderlineHeightPx), UITheme.GoldLight);
    }

    // Lebar satu tab: teks + padding kiri-kanan, atau lebar perkiraan jika font belum dimuat.
    private static int TabWidth(SpriteFont? font, string label, int paddingX) =>
        font is null ? FallbackTabWidthPx : ( int )MathF.Ceiling(font.MeasureString(label).X) + ( paddingX * 2 );
}

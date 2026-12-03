using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.UI;
using Pralaya.Engine.Input;
using Pralaya.Engine.UI.Layout;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Deretan tab teks horizontal rata tengah (mis. GRAPHICS | AUDIO | CONTROLS) gaya "simple":
 * hanya teks huruf besar tebal, tab aktif dan tab yang ditunjuk mouse berwarna putih, tab lain putih redup.
 * Di kiri dan kanan deretan bisa ditampilkan key-cap tombol pindah tab (mis. LB / RB).
 * Lebar tiap tab mengikuti panjang teksnya + padding dari UISize.
 * Urutan pemakaian tiap frame: Layout -> FindPointerSelection -> Draw. Tab aktif disimpan oleh pemanggil.
 *
 * Alasan pemisahan & `sealed class`: komponen reusable untuk navigasi tab horizontal tanpa terikat ke layar Settings;
 * dibuat non-static karena menyimpan array kotak klik (`_tabRects`), state hover, dan dua `UIHoverAnimator`.
 *
 * Konteks: dipakai oleh `SettingsScreen` (dan layar bertab lainnya seperti `InventoryScreen`). `Layout()` dan
 * `FindPointerSelection()` dipanggil di `Update()` untuk mendeteksi klik/hover tab, sedangkan `Draw()` dipanggil
 * di fase render dengan `selectedIndex` dari state layar.
 *
 * Contoh: dengan `tabCount = 3` ("GRAPHICS", "AUDIO", "CONTROLS") dan `UISize.Medium` (`PaddingX = 20`),
 * jika lebar total teks + padding = 360 px pada layar lebar 1280 px, `Layout(640, 80, ...)` memulai tab pertama di X=460.
 */
public sealed class UITabBar
{
    // Jarak antar tab (pixel).
    private const int TabGapPx = 4;
    // Jarak key-cap pindah tab dari tab terluar (pixel).
    private const int KeyCapGapPx = 18;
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

    /**
     * Membuat deretan tab dengan jumlah tetap (`tabCount`) dan ukuran standar (`size`, bawaan Medium).
     * `tabCount` menentukan ukuran array sekali di awal agar tidak ada alokasi ulang di loop Update/Draw.
     */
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

    /**
     * Menggambar semua tab. Parameter `selectedIndex` dikirim dari luar agar status tab aktif tetap di `Pralaya.Core`;
     * `keyFont`/`previousKey`/`nextKey` opsional: jika diisi, key-cap pindah tab (mis. "LB", "RB")
     * digambar di kiri tab pertama dan kanan tab terakhir. Harus dipanggil di antara spriteBatch.Begin dan End setelah Layout().
     */
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        string[] labels,
        int selectedIndex,
        float totalSeconds,
        SpriteFont? keyFont = null,
        string? previousKey = null,
        string? nextKey = null)
    {
        _activeAnimator.Update(totalSeconds, selectedIndex);
        _hoverAnimator.Update(totalSeconds, _hoveredIndex);

        for ( var tabIndex = 0; tabIndex < labels.Length; tabIndex++ )
        {
            var tabRect = _tabRects[tabIndex];
            // Putih penuh jika aktif atau di-hover (nilai terbesar dari keduanya), putih redup jika tidak.
            var emphasis = MathF.Max(_activeAnimator[tabIndex], _hoverAnimator[tabIndex]);
            UITheme.DrawCenteredText(
                spriteBatch,
                font,
                labels[tabIndex],
                tabRect.X + ( tabRect.Width * 0.5f ),
                tabRect.Y + ( ( tabRect.Height - font.LineSpacing ) * 0.5f ),
                Color.Lerp(UITheme.TextMuted, UITheme.TextActive, emphasis)
            );
        }

        if ( keyFont is null || _tabRects.Length == 0 )
        {
            return;
        }

        // Key-cap dipusatkan vertikal terhadap tinggi tab.
        var keyTop = _tabRects[0].Y + ( ( Height - UIKeyCap.Height(keyFont) ) / 2 );
        if ( previousKey is not null )
        {
            var keyX = _tabRects[0].X - KeyCapGapPx - UIKeyCap.Width(keyFont, previousKey);
            UIKeyCap.Draw(spriteBatch, pixelTexture, keyFont, previousKey, new Vector2(keyX, keyTop));
        }

        if ( nextKey is not null )
        {
            var lastRect = _tabRects[^1];
            UIKeyCap.Draw(spriteBatch, pixelTexture, keyFont, nextKey, new Vector2(lastRect.X + lastRect.Width + KeyCapGapPx, keyTop));
        }
    }

    // Lebar satu tab: teks + padding kiri-kanan, atau lebar perkiraan jika font belum dimuat.
    private static int TabWidth(SpriteFont? font, string label, int paddingX) =>
        font is null ? FallbackTabWidthPx : ( int )MathF.Ceiling(font.MeasureString(label).X) + ( paddingX * 2 );
}

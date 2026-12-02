using Matek.Core.UI;
using Matek.Engine.Input;
using Matek.Engine.UI.Layout;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Deretan tab horizontal rata tengah (mis. GRAPHICS | AUDIO | CONTROLS). Tiap tab digambar oleh UIButton
 * sehingga tampilannya sama dengan tombol menu: tab aktif emas gradasi, tab lain hanya garis tepi.
 * Urutan pemakaian tiap frame: Layout -> FindPointerSelection -> Draw. Tab aktif disimpan oleh pemanggil.
 */
public sealed class UITabBar
{
    // Ukuran tetap tiap tab dan jarak antar tab (pixel).
    private const int TabWidthPx = 170;
    private const int TabHeightPx = 44;
    private const int TabGapPx = 10;

    // Satu UIButton dipakai untuk semua tab karena ukurannya sama (tekstur dipakai ulang).
    private readonly UIButton _button = new();
    // Kotak tiap tab, dibuat sekali lalu diperbarui di Layout() dan dipakai bersama untuk gambar dan deteksi mouse.
    private readonly RectI[] _tabRects;
    // Animasi sorotan halus tiap tab saat tab aktif berpindah.
    private readonly UIHoverAnimator _hover;

    public UITabBar(int tabCount)
    {
        _tabRects = new RectI[tabCount];
        _hover = new UIHoverAnimator(tabCount);
    }

    // Tinggi deretan tab (pixel), dipakai untuk menghitung tata letak vertikal layar.
    public static int Height => TabHeightPx;

    // Menyusun posisi tab rata tengah terhadap centerX dengan sisi atas di top.
    public void Layout(float centerX, float top) =>
        UILayout.ArrangeRow(_tabRects, centerX, top, TabWidthPx, TabHeightPx, TabGapPx);

    // Mengecek apakah mouse menunjuk/mengklik salah satu tab (-1 jika tidak).
    public int FindPointerSelection(InputRouter inputRouter) => UILayout.FindPointerIndex(_tabRects, inputRouter);

    // Menggambar semua tab. Harus dipanggil di antara spriteBatch.Begin dan End setelah Layout().
    public void Draw(SpriteBatch spriteBatch, SpriteFont font, string[] labels, int selectedIndex, float totalSeconds)
    {
        _hover.Update(totalSeconds, selectedIndex);

        for ( var tabIndex = 0; tabIndex < labels.Length; tabIndex++ )
        {
            var tabRect = _tabRects[tabIndex];
            _button.Draw(
                spriteBatch,
                font,
                labels[tabIndex],
                new Rectangle(tabRect.X, tabRect.Y, tabRect.Width, tabRect.Height),
                _hover[tabIndex],
                totalSeconds
            );
        }
    }
}

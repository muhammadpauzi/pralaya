using Matek.Core.UI;
using Matek.Engine.Input;
using Matek.Engine.UI.Layout;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Komponen daftar tombol vertikal rata tengah yang dipakai di Main Menu dan Pause Menu.
 * Tiap tombol digambar oleh komponen UIButton; posisinya disusun oleh UILayout.ArrangeColumn.
 * Urutan pemakaian tiap frame: Layout (hitung posisi) -> FindPointerSelection (cek posisi mouse) -> Draw (gambar).
 * Komponen ini tidak menyimpan pilihan aktif sendiri; indeks tombol yang dipilih dikirim dari Matek.Core.
 */
public sealed class MenuButtonList
{
    // Jarak vertikal antar tombol (pixel).
    private const int ButtonGapPx = 10;

    // Satu komponen tombol dipakai untuk menggambar semua tombol karena ukuran dan tampilannya sama.
    private readonly UIButton _button = new();
    /**
     * Daftar kotak tiap tombol, dibuat sekali di konstruktor lalu diperbarui posisinya di Layout().
     * Kotak yang sama dipakai untuk menggambar tombol dan untuk mendeteksi mouse, jadi keduanya selalu sejajar.
     */
    private readonly RectI[] _buttonRects;

    // Membuat daftar tombol dengan jumlah tetap sesuai banyaknya tombol pada menu.
    public MenuButtonList(int itemCount)
    {
        _buttonRects = new RectI[itemCount];
    }

    // Tinggi total seluruh daftar tombol (pixel) untuk memusatkan menu secara vertikal.
    public float Height => UILayout.ColumnHeight(_buttonRects.Length, UIButton.DefaultHeight, ButtonGapPx);

    /**
     * Menyusun posisi tiap tombol: rata tengah terhadap centerX, dimulai dari posisi top ke bawah.
     * Dipanggil tiap frame agar posisi tetap pas meskipun ukuran jendela game diubah.
     */
    public void Layout(float centerX, float top) =>
        UILayout.ArrangeColumn(_buttonRects, centerX, top, UIButton.DefaultWidth, UIButton.DefaultHeight, ButtonGapPx);

    /**
     * Mengecek apakah kursor mouse sedang menunjuk atau mengklik salah satu tombol, atau mengembalikan -1 jika tidak.
     * Hanya aktif saat mouse benar-benar bergerak atau diklik, agar kursor yang diam tidak mengganggu navigasi keyboard/stick.
     */
    public int FindPointerSelection(InputRouter inputRouter)
    {
        /**
         * Jika mouse diam dan tidak diklik, abaikan saja. Tanpa pengecekan ini, kursor yang kebetulan diam
         * di atas satu tombol akan terus memaksa pilihan kembali ke tombol itu saat pemain menekan tombol panah.
         */
        if (!inputRouter.HasMouseMoved && !inputRouter.IsLeftClickJustPressed)
        {
            return -1;
        }

        // Mengecek satu per satu apakah posisi titik mouse berada di dalam kotak tombol.
        Point mousePoint = inputRouter.MousePosition;
        for (int itemIndex = 0; itemIndex < _buttonRects.Length; itemIndex++)
        {
            if (_buttonRects[itemIndex].Contains(mousePoint.X, mousePoint.Y))
            {
                return itemIndex;
            }
        }

        // Mouse bergerak tetapi berada di luar semua tombol.
        return -1;
    }

    // Menggambar semua tombol menu. Harus dipanggil di antara spriteBatch.Begin dan End setelah Layout().
    public void Draw(SpriteBatch spriteBatch, SpriteFont font, string[] labels, int selectedIndex)
    {
        for (int itemIndex = 0; itemIndex < labels.Length; itemIndex++)
        {
            // RectI (milik Core) diubah ke Rectangle (milik MonoGame) tepat sebelum digambar.
            RectI buttonRect = _buttonRects[itemIndex];
            _button.Draw(
                spriteBatch,
                font,
                labels[itemIndex],
                new Rectangle(buttonRect.X, buttonRect.Y, buttonRect.Width, buttonRect.Height),
                itemIndex == selectedIndex
            );
        }
    }
}

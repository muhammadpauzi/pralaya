using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.UI;
using Pralaya.Engine.Input;
using Pralaya.Engine.UI.Layout;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Komponen daftar tombol vertikal rata tengah yang dipakai di Main Menu dan Pause Menu.
 * Tiap tombol digambar oleh komponen UIButton; posisinya disusun oleh UILayout.ArrangeColumn.
 * Urutan pemakaian tiap frame: Layout (hitung posisi) -> FindPointerSelection (cek posisi mouse) -> Draw (gambar).
 * Komponen ini tidak menyimpan pilihan aktif sendiri; indeks tombol yang dipilih dikirim dari Pralaya.Core.
 *
 * Alasan pemisahan & `sealed class`: logika penyusunan kolom tombol, deteksi klik mouse, dan animasi hover
 * dipisah dari `MainMenuScreen`/`PauseMenuScreen` agar tidak diduplikasi. Setiap layar menu butuh instance sendiri
 * untuk menyimpan kotak klik (`_buttonRects`) dan animator sorotan (`_hover`), sementara `sealed` menandakan
 * komponen ini dipakai lewat komposisi, bukan pewarisan.
 *
 * Konteks: dipegang sebagai field oleh `MainMenuScreen` dan `PauseMenuScreen`. `Layout()` dan `FindPointerSelection()`
 * dipanggil saat `Update()` layar menu untuk meneruskan hover/klik ke state di `Pralaya.Core`, lalu `Draw()` dipanggil
 * saat render di antara `spriteBatch.Begin` dan `End`.
 *
 * Contoh: untuk Main Menu dengan 3 tombol (`itemCount = 3`), `Height` bernilai 3*32 + 2*10 = 116 px. Jika layar
 * berukuran 1280x720, `Layout(640, 302)` menyusun 3 kotak selebar 300 px di X=490 dengan Y masing-masing 302, 344, 386.
 */
public sealed class MenuButtonList
{
    // Jarak vertikal antar tombol (pixel).
    private const int ButtonGapPx = 10;
    // Tinggi tiap tombol memakai UISize.Small agar ketiga pilihan menu lebih rapat (kotak ini juga area klik mouse).
    private static readonly int ButtonHeight = UISizes.Height(UISize.Small);

    /**
     * Daftar kotak tiap tombol, dibuat sekali di konstruktor lalu diperbarui posisinya di Layout().
     * Kotak yang sama dipakai untuk menggambar tombol dan untuk mendeteksi mouse, jadi keduanya selalu sejajar.
     */
    private readonly RectI[] _buttonRects;
    // Animasi sorotan halus tiap tombol (0..1) saat pilihan berpindah.
    private readonly UIHoverAnimator _hover;

    /**
     * Membuat daftar tombol dengan jumlah tetap sesuai banyaknya tombol pada menu.
     * Parameter `itemCount` wajib dikirim di constructor agar array `_buttonRects` dan `_hover` langsung
     * dialokasikan sekali di awal (menghindari alokasi memori baru saat Update/Draw berjalan tiap frame).
     */
    public MenuButtonList(int itemCount)
    {
        _buttonRects = new RectI[itemCount];
        _hover = new UIHoverAnimator(itemCount);
    }

    // Tinggi total seluruh daftar tombol (pixel) untuk memusatkan menu secara vertikal.
    public float Height => UILayout.ColumnHeight(_buttonRects.Length, ButtonHeight, ButtonGapPx);

    /**
     * Menyusun posisi tiap tombol: rata tengah terhadap centerX, dimulai dari posisi top ke bawah.
     * Dipanggil tiap frame agar posisi tetap pas meskipun ukuran jendela game diubah.
     */
    public void Layout(float centerX, float top) =>
        UILayout.ArrangeColumn(_buttonRects, centerX, top, UIButton.DefaultWidth, ButtonHeight, ButtonGapPx);

    // Mengecek apakah kursor mouse menunjuk/mengklik salah satu tombol (-1 jika tidak); aturannya ada di UILayout.
    public int FindPointerSelection(InputRouter inputRouter) => UILayout.FindPointerIndex(_buttonRects, inputRouter);

    /**
     * Menggambar semua tombol menu. Harus dipanggil di antara spriteBatch.Begin dan End setelah Layout().
     * Parameter `labels` dan `selectedIndex` dikirim dari luar agar sumber kebenaran status menu tetap berada
     * di `Pralaya.Core`, sedangkan `totalSeconds` menggerakkan animasi sorotan agar halus di semua FPS.
     */
    public void Draw(SpriteBatch spriteBatch, SpriteFont font, string[] labels, int selectedIndex, float totalSeconds)
    {
        // Majukan animasi sorotan satu langkah sebelum menggambar.
        _hover.Update(totalSeconds, selectedIndex);

        for ( var itemIndex = 0; itemIndex < labels.Length; itemIndex++ )
        {
            // RectI (milik Core) diubah ke Rectangle (milik MonoGame) tepat sebelum digambar.
            var buttonRect = _buttonRects[itemIndex];
            UIButton.Draw(
                spriteBatch,
                font,
                labels[itemIndex],
                new Rectangle(buttonRect.X, buttonRect.Y, buttonRect.Width, buttonRect.Height),
                _hover[itemIndex]
            );
        }
    }
}

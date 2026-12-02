using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/**
 * Komponen daftar tombol rata tengah yang dipakai di Main Menu dan Pause Menu.
 * Semua tombol berukuran sama (lebar dan tinggi tetap) dengan teks huruf besar di tengahnya:
 * tombol yang dipilih berwarna emas dengan teks gelap, tombol lain gelap dengan teks emas redup.
 * Urutan pemakaian tiap frame: Layout (hitung posisi) -> FindPointerSelection (cek posisi mouse) -> Draw (gambar).
 * Komponen ini tidak menyimpan pilihan aktif sendiri; indeks tombol yang dipilih dikirim dari Matek.Core.
 */
public sealed class MenuButtonList
{
    // Ukuran tetap setiap tombol (pixel). Ukuran seragam membuat daftar terlihat rapi seperti kolom.
    private const int ButtonWidthPx = 300;
    private const int ButtonHeightPx = 46;
    // Jarak vertikal antar tombol (pixel).
    private const int ButtonGapPx = 10;

    /**
     * Daftar area kotak tiap tombol, dibuat sekali di konstruktor lalu diperbarui posisinya di Layout().
     * Kotak yang sama dipakai untuk menggambar tombol dan untuk mendeteksi mouse, jadi keduanya selalu sejajar.
     */
    private readonly RectI[] _buttonRects;

    // Membuat daftar tombol dengan jumlah tetap sesuai banyaknya tombol pada menu.
    public MenuButtonList(int itemCount)
    {
        _buttonRects = new RectI[itemCount];
    }

    /**
     * Tinggi total seluruh daftar tombol (pixel) untuk memusatkan menu secara vertikal.
     * Rumusnya: (jumlah tombol * tinggi tombol) + ((jumlah tombol - 1) * jarak antar tombol).
     */
    public float Height => (_buttonRects.Length * ButtonHeightPx) + ((_buttonRects.Length - 1) * ButtonGapPx);

    /**
     * Menyimpan posisi tiap tombol: rata tengah terhadap centerX, dimulai dari posisi top ke bawah.
     * Dipanggil tiap frame agar posisi tetap pas meskipun ukuran jendela game diubah.
     */
    public void Layout(float centerX, float top)
    {
        // Sisi kiri semua tombol sama: titik tengah dikurangi setengah lebar tombol, dibulatkan ke pixel utuh.
        int left = (int)MathF.Round(centerX - (ButtonWidthPx * 0.5f));
        int firstTop = (int)MathF.Round(top);
        for (int itemIndex = 0; itemIndex < _buttonRects.Length; itemIndex++)
        {
            _buttonRects[itemIndex] = new RectI(
                left,
                firstTop + (itemIndex * (ButtonHeightPx + ButtonGapPx)),
                ButtonWidthPx,
                ButtonHeightPx
            );
        }
    }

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
    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, string[] labels, int selectedIndex)
    {
        for (int itemIndex = 0; itemIndex < labels.Length; itemIndex++)
        {
            bool isSelected = itemIndex == selectedIndex;
            RectI buttonRect = _buttonRects[itemIndex];

            // Latar tombol digambar SEBELUM teks karena urutan panggilan menentukan lapisan (belakang ke depan).
            spriteBatch.Draw(
                pixelTexture,
                new Rectangle(buttonRect.X, buttonRect.Y, buttonRect.Width, buttonRect.Height),
                isSelected ? UiTheme.GoldLight : UiTheme.PanelFill
            );

            /**
             * Teks dipusatkan vertikal: sisi atas tombol + (tinggi tombol - tinggi baris font) / 2.
             * Warna teks: gelap di atas emas (terpilih), atau emas redup di atas latar gelap.
             */
            UiTheme.DrawCenteredText(
                spriteBatch,
                font,
                labels[itemIndex],
                buttonRect.X + (buttonRect.Width * 0.5f),
                buttonRect.Y + ((buttonRect.Height - font.LineSpacing) * 0.5f),
                isSelected ? UiTheme.TextOnGold : UiTheme.GoldMuted
            );
        }
    }
}

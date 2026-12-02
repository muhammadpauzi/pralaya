using System.Text;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/**
 * Komponen daftar tombol terminal rata tengah yang dipakai di Main Menu dan Pause Menu:
 * tombol yang aktif digambar dengan kotak sorotan amber dan teks gelap, disertai animasi acak
 * sebentar saat baru dipilih dan kursor berkedip. Tombol lainnya berwarna amber redup.
 * Urutan pemakaian tiap frame: Layout (hitung posisi) -> FindPointerSelection (cek posisi mouse) -> Draw (gambar).
 * Komponen ini tidak menyimpan pilihan aktif sendiri; indeks tombol yang dipilih dikirim dari Matek.Core.
 */
public sealed class TerminalMenuList
{
    // Jarak ruang di kiri dan kanan teks di dalam kotak sorotan (pixel).
    private const int ItemPaddingX = 14;
    // Jarak ruang di atas dan bawah teks tiap tombol (pixel); tinggi tombol = tinggi baris font + 2 * nilai ini.
    private const int ItemPaddingY = 8;
    // Jarak vertikal antar tombol menu (pixel).
    private const int ItemGapPx = 6;
    // Lebar area klik mouse dibuat tetap 320 pixel untuk semua tombol, tidak tergantung panjang teksnya.
    private const int ItemHitWidthPx = 320;
    /**
     * Efek "decode": selama 0.25 detik setelah pilihan berpindah, huruf acak berubah menjadi teks asli tombol.
     * Waktunya cukup singkat agar menu tetap terasa cepat, tapi cukup lama agar animasinya terlihat mata.
     */
    private const float DecodeDurationSeconds = 0.25f;

    // Penampung teks yang dipakai ulang tiap tombol dan tiap frame agar game tidak memesan memori baru saat menggambar.
    private readonly StringBuilder _lineBuffer = new(64);
    /**
     * Daftar area kotak klik untuk tiap tombol, dibuat sekali di konstruktor lalu diperbarui posisinya di Layout().
     * RectI adalah tipe kotak persegi panjang buatan Matek.Core yang tidak bergantung pada MonoGame.
     */
    private readonly RectI[] _hitRects;
    // Hasil perhitungan Layout(): titik tengah horizontal, posisi atas tombol pertama, dan tinggi satu baris font.
    private float _centerX;
    private float _top;
    // Nilai awal 17 pixel sebagai perkiraan tinggi baris font sebelum font asli dimuat.
    private float _cellHeight = 17f;

    /**
     * Untuk mendeteksi saat pilihan tombol berpindah: nilai awal -1 berarti belum pernah digambar,
     * sehingga saat menu pertama kali muncul animasi decode langsung berjalan.
     */
    private int _lastSelectedIndex = -1;
    private float _selectionChangedAtSeconds;

    // Membuat daftar tombol dengan jumlah tetap sesuai banyaknya tombol pada menu.
    public TerminalMenuList(int itemCount)
    {
        _hitRects = new RectI[itemCount];
    }

    // Tinggi satu tombol (pixel) = tinggi baris teks + jarak atas dan bawah. Dihitung ulang otomatis tiap diakses.
    private float ItemHeight => _cellHeight + (ItemPaddingY * 2);

    /**
     * Menghitung tinggi total seluruh daftar tombol (pixel) untuk memusatkan menu secara vertikal.
     * Rumusnya: (jumlah tombol * tinggi tombol) + ((jumlah tombol - 1) * jarak antar tombol).
     */
    public float Height(SpriteFont? font)
    {
        // Jika font belum ada (null), gunakan perkiraan tinggi baris sebelumnya (_cellHeight).
        float cellHeight = font?.LineSpacing ?? _cellHeight;
        return (_hitRects.Length * (cellHeight + (ItemPaddingY * 2))) + ((_hitRects.Length - 1) * ItemGapPx);
    }

    /**
     * Menyimpan posisi menu dan menghitung ulang area klik setiap tombol.
     * Dipanggil tiap frame agar posisi tetap pas meskipun ukuran jendela game diubah.
     */
    public void Layout(float centerX, float top, SpriteFont? font)
    {
        _centerX = centerX;
        // Posisi atas dibulatkan ke pixel utuh sekali di sini supaya semua tombol di bawahnya tampak tajam.
        _top = MathF.Round(top);
        // Font bisa bernilai null saat Update berjalan sebelum Draw pertama; jangan timpa nilai default dengan null.
        if (font is not null)
        {
            _cellHeight = font.LineSpacing;
        }

        /**
         * Area klik dibuat selebar tetap (320 pixel) dan rata tengah, jadi mouse tidak harus pas di atas huruf.
         * Tingginya hanya setinggi tombol (tanpa jarak antar tombol) agar kursor di celah kosong tidak memilih tombol mana pun.
         */
        for (int itemIndex = 0; itemIndex < _hitRects.Length; itemIndex++)
        {
            _hitRects[itemIndex] = new RectI(
                (int)(_centerX - (ItemHitWidthPx * 0.5f)),
                (int)ItemTop(itemIndex),
                ItemHitWidthPx,
                (int)ItemHeight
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

        // Mengecek satu per satu apakah posisi titik mouse berada di dalam kotak klik tombol.
        Point mousePoint = inputRouter.MousePosition;
        for (int itemIndex = 0; itemIndex < _hitRects.Length; itemIndex++)
        {
            if (_hitRects[itemIndex].Contains(mousePoint.X, mousePoint.Y))
            {
                return itemIndex;
            }
        }

        // Mouse bergerak tetapi berada di luar semua area tombol.
        return -1;
    }

    // Menggambar semua tombol menu. Harus dipanggil di antara spriteBatch.Begin dan End setelah Layout().
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        string[] labels,
        int selectedIndex,
        float totalSeconds,
        float glitchIntensity,
        uint glitchSeed)
    {
        // Jika tombol yang dipilih berubah (lewat keyboard, stick, atau mouse), catat waktunya untuk memulai animasi decode.
        if (selectedIndex != _lastSelectedIndex)
        {
            _lastSelectedIndex = selectedIndex;
            _selectionChangedAtSeconds = totalSeconds;
        }

        /**
         * Kursor berkedip 1 kali tiap detik: totalSeconds * 2 bertambah 1 setiap 0.5 detik;
         * operator "& 1" mengecek apakah angkanya genap atau ganjil (0.5 detik tampil, 0.5 detik hilang).
         */
        bool isCursorVisible = ((int)(totalSeconds * 2f) & 1) == 0;
        // Kemajuan animasi decode dari 0 ke 1 selama 0.25 detik; lewat dari 1 berarti seluruh huruf sudah terbaca jelas.
        float decodeProgress = (totalSeconds - _selectionChangedAtSeconds) / DecodeDurationSeconds;

        for (int itemIndex = 0; itemIndex < labels.Length; itemIndex++)
        {
            bool isSelected = itemIndex == selectedIndex;
            float itemTop = ItemTop(itemIndex);

            // Awalan dan akhiran dibuat sama panjang (2 karakter) agar teks tetap sejajar di tengah.
            _lineBuffer.Clear();
            // Tombol terpilih: "> LABEL _" di atas kotak amber terang.
            if (isSelected)
            {
                _lineBuffer.Append("> ");
                // Huruf yang belum selesai di-decode diganti karakter acak; jumlahnya berkurang seiring waktu.
                AsciiGlitch.AppendDecoding(_lineBuffer, labels[itemIndex], decodeProgress, glitchSeed, AsciiGlitch.NoiseGlyphs);
                // Saat kursor bersembunyi tetap ditambahkan 2 spasi agar lebar teks tidak berubah dan tidak bergoyang.
                _lineBuffer.Append(isCursorVisible ? " _" : "  ");

                /**
                 * Kotak sorotan digambar seukuran teks + ruang tepi, bukan selebar layar, meniru gaya kursor terminal lama.
                 * Kotak harus digambar SEBELUM teks karena urutan panggilan menentukan lapisan gambar dari belakang ke depan.
                 */
                float highlightWidth = TerminalTheme.MeasureTracked(font, _lineBuffer) + (ItemPaddingX * 2);
                spriteBatch.Draw(
                    pixelTexture,
                    new Rectangle(
                        (int)MathF.Round(_centerX - (highlightWidth * 0.5f)),
                        (int)itemTop,
                        (int)highlightWidth,
                        (int)ItemHeight
                    ),
                    TerminalTheme.Amber
                );
            }
            // Tombol tidak terpilih: "  LABEL  " berwarna amber redup yang sesekali ikut teracak ringan.
            else
            {
                _lineBuffer.Append("  ");
                /**
                 * Peluang acak maksimal 15% per huruf (lebih rendah dari judul agar tombol tetap mudah dibaca).
                 * Tambahan "+ 61 + itemIndex" memberi nilai acak berbeda agar tiap tombol tidak berkedip serempak.
                 */
                AsciiGlitch.AppendGlitched(
                    _lineBuffer,
                    labels[itemIndex],
                    0.15f * glitchIntensity,
                    glitchSeed + 61 + (uint)itemIndex,
                    AsciiGlitch.NoiseGlyphs
                );
                _lineBuffer.Append("  ");
            }

            /**
             * Teks digeser ke bawah sebesar ItemPaddingY agar berada tepat di tengah kotak tombol secara vertikal.
             * Warna teks dipilih otomatis: gelap di atas kotak amber, atau amber redup di atas latar gelap.
             */
            TerminalTheme.DrawCenteredTrackedText(
                spriteBatch,
                font,
                _lineBuffer,
                _centerX,
                itemTop + ItemPaddingY,
                isSelected ? TerminalTheme.InverseText : TerminalTheme.AmberMuted
            );
        }
    }

    /**
     * Menghitung posisi Y sisi atas tombol ke-i.
     * Rumus tunggal ini dipakai bersama oleh Layout dan Draw agar kotak klik dan gambarnya selalu sejajar.
     */
    private float ItemTop(int itemIndex) => _top + (itemIndex * (ItemHeight + ItemGapPx));
}

using System.Text;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Komponen daftar tombol terminal rata tengah yang dipakai Main Menu &amp; Pause Menu:
/// item aktif inverse-video (blok amber seukuran teks + padding) dengan efek "decode" dan kursor
/// berkedip, item lain amber redup yang ikut ter-glitch. Menyimpan area klik untuk hit-test mouse.
/// Alur pemakaian per frame: <see cref="Layout"/> (hitung posisi) → <see cref="FindPointerSelection"/>
/// (cek mouse) → <see cref="Draw"/> (gambar). Komponen ini tidak menyimpan pilihan; index terpilih
/// dimiliki state di Matek.Core dan dikirim lewat parameter.
/// </summary>
public sealed class TerminalMenuList
{
    // Padding kiri/kanan blok highlight terhadap teks (px).
    private const int ItemPaddingX = 14;
    // Padding atas/bawah tiap item (px); tinggi item = LineSpacing + 2 * nilai ini.
    private const int ItemPaddingY = 8;
    // Jarak vertikal antar item (px).
    private const int ItemGapPx = 6;
    // Lebar area klik tetap 320px untuk semua item, tidak bergantung panjang teks.
    private const int ItemHitWidthPx = 320;
    // Efek "decode": selama 0.25 detik setelah pilihan pindah, huruf acak berubah jadi label asli.
    // Cukup singkat agar terasa responsif, cukup lama agar mata menangkap animasinya.
    private const float DecodeDurationSeconds = 0.25f;

    // Buffer teks dipakai ulang tiap item tiap frame: nol alokasi di Draw().
    private readonly StringBuilder _lineBuffer = new(64);
    // Satu rectangle hit-test per item, dialokasikan sekali di konstruktor lalu ditimpa di Layout().
    // RectI = rectangle integer dari Matek.Core (tanpa dependensi MonoGame).
    private readonly RectI[] _hitRects;
    // Hasil Layout(): garis tengah horizontal, sisi atas item pertama, dan tinggi satu baris font.
    private float _centerX;
    private float _top;
    // Default 17px = perkiraan LineSpacing font terminal sebelum font benar-benar tersedia.
    private float _cellHeight = 17f;

    // Untuk mendeteksi perpindahan pilihan: -1 = belum pernah menggambar, jadi frame pertama
    // juga memicu animasi decode. Waktu perpindahan disimpan untuk menghitung progres decode.
    private int _lastSelectedIndex = -1;
    private float _selectionChangedAtSeconds;

    /// <summary>
    /// Buat daftar dengan jumlah item tetap.
    /// </summary>
    /// <param name="itemCount">Jumlah tombol (mis. panjang array Labels milik state menu).</param>
    public TerminalMenuList(int itemCount)
    {
        _hitRects = new RectI[itemCount];
    }

    // Tinggi satu item (px) = tinggi baris teks + padding atas & bawah. Expression-bodied property:
    // dihitung ulang tiap diakses sehingga selalu cocok dengan _cellHeight terbaru.
    private float ItemHeight => _cellHeight + (ItemPaddingY * 2);

    /// <summary>Tinggi total daftar (px) untuk memusatkan blok layar secara vertikal.</summary>
    /// <param name="font">Font aktif; null = pakai tinggi baris terakhir yang diketahui.</param>
    /// <returns>n * tinggi item + (n - 1) * gap. Gap hanya ada di antara item, bukan setelah item terakhir.</returns>
    public float Height(SpriteFont? font)
    {
        // ?. dan ?? : jika font null, font?.LineSpacing bernilai null lalu diganti _cellHeight.
        float cellHeight = font?.LineSpacing ?? _cellHeight;
        return (_hitRects.Length * (cellHeight + (ItemPaddingY * 2))) + ((_hitRects.Length - 1) * ItemGapPx);
    }

    /// <summary>
    /// Simpan posisi daftar dan hitung ulang area klik tiap item. Dipanggil tiap frame agar
    /// tetap benar setelah window di-resize.
    /// </summary>
    /// <param name="centerX">Garis tengah horizontal daftar (px).</param>
    /// <param name="top">Sisi atas item pertama (px); dibulatkan ke pixel utuh.</param>
    /// <param name="font">Font aktif; null = pertahankan tinggi baris sebelumnya.</param>
    public void Layout(float centerX, float top, SpriteFont? font)
    {
        _centerX = centerX;
        // Dibulatkan sekali di sini supaya semua item & teks turunannya jatuh di pixel utuh (tajam).
        _top = MathF.Round(top);
        // Font bisa null saat Update dipanggil sebelum Draw pertama; jangan timpa default dengan null.
        if (font is not null)
        {
            _cellHeight = font.LineSpacing;
        }

        // Area klik selebar tetap & berpusat, jadi mouse tidak harus tepat di atas teks
        // X kiri = tengah - lebar / 2; Y = sisi atas item ke-i; tinggi = tinggi item (tanpa gap,
        // sehingga mouse di celah antar item tidak memilih apa pun).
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

    /// <summary>
    /// Index item di bawah kursor yang boleh merebut pilihan, atau -1. Hover hanya dihitung saat mouse
    /// bergerak/klik, jadi kursor yang diam tidak membatalkan navigasi keyboard/GamePad.
    /// </summary>
    /// <param name="inputRouter">Sumber posisi mouse &amp; status klik.</param>
    /// <returns>Index item yang di-hover/diklik, atau -1 jika tidak ada.</returns>
    public int FindPointerSelection(InputRouter inputRouter)
    {
        // Mouse diam dan tidak klik: abaikan. Tanpa ini, kursor yang kebetulan diam di atas item
        // akan terus mengembalikan pilihan ke item itu setiap frame setelah pemain menekan panah.
        if (!inputRouter.HasMouseMoved && !inputRouter.IsLeftClickJustPressed)
        {
            return -1;
        }

        // Hit-test: cek satu per satu apakah titik mouse berada di dalam rectangle item.
        // Item pertama yang cocok langsung dikembalikan (rectangle tidak saling tumpang tindih).
        Point mousePoint = inputRouter.MousePosition;
        for (int itemIndex = 0; itemIndex < _hitRects.Length; itemIndex++)
        {
            if (_hitRects[itemIndex].Contains(mousePoint.X, mousePoint.Y))
            {
                return itemIndex;
            }
        }

        // Mouse bergerak tapi di luar semua item.
        return -1;
    }

    /// <summary>
    /// Gambar semua item. Panggil di antara spriteBatch.Begin dan End, setelah <see cref="Layout"/>.
    /// </summary>
    /// <param name="spriteBatch">Batch yang sudah di-Begin.</param>
    /// <param name="pixelTexture">Tekstur putih 1x1 px untuk blok highlight.</param>
    /// <param name="font">Font terminal.</param>
    /// <param name="labels">Teks tiap tombol; panjangnya harus sama dengan jumlah item di konstruktor.</param>
    /// <param name="selectedIndex">Index item terpilih (dari state menu).</param>
    /// <param name="totalSeconds">Waktu total untuk kedip kursor &amp; progres decode.</param>
    /// <param name="glitchIntensity">0..1 kekuatan glitch item tidak terpilih.</param>
    /// <param name="glitchSeed">Seed acak frame ini (berganti 24x per detik).</param>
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
        // Pilihan berpindah (keyboard, GamePad, atau mouse): catat waktunya untuk memulai ulang efek decode.
        if (selectedIndex != _lastSelectedIndex)
        {
            _lastSelectedIndex = selectedIndex;
            _selectionChangedAtSeconds = totalSeconds;
        }

        // Kursor berkedip 1x per detik: totalSeconds * 2 naik 1 tiap 0.5 detik; & 1 mengambil bit terakhir
        // (genap/ganjil). Genap = tampil, ganjil = sembunyi → 0.5 detik nyala, 0.5 detik mati.
        bool isCursorVisible = ((int)(totalSeconds * 2f) & 1) == 0;
        // Progres decode 0 → 1 selama 0.25 detik; lewat dari 1 berarti label sudah utuh.
        float decodeProgress = (totalSeconds - _selectionChangedAtSeconds) / DecodeDurationSeconds;

        for (int itemIndex = 0; itemIndex < labels.Length; itemIndex++)
        {
            bool isSelected = itemIndex == selectedIndex;
            float itemTop = ItemTop(itemIndex);

            // Prefix & suffix sama panjang (2 karakter) agar teks tetap simetris di tengah
            _lineBuffer.Clear();
            // Item terpilih: "> LABEL _" di atas blok amber (inverse video).
            if (isSelected)
            {
                _lineBuffer.Append("> ");
                // Huruf yang belum "ter-decode" diganti glyph noise; jumlahnya berkurang seiring decodeProgress.
                AsciiGlitch.AppendDecoding(_lineBuffer, labels[itemIndex], decodeProgress, glitchSeed, AsciiGlitch.NoiseGlyphs);
                // Saat kursor sembunyi tetap tambah 2 spasi agar lebar teks tidak berubah (teks tidak goyang).
                _lineBuffer.Append(isCursorVisible ? " _" : "  ");

                // Inverse video: blok amber seukuran teks + padding, bukan selebar layar
                // Seperti kursor terminal lama: latar dan teks bertukar warna (blok terang, huruf gelap).
                // Blok digambar SEBELUM teks; dalam mode Deferred urutan panggilan = urutan tumpukan.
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
            // Item tidak terpilih: "  LABEL  " amber redup, sesekali ter-glitch ringan.
            else
            {
                _lineBuffer.Append("  ");
                // 0.15f = peluang maks tiap huruf ter-glitch (lebih rendah dari judul agar tetap terbaca).
                // + 61 + itemIndex: offset seed supaya tiap item punya pola acak sendiri, tidak kembar.
                AsciiGlitch.AppendGlitched(
                    _lineBuffer,
                    labels[itemIndex],
                    0.15f * glitchIntensity,
                    glitchSeed + 61 + (uint)itemIndex,
                    AsciiGlitch.NoiseGlyphs
                );
                _lineBuffer.Append("  ");
            }

            // Teks digeser ItemPaddingY ke bawah agar berada di tengah vertikal blok item.
            // Operator ternary memilih warna: gelap di atas blok amber, amber redup di atas latar hitam.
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

    // Sisi atas item ke-i = top + i * (tinggi item + gap). Satu rumus dipakai Layout & Draw agar
    // area klik dan gambar selalu sejajar.
    private float ItemTop(int itemIndex) => _top + (itemIndex * (ItemHeight + ItemGapPx));
}

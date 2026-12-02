using System.Text;
using Matek.Core.Input;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/**
 * Layar Main Menu bergaya terminal amber di atas latar hitam berisi kisi-kisi karakter acak tipis.
 * Seluruh elemen disusun rata tengah: judul besar dari karakter blok, subjudul, daftar tombol
 * (TerminalMenuList), efek glitch berkala, garis layar CRT, serta bar petunjuk tombol.
 * Mendukung kontrol Mouse, Keyboard (WASD/Panah + Enter), dan GamePad.
 * Aturan pilihan menu disimpan di MainMenuState (Matek.Core); kelas ini khusus mengurus input dan tampilan.
 */
public sealed class MainMenuScreen
{
    // Bayangan judul digeser 1 baris ke bawah, jadi tinggi total judul = jumlah baris + 1.
    private const int TitleShadowRows = 1;
    // Jarak bar petunjuk tombol dari tepi bawah layar (pixel), disamakan dengan Pause dan HUD.
    private const int HintBottomMarginPx = 18;

    /**
     * Judul besar berukuran 5 baris x 29 kolom. Semua baris harus sama panjang karena lebar judul
     * dihitung dari baris pertama untuk memposisikannya di tengah layar.
     */
    private static readonly string[] TitleRows =
    [
        "█   █  ███  █████ █████ █   █",
        "██ ██ █   █   █   █     █  █ ",
        "█ █ █ █████   █   ████  ███  ",
        "█   █ █   █   █   █     █  █ ",
        "█   █ █   █   █   █████ █   █"
    ];

    /**
     * Bayangan judul memakai blok tipis '░' yang digeser ke kanan-bawah.
     * Array.ConvertAll hanya dijalankan sekali saat kelas dimuat agar tidak membebani proses gambar tiap frame.
     */
    private static readonly string[] TitleShadowText = Array.ConvertAll(TitleRows, row => row.Replace('█', '░'));

    private const string SubtitleText = "ISOMETRIC SURVIVAL // ONLINE";

    /**
     * Penampung teks yang disiapkan sekali di awal agar game tidak memesan memori baru saat menggambar.
     * Kapasitas 256 karakter sudah cukup untuk satu baris karakter acak selebar layar besar.
     */
    private readonly StringBuilder _lineBuffer = new(256);
    // Daftar tombol dengan jumlah tetap sesuai banyaknya pilihan di MainMenuState.
    private readonly TerminalMenuList _menuList = new(MainMenuState.Labels.Length);
    // Menyimpan perangkat input terakhir yang dipakai agar ikon petunjuk tombol selalu cocok.
    private InputDeviceKind _activeDevice;

    /**
     * Ukuran satu sel huruf diambil dari font saat menggambar; nilai awal ini adalah perkiraan
     * sebelum font asli dimuat agar Update tetap bisa menghitung posisi dengan benar.
     */
    private float _cellWidth = 8.4f;
    private float _cellHeight = 17f;
    // Hasil perhitungan tata letak: garis tengah X, posisi atas judul, dan posisi atas subjudul (pixel).
    private float _centerX;
    private float _titleTop;
    private float _subtitleTop;
    // Menyimpan font dari proses gambar terakhir untuk dipakai menghitung tata letak di dalam Update.
    private SpriteFont? _lastFont;

    // Menyimpan status pilihan menu saat ini.
    public MainMenuState State { get; } = new();

    /**
     * Memproses input pemain di Main Menu untuk satu frame.
     * Mengembalikan opsi menu yang dipilih pemain, atau null jika pemain belum menekan tombol konfirmasi.
     */
    public MainMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;

        // Hitung ulang posisi tombol tiap frame supaya tetap pas di tengah jika ukuran jendela berubah.
        ComputeLayout(viewport, _lastFont);

        // Gerakkan pilihan naik/turun lewat Keyboard (W/S/Panah) atau GamePad (D-Pad/Stick).
        if (inputRouter.IsMenuUpPressed())
        {
            State.MoveSelection(-1);
        }
        else if (inputRouter.IsMenuDownPressed())
        {
            State.MoveSelection(1);
        }

        // Mouse: mengarahkan kursor akan memindahkan pilihan; klik kiri langsung memilih tombol tersebut.
        int pointerIndex = _menuList.FindPointerSelection(inputRouter);
        if (pointerIndex >= 0)
        {
            State.SetSelection(pointerIndex);
            // Klik kiri di atas tombol langsung menjalankan aksi tombol itu.
            if (inputRouter.IsLeftClickJustPressed)
            {
                return State.CurrentOption;
            }
        }

        // Konfirmasi pilihan memakai tombol Enter, Space, atau tombol A di GamePad.
        if (inputRouter.IsMenuConfirmPressed())
        {
            return State.CurrentOption;
        }

        // Belum ada tombol yang dikonfirmasi pada frame ini.
        return null;
    }

    /**
     * Menggambar seluruh tampilan Main Menu untuk satu frame.
     * Layar dibersihkan menjadi hitam pekat karena Main Menu tidak menampilkan dunia 3D di belakangnya.
     */
    public void Draw(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? terminalFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        // Bersihkan layar jadi hitam penuh tiap frame agar sisa gambar frame sebelumnya tidak tertinggal.
        graphicsDevice.Clear(Color.Black);

        _lastFont = terminalFont;
        // Perbarui ukuran satu sel karakter dari font asli jika font sudah siap.
        if (terminalFont is not null)
        {
            _cellWidth = TerminalTheme.CellWidth(terminalFont);
            _cellHeight = terminalFont.LineSpacing;
        }

        // Hitung posisi elemen setelah ukuran huruf terbaru diketahui.
        ComputeLayout(viewport, terminalFont);

        /**
         * Nilai acak berubah 24 kali per detik supaya efek gangguan (glitch) terlihat bergetar cepat.
         * BurstIntensity bernilai 0..1: biasanya 0, lalu sesekali melonjak sebentar.
         */
        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds);
        uint glitchSeed = (uint)(totalSeconds * 24f);

        /**
         * Mulai batch gambar: digambar berurutan sesuai panggilan, mendukung transparansi,
         * dan memakai PointClamp agar tepi huruf bitmap tetap tajam tidak buram.
         */
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        if (terminalFont is not null)
        {
            // Urutan gambar dari belakang ke depan: latar acak -> judul -> subjudul -> daftar tombol.
            TerminalTheme.DrawNoiseField(spriteBatch, terminalFont, _lineBuffer, viewport, totalSeconds, glitchIntensity);
            DrawTitle(spriteBatch, terminalFont, glitchIntensity, glitchSeed);

            // Subjudul: maksimal 20% huruf teracak saat glitch. Tambahan "+ 31" agar polanya beda dari judul.
            _lineBuffer.Clear();
            AsciiGlitch.AppendGlitched(_lineBuffer, SubtitleText, 0.2f * glitchIntensity, glitchSeed + 31, AsciiGlitch.NoiseGlyphs);
            TerminalTheme.DrawCenteredTrackedText(spriteBatch, terminalFont, _lineBuffer, _centerX, _subtitleTop, TerminalTheme.AmberMuted);

            // Daftar tombol menu; posisinya sudah dihitung oleh ComputeLayout.
            _menuList.Draw(
                spriteBatch,
                pixelTexture,
                terminalFont,
                MainMenuState.Labels,
                State.SelectedIndex,
                totalSeconds,
                glitchIntensity,
                glitchSeed
            );
        }

        // Pakai font kecil untuk bar petunjuk jika ada; jika tidak ada, gunakan font terminal.
        SpriteFont? hintFont = smallFont ?? terminalFont;
        if (hintFont is not null)
        {
            ControlHintBar.DrawCenteredAtBottom(
                spriteBatch,
                pixelTexture,
                hintFont,
                ControlHints.MainMenu(_activeDevice),
                viewport,
                HintBottomMarginPx
            );
        }

        // Efek layar CRT (kedipan amber + garis horizontal) digambar paling akhir agar menutupi semua elemen.
        TerminalTheme.DrawCrtOverlay(spriteBatch, pixelTexture, viewport, glitchIntensity);
        spriteBatch.End();
    }

    /**
     * Menggambar judul besar baris demi baris: bayangan '░', efek sobek dan pergeseran warna RGB saat glitch,
     * lalu teks judul utama di lapisan paling depan.
     */
    private void DrawTitle(SpriteBatch spriteBatch, SpriteFont font, float glitchIntensity, uint glitchSeed)
    {
        /**
         * Posisi kiri judul dihitung dari (jumlah kolom * lebar sel), bukan dari MeasureString("█"),
         * karena ukuran kotak blok lebih lebar daripada jarak geser hurufnya.
         */
        float titleLeft = MathF.Round(_centerX - (TitleRows[0].Length * _cellWidth * 0.5f));

        for (int rowIndex = 0; rowIndex < TitleRows.Length; rowIndex++)
        {
            /**
             * Saat terjadi glitch, sebagian baris judul bergeser -2 sampai +2 kolom seperti sinyal TV rusak.
             * Peluang tiap baris tergeser adalah 40% * kekuatan glitch; angka +100 dan +200 memisahkan acakan arah dan jaraknya.
             */
            int shiftColumns = 0;
            if (glitchIntensity > 0f && AsciiGlitch.Hash01(glitchSeed, (uint)rowIndex + 100) < 0.4f * glitchIntensity)
            {
                // Sisa bagi 5 menghasilkan 0..4; dikurangi 2 menjadi -2..+2 kolom (minus = geser ke kiri).
                shiftColumns = (int)(AsciiGlitch.Hash(glitchSeed, (uint)rowIndex + 200) % 5) - 2;
            }

            // Posisi baris dibulatkan ke pixel utuh supaya karakter blok tampak rapi dan tidak buram.
            var rowPosition = new Vector2(
                MathF.Round(titleLeft + (shiftColumns * _cellWidth)),
                MathF.Round(_titleTop + (rowIndex * _cellHeight))
            );

            /**
             * Bayangan digambar lebih dulu di belakang teks utama: digeser 1 sel ke kanan dan 1 baris ke bawah
             * dengan warna amber gelap transparan 70%.
             */
            spriteBatch.DrawString(
                font,
                TitleShadowText[rowIndex],
                rowPosition + new Vector2(MathF.Round(_cellWidth), MathF.Round(_cellHeight)),
                TerminalTheme.AmberDim * 0.7f
            );

            /**
             * Mengisi baris judul ke penampung; saat glitch maksimal 30% blok diganti blok acak.
             * Tambahan rowIndex memastikan setiap baris punya pola acak sendiri.
             */
            _lineBuffer.Clear();
            AsciiGlitch.AppendGlitched(
                _lineBuffer,
                TitleRows[rowIndex],
                0.3f * glitchIntensity,
                glitchSeed + (uint)rowIndex,
                AsciiGlitch.BlockGlyphs
            );

            if (glitchIntensity > 0f)
            {
                /**
                 * Efek RGB split: menggambar salinan merah dan biru muda yang digeser berlawanan arah di belakang teks utama
                 * (maksimal 3 pixel), meniru warna monitor rusak yang tidak sejajar.
                 */
                float splitOffset = MathF.Round(3f * glitchIntensity);
                spriteBatch.DrawString(font, _lineBuffer, rowPosition - new Vector2(splitOffset, 0f), TerminalTheme.SplitRed);
                spriteBatch.DrawString(font, _lineBuffer, rowPosition + new Vector2(splitOffset, 0f), TerminalTheme.SplitCyan);
            }

            // Teks judul utama berwarna amber terang digambar terakhir agar tampil di atas bayangan dan efek RGB.
            spriteBatch.DrawString(font, _lineBuffer, rowPosition, TerminalTheme.Amber);
        }
    }

    // Menghitung posisi judul, subjudul, dan tombol agar seluruh blok menu berada tepat di tengah layar.
    private void ComputeLayout(Viewport viewport, SpriteFont? font)
    {
        /**
         * Tinggi blok = tinggi judul (+ bayangan) + jeda + subjudul + jeda + daftar tombol.
         * 3.5 baris terdiri dari: 1 baris jeda setelah judul + 1 baris subjudul + 1.5 baris jeda sebelum tombol.
         */
        float titleHeight = (TitleRows.Length + TitleShadowRows) * _cellHeight;
        float blockHeight = titleHeight + (_cellHeight * 3.5f) + _menuList.Height(font);

        // Garis tengah horizontal adalah setengah lebar layar.
        _centerX = viewport.Width * 0.5f;
        /**
         * Posisi atas judul dipusatkan secara vertikal; Math.Max(20f, ...) menjaga jarak minimal 20 pixel
         * dari tepi atas jika jendela terlalu pendek.
         */
        _titleTop = MathF.Round(Math.Max(20f, (viewport.Height - blockHeight) * 0.5f));
        // Subjudul diletakkan 1 baris di bawah judul.
        _subtitleTop = _titleTop + titleHeight + _cellHeight;
        // Tombol dimulai 2.5 baris di bawah sisi atas subjudul (1 baris subjudul + 1.5 baris jeda).
        _menuList.Layout(_centerX, _subtitleTop + (_cellHeight * 2.5f), font);
    }
}

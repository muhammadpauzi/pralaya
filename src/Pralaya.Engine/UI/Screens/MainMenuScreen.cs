using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Input;
using Pralaya.Core.UI;
using Pralaya.Engine.Input;
using Pralaya.Engine.UI.Components;
using Pralaya.Engine.UI.Layout;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Screens;

/**
 * Layar Main Menu di atas latar hitam pekat. Seluruh elemen disusun rata tengah:
 * judul "PRALAYA" (font Sofia Sans Condensed besar), subjudul, daftar tombol teks (MenuButtonList), serta bar petunjuk tombol.
 * Mendukung kontrol Mouse, Keyboard (WASD/Panah + Enter), dan GamePad.
 * Aturan pilihan menu disimpan di MainMenuState (Pralaya.Core); kelas ini khusus mengurus input dan tampilan.
 *
 * Alasan pemisahan: `MainMenuState` dapat diuji secara headless di `Pralaya.Core.Tests`, sedangkan `MainMenuScreen`
 * hanya merakit komponen UI (`MenuButtonList`, `UIParticleField`, `ControlHintBar`) dan membaca `InputRouter`.
 *
 * Konteks:
 * - Dipanggil oleh `SurvivalGame` setiap frame selama `GameScreenId.MainMenu` aktif.
 *
 * Contoh:
 * - Pemain menekan Enter saat `SelectedIndex == 0` -> `Update` mengembalikan `MainMenuOption.NewGame`,
 *   lalu `SurvivalGame` memulai dunia simulasi dan berpindah ke `GameScreenId.Playing`.
 */
public sealed class MainMenuScreen
{
    /**
     * Tagline menempel tepat di bawah judul: jarak negatif karena tinggi baris font judul menyisakan ruang kosong
     * untuk ekor huruf (g, p, y) yang tidak dipakai judul huruf besar. Blok judul+tagline lalu dijauhkan dari tombol menu.
     */
    private const float TitleGapPx = -8f;
    private const float SubtitleGapPx = 88f;

    // Nama game dan tagline. "Pralaya" (Sanskerta) = kehancuran total, akhir zaman; tagline menegaskan maknanya.
    private const string TitleText = "PRALAYA";
    private const string SubtitleText = "SURVIVE THE END OF ALL THINGS";

    // Daftar tombol dengan jumlah tetap sesuai banyaknya pilihan di MainMenuState.
    private readonly MenuButtonList _menuList = new(MainMenuState.Labels.Length);
    // Menyimpan perangkat input terakhir yang dipakai agar ikon petunjuk tombol selalu cocok.
    private InputDeviceKind _activeDevice;

    /**
     * Tinggi baris font judul dan subjudul diambil dari font saat menggambar; nilai awal ini adalah perkiraan
     * sebelum font asli dimuat agar Update tetap bisa menghitung posisi tombol (area klik mouse) dengan benar.
     */
    private float _titleLineHeight = 77f;
    private float _subtitleLineHeight = 27f;
    // Hasil perhitungan tata letak: garis tengah X, posisi atas judul, dan posisi atas subjudul (pixel).
    private float _centerX;
    private float _titleTop;
    private float _subtitleTop;

    // Menyimpan status pilihan menu saat ini.
    public MainMenuState State { get; } = new();

    /**
     * Memproses input pemain di Main Menu untuk satu frame.
     * Parameter `inputRouter` menyatukan input Keyboard/Mouse/GamePad, dan `viewport` dipakai menghitung area klik tombol.
     * Mengembalikan opsi menu yang dipilih pemain, atau null jika pemain belum menekan tombol konfirmasi.
     */
    public MainMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;

        // Hitung ulang posisi tombol tiap frame supaya tetap pas di tengah jika ukuran jendela berubah.
        ComputeLayout(viewport);

        // Gerakkan pilihan naik/turun lewat Keyboard (W/S/Panah) atau GamePad (D-Pad/Stick).
        if ( inputRouter.IsMenuUpPressed() )
        {
            State.MoveSelection(-1);
        }
        else if ( inputRouter.IsMenuDownPressed() )
        {
            State.MoveSelection(1);
        }

        // Mouse: mengarahkan kursor akan memindahkan pilihan; klik kiri langsung memilih tombol tersebut.
        var pointerIndex = _menuList.FindPointerSelection(inputRouter);
        if ( pointerIndex >= 0 )
        {
            State.SetSelection(pointerIndex);
            // Klik kiri di atas tombol langsung menjalankan aksi tombol itu.
            if ( inputRouter.IsLeftClickJustPressed )
            {
                return State.CurrentOption;
            }
        }

        // Konfirmasi pilihan memakai tombol Enter, Space, atau tombol A di GamePad.
        if ( inputRouter.IsMenuConfirmPressed() )
        {
            return State.CurrentOption;
        }

        // Belum ada tombol yang dikonfirmasi pada frame ini.
        return null;
    }

    /**
     * Menggambar seluruh tampilan Main Menu untuk satu frame.
     * Layar dibersihkan menjadi hitam pekat karena Main Menu tidak menampilkan dunia 3D di belakangnya.
     * Parameter font dikirim sebagai nullable dari `SurvivalGame` agar menu tetap berjalan tanpa crash bila ada font yang gagal dimuat;
     * `totalSeconds` menggerakkan animasi debu emas dan sorotan tombol.
     */
    public void Draw(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? titleFont,
        SpriteFont? uiFont,
        SpriteFont? menuFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        // Bersihkan layar jadi hitam penuh tiap frame agar sisa gambar frame sebelumnya tidak tertinggal.
        graphicsDevice.Clear(Color.Black);

        // Perbarui tinggi baris dari font asli jika font sudah siap, lalu hitung ulang tata letaknya.
        if ( titleFont is not null )
        {
            _titleLineHeight = titleFont.LineSpacing;
        }

        if ( uiFont is not null )
        {
            _subtitleLineHeight = uiFont.LineSpacing;
        }

        ComputeLayout(viewport);

        /**
         * Mulai batch gambar: digambar berurutan sesuai panggilan dan mendukung transparansi.
         * LinearClamp menghaluskan tepi huruf Sofia Sans Condensed (font proporsional, bukan bitmap kotak-kotak).
         */
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);

        // Efek latar: debu emas melayang di belakang semua elemen (digambar pertama = lapisan paling belakang).
        UIParticleField.Draw(spriteBatch, pixelTexture, viewport, totalSeconds);

        // Judul besar; jika font judul gagal dimuat, judul dilewati saja.
        if ( titleFont is not null )
        {
            // Judul putih polos (gaya "simple").
            UITheme.DrawCenteredText(spriteBatch, titleFont, TitleText, _centerX, _titleTop, UITheme.TextActive);
        }

        if ( uiFont is not null )
        {
            // Subjudul putih redup di bawah judul, lalu daftar tombol yang posisinya sudah dihitung ComputeLayout.
            UITheme.DrawCenteredText(spriteBatch, uiFont, SubtitleText, _centerX, _subtitleTop, UITheme.TextMuted);
            // Tombol memakai font menu yang sedikit lebih besar (UIMenuFont); jika gagal dimuat, pakai font UI biasa.
            _menuList.Draw(spriteBatch, menuFont ?? uiFont, MainMenuState.Labels, State.SelectedIndex, totalSeconds);
        }

        // Pakai font kecil untuk bar petunjuk jika ada; jika tidak ada, gunakan font UI biasa.
        var hintFont = smallFont ?? uiFont;
        if ( hintFont is not null )
        {
            ControlHintBar.DrawAtBottomLeft(spriteBatch, pixelTexture, hintFont, ControlHints.MainMenu(_activeDevice), viewport);
        }

        spriteBatch.End();
    }

    // Menghitung posisi judul, subjudul, dan tombol agar seluruh blok menu berada tepat di tengah layar.
    private void ComputeLayout(Viewport viewport)
    {
        // Tinggi blok = judul + jeda + subjudul + jeda + daftar tombol.
        var blockHeight = _titleLineHeight + TitleGapPx + _subtitleLineHeight + SubtitleGapPx + _menuList.Height;

        // Garis tengah horizontal adalah setengah lebar layar.
        _centerX = viewport.Width * 0.5f;
        // Posisi atas judul dipusatkan secara vertikal (dengan jarak minimal dari tepi atas jika jendela pendek).
        _titleTop = UILayout.CenteredTop(viewport.Height, blockHeight);
        _subtitleTop = _titleTop + _titleLineHeight + TitleGapPx;
        _menuList.Layout(_centerX, _subtitleTop + _subtitleLineHeight + SubtitleGapPx);
    }
}

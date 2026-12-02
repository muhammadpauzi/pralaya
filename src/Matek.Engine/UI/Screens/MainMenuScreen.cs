using Matek.Core.Input;
using Matek.Core.UI;
using Matek.Engine.Input;
using Matek.Engine.UI.Components;
using Matek.Engine.UI.Layout;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Screens;

/**
 * Layar Main Menu di atas latar hitam pekat. Seluruh elemen disusun rata tengah:
 * judul "MATEK" (font Roboto Condensed besar), subjudul, daftar tombol emas (MenuButtonList), serta bar petunjuk tombol.
 * Mendukung kontrol Mouse, Keyboard (WASD/Panah + Enter), dan GamePad.
 * Aturan pilihan menu disimpan di MainMenuState (Matek.Core); kelas ini khusus mengurus input dan tampilan.
 */
public sealed class MainMenuScreen
{
    // Jarak bar petunjuk tombol dari tepi bawah layar (pixel), disamakan dengan Pause dan HUD.
    private const int HintBottomMarginPx = 18;
    // Jarak antara judul dan subjudul, serta antara subjudul dan tombol pertama (pixel).
    private const float TitleGapPx = 4f;
    private const float SubtitleGapPx = 36f;

    private const string TitleText = "MATEK";
    private const string SubtitleText = "ISOMETRIC SURVIVAL";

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
     */
    public void Draw(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? titleFont,
        SpriteFont? uiFont,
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
         * LinearClamp menghaluskan tepi huruf Roboto Condensed (font proporsional, bukan bitmap kotak-kotak).
         */
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);

        // Efek latar: debu emas melayang di belakang semua elemen (digambar pertama = lapisan paling belakang).
        UIParticleField.Draw(spriteBatch, pixelTexture, viewport, totalSeconds);

        // Judul besar emas; jika font judul gagal dimuat, judul dilewati saja.
        if ( titleFont is not null )
        {
            // Judul berdenyut halus: warna bergeser sedikit ke putih-emas lalu kembali, siklus sekitar 4 detik.
            var titlePulse = 0.5f + ( 0.5f * MathF.Sin(totalSeconds * 1.6f) );
            UITheme.DrawCenteredText(spriteBatch, titleFont, TitleText, _centerX, _titleTop, Color.Lerp(UITheme.GoldLight, Color.White, 0.35f * titlePulse));
        }

        if ( uiFont is not null )
        {
            // Subjudul emas redup di bawah judul, lalu daftar tombol yang posisinya sudah dihitung ComputeLayout.
            UITheme.DrawCenteredText(spriteBatch, uiFont, SubtitleText, _centerX, _subtitleTop, UITheme.GoldMuted);
            _menuList.Draw(spriteBatch, uiFont, MainMenuState.Labels, State.SelectedIndex, totalSeconds);
        }

        // Pakai font kecil untuk bar petunjuk jika ada; jika tidak ada, gunakan font UI biasa.
        var hintFont = smallFont ?? uiFont;
        if ( hintFont is not null )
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

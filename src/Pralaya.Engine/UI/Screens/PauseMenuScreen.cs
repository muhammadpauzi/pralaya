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
 * Menu jeda yang seragam dengan Main Menu: dunia 3D di belakangnya digelapkan,
 * lalu judul "PAUSED", daftar tombol teks (MenuButtonList), serta bar petunjuk tombol di bawah layar.
 * Aturan pilihan dan status tampil/tidaknya disimpan di PauseMenuState (Pralaya.Core);
 * kelas ini hanya mengurus input dan menggambarnya.
 *
 * Alasan pemisahan dari `MainMenuScreen` & `PauseMenuState`: meski memakai `MenuButtonList` yang sama,
 * `PauseMenuScreen` punya logika toggle Esc/Start dan merender overlay transparan di atas dunia 3D (tanpa `Clear`).
 *
 * Konteks:
 * - Dipanggil oleh `SurvivalGame` selama `GameScreenId.Playing` aktif (`Update` selalu dipanggil agar Esc/Start bisa membuka/menutupnya,
 *   sedangkan `Draw` hanya menggambar saat `IsVisible == true`).
 *
 * Contoh:
 * - Pemain menekan `Esc` -> `IsVisible` menjadi `true` sehingga `SimulationWorld.Update` berhenti sementara.
 * - Pemain memilih `RESUME` -> `HandleConfirm` menutup `IsVisible` dan mengembalikan `PauseMenuOption.Resume`.
 */
public sealed class PauseMenuScreen
{
    // Jarak antara judul dan tombol pertama (pixel).
    private const float TitleGapPx = 28f;
    private const string TitleText = "PAUSED";

    // Daftar tombol dengan jumlah tetap sesuai banyaknya pilihan di PauseMenuState.
    private readonly MenuButtonList _menuList = new(PauseMenuState.Labels.Length);
    // Menyimpan perangkat input terakhir (Keyboard/Mouse/GamePad) untuk menampilkan ikon tombol yang tepat.
    private InputDeviceKind _activeDevice;
    // Tinggi baris font judul; nilai awal perkiraan sebelum font dimuat agar Update bisa menghitung area klik.
    private float _titleLineHeight = 77f;
    // Posisi Y sisi atas judul (pixel) hasil perhitungan ComputeLayout.
    private float _titleTop;

    // Menyimpan status tampil/tidaknya menu dan indeks tombol yang sedang dipilih.
    public PauseMenuState State { get; } = new();
    /**
     * Jalan pintas untuk mengecek apakah menu jeda sedang tampil.
     * SimulationWorld memakai nilai ini untuk menghentikan sementara jalannya simulasi dunia game.
     */
    public bool IsVisible => State.IsVisible;

    /**
     * Memproses input menu jeda untuk satu frame.
     * Mengembalikan opsi yang dikonfirmasi pemain, atau null jika belum ada keputusan.
     */
    public PauseMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;

        /**
         * Tombol Esc atau Start akan membuka/menutup menu jeda. Langsung kembalikan null agar tombol yang sama
         * tidak ikut terbaca sebagai navigasi atau konfirmasi di frame ini.
         */
        if ( inputRouter.IsPauseTogglePressed() )
        {
            State.Toggle();
            return null;
        }

        // Jika menu sedang tertutup, tidak ada yang perlu diproses di sini; input dilanjutkan ke gameplay.
        if ( !State.IsVisible )
        {
            return null;
        }

        // Hitung ulang area klik tiap frame agar posisi tombol tetap pas jika ukuran jendela diubah.
        ComputeLayout(viewport);

        // Navigasi naik/turun memakai Keyboard (W/S/Panah) atau GamePad (D-Pad/Stick), satu langkah per frame.
        if ( inputRouter.IsMenuUpPressed() )
        {
            State.MoveSelection(-1);
        }
        else if ( inputRouter.IsMenuDownPressed() )
        {
            State.MoveSelection(1);
        }

        // Mouse: mengarahkan kursor memindahkan pilihan; klik kiri langsung mengonfirmasi tombol tersebut.
        var pointerIndex = _menuList.FindPointerSelection(inputRouter);
        if ( pointerIndex >= 0 )
        {
            State.SetSelection(pointerIndex);
            if ( inputRouter.IsLeftClickJustPressed )
            {
                return HandleConfirm();
            }
        }

        // Konfirmasi pilihan dengan Enter, Space, atau tombol A di GamePad.
        if ( inputRouter.IsMenuConfirmPressed() )
        {
            return HandleConfirm();
        }

        return null;
    }

    /**
     * Menggambar menu jeda di atas dunia 3D yang sudah digambar sebelumnya.
     * Tidak membersihkan layar agar dunia 3D tetap tampak redup di belakang menu.
     * Parameter font dikirim dari `SurvivalGame` (nullable sebagai pengaman), `viewport` untuk posisi tengah dan
     * ukuran lapisan gelap, serta `totalSeconds` untuk animasi debu emas dan sorotan tombol.
     */
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? titleFont,
        SpriteFont? uiFont,
        SpriteFont? menuFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        // Jika menu tertutup, tidak perlu menggambar apa pun.
        if ( !State.IsVisible )
        {
            return;
        }

        if ( titleFont is not null )
        {
            _titleLineHeight = titleFont.LineSpacing;
        }

        ComputeLayout(viewport);
        // Garis tengah horizontal layar untuk memusatkan semua teks.
        var centerX = viewport.Width * 0.5f;

        // Satu batch untuk seluruh menu; LinearClamp menghaluskan tepi huruf Sofia Sans Condensed.
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);

        /**
         * Dunia 3D di belakang tetap terlihat samar, digelapkan dengan kotak hitam kepekatan 80%
         * agar tulisan menu tetap kontras dan mudah dibaca.
         */
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.8f);

        // Debu emas tipis di atas dunia yang digelapkan.
        UIParticleField.Draw(spriteBatch, pixelTexture, viewport, totalSeconds);

        // Judul putih di atas daftar tombol.
        if ( titleFont is not null )
        {
            UITheme.DrawCenteredText(spriteBatch, titleFont, TitleText, centerX, _titleTop, UITheme.TextActive);
        }

        // Menggambar daftar tombol yang posisinya sudah diatur oleh ComputeLayout.
        if ( uiFont is not null )
        {
            // Tombol memakai font menu yang sedikit lebih besar (UIMenuFont); jika gagal dimuat, pakai font UI biasa.
            _menuList.Draw(spriteBatch, menuFont ?? uiFont, PauseMenuState.Labels, State.SelectedIndex, totalSeconds);
        }

        // Pakai font kecil jika tersedia; jika tidak ada, gunakan font UI biasa.
        var hintFont = smallFont ?? uiFont;
        if ( hintFont is not null )
        {
            ControlHintBar.DrawAtBottomLeft(spriteBatch, pixelTexture, hintFont, ControlHints.PauseMenu(_activeDevice), viewport);
        }

        spriteBatch.End();
    }

    // Menjalankan efek langsung dari tombol yang dipilih (seperti menutup menu saat Resume), lalu mengembalikan opsinya ke SurvivalGame.
    private PauseMenuOption HandleConfirm()
    {
        var chosenOption = State.CurrentOption;
        // Untuk Resume cukup tutup menu jeda di sini; simulasi dunia game otomatis berjalan lagi saat IsVisible menjadi false.
        if ( chosenOption == PauseMenuOption.Resume )
        {
            State.IsVisible = false;
        }

        return chosenOption;
    }

    // Menghitung posisi judul dan daftar tombol agar seluruh blok menu berada di tengah layar secara vertikal.
    private void ComputeLayout(Viewport viewport)
    {
        // Tinggi blok = judul + jeda + daftar tombol.
        var blockHeight = _titleLineHeight + TitleGapPx + _menuList.Height;

        // Dipusatkan vertikal dengan jarak minimal dari tepi atas agar tidak terpotong jika jendela pendek.
        _titleTop = UILayout.CenteredTop(viewport.Height, blockHeight);
        // Daftar tombol dimulai tepat di bawah judul dan rata tengah secara horizontal.
        _menuList.Layout(viewport.Width * 0.5f, _titleTop + _titleLineHeight + TitleGapPx);
    }
}

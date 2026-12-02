using System.Text;
using Matek.Core.Input;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/**
 * Menu jeda bergaya terminal amber yang seragam dengan Main Menu: dunia 3D di belakangnya digelapkan,
 * ditambah kisi-kisi karakter acak tipis, judul "SYSTEM PAUSED", daftar tombol (TerminalMenuList),
 * efek layar CRT, serta bar petunjuk tombol di bawah layar.
 * Aturan pilihan dan status tampil/tidaknya disimpan di PauseMenuState (Matek.Core);
 * kelas ini hanya mengurus input dan menggambarnya.
 */
public sealed class PauseMenuScreen
{
    // Jarak bar petunjuk tombol dari tepi bawah layar (pixel), sama seperti Main Menu dan HUD.
    private const int HintBottomMarginPx = 18;
    private const string TitleText = "SYSTEM PAUSED";
    private const string SubtitleText = "// SIMULATION HALTED";

    // Penampung teks bersama untuk judul, subjudul, dan latar acak; dibersihkan (Clear) sebelum dipakai lagi.
    private readonly StringBuilder _lineBuffer = new(256);
    // Daftar tombol dengan jumlah tetap sesuai banyaknya pilihan di PauseMenuState.
    private readonly TerminalMenuList _menuList = new(PauseMenuState.Labels.Length);
    // Menyimpan perangkat input terakhir (Keyboard/Mouse/GamePad) untuk menampilkan ikon tombol yang tepat.
    private InputDeviceKind _activeDevice;
    // Menyimpan font dari proses gambar terakhir agar Update tetap bisa menghitung tata letak area klik.
    private SpriteFont? _lastFont;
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
        ComputeLayout(viewport, _lastFont);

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
        int pointerIndex = _menuList.FindPointerSelection(inputRouter);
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
     */
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? terminalFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        // Jika menu tertutup, tidak perlu menggambar apa pun.
        if ( !State.IsVisible )
        {
            return;
        }

        _lastFont = terminalFont;
        ComputeLayout(viewport, terminalFont);

        // Kekuatan efek glitch 0..1 (sebagian besar waktu bernilai 0, sesekali melonjak singkat).
        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds);
        // Nilai acak berubah 24 kali per detik agar huruf acak bergetar cepat namun konsisten.
        uint glitchSeed = ( uint )( totalSeconds * 24f );
        // Garis tengah horizontal layar untuk memusatkan semua teks.
        float centerX = viewport.Width * 0.5f;

        /**
         * Satu batch untuk seluruh menu: mendukung transparansi dan memakai PointClamp agar tepi huruf
         * bitmap tetap tajam tanpa dihaluskan.
         */
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        /**
         * Dunia 3D di belakang tetap terlihat samar, digelapkan dengan kotak hitam kepekatan 80%
         * agar tulisan menu tetap kontras dan mudah dibaca.
         */
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.8f);

        if ( terminalFont is not null )
        {
            // Latar karakter acak dibuat lebih tipis (4%) dibanding Main Menu (6%) karena masih ada dunia 3D di belakangnya.
            TerminalTheme.DrawNoiseField(spriteBatch, terminalFont, _lineBuffer, viewport, totalSeconds, glitchIntensity, baseOpacity: 0.04f);

            // Judul menu: maksimal 30% huruf teracak saat glitch penuh, berwarna amber terang.
            _lineBuffer.Clear();
            AsciiGlitch.AppendGlitched(_lineBuffer, TitleText, 0.3f * glitchIntensity, glitchSeed, AsciiGlitch.NoiseGlyphs);
            TerminalTheme.DrawCenteredTrackedText(spriteBatch, terminalFont, _lineBuffer, centerX, _titleTop, TerminalTheme.Amber);

            /**
             * Subjudul tanpa efek glitch, diletakkan satu baris di bawah judul dengan warna amber gelap.
             * Append(SubtitleText) hanya menyalin teks ke penampung tanpa membuat string baru di memori.
             */
            _lineBuffer.Clear();
            _lineBuffer.Append(SubtitleText);
            TerminalTheme.DrawCenteredTrackedText(
                spriteBatch,
                terminalFont,
                _lineBuffer,
                centerX,
                _titleTop + terminalFont.LineSpacing,
                TerminalTheme.AmberDim
            );

            // Menggambar daftar tombol yang posisinya sudah diatur oleh ComputeLayout.
            _menuList.Draw(
                spriteBatch,
                pixelTexture,
                terminalFont,
                PauseMenuState.Labels,
                State.SelectedIndex,
                totalSeconds,
                glitchIntensity,
                glitchSeed
            );
        }

        // Pakai font kecil jika tersedia; jika tidak ada, gunakan font terminal.
        SpriteFont? hintFont = smallFont ?? terminalFont;
        if ( hintFont is not null )
        {
            ControlHintBar.DrawCenteredAtBottom(
                spriteBatch,
                pixelTexture,
                hintFont,
                ControlHints.PauseMenu(_activeDevice),
                viewport,
                HintBottomMarginPx
            );
        }

        // Efek layar CRT digambar paling akhir agar garis-garisnya menutupi seluruh lapisan menu.
        TerminalTheme.DrawCrtOverlay(spriteBatch, pixelTexture, viewport, glitchIntensity);
        spriteBatch.End();
    }

    // Menjalankan efek langsung dari tombol yang dipilih (seperti menutup menu saat Resume), lalu mengembalikan opsinya ke SurvivalGame.
    private PauseMenuOption HandleConfirm()
    {
        PauseMenuOption chosenOption = State.CurrentOption;
        // Untuk Resume cukup tutup menu jeda di sini; simulasi dunia game otomatis berjalan lagi saat IsVisible menjadi false.
        if ( chosenOption == PauseMenuOption.Resume )
        {
            State.IsVisible = false;
        }

        return chosenOption;
    }

    // Menghitung posisi judul dan daftar tombol agar seluruh blok menu berada di tengah layar secara vertikal.
    private void ComputeLayout(Viewport viewport, SpriteFont? font)
    {
        /**
         * Tinggi header = 1 baris judul + 1 baris subjudul + 1.5 baris jeda = 3.5 baris.
         * Nilai 17f dipakai sebagai perkiraan tinggi baris jika font belum dimuat.
         */
        float lineHeight = font?.LineSpacing ?? 17f;
        float headerHeight = lineHeight * 3.5f;
        float blockHeight = headerHeight + _menuList.Height(font);

        /**
         * Dipusatkan vertikal dengan jarak minimal 20 pixel dari tepi atas agar tidak terpotong jika jendela pendek.
         * Dibulatkan ke pixel utuh supaya teks tetap tajam.
         */
        _titleTop = MathF.Round(Math.Max(20f, ( viewport.Height - blockHeight ) * 0.5f));
        // Daftar tombol dimulai tepat di bawah header dan rata tengah secara horizontal.
        _menuList.Layout(viewport.Width * 0.5f, _titleTop + headerHeight, font);
    }
}

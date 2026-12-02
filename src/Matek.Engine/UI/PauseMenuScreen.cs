using System.Text;
using Matek.Core.Input;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Menu jeda bergaya terminal amber, konsisten dengan Main Menu: dunia 3D digelapkan, grid noise
/// ASCII tipis, judul "SYSTEM PAUSED" ber-glitch, daftar tombol <see cref="TerminalMenuList"/>,
/// scanline CRT, dan bar key-cap kontrol di dasar layar. Tanpa PNG maupun alokasi per-frame.
/// Logika pilihan &amp; visibilitas ada di <see cref="PauseMenuState"/> (Matek.Core, bisa di-unit-test);
/// kelas ini hanya menerjemahkan input dan menggambar.
/// </summary>
public sealed class PauseMenuScreen
{
    // Jarak bar petunjuk kontrol dari dasar layar (px), sama dengan Main Menu & HUD.
    private const int HintBottomMarginPx = 18;
    private const string TitleText = "SYSTEM PAUSED";
    private const string SubtitleText = "// SIMULATION HALTED";

    // Buffer teks bersama untuk judul, subjudul, dan noise; di-Clear() sebelum tiap pemakaian.
    private readonly StringBuilder _lineBuffer = new(256);
    // Daftar tombol berukuran tetap sesuai jumlah label PauseMenuState.
    private readonly TerminalMenuList _menuList = new(PauseMenuState.Labels.Length);
    // Perangkat input terakhir (Keyboard/Mouse/GamePad) untuk memilih ikon di bar petunjuk.
    private InputDeviceKind _activeDevice;
    // Font dari Draw terakhir; Update tidak menerima font, jadi layout di Update memakai salinan ini.
    private SpriteFont? _lastFont;
    // Sisi atas judul (px) hasil ComputeLayout.
    private float _titleTop;

    /// <summary>State menu jeda: visibilitas dan index tombol terpilih.</summary>
    public PauseMenuState State { get; } = new();
    /// <summary>
    /// Shortcut ke <see cref="PauseMenuState.IsVisible"/>. SimulationWorld memakai nilai ini sebagai
    /// isPaused sehingga simulasi berhenti saat menu tampil.
    /// </summary>
    public bool IsVisible => State.IsVisible;

    /// <summary>
    /// Proses input menu jeda untuk satu frame.
    /// </summary>
    /// <param name="inputRouter">Sumber input gabungan.</param>
    /// <param name="viewport">Ukuran layar untuk layout area klik.</param>
    /// <returns>Opsi yang dikonfirmasi pemain, atau null jika belum ada keputusan.</returns>
    public PauseMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;

        // Esc/Start membuka atau menutup menu. return null agar tombol yang sama tidak sekaligus
        // diproses sebagai navigasi/konfirmasi di frame ini.
        if ( inputRouter.IsPauseTogglePressed() )
        {
            State.Toggle();
            return null;
        }

        // Menu tertutup: tidak ada yang perlu diproses, input diteruskan ke gameplay oleh pemanggil.
        if ( !State.IsVisible )
        {
            return null;
        }

        // Hitung ulang area klik tiap frame agar hit-test mouse tetap tepat setelah resize window.
        ComputeLayout(viewport, _lastFont);

        // Navigasi naik/turun (W/S/Panah atau D-Pad/Stick). else if: satu langkah per frame saja.
        if ( inputRouter.IsMenuUpPressed() )
        {
            State.MoveSelection(-1);
        }
        else if ( inputRouter.IsMenuDownPressed() )
        {
            State.MoveSelection(1);
        }

        // Mouse: hover memindahkan pilihan; klik kiri langsung mengonfirmasi item di bawah kursor.
        int pointerIndex = _menuList.FindPointerSelection(inputRouter);
        if ( pointerIndex >= 0 )
        {
            State.SetSelection(pointerIndex);
            if ( inputRouter.IsLeftClickJustPressed )
            {
                return HandleConfirm();
            }
        }

        // Konfirmasi dengan Enter/Space atau tombol A GamePad.
        if ( inputRouter.IsMenuConfirmPressed() )
        {
            return HandleConfirm();
        }

        return null;
    }

    /// <summary>
    /// Gambar menu jeda di atas frame 3D yang sudah dirender. Tidak memanggil Clear agar dunia tetap terlihat.
    /// </summary>
    /// <param name="spriteBatch">Batch 2D bersama; Begin/End dipanggil di sini.</param>
    /// <param name="pixelTexture">Tekstur putih 1x1 px untuk kotak, overlay, dan scanline.</param>
    /// <param name="terminalFont">Font terminal utama; null = hanya overlay &amp; scanline yang digambar.</param>
    /// <param name="smallFont">Font kecil bar petunjuk; null = pakai <paramref name="terminalFont"/>.</param>
    /// <param name="viewport">Ukuran layar.</param>
    /// <param name="totalSeconds">Waktu total untuk animasi glitch, decode, dan kursor.</param>
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? terminalFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        // Menu tertutup: tidak menggambar apa pun (tidak ada Begin/End kosong yang sia-sia).
        if ( !State.IsVisible )
        {
            return;
        }

        _lastFont = terminalFont;
        ComputeLayout(viewport, terminalFont);

        // Intensitas ledakan glitch 0..1 (sebagian besar waktu 0, sesekali melonjak).
        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds);
        // Seed berganti 24x per detik agar karakter glitch "bergetar" cepat tapi deterministik.
        uint glitchSeed = ( uint )( totalSeconds * 24f );
        // Garis tengah horizontal layar untuk semua teks rata tengah.
        float centerX = viewport.Width * 0.5f;

        // Satu batch untuk seluruh menu. AlphaBlend untuk overlay transparan; PointClamp agar glyph
        // bitmap diambil per pixel terdekat (nearest), tidak di-blur oleh filter bilinear.
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        // Dunia 3D tetap terlihat samar di belakang, digelapkan agar menu kontras
        // (kotak hitam selayar dengan opacity 80%: hanya 20% cahaya scene yang tembus).
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.8f);

        if ( terminalFont is not null )
        {
            // Noise latar 4% (lebih tipis dari Main Menu 6%) karena di belakangnya masih ada scene 3D.
            TerminalTheme.DrawNoiseField(spriteBatch, terminalFont, _lineBuffer, viewport, totalSeconds, glitchIntensity, baseOpacity: 0.04f);

            // Judul: maks 30% huruf diganti glyph noise saat glitch penuh, warna amber terang.
            _lineBuffer.Clear();
            AsciiGlitch.AppendGlitched(_lineBuffer, TitleText, 0.3f * glitchIntensity, glitchSeed, AsciiGlitch.NoiseGlyphs);
            TerminalTheme.DrawCenteredTrackedText(spriteBatch, terminalFont, _lineBuffer, centerX, _titleTop, TerminalTheme.Amber);

            // Subjudul tanpa glitch, satu baris (LineSpacing) di bawah judul, warna redup.
            // Append(const string) hanya menyalin karakter ke buffer, tidak mengalokasikan string baru.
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

            // Daftar tombol (posisinya sudah diatur di ComputeLayout).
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

        // Bar petunjuk memakai font kecil jika ada; fallback ke font terminal.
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

        // Overlay CRT digambar terakhir agar scanline menutupi semua elemen di bawahnya.
        TerminalTheme.DrawCrtOverlay(spriteBatch, pixelTexture, viewport, glitchIntensity);
        spriteBatch.End();
    }

    /// <summary>
    /// Terapkan efek samping konfirmasi lalu kembalikan opsi yang dipilih ke pemanggil.
    /// </summary>
    /// <returns>Opsi terpilih; pemanggil (SurvivalGame) yang menangani aksi seperti kembali ke Main Menu.</returns>
    private PauseMenuOption HandleConfirm()
    {
        PauseMenuOption chosenOption = State.CurrentOption;
        // Resume cukup menutup menu di sini; simulasi otomatis jalan lagi karena IsVisible = false.
        if ( chosenOption == PauseMenuOption.Resume )
        {
            State.IsVisible = false;
        }

        return chosenOption;
    }

    /// <summary>
    /// Hitung posisi judul dan daftar tombol agar seluruh blok berada di tengah vertikal layar.
    /// </summary>
    /// <param name="viewport">Ukuran layar.</param>
    /// <param name="font">Font aktif; null = pakai perkiraan tinggi baris 17px.</param>
    private void ComputeLayout(Viewport viewport, SpriteFont? font)
    {
        // Blok = judul + subjudul + jeda 1.5 baris + tombol, dipusatkan vertikal
        // 1 + 1 + 1.5 = 3.5 baris header. 17f = perkiraan LineSpacing saat font belum ada.
        float lineHeight = font?.LineSpacing ?? 17f;
        float headerHeight = lineHeight * 3.5f;
        float blockHeight = headerHeight + _menuList.Height(font);

        // Centering vertikal: (tinggi layar - tinggi blok) / 2. Math.Max(20f, ...) menjaga minimal 20px
        // dari atas saat window terlalu pendek (hasil centering bisa negatif). Dibulatkan agar teks tajam.
        _titleTop = MathF.Round(Math.Max(20f, ( viewport.Height - blockHeight ) * 0.5f));
        // Tombol dimulai tepat di bawah header, berpusat di tengah horizontal layar.
        _menuList.Layout(viewport.Width * 0.5f, _titleTop + headerHeight, font);
    }
}

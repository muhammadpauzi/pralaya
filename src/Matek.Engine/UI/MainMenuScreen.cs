using System.Text;
using Matek.Core.Input;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Main Menu bergaya terminal amber di atas latar hitam murni berisi grid noise ASCII abu-abu.
/// Semua elemen rata tengah horizontal & vertikal: judul ASCII-art blok, subjudul, daftar tombol
/// (<see cref="TerminalMenuList"/>), ledakan glitch berkala, scanline CRT, dan bar key-cap kontrol.
/// Mendukung Mouse (hover/klik), Keyboard (WASD/Panah + Enter), dan GamePad.
/// Logika pilihan ada di <see cref="MainMenuState"/> (Matek.Core); kelas ini hanya input + render.
/// </summary>
public sealed class MainMenuScreen
{
    // Bayangan judul digeser 1 baris ke bawah, jadi tinggi judul total = jumlah baris + 1.
    private const int TitleShadowRows = 1;
    // Jarak bar petunjuk kontrol dari dasar layar (px), sama dengan Pause & HUD.
    private const int HintBottomMarginPx = 18;

    // Judul ASCII-art 5 baris x 29 kolom. Semua baris harus sama panjang karena lebar judul
    // diukur dari TitleRows[0] untuk centering. Collection expression [ ... ] membuat string[].
    private static readonly string[] TitleRows =
    [
        "█   █  ███  █████ █████ █   █",
        "██ ██ █   █   █   █     █  █ ",
        "█ █ █ █████   █   ████  ███  ",
        "█   █ █   █   █   █     █  █ ",
        "█   █ █   █   █   █████ █   █"
    ];

    // Bayangan judul memakai blok tipis ░, digeser 1 sel ke kanan-bawah
    // Array.ConvertAll dijalankan sekali saat kelas dimuat (static readonly), bukan per frame,
    // jadi Replace() yang membuat string baru tidak membebani Draw().
    private static readonly string[] TitleShadowText = Array.ConvertAll(TitleRows, row => row.Replace('█', '░'));

    private const string SubtitleText = "ISOMETRIC SURVIVAL // ONLINE";

    // Pre-alokasi buffer sekali saat konstruksi agar tidak memicu Garbage Collector di dalam Draw()
    // Kapasitas 256 char cukup untuk satu baris noise selebar layar besar tanpa perlu tumbuh.
    private readonly StringBuilder _lineBuffer = new(256);
    // Daftar tombol berukuran tetap sesuai jumlah label MainMenuState.
    private readonly TerminalMenuList _menuList = new(MainMenuState.Labels.Length);
    // Perangkat input terakhir, menentukan ikon tombol di bar petunjuk.
    private InputDeviceKind _activeDevice;

    // Ukuran sel diambil dari font saat Draw; nilai awal = perkiraan DejaVu Sans Mono 14pt
    // (dipakai Update sebelum Draw pertama, saat font belum diketahui).
    private float _cellWidth = 8.4f;
    private float _cellHeight = 17f;
    // Hasil ComputeLayout: garis tengah X, sisi atas judul, dan sisi atas subjudul (px).
    private float _centerX;
    private float _titleTop;
    private float _subtitleTop;
    // Font dari Draw terakhir; Update tidak menerima font sehingga memakai salinan ini untuk layout.
    private SpriteFont? _lastFont;

    /// <summary>State Main Menu: index tombol terpilih dan opsi yang sesuai.</summary>
    public MainMenuState State { get; } = new();

    /// <summary>
    /// Proses input Main Menu untuk satu frame.
    /// </summary>
    /// <param name="inputRouter">Sumber input gabungan Keyboard/Mouse/GamePad.</param>
    /// <param name="viewport">Ukuran layar untuk layout area klik.</param>
    /// <returns>Opsi yang dikonfirmasi pemain, atau null jika belum ada keputusan.</returns>
    public MainMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;

        // Hitung ulang koordinat tombol tiap frame agar tetap di tengah jika window di-resize
        ComputeLayout(viewport, _lastFont);

        // Navigasi naik/turun memakai Keyboard (W/S/Panah) atau GamePad (D-Pad/Stick)
        if (inputRouter.IsMenuUpPressed())
        {
            State.MoveSelection(-1);
        }
        else if (inputRouter.IsMenuDownPressed())
        {
            State.MoveSelection(1);
        }

        // Mouse: hover (saat mouse bergerak) memindahkan pilihan; -1 = kursor tidak di atas tombol.
        int pointerIndex = _menuList.FindPointerSelection(inputRouter);
        if (pointerIndex >= 0)
        {
            State.SetSelection(pointerIndex);
            // Klik kiri di atas tombol = pilih + konfirmasi sekaligus.
            if (inputRouter.IsLeftClickJustPressed)
            {
                return State.CurrentOption;
            }
        }

        // Konfirmasi pilihan dengan Enter, Space, atau tombol A di GamePad
        if (inputRouter.IsMenuConfirmPressed())
        {
            return State.CurrentOption;
        }

        // Tidak ada konfirmasi di frame ini.
        return null;
    }

    /// <summary>
    /// Gambar seluruh Main Menu untuk satu frame.
    /// </summary>
    /// <param name="graphicsDevice">Dipakai untuk Clear back buffer jadi hitam (Main Menu tidak punya scene 3D).</param>
    /// <param name="spriteBatch">Batch 2D bersama; Begin/End dipanggil di sini.</param>
    /// <param name="pixelTexture">Tekstur putih 1x1 px untuk highlight, key-cap, dan scanline.</param>
    /// <param name="terminalFont">Font terminal; null = hanya bar petunjuk (jika ada smallFont) &amp; scanline.</param>
    /// <param name="smallFont">Font kecil bar petunjuk; null = pakai <paramref name="terminalFont"/>.</param>
    /// <param name="viewport">Ukuran layar.</param>
    /// <param name="totalSeconds">Waktu total untuk animasi glitch, noise, decode, dan kursor.</param>
    public void Draw(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? terminalFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        // Latar hitam murni; wajib Clear tiap frame agar sisa frame lama tidak tertinggal.
        graphicsDevice.Clear(Color.Black);

        _lastFont = terminalFont;
        // Ukuran sel diperbarui dari font sungguhan: lebar = advance rata-rata glyph, tinggi = LineSpacing.
        if (terminalFont is not null)
        {
            _cellWidth = TerminalTheme.CellWidth(terminalFont);
            _cellHeight = terminalFont.LineSpacing;
        }

        // Layout dihitung setelah ukuran sel terbaru diketahui.
        ComputeLayout(viewport, terminalFont);

        // Seed berganti 24x per detik agar noise glitch "bergetar" selama ledakan berlangsung
        // BurstIntensity 0..1: biasanya 0, sesekali melonjak singkat (ledakan glitch berkala).
        // Cast (uint) memotong pecahan: seed sama selama 1/24 detik, lalu naik 1.
        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds);
        uint glitchSeed = (uint)(totalSeconds * 24f);

        // PointClamp: glyph terminal tetap tajam tanpa filter bilinear
        // Begin..End mengumpulkan semua sprite lalu mengirimnya ke GPU sekaligus (batching = sedikit draw call).
        // Deferred: digambar sesuai urutan panggilan, jadi yang dipanggil belakangan tampil di atas.
        // AlphaBlend: warna * opacity (mis. Color.Black * 0.22f) menghasilkan transparansi yang benar.
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        if (terminalFont is not null)
        {
            // Urutan lapisan: noise latar → judul → subjudul → tombol.
            TerminalTheme.DrawNoiseField(spriteBatch, terminalFont, _lineBuffer, viewport, totalSeconds, glitchIntensity);
            DrawTitle(spriteBatch, terminalFont, glitchIntensity, glitchSeed);

            // Subjudul: maks 20% huruf ter-glitch. + 31 = offset seed agar polanya beda dari judul.
            _lineBuffer.Clear();
            AsciiGlitch.AppendGlitched(_lineBuffer, SubtitleText, 0.2f * glitchIntensity, glitchSeed + 31, AsciiGlitch.NoiseGlyphs);
            TerminalTheme.DrawCenteredTrackedText(spriteBatch, terminalFont, _lineBuffer, _centerX, _subtitleTop, TerminalTheme.AmberMuted);

            // Daftar tombol; posisinya sudah diatur di ComputeLayout lewat _menuList.Layout.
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

        // Bar petunjuk memakai font kecil jika ada, fallback ke font terminal (operator ??).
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

        // Overlay CRT (kedipan amber + scanline tiap 3px) paling akhir agar menutupi semua lapisan.
        TerminalTheme.DrawCrtOverlay(spriteBatch, pixelTexture, viewport, glitchIntensity);
        spriteBatch.End();
    }

    /// <summary>
    /// Gambar judul ASCII-art baris per baris: bayangan ░, efek glitch (sobek + RGB split), lalu teks utama.
    /// </summary>
    /// <param name="spriteBatch">Batch yang sudah di-Begin.</param>
    /// <param name="font">Font terminal monospace.</param>
    /// <param name="glitchIntensity">0..1 kekuatan glitch frame ini.</param>
    /// <param name="glitchSeed">Seed acak frame ini (berganti 24x per detik).</param>
    private void DrawTitle(SpriteBatch spriteBatch, SpriteFont font, float glitchIntensity, uint glitchSeed)
    {
        // Centering: kiri = tengah - (jumlah kolom * lebar sel) / 2. Lebar dihitung dari jumlah kolom,
        // bukan MeasureString("█"), karena bounding box glyph blok lebih lebar dari advance-nya.
        float titleLeft = MathF.Round(_centerX - (TitleRows[0].Length * _cellWidth * 0.5f));

        for (int rowIndex = 0; rowIndex < TitleRows.Length; rowIndex++)
        {
            // Saat glitch, sebagian baris "sobek" bergeser -2..+2 kolom seperti sinyal rusak
            // Hash01 memberi angka acak deterministik 0..1 per (seed, baris). Peluang baris sobek = 40% * intensitas.
            // + 100 / + 200: offset agar keputusan "sobek?" dan "berapa jauh?" memakai angka acak berbeda.
            int shiftColumns = 0;
            if (glitchIntensity > 0f && AsciiGlitch.Hash01(glitchSeed, (uint)rowIndex + 100) < 0.4f * glitchIntensity)
            {
                // Hash % 5 menghasilkan 0..4; dikurangi 2 menjadi -2..+2 kolom (negatif = geser ke kiri).
                shiftColumns = (int)(AsciiGlitch.Hash(glitchSeed, (uint)rowIndex + 200) % 5) - 2;
            }

            // Posisi baris: X = kiri judul + geseran glitch, Y = atas judul + baris ke-i * tinggi sel.
            // Keduanya dibulatkan ke pixel utuh supaya glyph blok tidak buram.
            var rowPosition = new Vector2(
                MathF.Round(titleLeft + (shiftColumns * _cellWidth)),
                MathF.Round(_titleTop + (rowIndex * _cellHeight))
            );

            // Bayangan digambar duluan (di belakang): digeser 1 sel ke kanan & 1 baris ke bawah,
            // warna AmberDim dengan opacity 70%. Memakai string[] statis, jadi tanpa alokasi.
            spriteBatch.DrawString(
                font,
                TitleShadowText[rowIndex],
                rowPosition + new Vector2(MathF.Round(_cellWidth), MathF.Round(_cellHeight)),
                TerminalTheme.AmberDim * 0.7f
            );

            // Isi buffer dengan baris judul; saat glitch maks 30% blok diganti glyph blok acak.
            // Seed + rowIndex: tiap baris punya pola glitch sendiri.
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
                // RGB split: salinan merah & cyan bergeser berlawanan arah di belakang teks utama
                // Pergeseran maks 3px saat glitch penuh, dibulatkan agar tetap di pixel utuh.
                // Meniru aberasi kromatik monitor rusak: channel warna tidak lagi sejajar.
                float splitOffset = MathF.Round(3f * glitchIntensity);
                spriteBatch.DrawString(font, _lineBuffer, rowPosition - new Vector2(splitOffset, 0f), TerminalTheme.SplitRed);
                spriteBatch.DrawString(font, _lineBuffer, rowPosition + new Vector2(splitOffset, 0f), TerminalTheme.SplitCyan);
            }

            // Teks utama amber terang digambar terakhir sehingga berada di atas bayangan & salinan RGB.
            spriteBatch.DrawString(font, _lineBuffer, rowPosition, TerminalTheme.Amber);
        }
    }

    /// <summary>
    /// Hitung posisi judul, subjudul, dan tombol agar seluruh blok rata tengah horizontal &amp; vertikal.
    /// </summary>
    /// <param name="viewport">Ukuran layar saat ini.</param>
    /// <param name="font">Font aktif; null = pakai ukuran sel perkiraan.</param>
    private void ComputeLayout(Viewport viewport, SpriteFont? font)
    {
        // Tinggi blok = judul (+bayangan) + jeda + subjudul + jeda + tombol; lalu dipusatkan vertikal
        // 3.5 baris = 1 jeda setelah judul + 1 subjudul + 1.5 jeda sebelum tombol.
        float titleHeight = (TitleRows.Length + TitleShadowRows) * _cellHeight;
        float blockHeight = titleHeight + (_cellHeight * 3.5f) + _menuList.Height(font);

        // Garis tengah horizontal = setengah lebar layar.
        _centerX = viewport.Width * 0.5f;
        // Centering vertikal: (tinggi layar - tinggi blok) / 2. Math.Max(20f, ...) menjaga minimal 20px
        // dari atas saat window terlalu pendek. MathF.Round agar semua turunan posisi jatuh di pixel utuh.
        _titleTop = MathF.Round(Math.Max(20f, (viewport.Height - blockHeight) * 0.5f));
        // Subjudul: di bawah judul + 1 baris jeda.
        _subtitleTop = _titleTop + titleHeight + _cellHeight;
        // Tombol: 2.5 baris di bawah sisi atas subjudul (1 baris subjudul + 1.5 jeda).
        _menuList.Layout(_centerX, _subtitleTop + (_cellHeight * 2.5f), font);
    }
}

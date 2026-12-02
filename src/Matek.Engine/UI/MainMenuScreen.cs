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
/// </summary>
public sealed class MainMenuScreen
{
    private const int TitleShadowRows = 1;
    private const int HintBottomMarginPx = 18;

    private static readonly string[] TitleRows =
    [
        "█   █  ███  █████ █████ █   █",
        "██ ██ █   █   █   █     █  █ ",
        "█ █ █ █████   █   ████  ███  ",
        "█   █ █   █   █   █     █  █ ",
        "█   █ █   █   █   █████ █   █"
    ];

    // Bayangan judul memakai blok tipis ░, digeser 1 sel ke kanan-bawah
    private static readonly string[] TitleShadowText = Array.ConvertAll(TitleRows, row => row.Replace('█', '░'));

    private const string SubtitleText = "ISOMETRIC SURVIVAL // ONLINE";

    // Pre-alokasi buffer sekali saat konstruksi agar tidak memicu Garbage Collector di dalam Draw()
    private readonly StringBuilder _lineBuffer = new(256);
    private readonly TerminalMenuList _menuList = new(MainMenuState.Labels.Length);
    private InputDeviceKind _activeDevice;

    // Ukuran sel diambil dari font saat Draw; nilai awal = perkiraan DejaVu Sans Mono 14pt
    private float _cellWidth = 8.4f;
    private float _cellHeight = 17f;
    private float _centerX;
    private float _titleTop;
    private float _subtitleTop;
    private SpriteFont? _lastFont;

    public MainMenuState State { get; } = new();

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

        int pointerIndex = _menuList.FindPointerSelection(inputRouter);
        if (pointerIndex >= 0)
        {
            State.SetSelection(pointerIndex);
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

        return null;
    }

    public void Draw(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? terminalFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        graphicsDevice.Clear(Color.Black);

        _lastFont = terminalFont;
        if (terminalFont is not null)
        {
            _cellWidth = TerminalTheme.CellWidth(terminalFont);
            _cellHeight = terminalFont.LineSpacing;
        }

        ComputeLayout(viewport, terminalFont);

        // Seed berganti 24x per detik agar noise glitch "bergetar" selama ledakan berlangsung
        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds);
        uint glitchSeed = (uint)(totalSeconds * 24f);

        // PointClamp: glyph terminal tetap tajam tanpa filter bilinear
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        if (terminalFont is not null)
        {
            TerminalTheme.DrawNoiseField(spriteBatch, terminalFont, _lineBuffer, viewport, totalSeconds, glitchIntensity);
            DrawTitle(spriteBatch, terminalFont, glitchIntensity, glitchSeed);

            _lineBuffer.Clear();
            AsciiGlitch.AppendGlitched(_lineBuffer, SubtitleText, 0.2f * glitchIntensity, glitchSeed + 31, AsciiGlitch.NoiseGlyphs);
            TerminalTheme.DrawCenteredTrackedText(spriteBatch, terminalFont, _lineBuffer, _centerX, _subtitleTop, TerminalTheme.AmberMuted);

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

        TerminalTheme.DrawCrtOverlay(spriteBatch, pixelTexture, viewport, glitchIntensity);
        spriteBatch.End();
    }

    private void DrawTitle(SpriteBatch spriteBatch, SpriteFont font, float glitchIntensity, uint glitchSeed)
    {
        float titleLeft = MathF.Round(_centerX - (TitleRows[0].Length * _cellWidth * 0.5f));

        for (int rowIndex = 0; rowIndex < TitleRows.Length; rowIndex++)
        {
            // Saat glitch, sebagian baris "sobek" bergeser -2..+2 kolom seperti sinyal rusak
            int shiftColumns = 0;
            if (glitchIntensity > 0f && AsciiGlitch.Hash01(glitchSeed, (uint)rowIndex + 100) < 0.4f * glitchIntensity)
            {
                shiftColumns = (int)(AsciiGlitch.Hash(glitchSeed, (uint)rowIndex + 200) % 5) - 2;
            }

            var rowPosition = new Vector2(
                MathF.Round(titleLeft + (shiftColumns * _cellWidth)),
                MathF.Round(_titleTop + (rowIndex * _cellHeight))
            );

            spriteBatch.DrawString(
                font,
                TitleShadowText[rowIndex],
                rowPosition + new Vector2(MathF.Round(_cellWidth), MathF.Round(_cellHeight)),
                TerminalTheme.AmberDim * 0.7f
            );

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
                float splitOffset = MathF.Round(3f * glitchIntensity);
                spriteBatch.DrawString(font, _lineBuffer, rowPosition - new Vector2(splitOffset, 0f), TerminalTheme.SplitRed);
                spriteBatch.DrawString(font, _lineBuffer, rowPosition + new Vector2(splitOffset, 0f), TerminalTheme.SplitCyan);
            }

            spriteBatch.DrawString(font, _lineBuffer, rowPosition, TerminalTheme.Amber);
        }
    }

    private void ComputeLayout(Viewport viewport, SpriteFont? font)
    {
        // Tinggi blok = judul (+bayangan) + jeda + subjudul + jeda + tombol; lalu dipusatkan vertikal
        float titleHeight = (TitleRows.Length + TitleShadowRows) * _cellHeight;
        float blockHeight = titleHeight + (_cellHeight * 3.5f) + _menuList.Height(font);

        _centerX = viewport.Width * 0.5f;
        _titleTop = MathF.Round(Math.Max(20f, (viewport.Height - blockHeight) * 0.5f));
        _subtitleTop = _titleTop + titleHeight + _cellHeight;
        _menuList.Layout(_centerX, _subtitleTop + (_cellHeight * 2.5f), font);
    }
}

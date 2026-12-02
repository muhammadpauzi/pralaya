using System.Text;
using Matek.Core.Input;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Main Menu bergaya terminal fosfor amber di atas latar hitam murni berisi grid noise ASCII abu-abu.
/// Semua elemen rata tengah horizontal & vertikal: judul ASCII-art blok, subjudul, dan tombol
/// inverse-video seukuran teksnya dengan efek "decode". Ledakan glitch ASCII berkala (karakter acak,
/// geser baris, RGB split), scanline CRT, dan bar key-cap kontrol di dasar layar.
/// Mendukung Mouse (hover/klik), Keyboard (WASD/Panah + Enter), dan GamePad.
/// </summary>
public sealed class MainMenuScreen
{
    private const int TitleShadowRows = 1;
    private const int ItemPaddingX = 14;
    private const int ItemPaddingY = 8;
    private const int ItemGapPx = 6;
    private const int ItemHitWidthPx = 320;
    private const int HintBottomMarginPx = 18;

    private const float LabelTrackingPx = 2f;
    private const float DecodeDurationSeconds = 0.25f;

    private static readonly Color Amber = new(255, 176, 64);
    private static readonly Color AmberMuted = new(205, 145, 70);
    private static readonly Color AmberDim = new(140, 92, 38);
    private static readonly Color HintText = new(170, 170, 170);
    private static readonly Color InverseText = new(18, 12, 6);
    private static readonly Color SplitRed = new Color(255, 40, 70) * 0.6f;
    private static readonly Color SplitCyan = new Color(40, 220, 255) * 0.6f;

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
    private const string CellMeasureSample = "0000000000000000";

    // Pre-alokasi buffer sekali saat konstruksi agar tidak memicu Garbage Collector di dalam Draw()
    private readonly StringBuilder _lineBuffer = new(256);
    private readonly RectI[] _buttonRects = new RectI[MainMenuState.Labels.Length];
    private InputDeviceKind _activeDevice;

    // Ukuran sel diambil dari font saat Draw; nilai awal = perkiraan DejaVu Sans Mono 14pt
    private float _cellWidth = 8.4f;
    private float _cellHeight = 17f;
    private float _centerX;
    private float _titleTop;
    private float _subtitleTop;
    private float _firstItemTop;

    private int _lastSelectedIndex = -1;
    private float _selectionChangedAtSeconds;

    public MainMenuState State { get; } = new();

    private float ItemHeight => _cellHeight + (ItemPaddingY * 2);

    public MainMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;

        // Hitung ulang koordinat tombol tiap frame agar tetap di tengah jika window di-resize
        ComputeLayout(viewport);

        // Navigasi naik/turun memakai Keyboard (W/S/Panah) atau GamePad (D-Pad/Stick)
        if (inputRouter.IsMenuUpPressed())
        {
            State.MoveSelection(-1);
        }
        else if (inputRouter.IsMenuDownPressed())
        {
            State.MoveSelection(1);
        }

        // Hit-test posisi kursor mouse terhadap kotak setiap tombol
        Point mousePoint = inputRouter.MousePosition;
        for (int buttonIndex = 0; buttonIndex < _buttonRects.Length; buttonIndex++)
        {
            if (_buttonRects[buttonIndex].Contains(mousePoint.X, mousePoint.Y))
            {
                // Hover hanya merebut pilihan saat mouse bergerak, jadi navigasi keyboard tidak dibatalkan paksa
                if (inputRouter.HasMouseMoved || inputRouter.IsLeftClickJustPressed)
                {
                    State.SetSelection(buttonIndex);
                }

                if (inputRouter.IsLeftClickJustPressed)
                {
                    return State.CurrentOption;
                }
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

        if (terminalFont is not null)
        {
            // Lebar sel = advance rata-rata glyph ASCII. MeasureString("█") lebih lebar dari advance
            // sebenarnya (bounding box blok), sehingga grid noise berhenti sebelum tepi kanan layar.
            _cellWidth = terminalFont.MeasureString(CellMeasureSample).X / CellMeasureSample.Length;
            _cellHeight = terminalFont.LineSpacing;
        }

        ComputeLayout(viewport);

        if (State.SelectedIndex != _lastSelectedIndex)
        {
            _lastSelectedIndex = State.SelectedIndex;
            _selectionChangedAtSeconds = totalSeconds;
        }

        // Seed berganti 24x per detik agar noise glitch "bergetar" selama ledakan berlangsung
        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds);
        uint glitchSeed = (uint)(totalSeconds * 24f);
        var screenRectangle = new Rectangle(0, 0, viewport.Width, viewport.Height);

        // PointClamp: glyph terminal tetap tajam tanpa filter bilinear
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        if (terminalFont is not null)
        {
            DrawNoiseField(spriteBatch, terminalFont, viewport, totalSeconds, glitchIntensity);
            DrawTitle(spriteBatch, terminalFont, glitchIntensity, glitchSeed);
            DrawSubtitle(spriteBatch, terminalFont, glitchIntensity, glitchSeed);
            DrawItems(spriteBatch, pixelTexture, terminalFont, glitchIntensity, glitchSeed, totalSeconds);
        }

        SpriteFont? hintFont = smallFont ?? terminalFont;
        if (hintFont is not null)
        {
            // Bar key-cap kontrol rata tengah di dasar layar
            ControlHint[] hints = ControlHints.MainMenu(_activeDevice);
            float hintWidth = ControlHintBar.Measure(hintFont, hints);
            var hintPosition = new Vector2(
                MathF.Round(_centerX - (hintWidth * 0.5f)),
                viewport.Height - HintBottomMarginPx - ControlHintBar.Height(hintFont)
            );
            ControlHintBar.Draw(spriteBatch, pixelTexture, hintFont, hints, hintPosition, HintText);
        }

        // Kedipan layar singkat saat glitch, lalu scanline CRT tiap 3px di atas semuanya
        spriteBatch.Draw(pixelTexture, screenRectangle, Amber * (0.05f * glitchIntensity));
        for (int scanlineY = 0; scanlineY < viewport.Height; scanlineY += 3)
        {
            spriteBatch.Draw(pixelTexture, new Rectangle(0, scanlineY, viewport.Width, 1), Color.Black * 0.22f);
        }

        spriteBatch.End();
    }

    private void DrawNoiseField(SpriteBatch spriteBatch, SpriteFont font, Viewport viewport, float totalSeconds, float glitchIntensity)
    {
        // Latar = grid karakter acak abu-abu transparan selebar layar; saat glitch makin padat & terang
        int columns = (int)(viewport.Width / _cellWidth) + 1;
        int rows = (int)(viewport.Height / _cellHeight) + 1;
        float density = 0.22f + (0.25f * glitchIntensity);
        Color noiseColor = Color.White * (0.06f + (0.06f * glitchIntensity));

        for (int row = 0; row < rows; row++)
        {
            _lineBuffer.Clear();
            AsciiGlitch.AppendNoiseRow(_lineBuffer, columns, row, totalSeconds, density);
            spriteBatch.DrawString(font, _lineBuffer, new Vector2(0f, MathF.Round(row * _cellHeight)), noiseColor);
        }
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
                AmberDim * 0.7f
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
                spriteBatch.DrawString(font, _lineBuffer, rowPosition - new Vector2(splitOffset, 0f), SplitRed);
                spriteBatch.DrawString(font, _lineBuffer, rowPosition + new Vector2(splitOffset, 0f), SplitCyan);
            }

            spriteBatch.DrawString(font, _lineBuffer, rowPosition, Amber);
        }
    }

    private void DrawSubtitle(SpriteBatch spriteBatch, SpriteFont font, float glitchIntensity, uint glitchSeed)
    {
        _lineBuffer.Clear();
        AsciiGlitch.AppendGlitched(_lineBuffer, SubtitleText, 0.2f * glitchIntensity, glitchSeed + 31, AsciiGlitch.NoiseGlyphs);
        DrawCenteredTrackedText(spriteBatch, font, _lineBuffer, _subtitleTop, AmberMuted);
    }

    private void DrawItems(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        float glitchIntensity,
        uint glitchSeed,
        float totalSeconds)
    {
        bool isCursorVisible = ((int)(totalSeconds * 2f) & 1) == 0;
        float decodeProgress = (totalSeconds - _selectionChangedAtSeconds) / DecodeDurationSeconds;

        for (int itemIndex = 0; itemIndex < MainMenuState.Labels.Length; itemIndex++)
        {
            bool isSelected = itemIndex == State.SelectedIndex;
            float itemTop = ItemTop(itemIndex);
            string label = MainMenuState.Labels[itemIndex];

            // Prefix & suffix sama panjang (2 karakter) agar teks tetap simetris di tengah
            _lineBuffer.Clear();
            if (isSelected)
            {
                _lineBuffer.Append("> ");
                AsciiGlitch.AppendDecoding(_lineBuffer, label, decodeProgress, glitchSeed, AsciiGlitch.NoiseGlyphs);
                _lineBuffer.Append(isCursorVisible ? " _" : "  ");

                // Inverse video: blok amber seukuran teks + padding, bukan selebar layar
                float highlightWidth = MeasureTracked(font, _lineBuffer) + (ItemPaddingX * 2);
                spriteBatch.Draw(
                    pixelTexture,
                    new Rectangle(
                        (int)MathF.Round(_centerX - (highlightWidth * 0.5f)),
                        (int)itemTop,
                        (int)highlightWidth,
                        (int)ItemHeight
                    ),
                    Amber
                );
            }
            else
            {
                _lineBuffer.Append("  ");
                AsciiGlitch.AppendGlitched(
                    _lineBuffer,
                    label,
                    0.15f * glitchIntensity,
                    glitchSeed + 61 + (uint)itemIndex,
                    AsciiGlitch.NoiseGlyphs
                );
                _lineBuffer.Append("  ");
            }

            DrawCenteredTrackedText(
                spriteBatch,
                font,
                _lineBuffer,
                itemTop + ItemPaddingY,
                isSelected ? InverseText : AmberMuted
            );
        }
    }

    private void ComputeLayout(Viewport viewport)
    {
        // Tinggi blok = judul (+bayangan) + jeda + subjudul + jeda + tombol; lalu dipusatkan vertikal
        float titleHeight = (TitleRows.Length + TitleShadowRows) * _cellHeight;
        float itemsHeight = (MainMenuState.Labels.Length * ItemHeight) + ((MainMenuState.Labels.Length - 1) * ItemGapPx);
        float blockHeight = titleHeight + _cellHeight + _cellHeight + (_cellHeight * 1.5f) + itemsHeight;

        _centerX = viewport.Width * 0.5f;
        _titleTop = MathF.Round(Math.Max(20f, (viewport.Height - blockHeight) * 0.5f));
        _subtitleTop = _titleTop + titleHeight + _cellHeight;
        _firstItemTop = MathF.Round(_subtitleTop + _cellHeight + (_cellHeight * 1.5f));

        // Area klik selebar tetap & berpusat, jadi mouse tidak harus tepat di atas teks
        for (int buttonIndex = 0; buttonIndex < _buttonRects.Length; buttonIndex++)
        {
            _buttonRects[buttonIndex] = new RectI(
                (int)(_centerX - (ItemHitWidthPx * 0.5f)),
                (int)ItemTop(buttonIndex),
                ItemHitWidthPx,
                (int)ItemHeight
            );
        }
    }

    private float ItemTop(int itemIndex) => _firstItemTop + (itemIndex * (ItemHeight + ItemGapPx));

    private void DrawCenteredTrackedText(SpriteBatch spriteBatch, SpriteFont font, StringBuilder text, float top, Color color)
    {
        float textWidth = MeasureTracked(font, text);
        var position = new Vector2(MathF.Round(_centerX - (textWidth * 0.5f)), MathF.Round(top));

        // Tracking (jarak antar huruf) ditambah sementara lewat SpriteFont.Spacing; font dipakai bersama HUD
        // sehingga nilai aslinya dikembalikan. DrawString menghitung posisi glyph saat dipanggil, jadi aman.
        float originalSpacing = font.Spacing;
        font.Spacing = originalSpacing + LabelTrackingPx;
        spriteBatch.DrawString(font, text, position, color);
        font.Spacing = originalSpacing;
    }

    private static float MeasureTracked(SpriteFont font, StringBuilder text) =>
        font.MeasureString(text).X + (Math.Max(0, text.Length - 1) * LabelTrackingPx);
}

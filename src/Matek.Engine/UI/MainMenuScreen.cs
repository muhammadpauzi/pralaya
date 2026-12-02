using System.Text;
using Matek.Core.Input;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Main Menu bergaya terminal fosfor amber di atas latar hitam murni berisi grid noise ASCII abu-abu:
/// judul ASCII-art blok, log boot, kotak menu Box-Drawing,
/// item aktif inverse-video dengan efek "decode", ledakan glitch ASCII berkala (karakter acak,
/// geser baris, RGB split), dan scanline CRT.
/// Semua tata letak memakai grid sel karakter monospace TerminalFont.
/// Mendukung Mouse (hover/klik), Keyboard (WASD/Panah + Enter), dan GamePad.
/// </summary>
public sealed class MainMenuScreen
{
    // Tata letak dalam satuan baris/kolom sel karakter
    private const int BoxInnerColumns = 34;
    private const int TitleRow = 0;
    private const int SubtitleRow = 7;
    private const int BootFirstRow = 9;
    private const int BoxTopRow = 13;
    private const int FirstItemRow = 15;
    private const int ItemRowStride = 2;
    private const int BoxBottomRow = 21;
    private const int HintRow = 23;
    private const int TotalRows = 24;
    private const int LabelColumn = 2;

    private const float LabelTrackingPx = 2f;
    private const float DecodeDurationSeconds = 0.25f;

    private static readonly Color Amber = new(255, 176, 64);
    private static readonly Color AmberMuted = new(205, 145, 70);
    private static readonly Color AmberDim = new(140, 92, 38);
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
    private static readonly string[] TitleShadowRows = Array.ConvertAll(TitleRows, row => row.Replace('█', '░'));

    private static readonly string[] BootLines =
    [
        "> KERNEL ................. OK",
        "> SAT-LINK ............... OK",
        "> BIO-SCAN ............... 98%"
    ];

    private const string SubtitleText = "ISOMETRIC SURVIVAL // ONLINE";
    private const string BoxLabel = "═[ SELECT OPERATION ]";
    private static readonly string BoxTopLine = "╔" + BoxLabel + new string('═', BoxInnerColumns - BoxLabel.Length) + "╗";
    private static readonly string BoxEmptyLine = "║" + new string(' ', BoxInnerColumns) + "║";
    private static readonly string BoxBottomLine = "╚" + new string('═', BoxInnerColumns) + "╝";

    // Pre-alokasi buffer sekali saat konstruksi agar tidak memicu Garbage Collector di dalam Draw()
    private readonly StringBuilder _lineBuffer = new(256);
    private readonly RectI[] _buttonRects = new RectI[MainMenuState.Labels.Length];
    private InputDeviceKind _activeDevice;

    // Ukuran sel diambil dari font saat Draw; nilai awal = perkiraan DejaVu Sans Mono 14pt
    private float _cellWidth = 8.4f;
    private float _cellHeight = 17f;
    private float _originX;
    private float _originY;

    private int _lastSelectedIndex = -1;
    private float _selectionChangedAtSeconds;

    public MainMenuState State { get; } = new();

    public MainMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;

        // Hitung ulang koordinat tombol tiap frame agar tetap pada posisinya jika window di-resize
        ComputeButtonLayout(viewport);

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
                State.SetSelection(buttonIndex);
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
        Viewport viewport,
        float totalSeconds)
    {
        graphicsDevice.Clear(Color.Black);

        if (terminalFont is not null)
        {
            _cellWidth = terminalFont.MeasureString("█").X;
            _cellHeight = terminalFont.LineSpacing;
        }

        ComputeButtonLayout(viewport);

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
            DrawStatusLines(spriteBatch, terminalFont, glitchIntensity, glitchSeed);
            DrawMenuBox(spriteBatch, pixelTexture, terminalFont, glitchIntensity, glitchSeed, totalSeconds);

            _lineBuffer.Clear();
            _lineBuffer.Append(ControlHints.MainMenu(_activeDevice));
            DrawTrackedText(spriteBatch, terminalFont, _lineBuffer, CellPosition(0, HintRow), AmberDim, LabelTrackingPx);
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
        for (int rowIndex = 0; rowIndex < TitleRows.Length; rowIndex++)
        {
            // Saat glitch, sebagian baris "sobek" bergeser -2..+2 kolom seperti sinyal rusak
            int shiftColumns = 0;
            if (glitchIntensity > 0f && AsciiGlitch.Hash01(glitchSeed, (uint)rowIndex + 100) < 0.4f * glitchIntensity)
            {
                shiftColumns = (int)(AsciiGlitch.Hash(glitchSeed, (uint)rowIndex + 200) % 5) - 2;
            }

            spriteBatch.DrawString(
                font,
                TitleShadowRows[rowIndex],
                CellPosition(shiftColumns + 1, TitleRow + rowIndex + 1),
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

            Vector2 rowPosition = CellPosition(shiftColumns, TitleRow + rowIndex);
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

    private void DrawStatusLines(SpriteBatch spriteBatch, SpriteFont font, float glitchIntensity, uint glitchSeed)
    {
        _lineBuffer.Clear();
        AsciiGlitch.AppendGlitched(_lineBuffer, SubtitleText, 0.2f * glitchIntensity, glitchSeed + 31, AsciiGlitch.NoiseGlyphs);
        DrawTrackedText(spriteBatch, font, _lineBuffer, CellPosition(0, SubtitleRow), AmberMuted, LabelTrackingPx);

        for (int lineIndex = 0; lineIndex < BootLines.Length; lineIndex++)
        {
            _lineBuffer.Clear();
            AsciiGlitch.AppendGlitched(
                _lineBuffer,
                BootLines[lineIndex],
                0.15f * glitchIntensity,
                glitchSeed + 47 + (uint)lineIndex,
                AsciiGlitch.NoiseGlyphs
            );
            spriteBatch.DrawString(font, _lineBuffer, CellPosition(0, BootFirstRow + lineIndex), AmberDim);
        }
    }

    private void DrawMenuBox(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        float glitchIntensity,
        uint glitchSeed,
        float totalSeconds)
    {
        // Isi kotak ditutup hitam pekat agar noise latar tidak mengganggu keterbacaan menu
        Vector2 boxPosition = CellPosition(0, BoxTopRow);
        spriteBatch.Draw(
            pixelTexture,
            new Rectangle(
                (int)boxPosition.X,
                (int)boxPosition.Y,
                (int)((BoxInnerColumns + 2) * _cellWidth),
                (int)((BoxBottomRow - BoxTopRow + 1) * _cellHeight)
            ),
            Color.Black
        );

        // Bingkai Box-Drawing digambar tanpa tracking agar garis ═ dan ║ tetap menyambung
        spriteBatch.DrawString(font, BoxTopLine, CellPosition(0, BoxTopRow), AmberDim);
        for (int rowIndex = BoxTopRow + 1; rowIndex < BoxBottomRow; rowIndex++)
        {
            spriteBatch.DrawString(font, BoxEmptyLine, CellPosition(0, rowIndex), AmberDim);
        }

        spriteBatch.DrawString(font, BoxBottomLine, CellPosition(0, BoxBottomRow), AmberDim);

        bool isCursorVisible = ((int)(totalSeconds * 2f) & 1) == 0;
        float decodeProgress = (totalSeconds - _selectionChangedAtSeconds) / DecodeDurationSeconds;

        for (int itemIndex = 0; itemIndex < MainMenuState.Labels.Length; itemIndex++)
        {
            bool isSelected = itemIndex == State.SelectedIndex;
            int itemRow = FirstItemRow + (itemIndex * ItemRowStride);
            string label = MainMenuState.Labels[itemIndex];

            _lineBuffer.Clear();
            if (isSelected)
            {
                // Inverse video: blok amber penuh selebar isi kotak, teks gelap di atasnya
                Vector2 highlightPosition = CellPosition(1, itemRow);
                spriteBatch.Draw(
                    pixelTexture,
                    new Rectangle(
                        (int)highlightPosition.X,
                        (int)highlightPosition.Y,
                        (int)(BoxInnerColumns * _cellWidth),
                        (int)_cellHeight
                    ),
                    Amber
                );

                _lineBuffer.Append("> ");
                AsciiGlitch.AppendDecoding(_lineBuffer, label, decodeProgress, glitchSeed, AsciiGlitch.NoiseGlyphs);
                _lineBuffer.Append(isCursorVisible ? " _" : "  ");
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
            }

            DrawTrackedText(
                spriteBatch,
                font,
                _lineBuffer,
                CellPosition(LabelColumn, itemRow),
                isSelected ? InverseText : AmberMuted,
                LabelTrackingPx
            );
        }
    }

    private void ComputeButtonLayout(Viewport viewport)
    {
        // Blok terminal menempel di sisi kiri dan dipusatkan vertikal
        _originX = Math.Max(40, (int)(viewport.Width * 0.07f));
        _originY = Math.Max(20, (int)((viewport.Height - (TotalRows * _cellHeight)) * 0.5f));

        // Area klik setinggi 2 baris dan berpusat di baris item, jadi celah antar item ikut terhitung
        for (int buttonIndex = 0; buttonIndex < _buttonRects.Length; buttonIndex++)
        {
            int itemRow = FirstItemRow + (buttonIndex * ItemRowStride);
            _buttonRects[buttonIndex] = new RectI(
                (int)(_originX + _cellWidth),
                (int)(_originY + ((itemRow - 0.5f) * _cellHeight)),
                (int)(BoxInnerColumns * _cellWidth),
                (int)(ItemRowStride * _cellHeight)
            );
        }
    }

    private Vector2 CellPosition(int column, int row) =>
        new(MathF.Round(_originX + (column * _cellWidth)), MathF.Round(_originY + (row * _cellHeight)));

    private static void DrawTrackedText(
        SpriteBatch spriteBatch,
        SpriteFont font,
        StringBuilder text,
        Vector2 position,
        Color color,
        float trackingPx)
    {
        // Tracking (jarak antar huruf) ditambah sementara lewat SpriteFont.Spacing; font dipakai bersama HUD
        // sehingga nilai aslinya dikembalikan. DrawString menghitung posisi glyph saat dipanggil, jadi aman.
        float originalSpacing = font.Spacing;
        font.Spacing = originalSpacing + trackingPx;
        spriteBatch.DrawString(font, text, position, color);
        font.Spacing = originalSpacing;
    }
}

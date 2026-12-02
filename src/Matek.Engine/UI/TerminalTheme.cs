using System.Text;
using Matek.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Gaya visual terminal amber bersama untuk semua layar (Main Menu, Pause, HUD): palet warna,
/// teks ber-tracking, grid noise ASCII, dan scanline CRT. Satu sumber gaya = tampilan konsisten.
/// </summary>
public static class TerminalTheme
{
    public static readonly Color Amber = new(255, 176, 64);
    public static readonly Color AmberMuted = new(205, 145, 70);
    public static readonly Color AmberDim = new(140, 92, 38);
    public static readonly Color HintText = new(170, 170, 170);
    public static readonly Color InverseText = new(18, 12, 6);
    public static readonly Color SplitRed = new Color(255, 40, 70) * 0.6f;
    public static readonly Color SplitCyan = new Color(40, 220, 255) * 0.6f;

    /// <summary>Jarak antar huruf tambahan (px) untuk label & judul.</summary>
    public const float TrackingPx = 2f;

    private const string CellMeasureSample = "0000000000000000";

    /// <summary>
    /// Lebar satu sel karakter = advance rata-rata glyph ASCII. Jangan ukur dari "█": bounding box
    /// blok lebih lebar dari advance sebenarnya sehingga grid berhenti sebelum tepi kanan layar.
    /// </summary>
    public static float CellWidth(SpriteFont font) => font.MeasureString(CellMeasureSample).X / CellMeasureSample.Length;

    public static float MeasureTracked(SpriteFont font, StringBuilder text) =>
        font.MeasureString(text).X + (Math.Max(0, text.Length - 1) * TrackingPx);

    public static void DrawTrackedText(SpriteBatch spriteBatch, SpriteFont font, StringBuilder text, Vector2 position, Color color)
    {
        // Tracking ditambah sementara lewat SpriteFont.Spacing; font dipakai bersama layar lain sehingga
        // nilai aslinya dikembalikan. DrawString menghitung posisi glyph saat dipanggil, jadi aman.
        float originalSpacing = font.Spacing;
        font.Spacing = originalSpacing + TrackingPx;
        spriteBatch.DrawString(font, text, new Vector2(MathF.Round(position.X), MathF.Round(position.Y)), color);
        font.Spacing = originalSpacing;
    }

    public static void DrawCenteredTrackedText(
        SpriteBatch spriteBatch,
        SpriteFont font,
        StringBuilder text,
        float centerX,
        float top,
        Color color)
    {
        float textWidth = MeasureTracked(font, text);
        DrawTrackedText(spriteBatch, font, text, new Vector2(centerX - (textWidth * 0.5f), top), color);
    }

    /// <summary>
    /// Latar grid karakter acak abu-abu transparan selebar layar; saat glitch makin padat & terang.
    /// <paramref name="lineBuffer"/> milik pemanggil agar tidak ada alokasi per frame.
    /// </summary>
    public static void DrawNoiseField(
        SpriteBatch spriteBatch,
        SpriteFont font,
        StringBuilder lineBuffer,
        Viewport viewport,
        float totalSeconds,
        float glitchIntensity,
        float baseOpacity = 0.06f)
    {
        float cellWidth = CellWidth(font);
        float cellHeight = font.LineSpacing;
        int columns = (int)(viewport.Width / cellWidth) + 1;
        int rows = (int)(viewport.Height / cellHeight) + 1;
        float density = 0.22f + (0.25f * glitchIntensity);
        Color noiseColor = Color.White * (baseOpacity * (1f + glitchIntensity));

        for (int row = 0; row < rows; row++)
        {
            lineBuffer.Clear();
            AsciiGlitch.AppendNoiseRow(lineBuffer, columns, row, totalSeconds, density);
            spriteBatch.DrawString(font, lineBuffer, new Vector2(0f, MathF.Round(row * cellHeight)), noiseColor);
        }
    }

    /// <summary>Kedipan amber singkat saat glitch, lalu scanline CRT tiap 3px di atas semuanya.</summary>
    public static void DrawCrtOverlay(SpriteBatch spriteBatch, Texture2D pixelTexture, Viewport viewport, float glitchIntensity)
    {
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Amber * (0.05f * glitchIntensity));
        for (int scanlineY = 0; scanlineY < viewport.Height; scanlineY += 3)
        {
            spriteBatch.Draw(pixelTexture, new Rectangle(0, scanlineY, viewport.Width, 1), Color.Black * 0.22f);
        }
    }
}

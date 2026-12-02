using System.Text;

namespace Matek.Core.UI;

public readonly record struct RectI(int X, int Y, int Width, int Height)
{
    public bool Contains(int pointX, int pointY) =>
        pointX >= X && pointX < X + Width && pointY >= Y && pointY < Y + Height;
}

/// <summary>
/// Utilitas tata letak Terminal ASCII tanpa alokasi GC dan pemusatan matematis terhadap viewport.
/// Menggunakan karakter Unicode Box-Drawing (╔═╗║╚╝) dan Block Elements (█░).
/// </summary>
public static class TerminalLayout
{
    public static RectI CenterRect(int viewportWidth, int viewportHeight, int panelWidth, int panelHeight)
    {
        int originX = ( viewportWidth - panelWidth ) / 2;
        int originY = ( viewportHeight - panelHeight ) / 2;
        return new RectI(originX, originY, panelWidth, panelHeight);
    }

    /// <summary>
    /// Menghitung persegi tujuan bergaya CSS <c>object-fit: cover</c> agar gambar selalu memenuhi
    /// seluruh layar di rasio aspek apa pun tanpa gepeng atau garis hitam.
    /// </summary>
    public static RectI ComputeCoverRectangle(int viewportWidth, int viewportHeight, int imageWidth, int imageHeight)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0 || imageWidth <= 0 || imageHeight <= 0)
        {
            return new RectI(0, 0, Math.Max(0, viewportWidth), Math.Max(0, viewportHeight));
        }

        float scaleX = (float)viewportWidth / imageWidth;
        float scaleY = (float)viewportHeight / imageHeight;
        float coverScale = MathF.Max(scaleX, scaleY);

        int drawWidth = (int)MathF.Ceiling(imageWidth * coverScale);
        int drawHeight = (int)MathF.Ceiling(imageHeight * coverScale);
        int originX = (viewportWidth - drawWidth) / 2;
        int originY = (viewportHeight - drawHeight) / 2;

        return new RectI(originX, originY, drawWidth, drawHeight);
    }

    /// <summary>
    /// Menulis bar progres ASCII seperti [████████░░░░] langsung ke StringBuilder yang dipakai ulang.
    /// </summary>
    public static void AppendProgressBar(StringBuilder stringBuilder, float normalizedValue, int totalCells = 12)
    {
        float clampedValue = Math.Clamp(normalizedValue, 0f, 1f);
        int filledCells = ( int )MathF.Round(clampedValue * totalCells);

        stringBuilder.Append('[');
        for ( int cellIndex = 0; cellIndex < totalCells; cellIndex++ )
        {
            stringBuilder.Append(cellIndex < filledCells ? '█' : '░');
        }

        stringBuilder.Append(']');
    }

    public static void AppendTopBorder(StringBuilder stringBuilder, int innerWidth)
    {
        stringBuilder.Append('╔');
        stringBuilder.Append('═', innerWidth);
        stringBuilder.Append('╗');
    }

    public static void AppendBottomBorder(StringBuilder stringBuilder, int innerWidth)
    {
        stringBuilder.Append('╚');
        stringBuilder.Append('═', innerWidth);
        stringBuilder.Append('╝');
    }

    public static void AppendBoxedLine(StringBuilder stringBuilder, ReadOnlySpan<char> text, int innerWidth)
    {
        stringBuilder.Append('║');
        int visibleLength = Math.Min(text.Length, innerWidth);
        int leftPadding = ( innerWidth - visibleLength ) / 2;
        int rightPadding = innerWidth - visibleLength - leftPadding;

        if ( leftPadding > 0 )
        {
            stringBuilder.Append(' ', leftPadding);
        }

        stringBuilder.Append(text[..visibleLength]);

        if ( rightPadding > 0 )
        {
            stringBuilder.Append(' ', rightPadding);
        }

        stringBuilder.Append('║');
    }
}

using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Kartu detail sederhana (tooltip item, detail resep): judul besar, sub-judul redup, garis pemisah,
 * lalu baris "LABEL ........ NILAI" (label kiri redup, nilai kanan terang) dan judul bagian kecil.
 * Garis putih 2 px di atas memberi bentuk tanpa warna tambahan. Semua teks disimpan di StringBuilder
 * yang dibuat sekali lalu diisi ulang tiap frame (Clear -> Add... -> Measure -> Draw), jadi tanpa memori baru.
 *
 * Alasan pemisahan & `sealed class`: penyusunan dan pengukuran kartu info multi-baris dipisah dari layar
 * seperti `InventoryScreen` dan `CraftingScreen` agar format tooltip seragam dan buffer `StringBuilder`
 * dapat dipakai ulang per instance kartu tanpa alokasi memori di hot loop.
 *
 * Konteks: dipanggil tiap frame di `Draw()` layar menu item/resep (mis. `InventoryScreen`). Pemanggil memanggil
 * `Clear()`, mengisi baris lewat `AddTitle()`/`AddRow()`/`AddDivider()`, memanggil `Measure()` untuk menghitung
 * ukuran kotak yang pas, lalu `Draw()` di posisi aman di dalam viewport.
 *
 * Contoh: `card.Clear(); card.AddTitle().Append("BANDAGE"); card.AddSubtitle().Append("MEDICAL");`
 * `card.AddDivider(); card.AddRow("WEIGHT", UITheme.TextActive).Append("0.2 KG");`
 * lalu `var size = card.Measure(uiFont, smallFont, 240);` menghasilkan ukuran kotak (mis. 240x128 px) untuk `Draw()`.
 */
public sealed class UIDetailCard
{
    public const int PaddingPx = 18;
    private const int MaxLines = 20;
    private const int AccentHeightPx = 2;
    // Jarak minimal antara label kiri dan nilai kanan pada satu baris (pixel).
    private const int ColumnGapPx = 28;
    private const int RowGapPx = 7;
    private const int SectionGapPx = 14;
    private const int SubtitleGapPx = 4;
    private static readonly Color Background = new(20, 20, 20);
    private static readonly Color Border = Color.White * 0.14f;
    private static readonly Color LabelColor = Color.White * 0.6f;

    private enum LineKind : byte
    {
        Title,
        Subtitle,
        Divider,
        Section,
        Row,
        Footer
    }

    private readonly LineKind[] _kinds = new LineKind[MaxLines];
    private readonly StringBuilder[] _left = Enumerable.Range(0, MaxLines).Select(_ => new StringBuilder(32)).ToArray();
    private readonly StringBuilder[] _right = Enumerable.Range(0, MaxLines).Select(_ => new StringBuilder(16)).ToArray();
    private readonly Color[] _colors = new Color[MaxLines];
    private int _count;

    public bool IsEmpty => _count == 0;

    public void Clear() => _count = 0;

    // Judul (font besar, putih). Kembalian = teks kiri; nilai kanan opsional lewat RightOfLast.
    public StringBuilder AddTitle() => Add(LineKind.Title, UITheme.TextActive);

    // Sub-judul kecil redup di bawah judul (mis. kategori kiri, berat kanan).
    public StringBuilder AddSubtitle() => Add(LineKind.Subtitle, UITheme.TextMuted);

    public void AddDivider() => Add(LineKind.Divider, UITheme.LineSubtle);

    // Judul bagian kecil redup dengan jarak lebih lega di atasnya (mis. "INGREDIENTS").
    public StringBuilder AddSection() => Add(LineKind.Section, UITheme.TextMuted);

    // Baris label kiri + nilai kanan; kembalian = penampung nilai kanan, valueColor = warna nilainya.
    public StringBuilder AddRow(string label, Color valueColor)
    {
        Add(LineKind.Row, valueColor).Append(label);
        return _right[_count - 1];
    }

    // Baris penutup kecil dengan jarak lega di atasnya (mis. status "READY TO CRAFT").
    public StringBuilder AddFooter(Color color) => Add(LineKind.Footer, color);

    // Teks kanan baris terakhir (untuk judul/sub-judul yang punya nilai di kanan).
    public StringBuilder RightOfLast() => _right[_count - 1];

    // Ukuran kartu (pixel) termasuk padding; lebar minimal minWidth.
    public Point Measure(SpriteFont titleFont, SpriteFont font, int minWidth)
    {
        var width = 0f;
        var height = 0f;
        for ( var lineIndex = 0; lineIndex < _count; lineIndex++ )
        {
            var kind = _kinds[lineIndex];
            var lineFont = kind == LineKind.Title ? titleFont : font;
            var lineWidth = lineFont.MeasureString(_left[lineIndex]).X;
            if ( _right[lineIndex].Length > 0 )
            {
                lineWidth += ColumnGapPx + font.MeasureString(_right[lineIndex]).X;
            }

            width = MathF.Max(width, lineWidth);
            height += GapBefore(lineIndex) + LineHeight(kind, titleFont, font);
        }

        var boxWidth = Math.Max(minWidth, ( int )MathF.Ceiling(width) + ( PaddingPx * 2 ));
        return new Point(boxWidth, ( int )MathF.Ceiling(height) + ( PaddingPx * 2 ) + AccentHeightPx);
    }

    // Menggambar kartu di bounds (pakai ukuran dari Measure). Harus di antara spriteBatch.Begin dan End.
    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont titleFont, SpriteFont font, Rectangle bounds)
    {
        // Latar padat + garis tepi tipis + garis putih di atas.
        spriteBatch.Draw(pixelTexture, bounds, Background);
        spriteBatch.Draw(pixelTexture, new Rectangle(bounds.X, bounds.Bottom - 1, bounds.Width, 1), Border);
        spriteBatch.Draw(pixelTexture, new Rectangle(bounds.X, bounds.Y, 1, bounds.Height), Border);
        spriteBatch.Draw(pixelTexture, new Rectangle(bounds.Right - 1, bounds.Y, 1, bounds.Height), Border);
        spriteBatch.Draw(pixelTexture, new Rectangle(bounds.X, bounds.Y, bounds.Width, AccentHeightPx), UITheme.TextActive * 0.85f);

        var left = bounds.X + PaddingPx;
        var right = bounds.Right - PaddingPx;
        var cursorY = ( float )( bounds.Y + AccentHeightPx + PaddingPx );
        for ( var lineIndex = 0; lineIndex < _count; lineIndex++ )
        {
            var kind = _kinds[lineIndex];
            cursorY += GapBefore(lineIndex);
            if ( kind == LineKind.Divider )
            {
                spriteBatch.Draw(pixelTexture, new Rectangle(left, ( int )cursorY, right - left, 1), _colors[lineIndex]);
                cursorY += 1;
                continue;
            }

            var lineFont = kind == LineKind.Title ? titleFont : font;
            var leftColor = kind == LineKind.Row ? LabelColor : _colors[lineIndex];
            spriteBatch.DrawString(lineFont, _left[lineIndex], new Vector2(left, MathF.Round(cursorY)), leftColor);
            if ( _right[lineIndex].Length > 0 )
            {
                // Nilai kanan sejajar bawah dengan teks kiri (judul memakai font lebih besar).
                var valueWidth = font.MeasureString(_right[lineIndex]).X;
                var valueTop = cursorY + ( lineFont.LineSpacing - font.LineSpacing );
                var valueColor = kind == LineKind.Row ? _colors[lineIndex] : UITheme.TextMuted;
                spriteBatch.DrawString(font, _right[lineIndex], new Vector2(MathF.Round(right - valueWidth), MathF.Round(valueTop)), valueColor);
            }

            cursorY += lineFont.LineSpacing;
        }
    }

    private StringBuilder Add(LineKind kind, Color color)
    {
        // Baris di atas batas menimpa baris terakhir (tidak terjadi dengan data sekarang).
        var lineIndex = Math.Min(_count, MaxLines - 1);
        _count = lineIndex + 1;
        _kinds[lineIndex] = kind;
        _colors[lineIndex] = color;
        _right[lineIndex].Clear();
        return _left[lineIndex].Clear();
    }

    private float GapBefore(int lineIndex)
    {
        if ( lineIndex == 0 )
        {
            return 0f;
        }

        var kind = _kinds[lineIndex];
        if ( kind is LineKind.Divider or LineKind.Section or LineKind.Footer || _kinds[lineIndex - 1] is LineKind.Divider )
        {
            return SectionGapPx;
        }

        return kind == LineKind.Subtitle ? SubtitleGapPx : RowGapPx;
    }

    private static float LineHeight(LineKind kind, SpriteFont titleFont, SpriteFont font) => kind switch
    {
        LineKind.Divider => 1f,
        LineKind.Title => titleFont.LineSpacing,
        _ => font.LineSpacing
    };
}

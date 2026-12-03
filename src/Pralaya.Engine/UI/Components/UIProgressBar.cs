using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Bar progress minimalis: label kecil huruf besar di kiri dan angka di kanan pada satu baris,
 * lalu bar tipis selebar komponen di bawahnya (lintasan putih samar + isian putih).
 * Dipakai HUD untuk HP/FOOD/WATER/STAMINA dan progress aksi. Label dan angka berupa StringBuilder
 * milik pemanggil, jadi teks yang berubah tiap frame tidak membuat string baru.
 *
 * Alasan pemisahan & `static class`: komponen reusable untuk berbagai indikator status dan progress aksi di HUD
 * tanpa menyimpan state sendiri (nilai rasio dan buffer teks dimiliki pemanggil).
 *
 * Konteks: dipanggil di tahap `Draw()` oleh `HudRenderer` (untuk panel vitals di kiri atas dan bar aksi di tengah bawah)
 * di dalam blok `spriteBatch.Begin`/`End`.
 *
 * Contoh: untuk HP 75%, pemanggil mengisi `label = "HP"`, `value = "75"`, `width = 180`, `ratio = 0.75f`,
 * sehingga bar bawah terisi sepanjang `180 * 0.75 = 135 px`. Jika `ratio < 0.25f`, `isEmphasized = true`
 * membuat label "HP" ikut menyala putih penuh sebagai peringatan.
 */
public static class UIProgressBar
{
    // Tebal bar dan jarak teks ke bar (pixel).
    public const int BarHeightPx = 3;
    public const int LabelGapPx = 5;

    private static readonly Color TrackColor = Color.White * 0.15f;

    // Tinggi total komponen (pixel) = satu baris teks + jarak + bar.
    public static int Height(SpriteFont font) => font.LineSpacing + LabelGapPx + BarHeightPx;

    /**
     * Menggambar komponen dengan pojok kiri atas di position dan lebar width. ratio 0..1 = panjang isian.
     * Parameter `label` dan `value` memakai `StringBuilder` dari pemanggil agar angka yang berubah tiap frame tidak memicu alokasi string;
     * `isEmphasized` = label ikut putih penuh (mis. nilai rendah sebagai peringatan); jika tidak, label putih redup.
     * Harus dipanggil di antara spriteBatch.Begin dan End.
     */
    public static void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        StringBuilder label,
        StringBuilder value,
        Vector2 position,
        int width,
        float ratio,
        bool isEmphasized = false)
    {
        var left = ( int )MathF.Round(position.X);
        var top = ( int )MathF.Round(position.Y);
        spriteBatch.DrawString(font, label, new Vector2(left, top), isEmphasized ? UITheme.TextActive : UITheme.TextMuted);
        var valueWidth = font.MeasureString(value).X;
        spriteBatch.DrawString(font, value, new Vector2(MathF.Round(left + width - valueWidth), top), UITheme.TextActive);

        var barTop = top + font.LineSpacing + LabelGapPx;
        spriteBatch.Draw(pixelTexture, new Rectangle(left, barTop, width, BarHeightPx), TrackColor);
        spriteBatch.Draw(pixelTexture, new Rectangle(left, barTop, ( int )MathF.Round(width * Math.Clamp(ratio, 0f, 1f)), BarHeightPx), UITheme.TextActive);
    }
}

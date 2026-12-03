using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Pemilih nilai berputar: "<   NILAI   >". Panah kiri/kanan bisa diklik; setengah kiri kotak = mundur,
 * setengah kanan = maju (lihat SideAt). Panah yang ditunjuk mouse menjadi putih, dan kedua panah
 * bergeser sedikit keluar saat baris disorot agar terasa "hidup".
 */
public static class UIOptionSelector
{
    private const string LeftArrow = "<";
    private const string RightArrow = ">";

    // Sisi yang ditunjuk titik pointerX: -1 untuk setengah kiri, +1 untuk setengah kanan.
    public static int SideAt(Rectangle bounds, int pointerX) => pointerX < bounds.Center.X ? -1 : 1;

    /**
     * Menggambar pemilih di dalam bounds. hoveredSide: -1/+1 untuk panah yang ditunjuk mouse, 0 jika tidak ada.
     * Harus dipanggil di antara spriteBatch.Begin dan End.
     */
    public static void Draw(SpriteBatch spriteBatch, SpriteFont font, Rectangle bounds, string value, float emphasis, int hoveredSide)
    {
        var textTop = bounds.Y + ( ( bounds.Height - font.LineSpacing ) * 0.5f );
        // Panah bergeser keluar maksimal 4 pixel saat baris disorot.
        var nudge = 4f * emphasis;

        var leftColor = hoveredSide < 0 ? UITheme.TextActive : Color.Lerp(UITheme.TextMuted * 0.6f, UITheme.TextMuted, emphasis);
        var rightColor = hoveredSide > 0 ? UITheme.TextActive : Color.Lerp(UITheme.TextMuted * 0.6f, UITheme.TextMuted, emphasis);
        spriteBatch.DrawString(font, LeftArrow, new Vector2(MathF.Round(bounds.X - nudge), MathF.Round(textTop)), leftColor);
        var rightWidth = font.MeasureString(RightArrow).X;
        spriteBatch.DrawString(font, RightArrow, new Vector2(MathF.Round(bounds.Right - rightWidth + nudge), MathF.Round(textTop)), rightColor);

        // Nilai di tengah kotak, putih redup -> putih penuh mengikuti sorotan.
        UITheme.DrawCenteredText(spriteBatch, font, value, bounds.Center.X, textTop, Color.Lerp(UITheme.TextMuted, UITheme.TextActive, emphasis));
    }
}

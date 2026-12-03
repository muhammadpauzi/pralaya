using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Pemilih nilai berputar: "<   NILAI   >". Panah kiri/kanan bisa diklik; setengah kiri kotak = mundur,
 * setengah kanan = maju (lihat SideAt). Panah yang ditunjuk mouse menjadi putih, dan kedua panah
 * bergeser sedikit keluar saat baris disorot agar terasa "hidup".
 *
 * Alasan pemisahan & `static class`: komponen reusable untuk `UISettingRow` maupun pemilih sumber di `InventoryScreen`.
 * Dibuat stateless agar nilai opsi yang sebenarnya tetap dikelola oleh `Pralaya.Core` atau layar pemanggil.
 *
 * Konteks: `SideAt()` dipanggil di fase `Update()` (mis. `SettingsScreen` / `InventoryScreen`) saat klik mouse terjadi
 * untuk menentukan arah geser (-1 atau +1); `Draw()` dipanggil di fase render di dalam `spriteBatch.Begin`/`End`.
 *
 * Contoh: jika kotak kontrol berada di X=700..960 (`Center.X = 830`), klik di X=740 menghasilkan `SideAt = -1` (mundur),
 * dan saat `emphasis = 1.0`, tanda `<` dan `>` masing-masing bergeser 4 px ke luar agar terlihat responsif.
 */
public static class UIOptionSelector
{
    private const string LeftArrow = "<";
    private const string RightArrow = ">";

    // Sisi yang ditunjuk titik pointerX: -1 untuk setengah kiri, +1 untuk setengah kanan.
    public static int SideAt(Rectangle bounds, int pointerX) => pointerX < bounds.Center.X ? -1 : 1;

    /**
     * Menggambar pemilih di dalam bounds. Parameter `value` adalah teks opsi saat ini dari luar,
     * `emphasis` (0..1) mengatur sorotan baris dan jarak geser panah, dan `hoveredSide` (-1/+1 untuk panah yang ditunjuk mouse, 0 jika tidak ada).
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

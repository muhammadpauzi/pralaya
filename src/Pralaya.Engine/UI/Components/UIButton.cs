using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Komponen tombol gaya "simple": hanya teks huruf besar tebal di tengah kotak, tanpa latar atau bingkai.
 * Tombol aktif/di-hover berteks putih penuh, tombol lain putih transparan (redup).
 * Perpindahan warna dianimasikan lewat hoverAmount 0..1 (dari UIHoverAnimator) agar halus.
 * Komponen ini hanya menggambar; posisi (bounds) dan status terpilih ditentukan oleh pemanggil.
 *
 * Alasan pemisahan & `static class`: tanggung jawab menggambar satu tombol dipisah dari tata letak daftar (`MenuButtonList`)
 * agar komponen ini reusable untuk tombol tunggal (mis. tombol APPLY di `SettingsScreen`) maupun daftar tombol
 * tanpa menyimpan state internal.
 *
 * Konteks: dipanggil di tahap `Draw()` oleh `MenuButtonList.Draw()` atau langsung oleh layar seperti `SettingsScreen`
 * untuk tombol aksi tunggal di dalam blok `spriteBatch.Begin`/`End`.
 *
 * Contoh: `UIButton.Draw(spriteBatch, font, "APPLY", new Rectangle(490, 600, 300, 44), 0.75f)` menggambar teks
 * "APPLY" tepat di tengah kotak (X=640, Y=600 + sisa tinggi/2) dengan warna 75% menuju putih penuh.
 */
public static class UIButton
{
    // Ukuran bawaan tombol menu (pixel). Kotak ini juga area klik mouse, jadi dibuat lebih lebar dari teksnya.
    public const int DefaultWidth = 300;
    public static readonly int DefaultHeight = UISizes.Height(UISize.Medium);

    /**
     * Menggambar satu tombol di dalam kotak bounds. Harus dipanggil di antara spriteBatch.Begin dan End.
     * Label digambar apa adanya, jadi tulis label dalam huruf besar (mis. "START NEW GAME").
     * Parameter `bounds` dan `hoverAmount` dikirim dari luar agar pemanggil bebas mengatur tata letak dan sumber animasi.
     */
    public static void Draw(SpriteBatch spriteBatch, SpriteFont font, string label, Rectangle bounds, float hoverAmount)
    {
        // Teks dipusatkan horizontal dan vertikal: sisi atas tombol + (tinggi tombol - tinggi baris font) / 2.
        UITheme.DrawCenteredText(
            spriteBatch,
            font,
            label,
            bounds.X + ( bounds.Width * 0.5f ),
            bounds.Y + ( ( bounds.Height - font.LineSpacing ) * 0.5f ),
            Color.Lerp(UITheme.TextMuted, UITheme.TextActive, hoverAmount)
        );
    }
}

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Saklar ON/OFF berbentuk pil: bingkai putih tipis, isi putih yang memudar masuk saat ON,
 * dan bulatan (knob) yang meluncur dari kiri (OFF) ke kanan (ON).
 * onAmount 0..1 dikirim dari animator sehingga perpindahannya halus, bukan langsung lompat.
 *
 * Alasan pemisahan & `sealed class`: komponen reusable untuk kontrol biner; dibuat non-static karena
 * perlu menyimpan cache 3 tekstur GPU (`_fillTexture`, `_borderTexture`, `_knobTexture`) agar dibuat sekali saja.
 *
 * Konteks: dipegang oleh `UISettingRow` untuk baris `SettingsRowKind.Toggle` (seperti SHOW FPS atau VSYNC).
 * Dipanggil di tahap `Draw()` di dalam `spriteBatch.Begin`/`End`, menerima `onAmount` hasil animasi dari `UIHoverAnimator`.
 *
 * Contoh: pada saklar berukuran 44x22 px di `position = (922, 210)`, saat `onAmount = 0f` (OFF), knob berada di kiri
 * (`knobX = 926`) dengan bingkai redup; saat `onAmount = 1f` (ON), latar terisi putih penuh dan knob bergeser ke kanan (`knobX = 948`).
 */
public sealed class UIToggle
{
    // Ukuran saklar (pixel). Jari-jari = setengah tinggi supaya ujungnya bulat penuh seperti pil.
    public const int Width = 44;
    public const int Height = 22;
    private const int KnobSize = 14;
    private const int KnobInsetPx = 4;

    // Tekstur dibuat sekali saat pertama digambar (butuh GraphicsDevice) lalu dipakai ulang.
    private Texture2D? _fillTexture;
    private Texture2D? _borderTexture;
    private Texture2D? _knobTexture;

    /**
     * Menggambar saklar dengan pojok kiri atas di `position` (ukuran saklar tetap `Width` x `Height`).
     * Parameter `onAmount` (0..1) dikirim dari animator luar agar komponen ini tidak terikat pada satu jenis timer.
     * Harus dipanggil di antara spriteBatch.Begin dan End.
     */
    public void Draw(SpriteBatch spriteBatch, Point position, float onAmount)
    {
        EnsureTextures(spriteBatch.GraphicsDevice);
        var bounds = new Rectangle(position.X, position.Y, Width, Height);

        // Isi putih memudar sesuai onAmount, bingkai selalu ada.
        spriteBatch.Draw(_fillTexture, bounds, Color.White * onAmount);
        spriteBatch.Draw(_borderTexture, bounds, Color.White);

        // Knob bergeser dari kiri ke kanan; warnanya putih redup saat OFF dan gelap di atas isi putih saat ON.
        var knobLeft = bounds.X + KnobInsetPx;
        var knobRight = bounds.Right - KnobInsetPx - KnobSize;
        var knobX = ( int )MathF.Round(MathHelper.Lerp(knobLeft, knobRight, onAmount));
        var knobY = bounds.Y + ( ( Height - KnobSize ) / 2 );
        spriteBatch.Draw(
            _knobTexture,
            new Rectangle(knobX, knobY, KnobSize, KnobSize),
            Color.Lerp(UITheme.SolidMuted, Color.Black, onAmount)
        );
    }

    private void EnsureTextures(GraphicsDevice graphicsDevice)
    {
        if ( _knobTexture is not null )
        {
            return;
        }

        const float radius = Height * 0.5f;
        _fillTexture = UITextures.CreateRoundedGradient(graphicsDevice, Width, Height, radius, Color.White, Color.White);
        _borderTexture = UITextures.CreateRoundedBorder(graphicsDevice, Width, Height, radius, 1.5f, UITheme.TextMuted);
        // Knob putih polos agar bisa diwarnai bebas lewat parameter warna SpriteBatch.Draw.
        _knobTexture = UITextures.CreateRoundedGradient(graphicsDevice, KnobSize, KnobSize, KnobSize * 0.5f, Color.White, Color.White);
    }
}

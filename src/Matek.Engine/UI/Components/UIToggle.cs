using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Saklar ON/OFF berbentuk pil: bingkai emas, isi gradasi emas yang memudar masuk saat ON,
 * dan bulatan (knob) yang meluncur dari kiri (OFF) ke kanan (ON).
 * onAmount 0..1 dikirim dari animator sehingga perpindahannya halus, bukan langsung lompat.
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

    // Menggambar saklar dengan pojok kiri atas di position. Harus dipanggil di antara spriteBatch.Begin dan End.
    public void Draw(SpriteBatch spriteBatch, Point position, float onAmount)
    {
        EnsureTextures(spriteBatch.GraphicsDevice);
        var bounds = new Rectangle(position.X, position.Y, Width, Height);

        // Isi emas memudar sesuai onAmount, bingkai selalu ada.
        spriteBatch.Draw(_fillTexture, bounds, Color.White * onAmount);
        spriteBatch.Draw(_borderTexture, bounds, Color.White);

        // Knob bergeser dari kiri ke kanan; warnanya emas redup saat OFF dan gelap di atas isi emas saat ON.
        var knobLeft = bounds.X + KnobInsetPx;
        var knobRight = bounds.Right - KnobInsetPx - KnobSize;
        var knobX = ( int )MathF.Round(MathHelper.Lerp(knobLeft, knobRight, onAmount));
        var knobY = bounds.Y + ( ( Height - KnobSize ) / 2 );
        spriteBatch.Draw(
            _knobTexture,
            new Rectangle(knobX, knobY, KnobSize, KnobSize),
            Color.Lerp(UITheme.GoldMuted, UITheme.TextOnGold, onAmount)
        );
    }

    private void EnsureTextures(GraphicsDevice graphicsDevice)
    {
        if ( _knobTexture is not null )
        {
            return;
        }

        const float radius = Height * 0.5f;
        _fillTexture = UITextures.CreateRoundedGradient(graphicsDevice, Width, Height, radius, UITheme.GoldLight, UITheme.GoldDark);
        _borderTexture = UITextures.CreateRoundedBorder(graphicsDevice, Width, Height, radius, 1.5f, UITheme.GoldMuted);
        // Knob putih polos agar bisa diwarnai bebas lewat parameter warna SpriteBatch.Draw.
        _knobTexture = UITextures.CreateRoundedGradient(graphicsDevice, KnobSize, KnobSize, KnobSize * 0.5f, Color.White, Color.White);
    }
}

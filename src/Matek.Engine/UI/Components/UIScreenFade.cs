using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Efek transisi antar layar: kotak hitam seluas layar yang memudar dari pekat ke bening sesaat
 * setelah layar berganti, sehingga perpindahan layar terasa halus, bukan "klik langsung ganti".
 */
public sealed class UIScreenFade
{
    // Lama pemudaran (detik): cukup singkat agar menu tetap terasa cepat.
    private const float DurationSeconds = 0.35f;

    private float _startedAtSeconds = float.NegativeInfinity;

    // Memulai pemudaran dari awal; dipanggil tepat saat layar aktif berganti.
    public void Restart(float totalSeconds) => _startedAtSeconds = totalSeconds;

    // Menggambar kotak hitam yang makin bening; setelah selesai tidak menggambar apa pun. Dipanggil paling akhir.
    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, Viewport viewport, float totalSeconds)
    {
        var progress = ( totalSeconds - _startedAtSeconds ) / DurationSeconds;
        if ( progress >= 1f )
        {
            return;
        }

        // Kuadrat membuat awal pemudaran lebih lambat dan akhirnya cepat (easing keluar yang terasa alami).
        var opacity = 1f - ( progress * progress );
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * opacity);
        spriteBatch.End();
    }
}

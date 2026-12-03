using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.UI.Components;

/**
 * Efek transisi antar layar: kotak hitam seluas layar yang memudar dari pekat ke bening sesaat
 * setelah layar berganti, sehingga perpindahan layar terasa halus, bukan "klik langsung ganti".
 *
 * Alasan pemisahan & `sealed class`: logika transisi dipisah agar bisa dipakai ulang di berbagai perpindahan layar
 * (mis. Splash -> MainMenu -> Gameplay) dan bukan `static` karena perlu menyimpan waktu mulai (`_startedAtSeconds`).
 *
 * Konteks: dipegang oleh `SurvivalGame`. `Restart(totalSeconds)` dipanggil tepat saat layar aktif berubah,
 * dan `Draw()` dipanggil paling akhir setelah seluruh layar dan HUD selesai digambar agar menutupi seluruh viewport.
 *
 * Contoh: jika `Restart(10.0f)` dipanggil, pada detik `10.175f` (`progress = 0.5`), `opacity = 1 - 0.25 = 0.75`
 * sehingga layar tertutup hitam 75%; pada detik `10.35f` ke atas (`progress >= 1.0`), `Draw()` langsung return.
 */
public sealed class UIScreenFade
{
    // Lama pemudaran (detik): cukup singkat agar menu tetap terasa cepat.
    private const float DurationSeconds = 0.35f;

    private float _startedAtSeconds = float.NegativeInfinity;

    // Memulai pemudaran dari awal; dipanggil tepat saat layar aktif berganti.
    public void Restart(float totalSeconds) => _startedAtSeconds = totalSeconds;

    /**
     * Menggambar kotak hitam yang makin bening; setelah selesai tidak menggambar apa pun. Dipanggil paling akhir.
     * Memanggil `spriteBatch.Begin`/`End` sendiri agar selalu menjadi lapisan paling atas di atas seluruh UI/dunia 3D.
     */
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

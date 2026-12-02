using System.Text;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Hud;

/**
 * Penghitung FPS (frame per detik) di pojok kanan atas, aktif jika pengaturan SHOW FPS menyala.
 * Cara hitung: jumlah frame yang digambar dibagi waktu yang berlalu, diperbarui tiap 0.5 detik
 * agar angkanya tidak berkedip terlalu cepat untuk dibaca.
 */
public sealed class FpsCounter
{
    private const float SampleSeconds = 0.5f;
    private const int MarginPx = 12;

    // Penampung teks "60 FPS" yang dipakai ulang agar tidak membuat string baru tiap frame.
    private readonly StringBuilder _buffer = new(12);
    private int _framesInSample;
    private float _sampleStartSeconds = -1f;
    private float _lastDrawSeconds = -1f;

    // Menghitung satu frame lalu menggambar angka FPS terakhir. Memulai dan mengakhiri batch sendiri.
    public void Draw(SpriteBatch spriteBatch, SpriteFont font, Viewport viewport, float totalSeconds)
    {
        // Mulai hitungan baru jika ini frame pertama atau penghitung baru dinyalakan lagi (jeda > 1 detik sejak gambar terakhir).
        if ( _sampleStartSeconds < 0f || totalSeconds - _lastDrawSeconds > 1f )
        {
            _sampleStartSeconds = totalSeconds;
            _framesInSample = 0;
            _buffer.Clear();
        }

        _lastDrawSeconds = totalSeconds;
        _framesInSample++;

        var elapsed = totalSeconds - _sampleStartSeconds;
        if ( elapsed >= SampleSeconds )
        {
            _buffer.Clear();
            _buffer.Append(( int )MathF.Round(_framesInSample / elapsed)).Append(" FPS");
            _framesInSample = 0;
            _sampleStartSeconds = totalSeconds;
        }

        if ( _buffer.Length == 0 )
        {
            return;
        }

        var position = new Vector2(MathF.Round(viewport.Width - MarginPx - font.MeasureString(_buffer).X), MarginPx);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
        spriteBatch.DrawString(font, _buffer, position, UITheme.TextMuted);
        spriteBatch.End();
    }
}

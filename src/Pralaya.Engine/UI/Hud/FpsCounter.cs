using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Hud;

/**
 * Penghitung FPS (frame per detik) di pojok kanan atas, aktif jika pengaturan SHOW FPS menyala.
 * Dipisah dari HudRenderer karena FPS counter tampil global di semua layar (termasuk Main Menu & Settings),
 * sedangkan HudRenderer hanya digambar saat berada di dunia gameplay. Dibuat "sealed" karena tidak untuk diwarisi.
 *
 * Konteks: dipegang oleh `SurvivalGame` dan dipanggil di akhir `Draw()` (sebelum `UIScreenFade`) hanya ketika
 * `GameSettings.ShowFps` bernilai `true`, memakai `UISmallFont`.
 *
 * Cara hitung: jumlah frame yang digambar dibagi waktu yang berlalu, diperbarui tiap 0.5 detik
 * agar angkanya tidak berkedip terlalu cepat untuk dibaca.
 *
 * Contoh: jika dalam selang waktu `elapsed = 0.502` detik tercatat `_framesInSample = 30`, buffer diisi `"60 FPS"`
 * lalu digambar 12 px dari tepi kanan dan atas layar (mis. X=1225, Y=12 pada viewport 1280x720).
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

    /**
     * Menghitung satu frame lalu menggambar angka FPS terakhir. Memulai dan mengakhiri batch sendiri.
     * Parameter:
     * - spriteBatch, font, viewport: dikirim dari SurvivalGame agar kelas ini tidak perlu menyimpan referensi aset sendiri.
     * - totalSeconds: waktu berjalan game dalam detik untuk mengukur jendela sampel 0.5 detik tanpa alokasi stopwatch baru.
     */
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

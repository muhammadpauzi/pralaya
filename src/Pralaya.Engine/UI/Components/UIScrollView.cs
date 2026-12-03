using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Area yang bisa di-scroll: isi yang lebih tinggi dari kotaknya digeser naik/turun dengan halus (easing),
 * dan bagian di luar kotak dipotong memakai "scissor rectangle" kartu grafis (pixel di luar kotak tidak digambar).
 * Juga menggambar scrollbar tipis dan bayangan pudar di tepi atas/bawah saat masih ada isi tersembunyi.
 * Koordinat "content" = posisi di dalam isi (0 = paling atas isi); koordinat "screen" = posisi di layar.
 *
 * Alasan pemisahan & `sealed class`: membungkus detail teknis GPU scissor clipping, konversi koordinat, dan easing scroll
 * menjadi satu komponen reusable agar layar seperti `SettingsScreen` tetap ringkas dan tidak mengurus `RasterizerState`.
 *
 * Konteks: dipakai oleh `SettingsScreen` (dan layar daftar panjang lainnya). Di `Update()` dipanggil `Layout()`,
 * `ScrollByWheel()` / `EnsureVisible()`, dan `ScreenToContentY()` untuk hit-test mouse; di `Draw()` pemanggil
 * membungkus isi dengan `BeginClip()`..`EndClip()`, lalu menggambar `DrawOverlay()` di batch biasa.
 *
 * Contoh: jika kotak scroll di layar memiliki tinggi 400 px (`Bounds.Y = 160`) dan isi tingginya 900 px (`MaxOffset = 500`),
 * saat `_offset = 120`, baris di `contentY = 200` akan digambar di layar pada Y = `160 + 200 - 120 = 240`.
 */
public sealed class UIScrollView
{
    // Jarak geser per 1 notch roda mouse (pixel) dan kecepatan easing geser.
    private const float WheelStepPx = 60f;
    private const float ScrollSpeed = 14f;
    // Tinggi bayangan pudar di tepi (pixel) dan jumlah strip pembentuk gradasinya.
    private const int EdgeFadeHeightPx = 18;
    private const int EdgeFadeStrips = 6;

    /**
     * RasterizerState dengan ScissorTestEnable = true membuat GPU membuang pixel di luar ScissorRectangle.
     * Dibuat sekali (static) karena objek state GPU tidak boleh dibuat ulang tiap frame.
     */
    private static readonly RasterizerState ClipRasterizer = new() { ScissorTestEnable = true, CullMode = CullMode.None };

    private float _offset;
    private float _targetOffset;
    private float _lastSeconds = -1f;

    // Kotak area scroll di layar (pixel).
    public Rectangle Bounds { get; private set; }
    // Tinggi total isi (pixel).
    public float ContentHeight { get; private set; }
    // Jarak geser saat ini (0 = paling atas).
    public float Offset => _offset;
    // Jarak geser terjauh; 0 jika isi muat tanpa scroll.
    public float MaxOffset => MathF.Max(0f, ContentHeight - Bounds.Height);

    /**
     * Mengatur kotak dan tinggi isi; dipanggil tiap frame karena ukuran jendela bisa berubah.
     * Parameter `bounds` dan `contentHeight` dikirim dari luar agar komponen tidak terikat pada jenis isi tertentu.
     */
    public void Layout(Rectangle bounds, float contentHeight)
    {
        Bounds = bounds;
        ContentHeight = contentHeight;
        _targetOffset = Math.Clamp(_targetOffset, 0f, MaxOffset);
        _offset = Math.Clamp(_offset, 0f, MaxOffset);
    }

    // Kembali ke paling atas tanpa animasi (misalnya saat berganti tab).
    public void ResetToTop()
    {
        _offset = 0f;
        _targetOffset = 0f;
    }

    // Menggeser dari roda mouse; nilai positif (roda ke atas) menggeser isi ke atas (melihat bagian atas).
    public void ScrollByWheel(int wheelDelta) =>
        _targetOffset = Math.Clamp(_targetOffset - ( wheelDelta / 120f * WheelStepPx ), 0f, MaxOffset);

    /**
     * Memastikan rentang isi [top, bottom] terlihat: jika di atas area, geser ke atas; jika di bawah, geser ke bawah.
     * Dipakai saat navigasi keyboard/gamepad agar baris terpilih tidak tersembunyi.
     */
    public void EnsureVisible(float contentTop, float contentBottom)
    {
        if ( contentTop < _targetOffset )
        {
            _targetOffset = contentTop;
        }
        else if ( contentBottom > _targetOffset + Bounds.Height )
        {
            _targetOffset = contentBottom - Bounds.Height;
        }

        _targetOffset = Math.Clamp(_targetOffset, 0f, MaxOffset);
    }

    // Menggerakkan jarak geser menuju tujuan dengan easing eksponensial (laju sama di semua FPS).
    public void Animate(float totalSeconds)
    {
        var stepSeconds = _lastSeconds < 0f ? 0f : Math.Clamp(totalSeconds - _lastSeconds, 0f, 0.1f);
        _lastSeconds = totalSeconds;
        _offset += ( _targetOffset - _offset ) * ( 1f - MathF.Exp(-ScrollSpeed * stepSeconds) );
    }

    // Mengubah posisi Y di dalam isi menjadi posisi Y di layar (dibulatkan agar teks tetap tajam).
    public int ContentToScreenY(float contentY) => ( int )MathF.Round(Bounds.Y + contentY - _offset);

    // Mengubah posisi Y layar (mis. mouse) menjadi posisi Y di dalam isi.
    public float ScreenToContentY(int screenY) => screenY - Bounds.Y + _offset;

    /**
     * Memulai batch gambar yang terpotong di dalam Bounds. Semua yang digambar sampai EndClip hanya tampak di dalam kotak.
     * Scissor dipotong lagi ke ukuran layar karena kotak di luar layar tidak sah bagi kartu grafis.
     */
    public void BeginClip(SpriteBatch spriteBatch)
    {
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, ClipRasterizer);
        var graphicsDevice = spriteBatch.GraphicsDevice;
        graphicsDevice.ScissorRectangle = Rectangle.Intersect(Bounds, graphicsDevice.Viewport.Bounds);
    }

    public static void EndClip(SpriteBatch spriteBatch) => spriteBatch.End();

    /**
     * Menggambar scrollbar dan bayangan tepi (di luar BeginClip/EndClip, di dalam batch biasa).
     * Dipisah dari BeginClip/EndClip karena scrollbar berada di luar kotak `Bounds` dan bayangan tepi harus
     * menimpa isi yang terpotong. Parameter `fadeColor` dikirim dari luar agar menyatu dengan warna latar layar.
     * Tidak menggambar apa pun jika isi muat tanpa scroll.
     */
    public void DrawOverlay(SpriteBatch spriteBatch, Texture2D pixelTexture, Color fadeColor)
    {
        var maxOffset = MaxOffset;
        if ( maxOffset <= 0.5f )
        {
            return;
        }

        // Bayangan pudar: strip-strip makin bening menjauhi tepi, hanya di sisi yang masih menyembunyikan isi.
        var stripHeight = EdgeFadeHeightPx / EdgeFadeStrips;
        for ( var stripIndex = 0; stripIndex < EdgeFadeStrips; stripIndex++ )
        {
            var opacity = 1f - ( stripIndex / ( float )EdgeFadeStrips );
            if ( _offset > 0.5f )
            {
                spriteBatch.Draw(pixelTexture, new Rectangle(Bounds.X, Bounds.Y + ( stripIndex * stripHeight ), Bounds.Width, stripHeight), fadeColor * opacity);
            }

            if ( _offset < maxOffset - 0.5f )
            {
                spriteBatch.Draw(pixelTexture, new Rectangle(Bounds.X, Bounds.Bottom - ( ( stripIndex + 1 ) * stripHeight ), Bounds.Width, stripHeight), fadeColor * opacity);
            }
        }

        // Scrollbar: jalur tipis di sisi kanan, dan pegangan yang tingginya sebanding dengan porsi isi yang terlihat.
        var trackX = Bounds.Right + 10;
        spriteBatch.Draw(pixelTexture, new Rectangle(trackX, Bounds.Y, 3, Bounds.Height), UITheme.LineSubtle);
        var thumbHeight = Math.Max(24, ( int )( Bounds.Height * ( Bounds.Height / ContentHeight ) ));
        var thumbY = Bounds.Y + ( int )( ( Bounds.Height - thumbHeight ) * ( _offset / maxOffset ) );
        spriteBatch.Draw(pixelTexture, new Rectangle(trackX, thumbY, 3, thumbHeight), UITheme.TextMuted);
    }
}

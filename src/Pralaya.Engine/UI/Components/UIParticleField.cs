using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Efek latar: butiran debu emas yang melayang pelan ke atas dan berkelip. Posisi tiap butir dihitung
 * langsung dari nomor urut dan waktu (rumus hash), jadi tidak ada daftar partikel yang harus disimpan
 * atau diperbarui, tidak ada memori baru per frame, dan hasilnya selalu sama untuk waktu yang sama.
 *
 * Alasan pemisahan & `static class`: dipisah sebagai komponen latar reusable (dipakai `MainMenuScreen`,
 * `PauseMenuScreen`, `SettingsScreen`) dan dibuat `static` karena tidak perlu menyimpan array partikel di memori.
 *
 * Konteks: dipanggil di tahap `Draw()` layar menu sebelum menggambar teks/tombol (di dalam `spriteBatch.Begin`/`End`)
 * menggunakan `pixelTexture` 1x1 putih yang diregangkan menjadi kotak 1..3 px berwarna `UITheme.GoldLight`.
 *
 * Contoh: pada `particleIndex = 0` dan `viewport = 1280x720`, `Hash01` menentukan posisi awal X, kecepatan naik
 * antara 8..30 px/detik, serta ukuran 1..3 px; seiring `totalSeconds` bertambah, Y bergerak naik dan berulang di bawah.
 */
public static class UIParticleField
{
    // Jumlah butiran; 48 cukup terasa hidup tanpa mengganggu teks menu.
    private const int ParticleCount = 48;

    /**
     * Hash bilangan bulat sederhana (varian Wang): mengubah nomor urut menjadi angka acak-tapi-tetap.
     * Dipakai agar tiap butir punya posisi awal, kecepatan, dan fase kedip sendiri tanpa memakai Random.
     */
    private static uint Hash(uint value)
    {
        value = ( value ^ 61u ) ^ ( value >> 16 );
        value *= 9u;
        value ^= value >> 4;
        value *= 0x27d4eb2du;
        value ^= value >> 15;
        return value;
    }

    // Hash dijadikan angka pecahan 0..1.
    private static float Hash01(uint value) => ( Hash(value) & 0xFFFFFF ) / ( float )0x1000000;

    /**
     * Menggambar semua butiran. Harus dipanggil di antara spriteBatch.Begin dan End.
     * Parameter `viewport` menentukan batas sebaran butiran sesuai ukuran layar saat ini;
     * `totalSeconds` menggerakkan animasi melayang & kedip; `opacity` opsional untuk meredupkan efek bila diperlukan.
     */
    public static void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, Viewport viewport, float totalSeconds, float opacity = 1f)
    {
        for ( uint particleIndex = 0; particleIndex < ParticleCount; particleIndex++ )
        {
            // Tiap butir: posisi X awal, kecepatan naik (px/detik), ukuran, dan fase kedip yang berbeda-beda.
            var startX = Hash01(particleIndex * 4u);
            var speed = 8f + ( Hash01(( particleIndex * 4u ) + 1u) * 22f );
            var size = 1f + MathF.Floor(Hash01(( particleIndex * 4u ) + 2u) * 2.99f);
            var phase = Hash01(( particleIndex * 4u ) + 3u) * MathF.Tau;

            // Y naik terus lalu berputar kembali dari bawah; Math.Abs + % menjaga hasil tetap 0..tinggi layar.
            var travelled = ( startX * viewport.Height ) + ( totalSeconds * speed );
            var positionY = viewport.Height - ( travelled % ( viewport.Height + 20f ) );
            // Goyangan X halus memakai sin supaya gerakannya melayang, bukan lurus kaku.
            var positionX = ( startX * viewport.Width ) + ( MathF.Sin(( totalSeconds * 0.4f ) + phase) * 14f );

            // Kedip: sin -1..1 diubah menjadi 0..1, dikecilkan agar butiran tetap halus (maks 35% kepekatan).
            var twinkle = 0.5f + ( 0.5f * MathF.Sin(( totalSeconds * 1.5f ) + phase) );
            var color = UITheme.GoldLight * ( 0.35f * twinkle * opacity );

            spriteBatch.Draw(
                pixelTexture,
                new Rectangle(( int )positionX, ( int )positionY, ( int )size, ( int )size),
                color
            );
        }
    }
}

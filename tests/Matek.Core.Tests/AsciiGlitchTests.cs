using System.Text;
using Matek.Core.UI;

namespace Matek.Core.Tests;

/**
 * Pengujian untuk AsciiGlitch, yaitu fitur efek teks "glitch" ala layar terminal
 * (mengacak huruf, membuka teks bertahap, baris noise, dan kedipan singkat).
 * Keacakannya dihitung dari angka seed tetap sehingga hasilnya selalu sama dan mudah diuji.
 * Semua fungsi menulis langsung ke StringBuilder milik pemanggil tanpa butuh layar atau GPU.
 */
public sealed class AsciiGlitchTests
{
    // Teks contoh yang dipakai bersama; sengaja ada spasi untuk menguji bahwa spasi tidak ikut diacak.
    private const string Source = "START NEW GAME";

    /**
     * Memastikan intensitas 0 membiarkan teks tetap utuh, sedangkan intensitas 1 mengganti
     * semua huruf dengan karakter acak sambil menjaga spasi dan panjang teks agar tata letak tidak bergeser.
     */
    [Fact]
    public void AppendGlitched_ZeroAmountKeepsTextAndFullAmountReplacesOnlyNonSpaces()
    {
        // Siapkan dua penampung teks terpisah untuk kondisi 0% dan 100% glitch.
        var untouched = new StringBuilder();
        var scrambled = new StringBuilder();

        // Jalankan dengan seed yang sama (42), hanya intensitas glitch yang dibedakan (0 dan 1).
        AsciiGlitch.AppendGlitched(untouched, Source, 0f, 42, AsciiGlitch.NoiseGlyphs);
        AsciiGlitch.AppendGlitched(scrambled, Source, 1f, 42, AsciiGlitch.NoiseGlyphs);

        // Intensitas 0 harus menghasilkan teks yang persis sama dengan teks asli.
        Assert.Equal(Source, untouched.ToString());
        // Panjang teks harus tetap sama supaya kolom di layar terminal tidak berantakan.
        Assert.Equal(Source.Length, scrambled.Length);

        // Periksa tiap huruf satu per satu: spasi tetap spasi, huruf lain harus berubah menjadi karakter noise.
        for (int charIndex = 0; charIndex < Source.Length; charIndex++)
        {
            if (Source[charIndex] == ' ')
            {
                // Spasi dipertahankan supaya pemisah antar kata tetap terlihat meski hurufnya teracak.
                Assert.Equal(' ', scrambled[charIndex]);
            }
            else
            {
                // Pastikan karakter hasil acakan berasal dari daftar karakter noise yang diizinkan.
                Assert.Contains(scrambled[charIndex], AsciiGlitch.NoiseGlyphs);
            }
        }
    }

    /**
     * Memastikan efek decode membuka huruf asli secara bertahap dari kiri ke kanan sesuai progres,
     * lalu menampilkan seluruh teks asli secara utuh saat progres mencapai 1.
     */
    [Fact]
    public void AppendDecoding_RevealsLeftToRightAndCompletesAtFullProgress()
    {
        // Siapkan penampung teks untuk kondisi setengah jalan (0.5) dan selesai (1.0).
        var halfway = new StringBuilder();
        var complete = new StringBuilder();

        // Progres 0.5 dari 14 karakter berarti 7 karakter pertama di sebelah kiri sudah terbuka.
        AsciiGlitch.AppendDecoding(halfway, Source, 0.5f, 7, AsciiGlitch.NoiseGlyphs);
        AsciiGlitch.AppendDecoding(complete, Source, 1f, 7, AsciiGlitch.NoiseGlyphs);

        /**
         * Ambil 7 karakter pertama dengan [..7] dan pastikan sudah sama persis dengan teks asli.
         * Sisa karakter di sebelah kanan masih berupa acakan sehingga tidak perlu dibandingkan persis.
         */
        Assert.Equal(Source[..7], halfway.ToString()[..7]);
        // Saat progres penuh, seluruh teks harus kembali asli tanpa sisa karakter acak.
        Assert.Equal(Source, complete.ToString());
    }

    /**
     * Memastikan baris noise selalu punya lebar sesuai permintaan, menghasilkan baris kosong
     * berisi spasi saat kepadatan 0, dan terisi penuh karakter acak saat kepadatan 1.
     */
    [Fact]
    public void AppendNoiseRow_HasRequestedWidthAndRespectsDensityBounds()
    {
        // Siapkan dua baris untuk menguji batas kepadatan paling rendah (0) dan paling tinggi (1).
        var emptyRow = new StringBuilder();
        var fullRow = new StringBuilder();

        // Buat baris selebar 80 kolom pada baris ke-3 di waktu 12.5 detik.
        AsciiGlitch.AppendNoiseRow(emptyRow, 80, 3, 12.5f, 0f);
        AsciiGlitch.AppendNoiseRow(fullRow, 80, 3, 12.5f, 1f);

        // Kepadatan 0 harus menghasilkan tepat 80 karakter spasi.
        Assert.Equal(new string(' ', 80), emptyRow.ToString());
        Assert.Equal(80, fullRow.Length);
        // Pastikan setiap karakter pada baris penuh merupakan karakter dari daftar NoiseGlyphs.
        Assert.All(fullRow.ToString(), glyph => Assert.Contains(glyph, AsciiGlitch.NoiseGlyphs));
    }

    /**
     * Memastikan kekuatan kedipan (burst) selalu berada di rentang 0 sampai 1 dan bernilai 0
     * di luar waktu kedipan (sekitar 0.22 detik awal tiap siklus 2.7 detik), diuji dari detik 0 sampai 60.
     */
    [Fact]
    public void BurstIntensity_IsZeroOutsideBurstWindowAndBoundedInside()
    {
        // Uji berulang setiap 0.01 detik selama 60 detik penuh (6000 titik waktu).
        for (float seconds = 0f; seconds < 60f; seconds += 0.01f)
        {
            // Hitung intensitas kedipan pada detik ini.
            float intensity = AsciiGlitch.BurstIntensity(seconds);
            // Cari posisi waktu di dalam satu siklus 2.7 detik menggunakan sisa pembagian (%).
            float timeInPeriod = seconds % 2.7f;

            // Intensitas tidak boleh kurang dari 0 atau lebih dari 1.
            Assert.InRange(intensity, 0f, 1f);

            /**
             * Beri sedikit jarak aman di sekitar batas siklus karena hitungan desimal komputer
             * kadang menghasilkan selisih sangat kecil. Di luar jendela kedipan, nilainya harus tepat 0.
             */
            if (timeInPeriod > 0.23f && timeInPeriod < 2.65f)
            {
                Assert.Equal(0f, intensity);
            }
        }
    }
}

using System.Text;
using Matek.Core.UI;

namespace Matek.Core.Tests;

/// <summary>
/// Unit test untuk <c>AsciiGlitch</c>: efek teks "glitch" terminal (acak, decode, hujan noise, burst).
/// Keacakan memakai hash dari seed (bukan <c>Random</c>), jadi hasilnya deterministik dan bisa dites.
/// Semua method menulis ke StringBuilder milik pemanggil (zero allocation), tanpa butuh GPU atau font.
/// </summary>
public sealed class AsciiGlitchTests
{
    // Teks contoh dipakai bersama oleh semua test; berisi spasi untuk menguji aturan "spasi tidak diganti".
    private const string Source = "START NEW GAME";

    // [Fact]: test tunggal tanpa parameter.
    /// <summary>
    /// Memastikan amount 0 menyalin teks apa adanya, dan amount 1 mengganti SEMUA karakter non-spasi
    /// dengan glyph noise sambil mempertahankan spasi dan panjang teks (agar layout tidak bergeser).
    /// </summary>
    [Fact]
    public void AppendGlitched_ZeroAmountKeepsTextAndFullAmountReplacesOnlyNonSpaces()
    {
        // Arrange: dua buffer terpisah untuk dua skenario ekstrem (0% dan 100% glitch).
        var untouched = new StringBuilder();
        var scrambled = new StringBuilder();

        // Act: seed 42 sama di kedua panggilan; yang dibedakan hanya amount (0f vs 1f).
        AsciiGlitch.AppendGlitched(untouched, Source, 0f, 42, AsciiGlitch.NoiseGlyphs);
        AsciiGlitch.AppendGlitched(scrambled, Source, 1f, 42, AsciiGlitch.NoiseGlyphs);

        // Assert: amount 0 harus identik dengan sumber.
        Assert.Equal(Source, untouched.ToString());
        // Panjang harus sama agar teks glitch menempati kolom terminal yang sama.
        Assert.Equal(Source.Length, scrambled.Length);
        // Cek per karakter: posisi spasi tetap spasi, sisanya harus glyph dari set noise.
        for (int charIndex = 0; charIndex < Source.Length; charIndex++)
        {
            if (Source[charIndex] == ' ')
            {
                // Spasi dipertahankan supaya batas kata tetap terbaca walau huruf teracak.
                Assert.Equal(' ', scrambled[charIndex]);
            }
            else
            {
                // Assert.Contains(char, string): string adalah koleksi char, jadi cek "glyph ini ada di NoiseGlyphs".
                Assert.Contains(scrambled[charIndex], AsciiGlitch.NoiseGlyphs);
            }
        }
    }

    /// <summary>
    /// Memastikan efek decode membuka huruf dari kiri ke kanan sesuai progress,
    /// dan pada progress 1 seluruh teks asli tampil lengkap.
    /// </summary>
    [Fact]
    public void AppendDecoding_RevealsLeftToRightAndCompletesAtFullProgress()
    {
        // Arrange: buffer untuk kondisi setengah jalan dan selesai.
        var halfway = new StringBuilder();
        var complete = new StringBuilder();

        // Act: progress 0.5 pada 14 karakter -> 7 karakter pertama sudah terbuka.
        AsciiGlitch.AppendDecoding(halfway, Source, 0.5f, 7, AsciiGlitch.NoiseGlyphs);
        AsciiGlitch.AppendDecoding(complete, Source, 1f, 7, AsciiGlitch.NoiseGlyphs);

        // Assert: range operator [..7] mengambil 7 karakter awal; bagian ini harus sudah sama dengan sumber.
        // Sisa kanan tidak dicek karena isinya noise acak (kecuali spasi).
        Assert.Equal(Source[..7], halfway.ToString()[..7]);
        // Progress penuh = teks asli utuh, tanpa satu pun glyph noise tersisa.
        Assert.Equal(Source, complete.ToString());
    }

    /// <summary>
    /// Memastikan baris noise selalu selebar yang diminta, density 0 menghasilkan baris kosong (spasi),
    /// dan density 1 mengisi setiap kolom dengan glyph noise.
    /// </summary>
    [Fact]
    public void AppendNoiseRow_HasRequestedWidthAndRespectsDensityBounds()
    {
        // Arrange: dua baris untuk batas bawah dan atas density.
        var emptyRow = new StringBuilder();
        var fullRow = new StringBuilder();

        // Act: lebar 80 kolom, baris ke-3, waktu 12.5 detik; hanya density yang berbeda (0f vs 1f).
        AsciiGlitch.AppendNoiseRow(emptyRow, 80, 3, 12.5f, 0f);
        AsciiGlitch.AppendNoiseRow(fullRow, 80, 3, 12.5f, 1f);

        // Assert: density 0 = 80 spasi persis (new string(' ', 80) membuat string berisi 80 spasi).
        Assert.Equal(new string(' ', 80), emptyRow.ToString());
        Assert.Equal(80, fullRow.Length);
        // Assert.All menjalankan lambda untuk tiap char; gagal bila ada satu saja yang bukan glyph noise.
        Assert.All(fullRow.ToString(), glyph => Assert.Contains(glyph, AsciiGlitch.NoiseGlyphs));
    }

    /// <summary>
    /// Memastikan intensitas burst selalu di rentang [0, 1] dan bernilai 0 di luar jendela burst
    /// (sekitar 0.22 detik pertama tiap periode 2.7 detik). Diuji dengan sapuan waktu 0-60 detik.
    /// </summary>
    [Fact]
    public void BurstIntensity_IsZeroOutsideBurstWindowAndBoundedInside()
    {
        // Tidak ada Arrange/Act/Assert terpisah: loop mengambil sampel tiap 0.01 detik (6000 sampel).
        for (float seconds = 0f; seconds < 60f; seconds += 0.01f)
        {
            // Act: hitung intensitas pada waktu ini.
            float intensity = AsciiGlitch.BurstIntensity(seconds);
            // Posisi waktu di dalam periode 2.7 detik (operator % = sisa bagi, juga berlaku untuk float).
            float timeInPeriod = seconds % 2.7f;

            // Assert.InRange(nilai, min, max) inklusif: intensitas tidak boleh negatif atau melebihi 1.
            Assert.InRange(intensity, 0f, 1f);
            // Batas periode diberi toleransi karena pembulatan float pada operator % vs pembagian
            // Jendela "pasti mati" dipersempit (0.23 s/d 2.65, bukan 0.22 s/d 2.7) agar sampel di dekat batas tidak gagal palsu.
            if (timeInPeriod > 0.23f && timeInPeriod < 2.65f)
            {
                // Di luar burst, intensitas harus tepat 0 (efek benar-benar mati, tidak ada kedip samar).
                Assert.Equal(0f, intensity);
            }
        }
    }
}

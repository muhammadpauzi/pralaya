// StringBuilder dari System.Text: semua efek menulis ke buffer milik pemanggil agar tidak ada alokasi.
using System.Text;

// File-scoped namespace: semua tipe di bawah masuk ke Matek.Core.UI.
namespace Matek.Core.UI;

/// <summary>
/// Efek glitch ASCII deterministik tanpa alokasi: karakter diacak memakai hash (bukan Random),
/// sehingga hasilnya stabil per seed, bisa di-test, dan aman dipanggil di Draw() setiap frame.
/// </summary>
/// <remarks>
/// Kenapa hash, bukan <see cref="Random"/>? Random menyimpan state yang berubah setiap dipanggil,
/// jadi urutan pemanggilan memengaruhi hasil dan efek akan "berkedip" acak tiap frame.
/// Hash adalah fungsi murni: input sama (seed, indeks karakter) selalu menghasilkan output sama.
/// Dengan mengganti seed secara berkala (mis. dari waktu), kita mengatur kapan efek berubah.
/// Kelas ini <c>static</c> dan tidak menyimpan state, jadi aman dipakai dari layar mana pun.
/// </remarks>
public static class AsciiGlitch
{
    /// <summary>Kumpulan karakter "noise" bergaya terminal untuk menggantikan huruf asli.</summary>
    public const string NoiseGlyphs = "#%&@$*+=?/<>01";
    /// <summary>Karakter blok bergradasi (terang, sedang, gelap) untuk glitch bergaya pita sinyal rusak.</summary>
    public const string BlockGlyphs = "░▒▓";

    /// <summary>Hash integer "lowbias32": murah dan sebarannya cukup acak untuk efek visual.</summary>
    /// <remarks>
    /// Pola xor-shift-multiply: <c>x ^= x &gt;&gt; n</c> mencampur bit atas ke bit bawah, lalu perkalian dengan
    /// konstanta ganjil besar menyebarkan bit bawah ke bit atas. Diulang beberapa kali, perubahan 1 bit input
    /// mengubah sekitar setengah bit output (avalanche effect). Konstanta 0x7feb352d dan 0x846ca68b
    /// ditemukan lewat pencarian komputer (oleh Chris Wellons) karena bias statistiknya rendah.
    /// Operasi uint otomatis wrap-around saat overflow (modulo 2^32), dan itu memang diinginkan di sini.
    /// </remarks>
    /// <param name="value">Nilai input apa pun.</param>
    /// <returns>Nilai 32-bit yang tampak acak namun selalu sama untuk input yang sama.</returns>
    public static uint Hash(uint value)
    {
        // Langkah 1: lipat 16 bit atas ke 16 bit bawah.
        value ^= value >> 16;
        // Langkah 2: perkalian konstanta ganjil menyebar bit ke atas.
        value *= 0x7feb352d;
        // Langkah 3: lipat lagi dengan jarak geser berbeda agar pola tidak berulang.
        value ^= value >> 15;
        // Langkah 4: perkalian kedua dengan konstanta lain.
        value *= 0x846ca68b;
        // Langkah 5: lipatan terakhir agar bit atas hasil perkalian ikut memengaruhi bit bawah.
        value ^= value >> 16;
        return value;
    }

    /// <summary>
    /// Hash dua nilai sekaligus (mis. seed + indeks karakter, atau kolom + baris).
    /// </summary>
    /// <remarks>
    /// <c>second</c> di-hash dulu lalu di-XOR dengan <c>first</c>, sehingga (1, 2) dan (2, 1) menghasilkan nilai berbeda.
    /// 0x9e3779b9 adalah "golden ratio" 2^32 / φ: konstanta klasik (dipakai juga di boost::hash_combine)
    /// yang memastikan <c>second = 0</c> tidak menghasilkan input nol yang lemah.
    /// </remarks>
    public static uint Hash(uint first, uint second) => Hash(first ^ Hash(second + 0x9e3779b9));

    /// <summary>Angka pseudo-acak 0..1 dari dua seed.</summary>
    /// <remarks>
    /// Ambil 24 bit bawah (<c>&amp; 0xFFFFFF</c>) lalu bagi dengan 2^24 = 16777216, hasilnya di rentang [0, 1).
    /// Dipakai 24 bit karena float hanya punya 24 bit presisi mantissa; bit lebih banyak tidak menambah ketelitian.
    /// </remarks>
    public static float Hash01(uint first, uint second) => (Hash(first, second) & 0xFFFFFF) / 16777216f;

    /// <summary>
    /// Jadwal ledakan glitch: setiap periode ada jendela singkat yang memudar dari 1 ke 0.
    /// Sepertiga periode dilewati agar ritmenya tidak terasa mekanis.
    /// </summary>
    /// <param name="totalSeconds">Total waktu game (detik), mis. dari GameTime.TotalGameTime.</param>
    /// <param name="periodSeconds">Jarak antar kemungkinan ledakan; default 2.7 detik.</param>
    /// <param name="burstSeconds">Lama satu ledakan; default 0.22 detik.</param>
    /// <returns>Intensitas 0..1 yang bisa dipakai sebagai <c>amount</c> di <see cref="AppendGlitched"/>.</returns>
    public static float BurstIntensity(float totalSeconds, float periodSeconds = 2.7f, float burstSeconds = 0.22f)
    {
        // Waktu negatif tidak valid: tidak ada glitch.
        if (totalSeconds < 0f)
        {
            return 0f;
        }

        // Nomor periode ke berapa sekarang (0, 1, 2, ...); cast (int) membuang pecahan.
        int periodIndex = (int)(totalSeconds / periodSeconds);
        // Posisi waktu di dalam periode ini, sama seperti totalSeconds modulo periodSeconds.
        float timeInPeriod = totalSeconds - (periodIndex * periodSeconds);
        // Tidak ada glitch jika sudah lewat jendela burst, ATAU periode ini "dilewati":
        // hash nomor periode % 3 == 0 terjadi kira-kira 1 dari 3 periode, secara acak namun deterministik.
        if (timeInPeriod >= burstSeconds || Hash((uint)periodIndex) % 3 == 0)
        {
            return 0f;
        }

        // Di dalam burst: intensitas mulai 1 lalu turun linear ke 0 di akhir jendela (glitch memudar).
        return 1f - (timeInPeriod / burstSeconds);
    }

    /// <summary>Salin teks sambil mengganti sebagian karakter non-spasi dengan glyph noise.</summary>
    /// <param name="output">Buffer tujuan yang dipakai ulang.</param>
    /// <param name="source">Teks asli.</param>
    /// <param name="amount">Peluang 0..1 setiap karakter diganti; 0 = teks asli utuh.</param>
    /// <param name="seed">Seed acak; ganti nilainya untuk pola glitch baru.</param>
    /// <param name="glyphs">Daftar karakter pengganti (mis. <see cref="NoiseGlyphs"/>).</param>
    public static void AppendGlitched(StringBuilder output, string source, float amount, uint seed, string glyphs)
    {
        // Proses satu karakter per iterasi; loop for dengan indeks tidak mengalokasi (beda dengan LINQ).
        for (int charIndex = 0; charIndex < source.Length; charIndex++)
        {
            char sourceChar = source[charIndex];
            // Spasi tidak pernah diganti agar bentuk kata dan tata letak tetap terbaca.
            // Hash01(seed, indeks) < amount: tiap karakter punya "angka acak" tetap; jika di bawah amount, diganti.
            // Jadi makin besar amount, makin banyak karakter yang terkena, dan polanya stabil untuk seed yang sama.
            bool isReplaced = sourceChar != ' ' && amount > 0f && Hash01(seed, (uint)charIndex) < amount;
            output.Append(isReplaced ? PickGlyph(glyphs, seed, charIndex) : sourceChar);
        }
    }

    /// <summary>Efek "decode" terminal: karakter terbuka kiri ke kanan, sisanya masih noise.</summary>
    /// <param name="output">Buffer tujuan yang dipakai ulang.</param>
    /// <param name="source">Teks akhir yang akan terungkap.</param>
    /// <param name="progress">Progres 0..1; 1 = seluruh teks terbuka.</param>
    /// <param name="seed">Seed acak; ubah tiap beberapa frame agar noise tampak bergerak.</param>
    /// <param name="glyphs">Daftar karakter noise.</param>
    public static void AppendDecoding(StringBuilder output, string source, float progress, uint seed, string glyphs)
    {
        // Jumlah karakter yang sudah terbuka = progres x panjang teks (dijepit 0..1 dulu).
        int revealedCount = (int)(Math.Clamp(progress, 0f, 1f) * source.Length);
        for (int charIndex = 0; charIndex < source.Length; charIndex++)
        {
            char sourceChar = source[charIndex];
            // Karakter di kiri batas sudah terbuka; spasi selalu tampil agar jarak antarkata terlihat sejak awal.
            bool isRevealed = charIndex < revealedCount || sourceChar == ' ';
            output.Append(isRevealed ? sourceChar : PickGlyph(glyphs, seed, charIndex));
        }
    }

    /// <summary>
    /// Satu baris "hujan" karakter ASCII acak untuk latar terminal. Tiap sel berganti karakter
    /// pada fase waktunya sendiri, jadi latar terasa hidup tanpa berkedip serempak.
    /// </summary>
    /// <param name="output">Buffer tujuan yang dipakai ulang.</param>
    /// <param name="columns">Jumlah kolom karakter dalam satu baris.</param>
    /// <param name="row">Nomor baris; ikut menjadi seed agar tiap baris berbeda.</param>
    /// <param name="totalSeconds">Total waktu game (detik).</param>
    /// <param name="density">Peluang 0..1 sebuah sel terisi karakter (sisanya spasi).</param>
    public static void AppendNoiseRow(StringBuilder output, int columns, int row, float totalSeconds, float density)
    {
        // Setiap sel berganti karakter sekali per 1.6 detik. const lokal = konstanta compile-time.
        const float cellPeriodSeconds = 1.6f;
        for (int column = 0; column < columns; column++)
        {
            // Seed unik dan tetap untuk sel (kolom, baris) ini.
            uint cellSeed = Hash((uint)column, (uint)row);
            // Geser fase waktu tiap sel: 16 bit bawah seed / 65536 = angka 0..1, dikali periode.
            // Hasilnya tiap sel berganti pada momen berbeda, tidak serempak.
            float cellPhase = (cellSeed & 0xFFFF) / 65536f * cellPeriodSeconds;
            // "Bucket" waktu: angka bulat yang naik 1 setiap periode sel lewat.
            // Selama bucket sama, karakter sel tetap; saat bucket naik, karakter berganti.
            uint cellBucket = (uint)((totalSeconds + cellPhase) / cellPeriodSeconds);

            // Tentukan sel terisi atau kosong untuk bucket ini, lalu pilih glyph-nya juga dari bucket.
            bool isFilled = Hash01(cellSeed, cellBucket) < density;
            output.Append(isFilled ? PickGlyph(NoiseGlyphs, cellBucket, (int)cellSeed) : ' ');
        }
    }

    /// <summary>Memilih satu karakter dari <paramref name="glyphs"/> secara deterministik.</summary>
    /// <remarks>
    /// 7919 adalah bilangan prima ke-1000; ditambahkan ke indeks agar hasilnya tidak berkorelasi dengan
    /// pemanggilan <see cref="Hash01"/> yang memakai (seed, indeks) yang sama untuk keputusan "diganti atau tidak".
    /// <c>% (uint)glyphs.Length</c> memetakan hash besar ke indeks valid 0..Length-1.
    /// </remarks>
    private static char PickGlyph(string glyphs, uint seed, int charIndex) =>
        glyphs[(int)(Hash((uint)charIndex + 7919, seed) % (uint)glyphs.Length)];
}

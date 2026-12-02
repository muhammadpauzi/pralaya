// StringBuilder dipakai untuk menulis teks ke wadah milik pemanggil tanpa membuat teks baru.
using System.Text;

// Semua tipe di file ini masuk ke namespace Matek.Core.UI.
namespace Matek.Core.UI;

/**
 * Efek gangguan (glitch) teks ASCII yang ringan dan stabil. Karakter diacak memakai rumus hash
 * (bukan Random biasa), sehingga dengan angka seed yang sama hasilnya selalu konsisten,
 * mudah diuji, dan aman dipanggil di Draw() setiap frame tanpa memesan memori baru.
 */
public static class AsciiGlitch
{
    // Kumpulan karakter "noise" bergaya terminal untuk menggantikan huruf asli.
    public const string NoiseGlyphs = "#%&@$*+=?/<>01";
    // Karakter blok bergradasi (terang, sedang, gelap) untuk efek pita sinyal rusak.
    public const string BlockGlyphs = "░▒▓";

    /**
     * Rumus acak integer "lowbias32": ringan dan hasil angkanya tersebar merata untuk efek visual.
     * Bit angka digeser lalu dikali dengan bilangan besar berulang kali supaya perubahan kecil
     * pada input langsung mengubah banyak bit di output. Angka uint otomatis berputar saat penuh.
     */
    public static uint Hash(uint value)
    {
        // Langkah 1: campurkan 16 bit atas ke 16 bit bawah.
        value ^= value >> 16;
        // Langkah 2: kalikan dengan konstanta ganjil untuk menyebarkan bit ke atas.
        value *= 0x7feb352d;
        // Langkah 3: campurkan lagi dengan jarak geser berbeda agar polanya tidak berulang.
        value ^= value >> 15;
        // Langkah 4: perkalian kedua dengan konstanta lain.
        value *= 0x846ca68b;
        // Langkah 5: campuran terakhir agar bit atas ikut memengaruhi bit bawah.
        value ^= value >> 16;
        return value;
    }

    /**
     * Mengacak dua nilai sekaligus (misalnya seed + urutan huruf, atau kolom + baris).
     * Nilai kedua diacak dulu dengan tambahan konstanta 0x9e3779b9 agar pasangan (1, 2)
     * dan (2, 1) menghasilkan output berbeda, serta input 0 tetap menghasilkan acakan yang baik.
     */
    public static uint Hash(uint first, uint second) => Hash(first ^ Hash(second + 0x9e3779b9));

    /**
     * Menghasilkan angka pecahan antara 0 sampai kurang dari 1 dari dua seed.
     * Hanya 24 bit bawah yang diambil lalu dibagi 2^24 (16777216) karena tipe float
     * memang hanya mampu menyimpan ketelitian 24 bit.
     */
    public static float Hash01(uint first, uint second) => (Hash(first, second) & 0xFFFFFF) / 16777216f;

    /**
     * Mengatur jadwal kemunculan glitch: setiap beberapa detik ada jeda singkat ketika efek
     * menyala kuat (1) lalu memudar ke 0. Sekitar sepertiga jadwal sengaja dilewati supaya
     * ritmenya terasa alami dan tidak terlalu teratur.
     */
    public static float BurstIntensity(float totalSeconds, float periodSeconds = 2.7f, float burstSeconds = 0.22f)
    {
        // Waktu negatif tidak valid: tidak ada glitch.
        if (totalSeconds < 0f)
        {
            return 0f;
        }

        // Hitung kita sedang berada di periode ke berapa (0, 1, 2, ...).
        int periodIndex = (int)(totalSeconds / periodSeconds);
        // Hitung sudah berapa detik berjalan di dalam periode saat ini.
        float timeInPeriod = totalSeconds - (periodIndex * periodSeconds);
        /**
         * Tidak ada glitch jika sudah lewat jendela burst, atau jika periode ini kebetulan dilewati
         * (kira-kira 1 dari 3 periode dilewati secara acak namun tetap konsisten).
         */
        if (timeInPeriod >= burstSeconds || Hash((uint)periodIndex) % 3 == 0)
        {
            return 0f;
        }

        // Selama burst berlangsung, intensitas mulai dari 1 lalu turun perlahan ke 0.
        return 1f - (timeInPeriod / burstSeconds);
    }

    /**
     * Menyalin teks ke output sambil mengganti sebagian huruf (selain spasi) dengan karakter acak.
     * Semakin besar nilai amount (0..1), semakin banyak huruf yang terganggu.
     */
    public static void AppendGlitched(StringBuilder output, string source, float amount, uint seed, string glyphs)
    {
        // Periksa huruf satu per satu memakai loop for biasa agar tidak memesan memori tambahan.
        for (int charIndex = 0; charIndex < source.Length; charIndex++)
        {
            char sourceChar = source[charIndex];
            /**
             * Spasi tidak pernah diganti agar bentuk kata dan jaraknya tetap terbaca.
             * Setiap posisi huruf punya angka acak tetap dari Hash01; jika di bawah amount, huruf diganti.
             */
            bool isReplaced = sourceChar != ' ' && amount > 0f && Hash01(seed, (uint)charIndex) < amount;
            output.Append(isReplaced ? PickGlyph(glyphs, seed, charIndex) : sourceChar);
        }
    }

    /**
     * Efek "decode" ala terminal: teks terbuka perlahan dari kiri ke kanan sesuai progress (0..1),
     * sementara huruf yang belum terbuka masih berupa karakter acak.
     */
    public static void AppendDecoding(StringBuilder output, string source, float progress, uint seed, string glyphs)
    {
        // Hitung berapa huruf dari kiri yang sudah terbuka berdasarkan progress (dijepit 0..1).
        int revealedCount = (int)(Math.Clamp(progress, 0f, 1f) * source.Length);
        for (int charIndex = 0; charIndex < source.Length; charIndex++)
        {
            char sourceChar = source[charIndex];
            // Huruf di kiri batas sudah terbuka; spasi selalu tampil agar jeda antarkata langsung terlihat.
            bool isRevealed = charIndex < revealedCount || sourceChar == ' ';
            output.Append(isRevealed ? sourceChar : PickGlyph(glyphs, seed, charIndex));
        }
    }

    /**
     * Membuat satu baris "hujan" karakter ASCII acak untuk latar belakang terminal.
     * Tiap kotak berganti karakter pada waktunya masing-masing, sehingga latar terasa hidup
     * tanpa berkedip bersamaan.
     */
    public static void AppendNoiseRow(StringBuilder output, int columns, int row, float totalSeconds, float density)
    {
        // Setiap kotak berganti karakter sekali setiap 1.6 detik.
        const float cellPeriodSeconds = 1.6f;
        for (int column = 0; column < columns; column++)
        {
            // Buat seed unik dan tetap untuk posisi (kolom, baris) ini.
            uint cellSeed = Hash((uint)column, (uint)row);
            /**
             * Geser waktu mulai tiap kotak secara acak antara 0 sampai 1.6 detik,
             * supaya setiap kotak berganti karakter di momen yang berbeda-beda.
             */
            float cellPhase = (cellSeed & 0xFFFF) / 65536f * cellPeriodSeconds;
            /**
             * Angka bulat yang bertambah 1 setiap 1.6 detik lewat untuk kotak ini.
             * Selama angkanya sama, karakternya tetap; begitu naik, karakternya berganti.
             */
            uint cellBucket = (uint)((totalSeconds + cellPhase) / cellPeriodSeconds);

            // Tentukan apakah kotak ini terisi karakter (sesuai density) lalu pilih karakternya.
            bool isFilled = Hash01(cellSeed, cellBucket) < density;
            output.Append(isFilled ? PickGlyph(NoiseGlyphs, cellBucket, (int)cellSeed) : ' ');
        }
    }

    /**
     * Memilih satu karakter pengganti dari daftar glyphs secara konsisten.
     * Angka prima 7919 ditambahkan ke indeks agar hasil pilihan karakternya tidak berpola sama
     * dengan pengecekan Hash01 di atas.
     */
    private static char PickGlyph(string glyphs, uint seed, int charIndex) =>
        glyphs[(int)(Hash((uint)charIndex + 7919, seed) % (uint)glyphs.Length)];
}

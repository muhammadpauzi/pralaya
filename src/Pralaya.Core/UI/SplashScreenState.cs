// Semua tipe di file ini masuk ke namespace Pralaya.Core.UI.
namespace Pralaya.Core.UI;

/**
 * Pengatur waktu dan tingkat transparansi (fade-in, diam, lalu fade-out) untuk layar logo pembuka.
 * Kenapa dipisah: memisahkan hitungan timer dan kurva transparansi dari `SplashScreen` (renderer MonoGame) agar animasi bisa diuji secara deterministik di Core.
 * Konteks: dipegang oleh `SplashScreen` di Engine; di-update tiap frame oleh `SurvivalGame` sampai `IsFinished == true`
 * (atau `Skip()` dipanggil saat pemain menekan tombol) sebelum berpindah ke `GameScreenId.MainMenu`.
 * Alurnya: dari 0 ke FadeIn transparansi naik 0 -> 1, selama Hold tetap 1, lalu selama FadeOut
 * turun 1 -> 0 hingga selesai. Hasilnya hanya bergantung pada waktu yang dimasukkan lewat Update,
 * bukan jam sistem, sehingga sangat mudah diuji dan bagian Engine tinggal membaca nilai Alpha.
 * Dideklarasikan `sealed` karena pengatur animasi sederhana ini tidak butuh pewarisan.
 * Contoh: dengan durasi bawaan (0.6s / 1.4s / 0.6s), pada detik `0.3` nilai `Alpha = 0.5f`, detik `1.0` `Alpha = 1f`, detik `2.3` `Alpha = 0.5f`, dan detik `2.6` `IsFinished = true`.
 */
public sealed class SplashScreenState
{
    /**
     * Durasi tiap fase dalam detik. Hanya bisa dibaca dari luar dan hanya diisi sekali saat
     * objek ini dibuat, jadi nilainya tidak berubah di tengah jalan.
     */
    // Lama fase muncul perlahan (Alpha 0 ke 1), dalam detik.
    public float FadeInSeconds { get; }
    // Lama fase logo tampil penuh (Alpha tetap 1), dalam detik.
    public float HoldSeconds { get; }
    // Lama fase menghilang perlahan (Alpha 1 ke 0), dalam detik.
    public float FadeOutSeconds { get; }

    /**
     * Data waktu dan transparansi yang berubah setiap frame; hanya kelas ini yang boleh mengubahnya.
     * ElapsedSeconds mencatat total waktu yang sudah berlalu sejak layar pembuka dimulai (detik).
     */
    public float ElapsedSeconds { get; private set; }
    // Tingkat kejelasan logo saat ini: 0 = tidak terlihat sama sekali, 1 = terlihat penuh.
    public float Alpha { get; private set; }
    // Bernilai true setelah seluruh animasi selesai atau dilewati; game lalu pindah ke Main Menu.
    public bool IsFinished { get; private set; }

    // Total durasi layar pembuka = fade-in + hold + fade-out.
    public float TotalDurationSeconds => FadeInSeconds + HoldSeconds + FadeOutSeconds;

    /**
     * Membuat pengatur layar pembuka dengan durasi tiap fase yang bisa disesuaikan
     * (bawaan: fade-in 0.6 detik, tahan 1.4 detik, fade-out 0.6 detik).
     * Parameter opsional ini memudahkan unit test menyuntikkan durasi singkat tanpa menunggu waktu nyata.
     */
    public SplashScreenState(
        float fadeInSeconds = 0.6f,
        float holdSeconds = 1.4f,
        float fadeOutSeconds = 0.6f)
    {
        /**
         * MathF.Max(0f, x) memastikan durasi tidak pernah negatif agar urutan waktu tidak rusak.
         * MathF dipakai khusus untuk tipe float supaya tidak perlu konversi ke double.
         */
        FadeInSeconds = MathF.Max(0f, fadeInSeconds);
        HoldSeconds = MathF.Max(0f, holdSeconds);
        FadeOutSeconds = MathF.Max(0f, fadeOutSeconds);
    }

    /**
     * Memajukan waktu lalu menghitung ulang nilai Alpha sesuai fase saat ini.
     * Dipanggil sekali setiap frame dari Update() dengan selang waktu sejak frame sebelumnya.
     */
    public void Update(float elapsedSeconds)
    {
        // Tidak ada yang perlu dihitung jika sudah selesai atau waktu tidak bergerak.
        if ( IsFinished || elapsedSeconds <= 0f )
        {
            return;
        }

        // Tambahkan waktu frame ini ke total waktu yang sudah berjalan.
        ElapsedSeconds += elapsedSeconds;

        /**
         * Fase 1 (fade-in): Alpha naik bertahap dari 0 ke 1.
         * Pengecekan "FadeInSeconds > 0f" mencegah pembagian dengan nol jika durasinya 0.
         */
        if ( ElapsedSeconds < FadeInSeconds )
        {
            Alpha = FadeInSeconds > 0f ? Math.Clamp(ElapsedSeconds / FadeInSeconds, 0f, 1f) : 1f;
        }
        // Fase 2 (hold): logo terlihat penuh.
        else if ( ElapsedSeconds < FadeInSeconds + HoldSeconds )
        {
            Alpha = 1f;
        }
        // Fase 3 (fade-out): hitung waktu sejak fase ini mulai, lalu Alpha turun dari 1 ke 0.
        else if ( ElapsedSeconds < TotalDurationSeconds )
        {
            var fadeOutElapsed = ElapsedSeconds - ( FadeInSeconds + HoldSeconds );
            // Math.Clamp menjaga Alpha tetap di rentang 0..1 meski ada sedikit selisih hitung float.
            Alpha = FadeOutSeconds > 0f ? Math.Clamp(1f - ( fadeOutElapsed / FadeOutSeconds ), 0f, 1f) : 0f;
        }
        // Waktu habis: logo menghilang sepenuhnya dan tandai selesai.
        else
        {
            Alpha = 0f;
            IsFinished = true;
        }
    }

    // Melompati layar pembuka (misalnya saat pemain menekan tombol) dengan langsung ke kondisi akhir.
    public void Skip()
    {
        // Atur semua nilai ke kondisi akhir yang sama seperti saat waktu habis di Update.
        ElapsedSeconds = TotalDurationSeconds;
        Alpha = 0f;
        IsFinished = true;
    }
}

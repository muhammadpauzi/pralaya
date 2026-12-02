// File-scoped namespace: semua tipe di bawah masuk ke Matek.Core.UI.
namespace Matek.Core.UI;

/// <summary>
/// State timer dan transparansi fade-in/hold/fade-out deterministik untuk pre-screen logo.
/// </summary>
/// <remarks>
/// Timeline: [0, FadeIn) alpha naik 0 ke 1, [FadeIn, FadeIn+Hold) alpha tetap 1,
/// [FadeIn+Hold, Total) alpha turun 1 ke 0, lalu selesai.
/// "Deterministik" artinya hasil hanya bergantung pada total waktu yang dimasukkan lewat
/// <see cref="Update"/>, bukan jam sistem. Test cukup memanggil Update(0.5f) dan mengecek Alpha.
/// Layer Engine (SplashScreen) hanya membaca <see cref="Alpha"/> untuk mewarnai logo di SpriteBatch.
/// </remarks>
public sealed class SplashScreenState
{
    // Durasi tiap fase dalam detik. Hanya ada getter (get-only), jadi nilainya
    // hanya bisa diisi di constructor dan tetap (immutable) sesudahnya.
    /// <summary>Lama fase fade-in (alpha 0 ke 1), dalam detik.</summary>
    public float FadeInSeconds { get; }
    /// <summary>Lama fase hold (alpha tetap 1), dalam detik.</summary>
    public float HoldSeconds { get; }
    /// <summary>Lama fase fade-out (alpha 1 ke 0), dalam detik.</summary>
    public float FadeOutSeconds { get; }

    // State yang berubah setiap Update. private set: dari luar hanya bisa dibaca.
    /// <summary>Total waktu yang sudah berlalu sejak splash dimulai, dalam detik.</summary>
    public float ElapsedSeconds { get; private set; }
    /// <summary>Opasitas logo saat ini: 0 = transparan penuh, 1 = terlihat penuh.</summary>
    public float Alpha { get; private set; }
    /// <summary>True setelah seluruh timeline selesai atau di-skip; game loop lalu pindah ke Main Menu.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>Durasi total splash = fade-in + hold + fade-out.</summary>
    public float TotalDurationSeconds => FadeInSeconds + HoldSeconds + FadeOutSeconds;

    /// <summary>Membuat state splash dengan durasi fase yang bisa diatur.</summary>
    /// <param name="fadeInSeconds">Durasi fade-in; default 0.6 detik.</param>
    /// <param name="holdSeconds">Durasi tahan; default 1.4 detik.</param>
    /// <param name="fadeOutSeconds">Durasi fade-out; default 0.6 detik.</param>
    public SplashScreenState(
        float fadeInSeconds = 0.6f,
        float holdSeconds = 1.4f,
        float fadeOutSeconds = 0.6f)
    {
        // MathF.Max(0f, x) menolak durasi negatif (dijepit ke 0) agar timeline tidak rusak.
        // MathF adalah versi float dari Math, menghindari konversi ke double.
        FadeInSeconds = MathF.Max(0f, fadeInSeconds);
        HoldSeconds = MathF.Max(0f, holdSeconds);
        FadeOutSeconds = MathF.Max(0f, fadeOutSeconds);
    }

    /// <summary>
    /// Memajukan timer lalu menghitung ulang <see cref="Alpha"/> sesuai fase saat ini.
    /// Dipanggil sekali per frame dari Update() game dengan waktu frame (delta time).
    /// </summary>
    /// <param name="elapsedSeconds">Waktu sejak frame sebelumnya, dalam detik.</param>
    public void Update(float elapsedSeconds)
    {
        // Guard: tidak ada yang perlu dihitung jika sudah selesai atau waktu tidak bergerak/negatif.
        if ( IsFinished || elapsedSeconds <= 0f )
        {
            return;
        }

        // Akumulasi waktu: total waktu = jumlah semua delta time yang pernah masuk.
        ElapsedSeconds += elapsedSeconds;

        // Fase 1, fade-in: alpha = progres linear 0..1 (waktu berjalan / durasi fade-in).
        // Ternary "FadeInSeconds > 0f ? ... : 1f" mencegah pembagian dengan nol jika durasi 0.
        if ( ElapsedSeconds < FadeInSeconds )
        {
            Alpha = FadeInSeconds > 0f ? Math.Clamp(ElapsedSeconds / FadeInSeconds, 0f, 1f) : 1f;
        }
        // Fase 2, hold: logo terlihat penuh.
        else if ( ElapsedSeconds < FadeInSeconds + HoldSeconds )
        {
            Alpha = 1f;
        }
        // Fase 3, fade-out: hitung waktu sejak fase ini dimulai, lalu alpha = 1 - progres.
        else if ( ElapsedSeconds < TotalDurationSeconds )
        {
            float fadeOutElapsed = ElapsedSeconds - ( FadeInSeconds + HoldSeconds );
            // Math.Clamp menjaga alpha tetap di 0..1 walau ada galat pembulatan float.
            Alpha = FadeOutSeconds > 0f ? Math.Clamp(1f - ( fadeOutElapsed / FadeOutSeconds ), 0f, 1f) : 0f;
        }
        // Timeline habis: logo hilang dan tandai selesai.
        else
        {
            Alpha = 0f;
            IsFinished = true;
        }
    }

    /// <summary>
    /// Melompati splash (mis. pemain menekan tombol): langsung lompat ke akhir timeline.
    /// </summary>
    public void Skip()
    {
        // Set semua state ke kondisi akhir yang sama seperti cabang "else" di Update.
        ElapsedSeconds = TotalDurationSeconds;
        Alpha = 0f;
        IsFinished = true;
    }
}

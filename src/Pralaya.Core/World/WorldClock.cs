namespace Pralaya.Core.World;

// Bagian hari untuk teks UI dan tombol cepat DevTools.
public enum DayPhase : byte
{
    Night = 0,
    Morning = 1,
    Day = 2,
    Evening = 3
}

/**
 * Jam dunia game: melacak waktu dalam hari (0..24 jam, pecahan = menit) dan nomor hari.
 *
 * Kenapa dipisah:
 * Dipisah dari DayNightCycle (perhitungan warna/cahaya atmosfer) dan SimulationWorld agar pelacakan
 * waktu serta tombol cepat DevTools terisolasi dan bisa diuji tanpa sistem lain.
 *
 * Konteks:
 * Dimiliki oleh SimulationWorld.Clock. Dimajukan setiap frame oleh SimulationWorld.Update() lewat Advance()
 * (otomatis berhenti saat game di-pause), dibaca oleh DayNightCycle.Evaluate() untuk pencahayaan,
 * serta oleh HUD dan DevToolsPanel (SetTime / PresetHour / GameMinutesPerSecond).
 * Bawaannya 0.4 menit game per detik nyata (sama dengan bawaan Project Zomboid): 1 jam game = 2.5 menit nyata,
 * satu hari penuh = 1 jam bermain, jadi bayangan matahari bergerak pelan (0 = jam berhenti).
 *
 * Contoh:
 * Mulai hari ke-1 jam 8.0 (StartHour); memanggil Advance(150f) dengan kecepatan bawaan 0.4 menit/detik
 * memajukan TimeOfDayHours menjadi 9.0 (jam 09:00 pagi, DayPhase.Morning).
 */
public sealed class WorldClock
{
    public const float HoursPerDay = 24f;
    public const float DefaultGameMinutesPerSecond = 0.4f;
    // Detik nyata untuk satu jam game pada kecepatan bawaan (150 detik).
    public const float DefaultSecondsPerGameHour = 60f / DefaultGameMinutesPerSecond;
    public const float StartHour = 8f;

    // Jam mulai tiap bagian hari (dipakai Phase) dan jam tujuan tombol cepat DevTools.
    public const float MorningStartHour = 5f;
    public const float DayStartHour = 10f;
    public const float EveningStartHour = 17f;
    public const float NightStartHour = 20f;

    public float TimeOfDayHours { get; private set; } = StartHour;
    public int Day { get; private set; } = 1;
    public float GameMinutesPerSecond { get; set; } = DefaultGameMinutesPerSecond;

    // Total jam sejak hari 1 jam 0 (untuk variasi kabut antar hari).
    public float TotalHours => ( ( Day - 1 ) * HoursPerDay ) + TimeOfDayHours;

    public DayPhase Phase => PhaseAt(TimeOfDayHours);

    // Memajukan jam dunia sebesar elapsedSeconds detik nyata sesuai GameMinutesPerSecond.
    // Otomatis menaikkan Day saat melewati jam 24.0; diabaikan jika waktu <= 0 atau jam dijeda (0).
    public void Advance(float elapsedSeconds)
    {
        if ( elapsedSeconds <= 0f || GameMinutesPerSecond <= 0f )
        {
            return;
        }

        TimeOfDayHours += elapsedSeconds * GameMinutesPerSecond / 60f;
        while ( TimeOfDayHours >= HoursPerDay )
        {
            TimeOfDayHours -= HoursPerDay;
            Day++;
        }
    }

    // Mengatur jam langsung (DevTools); nilai di luar 0..24 dibungkus, nomor hari tidak berubah.
    public void SetTime(float hours) => TimeOfDayHours = ( ( hours % HoursPerDay ) + HoursPerDay ) % HoursPerDay;

    public static DayPhase PhaseAt(float hours) => hours switch
    {
        < MorningStartHour => DayPhase.Night,
        < DayStartHour => DayPhase.Morning,
        < EveningStartHour => DayPhase.Day,
        < NightStartHour => DayPhase.Evening,
        _ => DayPhase.Night
    };

    // Jam yang mewakili tiap bagian hari (tombol cepat DevTools): pagi berkabut, siang terik, senja jingga, malam gelap.
    public static float PresetHour(DayPhase phase) => phase switch
    {
        DayPhase.Morning => 7f,
        DayPhase.Day => 12f,
        DayPhase.Evening => 18.5f,
        _ => 23f
    };
}

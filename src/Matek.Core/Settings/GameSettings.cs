// Semua tipe di file ini masuk ke namespace Matek.Core.Settings.
namespace Matek.Core.Settings;

/**
 * Cara jendela game ditampilkan. Nilai angka ditulis langsung agar file settings.json lama
 * tetap terbaca benar walau urutan daftar ini diubah suatu hari nanti.
 */
public enum WindowMode : byte
{
    // Jendela biasa yang bisa digeser dan diubah ukurannya.
    Windowed = 0,
    // Jendela tanpa bingkai seukuran layar (cepat berpindah aplikasi dengan Alt+Tab).
    Borderless = 1,
    // Layar penuh eksklusif: monitor berganti ke resolusi yang dipilih.
    Fullscreen = 2
}

// Batas jumlah frame per detik. Unlimited berarti game menggambar secepat mungkin.
public enum FrameRateLimit : byte
{
    Fps30 = 0,
    Fps60 = 1,
    Fps120 = 2,
    Fps144 = 3,
    Unlimited = 4
}

/**
 * Semua pengaturan pemain dalam satu objek (tanpa urusan GPU), sehingga bisa disimpan ke file JSON,
 * dimuat ulang saat game dibuka, dan diuji tanpa membuka jendela game.
 * Volume dan persentase disimpan sebagai bilangan bulat 0..100 agar mudah ditampilkan dan dibandingkan.
 */
public sealed class GameSettings
{
    // ===== Graphics =====
    public WindowMode WindowMode { get; set; } = WindowMode.Windowed;
    /**
     * Resolusi disimpan sebagai lebar dan tinggi (bukan nomor urut), karena daftar pilihan mengikuti monitor
     * (DisplayResolutions) dan nomor urutnya bisa berbeda di monitor lain. Bawaan 1280 x 720 (ukuran awal jendela).
     */
    public int ResolutionWidth { get; set; } = 1280;
    public int ResolutionHeight { get; set; } = 720;
    // VSync menyamakan waktu gambar dengan refresh monitor agar layar tidak "sobek" (tearing).
    public bool VSync { get; set; } = true;
    public FrameRateLimit FrameRateLimit { get; set; } = FrameRateLimit.Fps60;
    public bool ShowFps { get; set; }

    // ===== Audio (0..100) =====
    public int MasterVolume { get; set; } = 80;
    public int MusicVolume { get; set; } = 70;
    public int EffectsVolume { get; set; } = 80;

    // ===== Controls =====
    // Kepekaan zoom scroll dalam persen (100 = normal).
    public int ZoomSensitivity { get; set; } = 100;
    // Membalik arah scroll zoom (scroll ke atas menjauh, bukan mendekat).
    public bool InvertZoom { get; set; }
    // Area mati stik analog dalam persen dorongan; di bawah nilai ini stik dianggap diam.
    public int StickDeadzone { get; set; } = 20;

    // Pilihan resolusi yang cocok (atau paling dekat) dengan ResolutionWidth x ResolutionHeight di daftar monitor.
    public ResolutionOption Resolution => DisplayResolutions.Available[DisplayResolutions.IndexOf(ResolutionWidth, ResolutionHeight)];

    /**
     * Salinan lepas: layar Settings mengubah salinan ini (draft) dan baru menyalinnya balik saat APPLY,
     * sehingga perubahan yang belum di-apply tidak memengaruhi game. MemberwiseClone cukup karena semua isinya nilai sederhana.
     */
    public GameSettings Clone() => ( GameSettings )MemberwiseClone();

    // True jika pengaturan grafis (yang butuh membuat ulang kanvas layar) sama persis dengan other.
    public bool HasSameGraphics(GameSettings other) =>
        WindowMode == other.WindowMode &&
        ResolutionWidth == other.ResolutionWidth &&
        ResolutionHeight == other.ResolutionHeight &&
        VSync == other.VSync &&
        FrameRateLimit == other.FrameRateLimit;

    /**
     * Merapikan nilai yang mungkin rusak (misalnya file JSON yang diedit manual): angka dikunci ke batasnya
     * dan enum yang tidak dikenal dikembalikan ke nilai bawaan. Wajib dipanggil setelah memuat dari file,
     * karena isi file adalah input luar yang tidak bisa dipercaya begitu saja.
     */
    public void Normalize()
    {
        if ( !Enum.IsDefined(WindowMode) )
        {
            WindowMode = WindowMode.Windowed;
        }

        if ( !Enum.IsDefined(FrameRateLimit) )
        {
            FrameRateLimit = FrameRateLimit.Fps60;
        }

        // Resolusi yang tidak ada di monitor ini (mis. dari monitor lain atau file diedit) diganti yang paling dekat.
        var resolution = Resolution;
        ResolutionWidth = resolution.Width;
        ResolutionHeight = resolution.Height;
        MasterVolume = Math.Clamp(MasterVolume, 0, 100);
        MusicVolume = Math.Clamp(MusicVolume, 0, 100);
        EffectsVolume = Math.Clamp(EffectsVolume, 0, 100);
        ZoomSensitivity = Math.Clamp(ZoomSensitivity, SettingsCatalog.ZoomSensitivityMin, SettingsCatalog.ZoomSensitivityMax);
        StickDeadzone = Math.Clamp(StickDeadzone, SettingsCatalog.StickDeadzoneMin, SettingsCatalog.StickDeadzoneMax);
    }
}

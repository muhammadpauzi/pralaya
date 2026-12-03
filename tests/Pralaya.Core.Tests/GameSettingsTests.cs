using Pralaya.Core.Settings;
using Pralaya.Core.UI;

namespace Pralaya.Core.Tests;

/**
 * Pengujian pengaturan game: aturan perubahan nilai di SettingsCatalog, perapian nilai rusak (Normalize),
 * penyimpanan/pemuatan file JSON, dan navigasi baris di SettingsMenuState.
 *
 * Kenapa dipisah dari SettingsMenuStateTests? File ini fokus pada aturan data, validasi, dan I/O file
 * pengaturan, sedangkan SettingsMenuStateTests khusus menguji perpindahan tab UI.
 * Kata kunci `sealed` menandakan suite pengujian ini berdiri sendiri dan tidak dimaksudkan untuk diwarisi.
 */
public sealed class GameSettingsTests
{
    // RESET kelompok CAMERA mengembalikan slider + saklar ke bawaan tanpa menyentuh kelompok lain; grafis tidak bisa di-reset.
    [Fact]
    public void ResetGroup_RestoresOnlyThatGroup()
    {
        var settings = new GameSettings { ZoomSensitivity = 150, InvertZoom = true, StickDeadzone = 40 };
        var rows = SettingsCatalog.ControlsRows;
        var cameraHeader = SettingsCatalog.GroupHeaderOf(rows, 1);

        Assert.Equal(0, cameraHeader);
        Assert.False(SettingsCatalog.IsGroupDefault(settings, rows, cameraHeader));
        Assert.True(SettingsCatalog.ResetGroup(settings, rows, cameraHeader));
        Assert.Equal(100, settings.ZoomSensitivity);
        Assert.False(settings.InvertZoom);
        Assert.Equal(40, settings.StickDeadzone);
        Assert.True(SettingsCatalog.IsGroupDefault(settings, rows, cameraHeader));
        Assert.False(SettingsCatalog.ResetGroup(settings, rows, cameraHeader));

        // Grafis (PERFORMANCE berisi VSync) sengaja tanpa RESET.
        settings.VSync = false;
        var performanceHeader = SettingsCatalog.GroupHeaderOf(SettingsCatalog.GraphicsRows, 4);
        Assert.False(SettingsCatalog.ResetGroup(settings, SettingsCatalog.GraphicsRows, performanceHeader));
        Assert.False(settings.VSync);
    }

    /**
     * Pilihan berputar di kedua arah, saklar terbalik, dan slider berhenti di batasnya.
     * Konteks: SettingsCatalog.Adjust dipanggil oleh SettingsScreen saat pemain menekan kiri/kanan pada baris pengaturan.
     * Contoh: WindowMode mundur (-1) dari Windowed berputar ke Fullscreen; MasterVolume di 100 tidak bisa naik (+1),
     * tetapi turun (-1) menjadi 100 - VolumeStep.
     */
    [Fact]
    public void Adjust_WrapsChoices_FlipsToggles_ClampsSliders()
    {
        var settings = new GameSettings();

        SettingsCatalog.Adjust(settings, SettingId.WindowMode, -1);
        Assert.Equal(WindowMode.Fullscreen, settings.WindowMode);

        SettingsCatalog.Adjust(settings, SettingId.VSync, 1);
        Assert.False(settings.VSync);

        settings.MasterVolume = 100;
        Assert.False(SettingsCatalog.Adjust(settings, SettingId.MasterVolume, 1));
        Assert.True(SettingsCatalog.Adjust(settings, SettingId.MasterVolume, -1));
        Assert.Equal(100 - SettingsCatalog.VolumeStep, settings.MasterVolume);
    }

    // Posisi mouse 0..1 diubah ke nilai slider yang dibulatkan ke kelipatan langkah.
    [Fact]
    public void SetSliderAmount_SnapsToStep()
    {
        var settings = new GameSettings();

        SettingsCatalog.SetSliderAmount(settings, SettingId.ZoomSensitivity, 0.5f);

        // 50 + 0.5 * (200 - 50) = 125, tepat di tengah 120 dan 130; yang penting hasilnya kelipatan langkah dan di sekitar tengah.
        Assert.Equal(0, ( settings.ZoomSensitivity - SettingsCatalog.ZoomSensitivityMin ) % SettingsCatalog.ZoomSensitivityStep);
        Assert.InRange(settings.ZoomSensitivity, 120, 130);
    }

    /**
     * Nilai di luar batas dari file yang diedit manual dirapikan kembali ke batas yang sah.
     * Konteks: GameSettings.Normalize dipanggil oleh GameSettingsStore.Load sebelum pengaturan diterapkan ke MonoGame.
     * Contoh: MasterVolume = -5 dijepit ke 0; StickDeadzone = 1000 dijepit ke StickDeadzoneMax; WindowMode = 200 kembali ke Windowed.
     */
    [Fact]
    public void Normalize_ClampsOutOfRangeValues()
    {
        var settings = new GameSettings
        {
            ResolutionWidth = 99999,
            ResolutionHeight = 1,
            MasterVolume = -5,
            StickDeadzone = 1000,
            WindowMode = ( WindowMode )200
        };

        settings.Normalize();

        // Resolusi mustahil diganti pilihan terdekat yang benar-benar ada di daftar monitor.
        Assert.Contains(DisplayResolutions.Available, option => option.Width == settings.ResolutionWidth && option.Height == settings.ResolutionHeight);
        Assert.Equal(0, settings.MasterVolume);
        Assert.Equal(SettingsCatalog.StickDeadzoneMax, settings.StickDeadzone);
        Assert.Equal(WindowMode.Windowed, settings.WindowMode);
    }

    // Pengaturan yang disimpan harus terbaca kembali sama persis; file rusak menghasilkan pengaturan bawaan.
    // Memakai folder sementara unik (Guid) + try/finally agar tidak menyentuh settings.json asli milik pemain
    // dan selalu bersih kembali meski ada assertion yang gagal.
    [Fact]
    public void Store_RoundTripsAndFallsBackOnCorruptFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), "pralaya-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var saved = new GameSettings { WindowMode = WindowMode.Borderless, MusicVolume = 35, InvertZoom = true };
            Assert.True(GameSettingsStore.Save(path, saved));

            var loaded = GameSettingsStore.Load(path);
            Assert.Equal(WindowMode.Borderless, loaded.WindowMode);
            Assert.Equal(35, loaded.MusicVolume);
            Assert.True(loaded.InvertZoom);

            File.WriteAllText(path, "{ bukan json");
            Assert.Equal(new GameSettings().MasterVolume, GameSettingsStore.Load(path).MasterVolume);
        }
        finally
        {
            if ( Directory.Exists(directory) )
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    // RESOLUTION berisi mode monitor sampai seukuran desktop (FHD ikut, 2K tidak), tanpa duplikat; jendela yang tidak muat diperkecil.
    // Karena DisplayResolutions bersifat static (dibagikan ke seluruh aplikasi), nilai aslinya disimpan dulu
    // lalu dikembalikan di blok finally agar tes lain yang berjalan setelahnya tidak terpengaruh.
    [Fact]
    public void DisplayResolutions_UpToDesktop_AndFitWindowShrinks()
    {
        var original = DisplayResolutions.Available;
        var (originalWidth, originalHeight) = (DisplayResolutions.DesktopWidth, DisplayResolutions.DesktopHeight);
        try
        {
            DisplayResolutions.SetAvailable([(800, 600), (1280, 720), (1280, 720), (1600, 900), (1440, 1080), (1920, 1080), (2560, 1440)], 1920, 1080);

            Assert.Equal(["1280 x 720", "1440 x 1080", "1600 x 900", "1920 x 1080"], DisplayResolutions.Available.Select(option => option.Label));
            // 1920 x 1080 tidak muat sebagai jendela (maks 1840 x 980): diperkecil ke tinggi 980 dengan rasio 16:9.
            Assert.Equal((1742, 980), DisplayResolutions.FitWindow(1920, 1080));
            Assert.Equal((1600, 900), DisplayResolutions.FitWindow(1600, 900));

            // Monitor tanpa mode yang dilaporkan: daftar umum sampai desktop, ditambah resolusi desktop itu sendiri.
            DisplayResolutions.SetAvailable([], 1366, 768);
            Assert.Equal(["1280 x 720", "1366 x 768"], DisplayResolutions.Available.Select(option => option.Label));
        }
        finally
        {
            // Kembalikan daftar semula agar tes lain tidak terpengaruh.
            DisplayResolutions.SetAvailable(original.Select(option => (option.Width, option.Height)), originalWidth, originalHeight);
        }
    }

    /**
     * Penanda crash: ada setelah Arm, hilang setelah Disarm; ResetGraphics hanya mengembalikan grafis.
     * Konteks: LaunchGuard dipasang sebelum menerapkan mode layar baru; jika game crash sebelum Disarm,
     * peluncuran berikutnya mendeteksi WasLastAttemptUnstable = true dan memanggil ResetGraphics() tanpa menghapus audio.
     * Contoh: Fullscreen + VSync=false + MusicVolume=12 -> setelah ResetGraphics menjadi Windowed + VSync=true, MusicVolume tetap 12.
     */
    [Fact]
    public void LaunchGuard_ArmDisarm_AndResetGraphicsKeepsAudio()
    {
        var directory = Path.Combine(Path.GetTempPath(), "pralaya-tests-" + Guid.NewGuid().ToString("N"));
        var markerPath = LaunchGuard.MarkerPathFor(Path.Combine(directory, "settings.json"));
        try
        {
            LaunchGuard.Arm(markerPath);
            Assert.True(LaunchGuard.WasLastAttemptUnstable(markerPath));
            LaunchGuard.Disarm(markerPath);
            Assert.False(LaunchGuard.WasLastAttemptUnstable(markerPath));
        }
        finally
        {
            if ( Directory.Exists(directory) )
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        var settings = new GameSettings { WindowMode = WindowMode.Fullscreen, VSync = false, MusicVolume = 12 };
        settings.ResetGraphics();
        Assert.Equal(WindowMode.Windowed, settings.WindowMode);
        Assert.True(settings.VSync);
        Assert.Equal(12, settings.MusicVolume);
    }

    /**
     * Draft hasil Clone bisa diubah tanpa memengaruhi aslinya; HasSameGraphics hanya peduli pengaturan grafis.
     * Konteks: SettingsScreen menyunting salinan Clone() agar perubahan bisa dibatalkan, dan memakai HasSameGraphics
     * untuk menentukan apakah GraphicsDevice perlu ApplyChanges atau cukup simpan audio saja.
     * Contoh: Mengubah MasterVolume di draft tetap membuat HasSameGraphics == true; mengubah VSync membuatnya false.
     */
    [Fact]
    public void Clone_IsIndependent_AndHasSameGraphicsIgnoresAudio()
    {
        var live = new GameSettings();
        var draft = live.Clone();

        draft.MasterVolume = 10;
        Assert.Equal(new GameSettings().MasterVolume, live.MasterVolume);
        Assert.True(live.HasSameGraphics(draft));

        draft.VSync = !draft.VSync;
        Assert.False(live.HasSameGraphics(draft));
    }

    // Navigasi baris melewati Header dan berputar; ganti tab mengembalikan sorotan ke baris pertama yang bisa dipilih.
    [Fact]
    public void MenuState_MoveRow_SkipsHeadersAndWraps()
    {
        var state = new SettingsMenuState();
        // Baris 0 di GRAPHICS adalah Header "DISPLAY", jadi sorotan awal ada di baris 1.
        Assert.Equal(1, state.SelectedRowIndex);

        // Naik dari baris pertama berputar ke baris terakhir.
        state.MoveRow(-1);
        Assert.Equal(SettingsCatalog.GraphicsRows.Length - 1, state.SelectedRowIndex);

        // Turun dari baris 2 melewati Header "PERFORMANCE" (baris 3) langsung ke baris 4.
        state.SetRow(2);
        state.MoveRow(1);
        Assert.Equal(4, state.SelectedRowIndex);

        state.MoveTab(1);
        Assert.Equal(SettingsTab.Audio, state.CurrentTab);
        Assert.Equal(1, state.SelectedRowIndex);
    }
}

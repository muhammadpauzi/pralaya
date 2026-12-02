using Matek.Core.Settings;
using Matek.Core.UI;

namespace Matek.Core.Tests;

/**
 * Pengujian pengaturan game: aturan perubahan nilai di SettingsCatalog, perapian nilai rusak (Normalize),
 * penyimpanan/pemuatan file JSON, dan navigasi baris di SettingsMenuState.
 */
public sealed class GameSettingsTests
{
    // Pilihan berputar di kedua arah, saklar terbalik, dan slider berhenti di batasnya.
    [Fact]
    public void Adjust_WrapsChoices_FlipsToggles_ClampsSliders()
    {
        var settings = new GameSettings();

        SettingsCatalog.Adjust(settings, SettingId.DisplayMode, -1);
        Assert.Equal(DisplayMode.Fullscreen, settings.DisplayMode);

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

    // Nilai di luar batas dari file yang diedit manual dirapikan kembali ke batas yang sah.
    [Fact]
    public void Normalize_ClampsOutOfRangeValues()
    {
        var settings = new GameSettings
        {
            ResolutionIndex = 99,
            MasterVolume = -5,
            StickDeadzone = 1000,
            DisplayMode = ( DisplayMode )200
        };

        settings.Normalize();

        Assert.Equal(GameSettings.Resolutions.Length - 1, settings.ResolutionIndex);
        Assert.Equal(0, settings.MasterVolume);
        Assert.Equal(SettingsCatalog.StickDeadzoneMax, settings.StickDeadzone);
        Assert.Equal(DisplayMode.Windowed, settings.DisplayMode);
    }

    // Pengaturan yang disimpan harus terbaca kembali sama persis; file rusak menghasilkan pengaturan bawaan.
    [Fact]
    public void Store_RoundTripsAndFallsBackOnCorruptFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), "matek-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var saved = new GameSettings { DisplayMode = DisplayMode.Borderless, MusicVolume = 35, InvertZoom = true };
            Assert.True(GameSettingsStore.Save(path, saved));

            var loaded = GameSettingsStore.Load(path);
            Assert.Equal(DisplayMode.Borderless, loaded.DisplayMode);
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

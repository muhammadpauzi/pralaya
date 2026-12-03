using System.Numerics;
using Pralaya.Core.DevTools;
using Pralaya.Core.Simulation;
using Pralaya.Core.World;

namespace Pralaya.Core.Tests;

/**
 * Pengujian waktu dan suasana tanpa grafis: jam dunia (maju, ganti hari, berhenti saat jeda), bagian hari,
 * siklus cahaya (siang lebih terang dari malam, matahari di atas saat siang, tengah malam tersambung),
 * kabut (pagi paling tebal, MANUAL menimpa AUTO).
 *
 * Kenapa dipisah: Dipisah dari SimulationAndEntitiesTests agar logika kalender/jam (WorldClock), kurva atmosfer
 * (DayNightCycle), dan override DevTools dapat diuji terisolasi tanpa mencampur fisika/kerangka karakter.
 * Konteks: WorldClock diperbarui setiap frame di SimulationWorld.Update (kecuali saat jeda), lalu DayNightCycle
 * dan DevToolsState dibaca oleh renderer untuk menentukan arah matahari, warna langit, dan kepadatan kabut.
 */
public sealed class TimeOfDayTests
{
    /**
     * Kecepatan bawaan: DefaultSecondsPerGameHour detik nyata = 1 jam game. Lewat jam 24 kembali ke 0 dan nomor hari bertambah.
     * Konteks: WorldClock.Advance dipanggil tiap frame dengan delta detik nyata; GameMinutesPerSecond = 0 membekukan jam.
     * Contoh: Jam 23.5 dimajukan 1 jam -> menjadi jam 0.5 pada Day = 2; saat laju 0, dimajukan 600 detik tetap 0.5.
     */
    [Fact]
    public void WorldClock_AdvancesAndWrapsToNextDay()
    {
        var clock = new WorldClock();
        clock.SetTime(23.5f);
        clock.Advance(WorldClock.DefaultSecondsPerGameHour);

        Assert.Equal(0.5f, clock.TimeOfDayHours, 1e-3f);
        Assert.Equal(2, clock.Day);

        clock.GameMinutesPerSecond = 0f;
        clock.Advance(600f);
        Assert.Equal(0.5f, clock.TimeOfDayHours, 1e-3f);
    }

    /**
     * Jam dunia ikut berhenti saat simulasi dijeda.
     * Konteks: Memastikan menu pause membekukan waktu siang/malam bersama seluruh simulasi dunia.
     * Contoh: Update 1 jam game dengan isPaused = true -> TimeOfDayHours tidak berubah; isPaused = false -> bertambah 1 jam.
     */
    [Fact]
    public void SimulationWorld_ClockStopsWhilePaused()
    {
        var world = new SimulationWorld();
        var start = world.Clock.TimeOfDayHours;
        world.Update(WorldClock.DefaultSecondsPerGameHour, Vector2.Zero, isPaused: true);
        Assert.Equal(start, world.Clock.TimeOfDayHours);

        world.Update(WorldClock.DefaultSecondsPerGameHour, Vector2.Zero, isPaused: false);
        Assert.Equal(start + 1f, world.Clock.TimeOfDayHours, 1e-3f);
    }

    /**
     * Jam tombol cepat DevTools selalu berada di bagian hari yang sesuai namanya.
     * Konteks: Tombol preset di panel DevTools melompat ke jam tertentu (PresetHour) dan HUD menampilkan PhaseAt.
     * Parameter: phase adalah bagian hari (Morning, Day, Evening, Night) yang diuji konsistensinya.
     * Contoh: PresetHour(DayPhase.Morning) harus kembali terbaca sebagai DayPhase.Morning oleh WorldClock.PhaseAt.
     */
    [Theory]
    [InlineData(DayPhase.Morning)]
    [InlineData(DayPhase.Day)]
    [InlineData(DayPhase.Evening)]
    [InlineData(DayPhase.Night)]
    public void PresetHour_IsInsideItsPhase(DayPhase phase)
    {
        Assert.Equal(phase, WorldClock.PhaseAt(WorldClock.PresetHour(phase)));
    }

    /**
     * Siang lebih terang dan matahari lebih tinggi daripada malam; jam 0 dan jam 24 sama (tidak ada loncatan warna).
     * Konteks: DayNightCycle.Evaluate menghasilkan AtmosphereSample untuk shader pencahayaan dan langit setiap frame.
     * Contoh: Pada jam 12, kecerahan > 3x malam (jam 0), vektor matahari ternormalisasi dengan Y < -0.9, dan SkyColor(0) == SkyColor(24).
     */
    [Fact]
    public void DayNightCycle_NoonIsBrighterAndMidnightWraps()
    {
        var noon = DayNightCycle.Evaluate(12f, 12f);
        var midnight = DayNightCycle.Evaluate(0f, 0f);

        Assert.True(Brightness(noon) > Brightness(midnight) * 3f);
        Assert.True(noon.SunDirection.Y < -0.9f);
        Assert.Equal(1f, noon.SunDirection.Length(), 1e-4f);
        Assert.Equal(midnight.SkyColor, DayNightCycle.Evaluate(24f, 0f).SkyColor);
    }

    /**
     * Kabut fajar lebih tebal dari kabut siang (pada hari dan variasi yang sama).
     * Konteks: Memberikan suasana embun/kabut pagi yang lebih pekat di jam 06.30 dibandingkan tengah hari jam 13.00.
     * Contoh: FogDensity pada jam 6.5 (totalHours 12) bernilai > 2x FogDensity pada jam 13.0.
     */
    [Fact]
    public void DayNightCycle_MorningMistIsThickerThanNoon()
    {
        Assert.True(DayNightCycle.Evaluate(6.5f, 12f).FogDensity > DayNightCycle.Evaluate(13f, 12f).FogDensity * 2f);
    }

    /**
     * MANUAL menimpa kabut otomatis dan dijepit ke batas; AUTO meneruskan nilai otomatis.
     * Konteks: Memungkinkan pengembang menguji kepadatan kabut ekstrem via DevTools tanpa menunggu jam pagi.
     * Contoh: Saat IsFogOverridden = false, FogDensity(0.02) mengembalikan 0.02; saat true dan disetel 1.0, dijepit ke MaxFogDensity.
     */
    [Fact]
    public void DevTools_FogOverrideReplacesAutomaticDensity()
    {
        var devTools = new DevToolsState();
        Assert.Equal(0.02f, devTools.FogDensity(0.02f));

        devTools.IsFogOverridden = true;
        devTools.SetFogDensityOverride(1f);
        Assert.Equal(DevToolsState.MaxFogDensity, devTools.FogDensity(0.02f));
    }

    // Helper menghitung total kecerahan efektif dari AtmosphereSample (cahaya ambien + kontribusi matahari sesuai sudut tingginya).
    // Parameter: sample adalah hasil evaluasi atmosfer pada jam tertentu dari DayNightCycle.Evaluate.
    private static float Brightness(AtmosphereSample sample) =>
        ( sample.AmbientColor + ( sample.SunColor * -sample.SunDirection.Y ) ).Length();

    // Lampu padam di siang hari, menyala penuh di malam hari, dan berpindah halus saat senja dan fajar.
    [Fact]
    public void LampIntensity_OnAtNight_OffAtDay_FadesAtDuskAndDawn()
    {
        Assert.Equal(0f, DayNightCycle.LampIntensity(12f));
        Assert.Equal(1f, DayNightCycle.LampIntensity(22f));
        Assert.Equal(1f, DayNightCycle.LampIntensity(3f));
        Assert.InRange(DayNightCycle.LampIntensity(18f), 0.1f, 0.9f);
        Assert.InRange(DayNightCycle.LampIntensity(6.5f), 0.1f, 0.9f);
    }
}

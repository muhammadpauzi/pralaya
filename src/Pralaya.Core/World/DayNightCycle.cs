using System.Numerics;

namespace Pralaya.Core.World;

/**
 * Keadaan cahaya dan kabut pada satu waktu (dikirim Engine ke shader tiap frame).
 * - SunDirection: arah sinar DARI matahari/bulan KE tanah (panjang 1).
 * - SunColor / AmbientColor: warna x kekuatan cahaya langsung dan cahaya sekitar (RGB 0..1).
 *   Siang: ambient + sun x (sudut sinar) ~ 1, jadi tekstur tampil dengan warna aslinya.
 * - SkyColor: warna latar dan warna kabut.
 * - FogDensity: kepekatan kabut per meter (0.015 = hampir bening, 0.1 = kabut pagi tebal).
 */
public readonly record struct AtmosphereSample(Vector3 SunDirection, Vector3 SunColor, Vector3 AmbientColor, Vector3 SkyColor, float FogDensity);

/**
 * Siklus siang-malam tanpa GPU: menghitung warna cahaya, langit, arah sinar, dan kabut dari "keyframe" per jam
 * yang dicampur halus, ditambah arah matahari dari jam (terbit jam 6 di timur, tertinggi jam 12, terbenam jam 18 di barat).
 *
 * Kenapa dipisah:
 * Dipisah dari WorldClock karena WorldClock hanya menyimpan dan memajukan angka waktu/hari, sedangkan
 * DayNightCycle adalah fungsi murni (stateless) yang mengubah angka jam menjadi data atmosfer untuk shader.
 *
 * Konteks:
 * Dipanggil tiap frame oleh renderer di Pralaya.Engine menggunakan SimulationWorld.Clock.TimeOfDayHours dan
 * TotalHours, lalu hasilnya dikirim ke shader 3D (dengan FogDensity melewati DevToolsState.FogDensity dulu).
 * Kabut paling tebal saat fajar (embun pagi), tipis siang hari, sedang di malam hari. Kepekatannya juga berubah
 * pelan antar hari memakai noise dari total jam, jadi tidak acak tiap frame.
 *
 * Contoh:
 * Evaluate(timeOfDayHours: 12f, totalHours: 12f) menghasilkan matahari tepat di atas (terang siang),
 * langit biru cerah, dan kabut tipis (~0.015..0.02 per meter).
 */
public static class DayNightCycle
{
    private readonly record struct Keyframe(float Hour, Vector3 Sun, Vector3 Ambient, Vector3 Sky, float Fog);

    // Urut berdasarkan jam; keyframe jam 24 sama dengan jam 0 supaya tengah malam tersambung mulus.
    private static readonly Keyframe[] Keyframes =
    [
        new(0f, new(0.10f, 0.13f, 0.22f), new(0.15f, 0.17f, 0.27f), new(0.04f, 0.05f, 0.09f), 0.035f),
        new(4.5f, new(0.10f, 0.13f, 0.22f), new(0.16f, 0.17f, 0.27f), new(0.06f, 0.07f, 0.11f), 0.05f),
        new(6f, new(0.60f, 0.40f, 0.28f), new(0.34f, 0.31f, 0.36f), new(0.56f, 0.53f, 0.55f), 0.07f),
        new(7.5f, new(0.80f, 0.62f, 0.45f), new(0.46f, 0.44f, 0.47f), new(0.72f, 0.70f, 0.68f), 0.05f),
        new(10f, new(0.66f, 0.63f, 0.58f), new(0.44f, 0.46f, 0.50f), new(0.70f, 0.76f, 0.82f), 0.02f),
        new(14f, new(0.68f, 0.64f, 0.58f), new(0.44f, 0.46f, 0.50f), new(0.70f, 0.76f, 0.82f), 0.015f),
        new(17f, new(0.80f, 0.60f, 0.40f), new(0.42f, 0.40f, 0.42f), new(0.76f, 0.68f, 0.60f), 0.025f),
        new(18.5f, new(0.72f, 0.42f, 0.26f), new(0.34f, 0.29f, 0.32f), new(0.58f, 0.47f, 0.44f), 0.04f),
        new(20f, new(0.14f, 0.15f, 0.27f), new(0.17f, 0.18f, 0.28f), new(0.08f, 0.08f, 0.14f), 0.045f),
        new(24f, new(0.10f, 0.13f, 0.22f), new(0.15f, 0.17f, 0.27f), new(0.04f, 0.05f, 0.09f), 0.035f),
    ];

    // Matahari tidak pernah benar-benar mendatar, supaya sisi atas benda selalu sedikit terkena cahaya.
    private const float MinimumElevation = 0.2f;

    /**
     * Menghitung sampel atmosfer (arah sinar, warna matahari/bulan, ambient, langit, dan kepekatan kabut)
     * pada jam tertentu (timeOfDayHours 0..24) dan total jam sejak hari ke-1 (totalHours untuk variasi kabut harian).
     */
    public static AtmosphereSample Evaluate(float timeOfDayHours, float totalHours)
    {
        var hours = Math.Clamp(timeOfDayHours, 0f, WorldClock.HoursPerDay);
        var next = 1;
        while ( next < Keyframes.Length - 1 && Keyframes[next].Hour < hours )
        {
            next++;
        }

        var from = Keyframes[next - 1];
        var to = Keyframes[next];
        var amount = SmoothStep(( hours - from.Hour ) / ( to.Hour - from.Hour ));
        var fog = Lerp(from.Fog, to.Fog, amount) * DailyFogVariation(totalHours);
        return new AtmosphereSample(
            SunDirectionAt(hours),
            Vector3.Lerp(from.Sun, to.Sun, amount),
            Vector3.Lerp(from.Ambient, to.Ambient, amount),
            Vector3.Lerp(from.Sky, to.Sky, amount),
            fog
        );
    }

    /**
     * Arah sinar: sudut 0 saat jam 6 (timur, +X), 90 derajat jam 12 (atas), 180 derajat jam 18 (barat, -X), sedikit miring
     * ke selatan (+Z) agar bayangan sisi benda terbaca dari kamera isometrik. Malam: bulan di posisi berlawanan, dengan rumus sama.
     */
    public static Vector3 SunDirectionAt(float hours)
    {
        var angle = ( hours - 6f ) / 12f * MathF.PI;
        var elevation = MathF.Sin(angle);
        var across = MathF.Cos(angle);
        // Di bawah cakrawala (malam): pakai bulan, yaitu posisi matahari 12 jam kemudian.
        if ( elevation < 0f )
        {
            elevation = -elevation;
            across = -across;
        }

        var towardLight = new Vector3(across, MathF.Max(elevation, MinimumElevation), 0.35f);
        return -Vector3.Normalize(towardLight);
    }

    /**
     * Kekuatan lampu 0..1 menurut jam: menyala perlahan saat senja (17.5 -> 18.5) dan padam perlahan saat pagi (6 -> 7),
     * seperti lampu rumah yang dinyalakan saat langit mulai gelap. Di antaranya 1 (malam) atau 0 (siang).
     */
    public static float LampIntensity(float timeOfDayHours)
    {
        var hours = Math.Clamp(timeOfDayHours, 0f, WorldClock.HoursPerDay);
        var evening = SmoothStep(hours - 17.5f);
        var morning = 1f - SmoothStep(hours - 6f);
        return MathF.Max(evening, morning);
    }

    // Pengali kabut 0.6..1.4 yang berubah pelan (siklus beberapa jam) dan tidak berulang persis tiap hari.
    private static float DailyFogVariation(float totalHours)
    {
        var slow = MathF.Sin(totalHours * 0.21f) + ( 0.5f * MathF.Sin(( totalHours * 0.077f ) + 1.3f ));
        return 1f + ( 0.4f * ( slow / 1.5f ) );
    }

    private static float SmoothStep(float amount)
    {
        var clamped = Math.Clamp(amount, 0f, 1f);
        return clamped * clamped * ( 3f - ( 2f * clamped ) );
    }

    private static float Lerp(float start, float end, float amount) => start + ( ( end - start ) * amount );
}

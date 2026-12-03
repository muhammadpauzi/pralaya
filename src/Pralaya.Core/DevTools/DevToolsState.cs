namespace Pralaya.Core.DevTools;

/**
 * Pengaturan alat bantu developer saat bermain (tanpa GPU, jadi bisa dipakai dan diuji tanpa layar).
 *
 * Kenapa dipisah:
 * Status debug sementara ini dipisah dari GameSettings (pengaturan permanen pemain) dan dari UI panel
 * di Engine agar tidak tersimpan ke settings.json dan tetap bisa diuji di Pralaya.Core tanpa MonoGame.
 *
 * Konteks:
 * Dimiliki oleh SurvivalGame / SimulationWorld, diubah oleh DevToolsPanel (tombol F1/Back atau pintasan F3/F4),
 * lalu dibaca oleh renderer di Engine saat menggambar collider, wireframe, dan menghitung kabut shader.
 * Waktu dan kecepatan jam tidak disimpan di sini melainkan di SimulationWorld.Clock.
 *
 * Contoh:
 * Menekan F3 memanggil ToggleColliders() -> ShowColliders menjadi true -> Engine menggambar garis hijau
 * di sekitar SimEntity dan StaticCollider.
 */
public sealed class DevToolsState
{
    // Batas kepekatan kabut manual (per meter): 0 = bening, 0.15 = kabut sangat tebal.
    public const float MaxFogDensity = 0.15f;

    public bool ShowColliders { get; private set; }
    public bool ShowWireframe { get; private set; }
    public bool IsFogOverridden { get; set; }
    public float FogDensityOverride { get; private set; } = 0.05f;

    // Membalik status tampilan garis collider (tombol pintas F3).
    public void ToggleColliders() => ShowColliders = !ShowColliders;

    // Membalik status mode gambar rangka garis/wireframe pada mesh 3D (tombol pintas F4).
    public void ToggleWireframe() => ShowWireframe = !ShowWireframe;

    // Mengatur kepekatan kabut manual (density dalam satuan per meter), dijepit ke rentang 0..MaxFogDensity.
    // Contoh: SetFogDensityOverride(0.20f) otomatis dijepit menjadi 0.15f.
    public void SetFogDensityOverride(float density) => FogDensityOverride = Math.Clamp(density, 0f, MaxFogDensity);

    // Kepekatan kabut yang dipakai shader: mengembalikan FogDensityOverride jika IsFogOverridden true,
    // selain itu memakai automaticDensity yang dikirim dari DayNightCycle.
    // Contoh: saat IsFogOverridden = false dan automaticDensity = 0.02f, hasilnya 0.02f.
    public float FogDensity(float automaticDensity) => IsFogOverridden ? FogDensityOverride : automaticDensity;
}

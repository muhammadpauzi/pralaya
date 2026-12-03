using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Nilai cahaya dan kabut satu frame untuk shader (tipe MonoGame).
 *
 * Kenapa dipisah dari AtmosphereSample di Pralaya.Core: Core memakai System.Numerics.Vector3 dan bebas
 * ketergantungan GPU, sedangkan shader membutuhkan Microsoft.Xna.Framework.Vector3 ditambah FogDensity
 * hasil DevTools dan FogTime untuk animasi kabut.
 *
 * Konteks: disusun tiap frame oleh SurvivalGame.CurrentAtmosphere() lalu dikirim ke semua shader dunia
 * (TerrainSplatEffect, LitModelEffect, WaterEffect) agar tanah, model, dan air selalu serasi.
 * Contoh: pada pukul 18.00, DayNightCycle memberi SunColor jingga hangat dan FogColor senja yang sama ke ketiganya.
 */
public readonly record struct AtmosphereFrame(
    Vector3 SunDirection,
    Vector3 SunColor,
    Vector3 AmbientColor,
    Vector3 FogColor,
    float FogDensity,
    Vector2 FogCenter,
    float FogTime);

/**
 * Pengelola 7 parameter Atmosphere.fxh pada satu Effect (TerrainSplat, LitModel, atau Water).
 *
 * Kenapa dipisah: ketiga shader dunia berbagi blok uniform Atmosphere.fxh yang sama; memisahkannya mencegah
 * duplikasi pencarian dan pengisian parameter di setiap kelas Effect.
 * Konteks: dibuat sekali di constructor pembungkus shader saat LoadContent, lalu Apply() dipanggil sekali
 * per frame sebelum menggambar. SetValue hanya menyalin angka, jadi tanpa alokasi memori baru di hot loop.
 */
public sealed class AtmosphereParameters
{
    private readonly EffectParameter _sunDirection;
    private readonly EffectParameter _sunColor;
    private readonly EffectParameter _ambientColor;
    private readonly EffectParameter _fogColor;
    private readonly EffectParameter _fogDensity;
    private readonly EffectParameter _fogCenter;
    private readonly EffectParameter _fogTime;

    /**
     * Mengikat semua parameter atmosfer dari shader yang sudah dimuat.
     * Parameter:
     * - effect: objek shader hasil Content.Load<Effect>.
     * - shaderName: nama file shader (misal "LitModel.fx") untuk pesan error yang jelas jika ada parameter hilang.
     */
    public AtmosphereParameters(Effect effect, string shaderName)
    {
        _sunDirection = Required(effect, "SunDirection", shaderName);
        _sunColor = Required(effect, "SunColor", shaderName);
        _ambientColor = Required(effect, "AmbientColor", shaderName);
        _fogColor = Required(effect, "FogColor", shaderName);
        _fogDensity = Required(effect, "FogDensity", shaderName);
        _fogCenter = Required(effect, "FogCenter", shaderName);
        _fogTime = Required(effect, "FogTime", shaderName);
    }

    /**
     * Menyalin seluruh nilai cahaya dan kabut frame ini ke parameter GPU.
     * Parameter frame dikirim dengan "in" (referensi baca-saja) agar struct tidak disalin berulang kali.
     * Contoh: dipanggil dari TerrainSplatEffect.SetFrame(...) tepat sebelum 25 chunk tanah digambar.
     */
    public void Apply(in AtmosphereFrame frame)
    {
        _sunDirection.SetValue(frame.SunDirection);
        _sunColor.SetValue(frame.SunColor);
        _ambientColor.SetValue(frame.AmbientColor);
        _fogColor.SetValue(frame.FogColor);
        _fogDensity.SetValue(frame.FogDensity);
        _fogCenter.SetValue(frame.FogCenter);
        _fogTime.SetValue(frame.FogTime);
    }

    /**
     * Mencari parameter shader wajib dan gagal cepat saat LoadContent jika tidak ditemukan.
     * Parameter yang tidak terpakai di HLSL otomatis dihapus compiler DXC, jadi pengecekan ini memberi pesan
     * jelas daripada NullReferenceException di tengah Draw. Dipakai juga oleh LitModelEffect, TerrainSplatEffect, dan WaterEffect.
     * Contoh: jika Water.fx lupa memakai "FogTime", pemanggilan ini melempar InvalidOperationException dengan nama "Water.fx".
     */
    public static EffectParameter Required(Effect effect, string name, string shaderName) =>
        effect.Parameters[name] ?? throw new InvalidOperationException($"Parameter shader '{name}' tidak ditemukan di {shaderName}.");
}

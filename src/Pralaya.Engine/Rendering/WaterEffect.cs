using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.World;

namespace Pralaya.Engine.Rendering;

/**
 * Pembungkus shader Content/Assets/Shaders/Water.fx untuk permukaan air kolam/sungai peta.
 *
 * Kenapa dipisah: agar konstanta warna air dangkal/dalam, MaxDepth, dan pengikatan CameraPosition (untuk efek
 * pantulan Fresnel) terisolasi dari SurvivalGame dan tidak dicari ulang lewat string setiap frame.
 * Konteks: dibuat sekali di SurvivalGame.LoadWater() saat LoadContent; tiap frame SetFrame() dipanggil di
 * DrawWater() tepat sebelum WaterMesh.Draw(), setelah semua objek padat selesai digambar. Effect milik
 * ContentManager (dibersihkan saat UnloadContent), jadi tanpa Dispose.
 */
public sealed class WaterEffect
{
    private const string ShaderName = "Water.fx";
    // Hijau kebiruan jernih di tepi, biru gelap di tengah kolam (nilai linear 0..1).
    private static readonly Vector3 ShallowColor = new(0.30f, 0.52f, 0.50f);
    private static readonly Vector3 DeepColor = new(0.06f, 0.18f, 0.24f);

    private readonly EffectParameter _view;
    private readonly EffectParameter _projection;
    private readonly EffectParameter _cameraPosition;
    private readonly AtmosphereParameters _atmosphere;
    private readonly VisionParameters _vision;

    // Effect terikat yang diteruskan ke WaterMesh.Draw(...) saat menggambar air transparan.
    public Effect Effect { get; }

    /**
     * Mengikat parameter kamera, atmosfer, serta warna air dangkal/dalam sekali saat LoadContent.
     * Parameter effect adalah shader Water.fx yang dimuat oleh ContentManager.
     * Contoh: MaxDepth dihitung dari WaterPlaneHeightY - WaterBedDepthY agar kedalaman 0..MaxDepth memudarkan
     * warna secara mulus dari ShallowColor di tepi pantai menuju DeepColor di bagian terdalam.
     */
    public WaterEffect(Effect effect)
    {
        Effect = effect;
        _view = AtmosphereParameters.Required(effect, "View", ShaderName);
        _projection = AtmosphereParameters.Required(effect, "Projection", ShaderName);
        _cameraPosition = AtmosphereParameters.Required(effect, "CameraPosition", ShaderName);
        _atmosphere = new AtmosphereParameters(effect, ShaderName);
        _vision = new VisionParameters(effect, ShaderName);
        AtmosphereParameters.Required(effect, "ShallowColor", ShaderName).SetValue(ShallowColor);
        AtmosphereParameters.Required(effect, "DeepColor", ShaderName).SetValue(DeepColor);
        // Kedalaman terdalam = permukaan air dikurangi dasar kolam (keduanya di bawah 0).
        AtmosphereParameters.Required(effect, "MaxDepth", ShaderName).SetValue(TerrainConstants.WaterPlaneHeightY - TerrainConstants.WaterBedDepthY);
    }

    /**
     * Memperbarui kamera dan atmosfer frame ini sebelum WaterMesh.Draw().
     * Parameter cameraPosition diperlukan shader Water.fx untuk menghitung sudut pandang pantulan langit (Fresnel)
     * dan kilau matahari di atas riak air. vision: garis pandang pemain (air di luar pandangan ikut digelapkan).
     */
    public void SetFrame(Matrix view, Matrix projection, Vector3 cameraPosition, in AtmosphereFrame atmosphere, VisionMap vision)
    {
        _view.SetValue(view);
        _projection.SetValue(projection);
        _cameraPosition.SetValue(cameraPosition);
        _atmosphere.Apply(atmosphere);
        _vision.Apply(vision);
    }
}

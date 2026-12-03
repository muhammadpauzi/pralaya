using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Pembungkus shader Content/Assets/Shaders/LitModel.fx untuk semua model 3D statis (entitas, peti, dinding, furnitur).
 *
 * Kenapa dipisah: agar SurvivalGame tidak perlu memanggil Effect.Parameters["Nama"] berbasis teks di dalam loop Draw
 * yang mahal dan rawan salah ketik. Semua parameter dicari SEKALI di constructor dan disimpan sebagai referensi.
 * Konteks: dibuat sekali di SurvivalGame.LoadEntityModel() saat LoadContent; tiap frame SetFrame() dipanggil di DrawWorld,
 * lalu Draw() dipanggil untuk setiap entitas, wadah dunia, dan model peta. Effect-nya milik ContentManager
 * (dibersihkan otomatis saat UnloadContent), jadi kelas ini tidak perlu Dispose.
 */
public sealed class LitModelEffect : IModelEffect
{
    private const string ShaderName = "LitModel.fx";

    private readonly Effect _effect;
    private readonly EffectParameter _world;
    private readonly EffectParameter _view;
    private readonly EffectParameter _projection;
    private readonly EffectParameter _tint;
    private readonly EffectParameter _glow;
    private readonly EffectParameter _cutHeight;
    private readonly EffectParameter _cameraPosition;
    private readonly AtmosphereParameters _atmosphere;
    private readonly LightingParameters _lighting;
    private readonly VisionParameters _vision;

    // Mengikat parameter matriks, warna pengali, dan atmosfer dari shader LitModel.fx yang dimuat ContentManager.
    public LitModelEffect(Effect effect)
    {
        _effect = effect;
        _world = AtmosphereParameters.Required(effect, "World", ShaderName);
        _view = AtmosphereParameters.Required(effect, "View", ShaderName);
        _projection = AtmosphereParameters.Required(effect, "Projection", ShaderName);
        _tint = AtmosphereParameters.Required(effect, "Tint", ShaderName);
        _glow = AtmosphereParameters.Required(effect, "Glow", ShaderName);
        _cutHeight = AtmosphereParameters.Required(effect, "CutHeight", ShaderName);
        _cameraPosition = AtmosphereParameters.Required(effect, "CameraPosition", ShaderName);
        _atmosphere = new AtmosphereParameters(effect, ShaderName);
        _lighting = new LightingParameters(effect, ShaderName);
        _vision = new VisionParameters(effect, ShaderName);
    }

    /**
     * Dipanggil sekali per frame di SurvivalGame.DrawWorld sebelum menggambar model apa pun.
     * Parameter:
     * - view & projection: matriks kamera aktif dari IsometricCamera; cameraPosition: posisi kamera itu (untuk tutup dinding terpotong).
     * - atmosphere: cahaya matahari, ambient, dan kabut jam dunia saat ini.
     * - shadows: shadow map matahari/lampu dan data lampu frame ini; vision: garis pandang pemain (VisionMap).
     */
    public void SetFrame(Matrix view, Matrix projection, Vector3 cameraPosition, in AtmosphereFrame atmosphere, ShadowRenderer shadows, VisionMap vision)
    {
        _view.SetValue(view);
        _cameraPosition.SetValue(cameraPosition);
        _projection.SetValue(projection);
        _atmosphere.Apply(atmosphere);
        _lighting.Apply(shadows);
        _vision.Apply(vision);
    }

    /**
     * Menggambar satu mesh pada posisi/rotasi/skala worldMatrix dengan warna pengali tint.
     * Contoh: peti di luar jangkauan pemain dikirim dengan tint abu-abu (140, 140, 140) agar tampak redup
     * sekaligus tetap mengikuti pencahayaan siang-malam dan kabut. glow > 0 membuat mesh bercahaya sendiri (lampu menyala).
     * cutHeightMeters < NoCutHeight memotong mesh di ketinggian itu (dinding cutaway). Sisi belakang mesh ikut digambar (CullNone)
     * supaya lubang di atas potongan tertutup "tutup" datar; mode wireframe DevTools dibiarkan apa adanya.
     */
    public void Draw(GraphicsDevice graphicsDevice, StaticGlbMesh mesh, Matrix worldMatrix, Color tint, float glow = 0f, float cutHeightMeters = IModelEffect.NoCutHeight)
    {
        _world.SetValue(worldMatrix);
        _tint.SetValue(tint.ToVector4());
        _glow.SetValue(glow);
        _cutHeight.SetValue(cutHeightMeters);
        var previousRasterizerState = graphicsDevice.RasterizerState;
        var drawsCutCap = cutHeightMeters < IModelEffect.NoCutHeight && previousRasterizerState.FillMode == FillMode.Solid;
        if ( drawsCutCap )
        {
            graphicsDevice.RasterizerState = RasterizerState.CullNone;
        }

        mesh.Draw(graphicsDevice, _effect);
        if ( drawsCutCap )
        {
            graphicsDevice.RasterizerState = previousRasterizerState;
        }
    }
}

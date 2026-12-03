using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.World;

namespace Pralaya.Engine.Rendering;

/**
 * Pembungkus shader Content/Assets/Shaders/TerrainSplat.fx beserta 5 teksturnya (rumput, tanah, pasir, aspal, kerikil).
 *
 * Kenapa dipisah: memisahkan pengikatan 5 tekstur dan konstanta splatting dari SurvivalGame agar loop DrawWorld
 * tetap ringkas dan tidak mengulang pencarian parameter berbasis teks setiap frame.
 * Konteks: dibuat sekali di SurvivalGame.LoadTerrainEffect() saat LoadContent; tiap frame SetFrame() dipanggil di
 * DrawWorld sebelum 25 TerrainChunkMesh digambar. Effect dan tekstur milik ContentManager (dibersihkan otomatis saat
 * UnloadContent), jadi kelas ini tidak perlu Dispose.
 */
public sealed class TerrainSplatEffect
{
    /**
     * Pengaturan tampilan (dipilih dengan melihat hasilnya dari kamera isometrik):
     * - TileScale 0.22: satu gambar tekstur 1k mencakup ~4.55 m (1 / 0.22); butiran rumput/kerikil tetap seukuran aslinya.
     * - NoiseStrength 0.45 + BlendSharpness 0.2: batas tanah berliku mengikuti butiran tekstur, zona campurannya sempit.
     * - VariationScale 0.06: bercak terang-gelap ~16.7 m untuk menyamarkan pengulangan tiap 4.55 m.
     * Contoh: pada koordinat dunia X = 9.1 m, UV tekstur berada di 9.1 * 0.22 = 2.0 (tepat 2 kali pengulangan penuh).
     */
    private const float TileScale = 0.22f;
    private const float NoiseStrength = 0.45f;
    private const float BlendSharpness = 0.2f;
    private const float VariationScale = 0.06f;

    private const string ShaderName = "TerrainSplat.fx";

    private readonly EffectParameter _view;
    private readonly EffectParameter _projection;
    private readonly AtmosphereParameters _atmosphere;
    private readonly LightingParameters _lighting;

    // Effect terikat yang diteruskan ke TerrainChunkMesh.Draw(...) pada setiap frame.
    public Effect Effect { get; }

    /**
     * Mengisi tekstur dan konstanta splatting sekali di LoadContent.
     * Parameter:
     * - effect: shader TerrainSplat.fx yang sudah dikompilasi.
     * - grass, dirt, sand, asphalt, pebbles: 5 tekstur permukaan tanah dari folder Content/Textures/Terrain.
     */
    public TerrainSplatEffect(Effect effect, Texture2D grass, Texture2D dirt, Texture2D sand, Texture2D asphalt, Texture2D pebbles)
    {
        Effect = effect;
        _view = RequiredParameter(effect, "View");
        _projection = RequiredParameter(effect, "Projection");
        _atmosphere = new AtmosphereParameters(effect, ShaderName);
        _lighting = new LightingParameters(effect, ShaderName);
        // Titik tanah sudah di posisi dunia, jadi World selalu Identity.
        RequiredParameter(effect, "World").SetValue(Matrix.Identity);
        RequiredParameter(effect, "TileScale").SetValue(TileScale);
        RequiredParameter(effect, "NoiseStrength").SetValue(NoiseStrength);
        RequiredParameter(effect, "BlendSharpness").SetValue(BlendSharpness);
        RequiredParameter(effect, "VariationScale").SetValue(VariationScale);
        // Kerikil penuh di dasar sungai terdalam (WaterBedDepthY bernilai negatif).
        RequiredParameter(effect, "RiverBedDepth").SetValue(-TerrainConstants.WaterBedDepthY);
        RequiredParameter(effect, "GrassTexture").SetValue(grass);
        RequiredParameter(effect, "DirtTexture").SetValue(dirt);
        RequiredParameter(effect, "SandTexture").SetValue(sand);
        RequiredParameter(effect, "AsphaltTexture").SetValue(asphalt);
        RequiredParameter(effect, "PebblesTexture").SetValue(pebbles);
    }

    /**
     * Dipanggil sekali per frame di SurvivalGame.DrawWorld sebelum menggambar semua chunk tanah.
     * Parameter view dan projection berasal dari IsometricCamera, atmosphere dari CurrentAtmosphere(),
     * dan shadows (bayangan matahari + lampu) dari ShadowRenderer.
     */
    public void SetFrame(Matrix view, Matrix projection, in AtmosphereFrame atmosphere, ShadowRenderer shadows)
    {
        _view.SetValue(view);
        _projection.SetValue(projection);
        _atmosphere.Apply(atmosphere);
        _lighting.Apply(shadows);
    }

    /**
     * Memasang tekstur ambient occlusion tanah (GroundOcclusion.Bake) beserta area dunia yang dicakupnya.
     * Dipanggil sekali setelah dunia dibuat; strength 0.825 = sudut tergelap kehilangan ~82% cahaya langit.
     */
    public void SetGroundOcclusion(Texture2D occlusionMap, Vector2 worldOrigin, float worldSizeMeters, float strength = 0.825f)
    {
        RequiredParameter(Effect, "GroundOcclusionMap").SetValue(occlusionMap);
        RequiredParameter(Effect, "GroundOcclusionOrigin").SetValue(worldOrigin);
        RequiredParameter(Effect, "GroundOcclusionInverseSize").SetValue(1f / worldSizeMeters);
        RequiredParameter(Effect, "GroundOcclusionStrength").SetValue(strength);
    }

    private static EffectParameter RequiredParameter(Effect effect, string name) => AtmosphereParameters.Required(effect, name, ShaderName);
}

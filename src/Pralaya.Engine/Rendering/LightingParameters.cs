using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Parameter Lighting.fxh (bayangan matahari + lampu) pada satu Effect penerima (TerrainSplat atau LitModel),
 * dicari sekali di constructor. Apply menyalin data ShadowRenderer frame ini, tanpa memori baru.
 */
public sealed class LightingParameters
{
    /**
     * Bias dan geser normal dalam satuan piksel bayangan: cukup besar untuk menghapus "jerawat" bayangan (shadow acne)
     * di permukaan datar, cukup kecil agar bayangan tetap menempel ke kaki benda.
     */
    // Filter PCF menjangkau 3 piksel dari titik uji, jadi toleransinya ikut sebesar itu (lihat ShadowCompare di Lighting.fxh).
    private const float SunBiasTexels = 3f;
    private const float SunNormalOffsetTexels = 3f;
    private const float LampBiasMeters = 0.03f;
    private const float LampNormalOffsetMeters = 0.03f;

    private readonly EffectParameter _sunViewProjection;
    private readonly EffectParameter _sunOrigin;
    private readonly EffectParameter _sunRange;
    private readonly EffectParameter _sunBias;
    private readonly EffectParameter _sunTexelSize;
    private readonly EffectParameter _sunNormalOffset;
    private readonly EffectParameter _sunMap;
    private readonly EffectParameter _lampPositions;
    private readonly EffectParameter _lampColors;
    private readonly EffectParameter _lampViewProjections;
    private readonly EffectParameter _lampBias;
    private readonly EffectParameter _lampTexelSize;
    private readonly EffectParameter _lampNormalOffset;
    private readonly EffectParameter[] _lampMaps = new EffectParameter[ShadowRenderer.MaxLamps];

    public LightingParameters(Effect effect, string shaderName)
    {
        _sunViewProjection = AtmosphereParameters.Required(effect, "SunShadowViewProjection", shaderName);
        _sunOrigin = AtmosphereParameters.Required(effect, "SunShadowOrigin", shaderName);
        _sunRange = AtmosphereParameters.Required(effect, "SunShadowRange", shaderName);
        _sunBias = AtmosphereParameters.Required(effect, "SunShadowBias", shaderName);
        _sunTexelSize = AtmosphereParameters.Required(effect, "SunShadowTexelSize", shaderName);
        _sunNormalOffset = AtmosphereParameters.Required(effect, "SunShadowNormalOffset", shaderName);
        _sunMap = AtmosphereParameters.Required(effect, "SunShadowMap", shaderName);
        _lampPositions = AtmosphereParameters.Required(effect, "LampPositions", shaderName);
        _lampColors = AtmosphereParameters.Required(effect, "LampColors", shaderName);
        _lampViewProjections = AtmosphereParameters.Required(effect, "LampShadowViewProjections", shaderName);
        _lampBias = AtmosphereParameters.Required(effect, "LampShadowBias", shaderName);
        _lampTexelSize = AtmosphereParameters.Required(effect, "LampShadowTexelSize", shaderName);
        _lampNormalOffset = AtmosphereParameters.Required(effect, "LampShadowNormalOffset", shaderName);
        for ( var lampIndex = 0; lampIndex < ShadowRenderer.MaxLamps; lampIndex++ )
        {
            _lampMaps[lampIndex] = AtmosphereParameters.Required(effect, $"LampShadowMap{lampIndex}", shaderName);
        }
    }

    public void Apply(ShadowRenderer shadows)
    {
        _sunViewProjection.SetValue(shadows.SunViewProjection);
        _sunOrigin.SetValue(shadows.SunOrigin);
        _sunRange.SetValue(ShadowRenderer.SunRange);
        _sunBias.SetValue(shadows.SunTexelMeters * SunBiasTexels / ShadowRenderer.SunRange);
        _sunTexelSize.SetValue(ShadowRenderer.SunTexelSize);
        _sunNormalOffset.SetValue(shadows.SunTexelMeters * SunNormalOffsetTexels);
        _sunMap.SetValue(shadows.SunMap);

        _lampPositions.SetValue(shadows.LampPositions);
        _lampColors.SetValue(shadows.LampColors);
        _lampViewProjections.SetValue(shadows.LampViewProjections);
        // Bias lampu dalam satuan 0..1 dari jangkauan lampu; semua lampu memakai jangkauan yang sama (LampRadiusMeters).
        var lampRange = MathF.Max(shadows.LampPositions[0].W, 1f);
        _lampBias.SetValue(LampBiasMeters / lampRange);
        _lampTexelSize.SetValue(ShadowRenderer.LampTexelSize);
        _lampNormalOffset.SetValue(LampNormalOffsetMeters);
        for ( var lampIndex = 0; lampIndex < ShadowRenderer.MaxLamps; lampIndex++ )
        {
            _lampMaps[lampIndex].SetValue(shadows.LampMap(lampIndex));
        }
    }
}

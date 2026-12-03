using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.World;

namespace Pralaya.Engine.Rendering;

/**
 * Parameter Vision.fxh (garis pandang pemain) pada satu Effect penerima (TerrainSplat, LitModel, Water), dicari sekali
 * di constructor. Apply menyalin data VisionMap frame ini, tanpa memori baru.
 */
public sealed class VisionParameters
{
    private readonly EffectParameter _map;
    private readonly EffectParameter _eye;
    private readonly EffectParameter _forward;
    private readonly EffectParameter _cosHalfAngle;
    private readonly EffectParameter _coneRounding;
    private readonly EffectParameter _bodyRadius;
    private readonly EffectParameter _strength;
    private readonly EffectParameter _rayCount;

    public VisionParameters(Effect effect, string shaderName)
    {
        _map = AtmosphereParameters.Required(effect, "VisionMap", shaderName);
        _eye = AtmosphereParameters.Required(effect, "VisionEye", shaderName);
        _forward = AtmosphereParameters.Required(effect, "VisionForward", shaderName);
        _cosHalfAngle = AtmosphereParameters.Required(effect, "VisionCosHalfAngle", shaderName);
        _coneRounding = AtmosphereParameters.Required(effect, "VisionConeRounding", shaderName);
        _bodyRadius = AtmosphereParameters.Required(effect, "VisionBodyRadius", shaderName);
        _strength = AtmosphereParameters.Required(effect, "VisionStrength", shaderName);
        _rayCount = AtmosphereParameters.Required(effect, "VisionRayCount", shaderName);
    }

    public void Apply(VisionMap vision)
    {
        _map.SetValue(vision.Texture);
        _eye.SetValue(vision.Eye);
        _forward.SetValue(vision.Forward);
        _cosHalfAngle.SetValue(MathF.Cos(LineOfSight.HalfFieldOfViewRadians));
        _coneRounding.SetValue(LineOfSight.ConeRoundingMeters);
        _bodyRadius.SetValue(LineOfSight.BodyRadiusMeters);
        _strength.SetValue(1f);
        _rayCount.SetValue(( float )LineOfSight.RayCount);
    }
}

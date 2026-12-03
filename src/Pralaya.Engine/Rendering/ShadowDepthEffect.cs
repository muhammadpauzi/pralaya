using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Pembungkus shader Content/Assets/Shaders/ShadowDepth.fx: menggambar mesh ke shadow map yang sedang aktif.
 * Kamera cahaya diatur ShadowRenderer lewat SetLight sebelum tiap pass. Effect milik ContentManager, jadi tanpa Dispose.
 */
public sealed class ShadowDepthEffect : IModelEffect
{
    private const string ShaderName = "ShadowDepth.fx";

    private readonly Effect _effect;
    private readonly EffectParameter _world;
    private readonly EffectParameter _viewProjection;
    private readonly EffectParameter _origin;
    private readonly EffectParameter _range;

    public ShadowDepthEffect(Effect effect)
    {
        _effect = effect;
        _world = AtmosphereParameters.Required(effect, "World", ShaderName);
        _viewProjection = AtmosphereParameters.Required(effect, "ShadowViewProjection", ShaderName);
        _origin = AtmosphereParameters.Required(effect, "ShadowOrigin", ShaderName);
        _range = AtmosphereParameters.Required(effect, "ShadowRange", ShaderName);
    }

    public void SetLight(Matrix viewProjection, Vector3 origin, float range)
    {
        _viewProjection.SetValue(viewProjection);
        _origin.SetValue(origin);
        _range.SetValue(range);
    }

    public void Draw(GraphicsDevice graphicsDevice, StaticGlbMesh mesh, Matrix worldMatrix, Color tint, float glow = 0f, float cutHeightMeters = IModelEffect.NoCutHeight)
    {
        _world.SetValue(worldMatrix);
        mesh.Draw(graphicsDevice, _effect);
    }
}

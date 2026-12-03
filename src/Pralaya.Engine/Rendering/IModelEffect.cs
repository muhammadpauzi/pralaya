using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Cara menggambar satu StaticGlbMesh di satu posisi. Dipakai bersama oleh LitModelEffect (gambar ke layar) dan
 * ShadowDepthEffect (gambar ke shadow map), supaya daftar benda yang digambar cukup ditulis sekali di SurvivalGame.
 * tint dan glow hanya dipakai saat menggambar ke layar; shadow map mengabaikannya.
 */
public interface IModelEffect
{
    void Draw(GraphicsDevice graphicsDevice, StaticGlbMesh mesh, Matrix worldMatrix, Color tint, float glow = 0f);
}

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Cara menggambar satu StaticGlbMesh di satu posisi. Dipakai bersama oleh LitModelEffect (gambar ke layar) dan
 * ShadowDepthEffect (gambar ke shadow map), supaya daftar benda yang digambar cukup ditulis sekali di SurvivalGame.
 * tint, glow, dan cutHeightMeters hanya dipakai saat menggambar ke layar; shadow map mengabaikannya
 * (dinding yang dipotong tetap memberi bayangan utuh, jadi cahaya ruangan tidak berubah saat dinding terpotong).
 */
public interface IModelEffect
{
    // Nilai cutHeightMeters untuk model yang tidak dipotong (jauh di atas benda mana pun).
    const float NoCutHeight = 1000f;

    void Draw(GraphicsDevice graphicsDevice, StaticGlbMesh mesh, Matrix worldMatrix, Color tint, float glow = 0f, float cutHeightMeters = IModelEffect.NoCutHeight);
}

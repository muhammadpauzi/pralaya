using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.Rendering;

/// <summary>
/// Merender model 3D rigid langsung ke RenderTarget2D untuk thumbnail inventori dan paperdoll karakter.
/// </summary>
public sealed class ItemThumbnailRenderer
{
    private readonly GraphicsDevice _graphicsDevice;

    public ItemThumbnailRenderer(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
    }

    public RenderTarget2D RenderModelThumbnail(Model model, int thumbnailSize = 128, float yawRadians = 0.6f)
    {
        var renderTarget = new RenderTarget2D(
            _graphicsDevice,
            thumbnailSize,
            thumbnailSize,
            mipMap: false,
            preferredFormat: SurfaceFormat.Color,
            preferredDepthFormat: DepthFormat.Depth24
        );

        // Simpan target render sebelumnya agar bisa dikembalikan setelah thumbnail selesai digambar
        RenderTargetBinding[] previousTargets = _graphicsDevice.GetRenderTargets();
        _graphicsDevice.SetRenderTarget(renderTarget);
        _graphicsDevice.Clear(Color.Transparent);

        Matrix worldMatrix = Matrix.CreateRotationY(yawRadians);
        Matrix viewMatrix = Matrix.CreateLookAt(new Vector3(0f, 0.7f, 1.8f), new Vector3(0f, 0.35f, 0f), Vector3.Up);
        Matrix projectionMatrix = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(38f), 1.0f, 0.05f, 20f);

        foreach ( ModelMesh mesh in model.Meshes )
        {
            foreach ( BasicEffect basicEffect in mesh.Effects )
            {
                basicEffect.EnableDefaultLighting();
                basicEffect.World = worldMatrix;
                basicEffect.View = viewMatrix;
                basicEffect.Projection = projectionMatrix;
            }

            mesh.Draw();
        }

        _graphicsDevice.SetRenderTargets(previousTargets);
        return renderTarget;
    }
}

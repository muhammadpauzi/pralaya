using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.Rendering;

/// <summary>
/// Blur latar tanpa shader: scene dirender di 1/2 resolusi, lalu diperkecil 2x berulang sampai 1/32
/// dan diperbesar kembali 2x per langkah. Tiap langkah bilinear 2x = rata-rata 2x2, sehingga rantainya
/// menghasilkan blur lebar yang halus (bukan kotak-kotak seperti upscale sekali jalan).
/// </summary>
public sealed class BlurredBackdrop : IDisposable
{
    // Level 0 = 1/2 resolusi (punya depth untuk pass 3D), level 1..4 = 1/4, 1/8, 1/16, 1/32
    private readonly RenderTarget2D?[] _levels = new RenderTarget2D?[5];

    /// <summary>Pasang target scene; panggil sebelum menggambar dunia 3D.</summary>
    public void BeginScene(GraphicsDevice graphicsDevice)
    {
        EnsureTargets(graphicsDevice);
        graphicsDevice.SetRenderTarget(_levels[0]);
    }

    /// <summary>Jalankan rantai blur dan kembalikan tekstur hasil (1/2 resolusi) siap di-upscale ke layar.</summary>
    public Texture2D Resolve(GraphicsDevice graphicsDevice, SpriteBatch spriteBatch)
    {
        for (int levelIndex = 1; levelIndex < _levels.Length; levelIndex++)
        {
            Blit(graphicsDevice, spriteBatch, _levels[levelIndex - 1]!, _levels[levelIndex]!);
        }

        // Isi level besar sudah tidak dibutuhkan, jadi target yang sama dipakai ulang untuk jalur naik
        for (int levelIndex = _levels.Length - 1; levelIndex > 0; levelIndex--)
        {
            Blit(graphicsDevice, spriteBatch, _levels[levelIndex]!, _levels[levelIndex - 1]!);
        }

        graphicsDevice.SetRenderTarget(null);
        return _levels[0]!;
    }

    public void Dispose()
    {
        foreach (RenderTarget2D? level in _levels)
        {
            level?.Dispose();
        }
    }

    private static void Blit(GraphicsDevice graphicsDevice, SpriteBatch spriteBatch, Texture2D source, RenderTarget2D destination)
    {
        graphicsDevice.SetRenderTarget(destination);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, null, null);
        spriteBatch.Draw(source, new Rectangle(0, 0, destination.Width, destination.Height), Color.White);
        spriteBatch.End();
    }

    private void EnsureTargets(GraphicsDevice graphicsDevice)
    {
        int sceneWidth = Math.Max(1, graphicsDevice.Viewport.Width / 2);
        int sceneHeight = Math.Max(1, graphicsDevice.Viewport.Height / 2);
        if (_levels[0] is not null && _levels[0]!.Width == sceneWidth && _levels[0]!.Height == sceneHeight)
        {
            return;
        }

        // Alokasi hanya saat ukuran window berubah, tidak setiap frame
        Dispose();
        for (int levelIndex = 0; levelIndex < _levels.Length; levelIndex++)
        {
            _levels[levelIndex] = new RenderTarget2D(
                graphicsDevice,
                Math.Max(1, sceneWidth >> levelIndex),
                Math.Max(1, sceneHeight >> levelIndex),
                false,
                SurfaceFormat.Color,
                levelIndex == 0 ? DepthFormat.Depth24 : DepthFormat.None
            );
        }
    }
}

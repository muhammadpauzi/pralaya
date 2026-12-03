using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.World;

namespace Pralaya.Engine.Rendering;

/**
 * Tekstur garis pandang untuk Vision.fxh: LineOfSight.RayCount x 1 piksel, tiap piksel = jarak (meter) dari mata pemain
 * ke dinding pertama di sudut itu. Format Single (float 32-bit, sama dengan shadow map); shader mencampur antar piksel sendiri.
 * Tekstur dan buffer dibuat sekali; Upload dipanggil sekali per frame sebelum dunia digambar, tanpa memori baru.
 * IDisposable karena teksturnya ada di memori GPU.
 */
public sealed class VisionMap : IDisposable
{
    private readonly Texture2D _texture;

    public VisionMap(GraphicsDevice graphicsDevice)
    {
        _texture = new Texture2D(graphicsDevice, LineOfSight.RayCount, 1, false, SurfaceFormat.Single);
        // Isi awal: tidak ada dinding di mana pun.
        var empty = new float[LineOfSight.RayCount];
        Array.Fill(empty, LineOfSight.MaxDistanceMeters);
        _texture.SetData(empty);
    }

    public Texture2D Texture => _texture;
    // Posisi kaki pemain (X, tinggi kaki, Z).
    public Vector3 Eye { get; private set; }
    public Vector2 Forward { get; private set; } = Vector2.UnitY;

    public void Upload(LineOfSight sight, float footHeight)
    {
        _texture.SetData(sight.Distances);
        Eye = new Vector3(sight.Eye.X, footHeight, sight.Eye.Y);
        Forward = new Vector2(sight.Forward.X, sight.Forward.Y);
    }

    public void Dispose() => _texture.Dispose();
}

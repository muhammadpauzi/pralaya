using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Entities;
using Pralaya.Core.Physics;
using Pralaya.Core.Simulation;

namespace Pralaya.Engine.Rendering;

/**
 * DevTools (F3): menggambar garis collider di dunia 3D supaya ukuran tabrakan bisa dicocokkan dengan model.
 * - Entitas hidup: tabung (lingkaran bawah, lingkaran atas, 4 garis tegak). Hijau = pemain, kuning = entitas lain.
 * - Penghalang diam: kotak (12 rusuk) atau tabung, biru muda.
 *
 * Kenapa dipisah: agar logika penyusunan vertex garis debug dan BasicEffect-nya tidak mengotori SurvivalGame.DrawWorld().
 * Konteks: dibuat sekali di SurvivalGame.LoadContent(), dipanggil paling akhir di DrawWorld() hanya saat
 * _devTools.ShowColliders bernilai true (tombol F3 atau panel DevTools), dan dibersihkan di UnloadContent().
 * Semua titik garis ditulis ulang tiap frame ke satu array yang dipesan sekali di constructor (tanpa memori baru),
 * lalu digambar dengan satu draw call LineList. Garis digambar tanpa depth test agar tetap terlihat walau tertutup model.
 * Contoh: pemain di (12, 0, 12) dengan Radius 0.35 m dan Height 1.75 m digambar sebagai tabung hijau 24 segmen dari Y = 0.02 m hingga 1.75 m.
 */
public sealed class DebugColliderRenderer : IDisposable
{
    // Alas garis sedikit di atas tanah supaya tidak berkedip bertumpuk dengan permukaan tanah (z-fighting).
    public const float GroundOffsetMeters = 0.02f;
    private const int CircleSegments = 24;
    private const int SideLineCount = 4;
    // Tiap garis = 2 titik: 2 lingkaran x CircleSegments garis + garis tegak.
    private const int CylinderVertexCount = ( ( CircleSegments * 2 ) + SideLineCount ) * 2;
    private const int BoxVertexCount = 12 * 2;
    private const int MaxCylinders = 64;
    private const int MaxBoxes = 128;
    private static readonly Color PlayerColor = new(80, 255, 120);
    private static readonly Color EntityColor = new(255, 220, 60);
    private static readonly Color StaticColor = new(90, 200, 255);

    private readonly VertexPositionColor[] _vertices = new VertexPositionColor[( MaxCylinders * CylinderVertexCount ) + ( MaxBoxes * BoxVertexCount )];
    // Titik lingkaran berjari-jari 1 (cos, sin), dihitung sekali agar tidak memanggil fungsi trigonometri tiap frame.
    private readonly Vector2[] _unitCircle = new Vector2[CircleSegments];
    private readonly BasicEffect _effect;
    private int _vertexCount;

    // Menyiapkan BasicEffect berwarna per titik (tanpa cahaya/tekstur) dan tabel sudut lingkaran 24 segmen sekali di LoadContent.
    public DebugColliderRenderer(GraphicsDevice graphicsDevice)
    {
        _effect = new BasicEffect(graphicsDevice)
        {
            VertexColorEnabled = true,
            LightingEnabled = false,
            TextureEnabled = false,
        };

        for ( var segmentIndex = 0; segmentIndex < CircleSegments; segmentIndex++ )
        {
            var angle = segmentIndex * MathF.Tau / CircleSegments;
            _unitCircle[segmentIndex] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }
    }

    /**
     * Menyusun garis semua collider dunia dari SimulationWorld lalu menggambarnya dalam satu draw call LineList.
     * Parameter:
     * - graphicsDevice: perangkat GPU untuk menggambar primitive garis.
     * - world: sumber posisi/ukuran collider entitas hidup dan penghalang statis (dinding/furnitur).
     * - view & projection: matriks kamera aktif dari IsometricCamera agar garis menempel tepat di dunia 3D.
     */
    public void Draw(GraphicsDevice graphicsDevice, SimulationWorld world, Matrix view, Matrix projection)
    {
        _vertexCount = 0;
        var entities = world.Entities;
        for ( var entityIndex = 0; entityIndex < entities.Count; entityIndex++ )
        {
            var entity = entities[entityIndex];
            if ( entity.IsAlive )
            {
                var color = entity.Kind == EntityKind.Player ? PlayerColor : EntityColor;
                AddCylinder(entity.Position.X, entity.Position.Y, entity.Position.Z, entity.Radius, entity.Height, color);
            }
        }

        var colliders = world.StaticColliders;
        for ( var colliderIndex = 0; colliderIndex < colliders.Count; colliderIndex++ )
        {
            var collider = colliders[colliderIndex];
            if ( collider.Shape == ColliderShape.Box )
            {
                // Collider Core memakai System.Numerics.Vector2 (Y = Z dunia), jadi diteruskan sebagai angka biasa.
                AddBox(
                    collider.Center.X - collider.HalfExtents.X,
                    collider.Center.Y - collider.HalfExtents.Y,
                    collider.Center.X + collider.HalfExtents.X,
                    collider.Center.Y + collider.HalfExtents.Y,
                    collider.Height,
                    StaticColor
                );
            }
            else
            {
                AddCylinder(collider.Center.X, 0f, collider.Center.Y, collider.Radius, collider.Height, StaticColor);
            }
        }

        if ( _vertexCount == 0 )
        {
            return;
        }

        _effect.World = Matrix.Identity;
        _effect.View = view;
        _effect.Projection = projection;
        graphicsDevice.BlendState = BlendState.Opaque;
        graphicsDevice.DepthStencilState = DepthStencilState.None;
        graphicsDevice.RasterizerState = RasterizerState.CullNone;
        foreach ( var pass in _effect.CurrentTechnique.Passes )
        {
            pass.Apply();
            graphicsDevice.DrawUserPrimitives(PrimitiveType.LineList, _vertices, 0, _vertexCount / 2);
        }
    }

    public void Dispose() => _effect.Dispose();

    // Tabung tegak: alas di (baseY + GroundOffsetMeters), puncak di (baseY + height). Dilewati jika array sudah penuh.
    private void AddCylinder(float centerX, float baseY, float centerZ, float radius, float height, Color color)
    {
        if ( _vertexCount + CylinderVertexCount > _vertices.Length )
        {
            return;
        }

        var bottomY = baseY + GroundOffsetMeters;
        var topY = baseY + height;
        for ( var segmentIndex = 0; segmentIndex < CircleSegments; segmentIndex++ )
        {
            var current = _unitCircle[segmentIndex] * radius;
            var next = _unitCircle[( segmentIndex + 1 ) % CircleSegments] * radius;
            AddLine(new Vector3(centerX + current.X, bottomY, centerZ + current.Y), new Vector3(centerX + next.X, bottomY, centerZ + next.Y), color);
            AddLine(new Vector3(centerX + current.X, topY, centerZ + current.Y), new Vector3(centerX + next.X, topY, centerZ + next.Y), color);
        }

        // Garis tegak di 4 arah (0, 90, 180, 270 derajat) supaya bentuk tabung terbaca dari sudut kamera isometrik.
        for ( var sideIndex = 0; sideIndex < SideLineCount; sideIndex++ )
        {
            var point = _unitCircle[sideIndex * ( CircleSegments / SideLineCount )] * radius;
            AddLine(new Vector3(centerX + point.X, bottomY, centerZ + point.Y), new Vector3(centerX + point.X, topY, centerZ + point.Y), color);
        }
    }

    // Kotak dari sudut (minimumX, minimumZ) ke (maximumX, maximumZ) di bidang tanah, tinggi height dari tanah.
    private void AddBox(float minimumX, float minimumZ, float maximumX, float maximumZ, float height, Color color)
    {
        if ( _vertexCount + BoxVertexCount > _vertices.Length )
        {
            return;
        }

        for ( var levelIndex = 0; levelIndex < 2; levelIndex++ )
        {
            var y = levelIndex == 0 ? GroundOffsetMeters : height;
            AddLine(new Vector3(minimumX, y, minimumZ), new Vector3(maximumX, y, minimumZ), color);
            AddLine(new Vector3(maximumX, y, minimumZ), new Vector3(maximumX, y, maximumZ), color);
            AddLine(new Vector3(maximumX, y, maximumZ), new Vector3(minimumX, y, maximumZ), color);
            AddLine(new Vector3(minimumX, y, maximumZ), new Vector3(minimumX, y, minimumZ), color);
        }

        AddLine(new Vector3(minimumX, GroundOffsetMeters, minimumZ), new Vector3(minimumX, height, minimumZ), color);
        AddLine(new Vector3(maximumX, GroundOffsetMeters, minimumZ), new Vector3(maximumX, height, minimumZ), color);
        AddLine(new Vector3(maximumX, GroundOffsetMeters, maximumZ), new Vector3(maximumX, height, maximumZ), color);
        AddLine(new Vector3(minimumX, GroundOffsetMeters, maximumZ), new Vector3(minimumX, height, maximumZ), color);
    }

    private void AddLine(Vector3 start, Vector3 end, Color color)
    {
        _vertices[_vertexCount++] = new VertexPositionColor(start, color);
        _vertices[_vertexCount++] = new VertexPositionColor(end, color);
    }
}

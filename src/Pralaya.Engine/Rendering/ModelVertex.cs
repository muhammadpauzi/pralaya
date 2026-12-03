using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Satu titik mesh model .glb: posisi, normal (arah permukaan untuk cahaya), warna dasar material, dan UV.
 *
 * Kenapa dipisah: MonoGame tidak punya tipe vertex bawaan yang berisi keempatnya sekaligus, jadi tata letak byte-nya
 * didefinisikan sendiri di VertexDeclaration agar cocok dengan input vertex shader LitModel.fx.
 * Konteks: diisi di CPU oleh GlbModelLoader dan StaticGlbMesh.CreateBox, lalu diunggah ke VertexBuffer GPU di StaticGlbMesh.
 * Warna material disimpan per titik (bukan parameter shader) supaya satu model dengan beberapa material
 * (mis. baju dan celana) tetap bisa digambar dengan satu draw call.
 * LayoutKind.Sequential + Pack = 1 menjamin urutan field di memori sama persis dengan offset di bawah (0, 12, 24, 28).
 * Contoh: 1 titik berukuran tepat 36 byte (12 byte Position + 12 byte Normal + 4 byte Color + 8 byte TextureCoordinate).
 */
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ModelVertex : IVertexType
{
    public Vector3 Position;
    public Vector3 Normal;
    public Color Color;
    public Vector2 TextureCoordinate;

    public static readonly VertexDeclaration Declaration = new(
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
        new VertexElement(24, VertexElementFormat.Color, VertexElementUsage.Color, 0),
        new VertexElement(28, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0)
    );

    // Menyusun satu titik model lengkap dari posisi 3D, arah normal permukaan, warna material, dan koordinat UV.
    public ModelVertex(Vector3 position, Vector3 normal, Color color, Vector2 textureCoordinate)
    {
        Position = position;
        Normal = normal;
        Color = color;
        TextureCoordinate = textureCoordinate;
    }

    readonly VertexDeclaration IVertexType.VertexDeclaration => Declaration;
}

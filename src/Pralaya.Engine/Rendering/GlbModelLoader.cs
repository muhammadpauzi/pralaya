using System.Buffers.Binary;
using System.Text.Json;
using Microsoft.Xna.Framework;

namespace Pralaya.Engine.Rendering;

// Hasil baca .glb di memori CPU: titik (sudah di ruang model akhir) dan indeks segitiga, siap diunggah ke GPU.
public sealed record GlbMeshData(ModelVertex[] Vertices, int[] Indices);

/**
 * Pembaca file .glb (glTF 2.0 biner) untuk mesh statis hasil ekspor Blender, tanpa library tambahan.
 * Format .glb = header 12 byte, lalu potongan (chunk) JSON (penjelasan isi) dan potongan BIN (angka mentah).
 * JSON menunjuk ke "accessor" -> "bufferView" -> potongan BIN, jadi angka posisi/normal/UV/indeks dibaca langsung dari sana.
 *
 * Kenapa dipisah dari StaticGlbMesh: parsing format biner/JSON murni di CPU dipisahkan dari urusan GPU (VertexBuffer),
 * sehingga pembacaan data mentah bisa diuji atau dipakai tanpa GraphicsDevice.
 * Konteks: dipanggil sekali saat LoadContent melalui StaticGlbMesh.Load(...) untuk memuat model karakter dan peta
 * (dummy_person.glb, wall_solid.glb, furnitur), jadi aman memakai alokasi sementara (List, JsonDocument).
 *
 * Yang didukung (cukup untuk pipeline Blender di docs/specs/blender-glb-pipeline.md):
 * - Semua node scene beserta anaknya; transformasi node (translation/rotation/scale atau matrix) DIBAKAR ke titik.
 *   Contoh: dummy_person.glb menyimpan skala (0.25, 0.875, 0.25) di node, bukan di mesh; hasilnya langsung setinggi 1.75 m.
 * - Primitive segitiga: POSITION (wajib), NORMAL, TEXCOORD_0, indeks 8/16/32-bit, warna baseColorFactor material.
 * Yang tidak didukung (melempar InvalidDataException): buffer file luar (.gltf + .bin), sparse accessor.
 * Tekstur, tulang (skin), dan animasi belum dibaca.
 */
public static class GlbModelLoader
{
    private const uint GlbMagic = 0x46546C67;
    private const uint JsonChunkType = 0x4E4F534A;
    private const uint BinaryChunkType = 0x004E4942;
    private const int HeaderSize = 12;
    private const int ChunkHeaderSize = 8;
    private const int TrianglesMode = 4;
    private const int UnsignedByteComponent = 5121;
    private const int UnsignedShortComponent = 5123;
    private const int UnsignedIntComponent = 5125;
    private const int FloatComponent = 5126;

    // Membaca seluruh isi stream file .glb ke byte array lalu meneruskannya ke Parse().
    public static GlbMeshData Load(Stream stream)
    {
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return Parse(memory.ToArray());
    }

    /**
     * Mem-parsing byte mentah file .glb menjadi GlbMeshData (daftar ModelVertex dan indeks segitiga).
     * Parameter data adalah isi utuh file .glb; melempar InvalidDataException jika header bukan glTF v2 atau format tidak didukung.
     */
    public static GlbMeshData Parse(byte[] data)
    {
        if ( data.Length < HeaderSize || ReadUInt32(data, 0) != GlbMagic )
        {
            throw new InvalidDataException("Bukan file .glb (header 'glTF' tidak ditemukan).");
        }

        if ( ReadUInt32(data, 4) != 2 )
        {
            throw new InvalidDataException("Hanya glTF versi 2 yang didukung.");
        }

        var jsonChunk = ReadOnlyMemory<byte>.Empty;
        var binary = new BinaryChunk(data, -1, 0);
        var end = ( int )Math.Min(ReadUInt32(data, 8), ( uint )data.Length);
        var offset = HeaderSize;
        while ( offset + ChunkHeaderSize <= end )
        {
            var chunkLength = ( int )ReadUInt32(data, offset);
            var chunkType = ReadUInt32(data, offset + 4);
            var chunkStart = offset + ChunkHeaderSize;
            if ( chunkStart + chunkLength > end )
            {
                throw new InvalidDataException("Potongan .glb terpotong (panjang melebihi ukuran file).");
            }

            if ( chunkType == JsonChunkType )
            {
                jsonChunk = data.AsMemory(chunkStart, chunkLength);
            }
            else if ( chunkType == BinaryChunkType && binary.Offset < 0 )
            {
                binary = new BinaryChunk(data, chunkStart, chunkLength);
            }

            offset = chunkStart + chunkLength;
        }

        if ( jsonChunk.IsEmpty )
        {
            throw new InvalidDataException("File .glb tidak punya potongan JSON.");
        }

        using var document = JsonDocument.Parse(jsonChunk);
        var builder = new MeshBuilder(document.RootElement, binary);
        foreach ( var nodeIndex in RootNodes(document.RootElement) )
        {
            builder.VisitNode(nodeIndex, Matrix.Identity);
        }

        if ( builder.Vertices.Count == 0 )
        {
            throw new InvalidDataException("File .glb tidak berisi mesh segitiga.");
        }

        return new GlbMeshData(builder.Vertices.ToArray(), builder.Indices.ToArray());
    }

    // Node akar scene aktif ("scene", bawaan 0). File tanpa scene: semua node dianggap akar.
    private static IEnumerable<int> RootNodes(JsonElement root)
    {
        if ( root.TryGetProperty("scenes", out var scenes) )
        {
            var sceneIndex = root.TryGetProperty("scene", out var scene) ? scene.GetInt32() : 0;
            if ( scenes[sceneIndex].TryGetProperty("nodes", out var sceneNodes) )
            {
                foreach ( var node in sceneNodes.EnumerateArray() )
                {
                    yield return node.GetInt32();
                }
            }

            yield break;
        }

        if ( root.TryGetProperty("nodes", out var nodes) )
        {
            for ( var nodeIndex = 0; nodeIndex < nodes.GetArrayLength(); nodeIndex++ )
            {
                yield return nodeIndex;
            }
        }
    }

    private static uint ReadUInt32(byte[] data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, 4));

    // Potongan BIN di dalam file (Offset = -1 jika tidak ada).
    private readonly record struct BinaryChunk(byte[] Data, int Offset, int Length);

    /**
     * Pandangan ke satu accessor glTF: elemen ke-n berada di Start + n * Stride, berisi ComponentCount angka
     * bertipe ComponentType. Normalized = angka bulat yang mewakili 0..1 (mis. UV 16-bit).
     */
    private readonly record struct AccessorView(byte[] Data, int Start, int Stride, int Count, int ComponentType, int ComponentCount, bool Normalized)
    {
        public float ReadFloat(int elementIndex, int componentIndex)
        {
            var offset = Start + ( elementIndex * Stride );
            return ComponentType switch
            {
                FloatComponent => BinaryPrimitives.ReadSingleLittleEndian(Data.AsSpan(offset + ( componentIndex * 4 ), 4)),
                UnsignedShortComponent => Scale(BinaryPrimitives.ReadUInt16LittleEndian(Data.AsSpan(offset + ( componentIndex * 2 ), 2)), ushort.MaxValue),
                UnsignedByteComponent => Scale(Data[offset + componentIndex], byte.MaxValue),
                _ => throw new InvalidDataException($"Tipe angka accessor {ComponentType} tidak didukung untuk data float.")
            };
        }

        public uint ReadIndex(int elementIndex)
        {
            var offset = Start + ( elementIndex * Stride );
            return ComponentType switch
            {
                UnsignedIntComponent => BinaryPrimitives.ReadUInt32LittleEndian(Data.AsSpan(offset, 4)),
                UnsignedShortComponent => BinaryPrimitives.ReadUInt16LittleEndian(Data.AsSpan(offset, 2)),
                UnsignedByteComponent => Data[offset],
                _ => throw new InvalidDataException($"Tipe angka indeks {ComponentType} tidak didukung.")
            };
        }

        private float Scale(float value, float maximum) => Normalized ? value / maximum : value;
    }

    // Mengumpulkan titik dan indeks semua mesh sambil menelusuri pohon node.
    private sealed class MeshBuilder(JsonElement root, BinaryChunk binary)
    {
        public List<ModelVertex> Vertices { get; } = new();
        public List<int> Indices { get; } = new();

        /**
         * Matriks dunia node = matriks lokal x matriks induk (MonoGame memakai vektor baris, jadi yang diterapkan
         * lebih dulu ditulis di kiri). Mesh node dibakar dengan matriks ini, lalu anak-anaknya ditelusuri.
         */
        public void VisitNode(int nodeIndex, Matrix parentMatrix)
        {
            var node = root.GetProperty("nodes")[nodeIndex];
            var worldMatrix = LocalMatrix(node) * parentMatrix;
            if ( node.TryGetProperty("mesh", out var mesh) )
            {
                AppendMesh(mesh.GetInt32(), worldMatrix);
            }

            if ( node.TryGetProperty("children", out var children) )
            {
                foreach ( var child in children.EnumerateArray() )
                {
                    VisitNode(child.GetInt32(), worldMatrix);
                }
            }
        }

        /**
         * glTF menulis "matrix" kolom demi kolom; urutan 16 angka itu sama dengan urutan M11..M44 matriks vektor-baris MonoGame,
         * jadi bisa disalin langsung. Tanpa "matrix": skala -> rotasi -> geser (rotasi glTF = quaternion x, y, z, w).
         */
        private static Matrix LocalMatrix(JsonElement node)
        {
            if ( node.TryGetProperty("matrix", out var matrix) )
            {
                var values = new float[16];
                for ( var valueIndex = 0; valueIndex < 16; valueIndex++ )
                {
                    values[valueIndex] = matrix[valueIndex].GetSingle();
                }

                return new Matrix(
                    values[0], values[1], values[2], values[3],
                    values[4], values[5], values[6], values[7],
                    values[8], values[9], values[10], values[11],
                    values[12], values[13], values[14], values[15]
                );
            }

            var scale = node.TryGetProperty("scale", out var scaleValues) ? ReadVector3(scaleValues) : Vector3.One;
            var rotation = node.TryGetProperty("rotation", out var rotationValues)
                ? new Quaternion(rotationValues[0].GetSingle(), rotationValues[1].GetSingle(), rotationValues[2].GetSingle(), rotationValues[3].GetSingle())
                : Quaternion.Identity;
            var translation = node.TryGetProperty("translation", out var translationValues) ? ReadVector3(translationValues) : Vector3.Zero;
            return Matrix.CreateScale(scale) * Matrix.CreateFromQuaternion(rotation) * Matrix.CreateTranslation(translation);
        }

        private void AppendMesh(int meshIndex, Matrix worldMatrix)
        {
            // Normal ikut diubah dengan invers-transpos matriks agar tetap tegak lurus permukaan walau skalanya tidak rata.
            var normalMatrix = Matrix.Transpose(Matrix.Invert(worldMatrix));
            /**
             * glTF menganggap segitiga berlawanan jarum jam (CCW) sebagai sisi depan, sedangkan RasterizerState bawaan MonoGame
             * (CullCounterClockwise) membuang sisi CCW. Karena itu urutan indeks dibalik. Skala negatif (cermin) sudah membalik
             * urutannya sendiri, jadi dalam kasus itu dibalik sekali lagi.
             */
            var shouldFlipWinding = worldMatrix.Determinant() >= 0f;
            var primitives = root.GetProperty("meshes")[meshIndex].GetProperty("primitives");
            foreach ( var primitive in primitives.EnumerateArray() )
            {
                if ( primitive.TryGetProperty("mode", out var mode) && mode.GetInt32() != TrianglesMode )
                {
                    continue;
                }

                AppendPrimitive(primitive, worldMatrix, normalMatrix, shouldFlipWinding);
            }
        }

        private void AppendPrimitive(JsonElement primitive, Matrix worldMatrix, Matrix normalMatrix, bool shouldFlipWinding)
        {
            var attributes = primitive.GetProperty("attributes");
            if ( !attributes.TryGetProperty("POSITION", out var positionAccessor) )
            {
                throw new InvalidDataException("Primitive tanpa POSITION.");
            }

            var positions = Accessor(positionAccessor.GetInt32());
            AccessorView? normals = attributes.TryGetProperty("NORMAL", out var normalAccessor) ? Accessor(normalAccessor.GetInt32()) : null;
            AccessorView? textureCoordinates = attributes.TryGetProperty("TEXCOORD_0", out var uvAccessor) ? Accessor(uvAccessor.GetInt32()) : null;
            var color = MaterialColor(primitive);

            var firstVertex = Vertices.Count;
            for ( var vertexIndex = 0; vertexIndex < positions.Count; vertexIndex++ )
            {
                var position = Vector3.Transform(ReadVector3(positions, vertexIndex), worldMatrix);
                // Tanpa NORMAL (jarang dari Blender), permukaan dianggap menghadap ke atas supaya tetap terang, bukan hitam.
                var normal = normals is { } normalView
                    ? Vector3.Normalize(Vector3.TransformNormal(ReadVector3(normalView, vertexIndex), normalMatrix))
                    : Vector3.Up;
                var textureCoordinate = textureCoordinates is { } uvView
                    ? new Vector2(uvView.ReadFloat(vertexIndex, 0), uvView.ReadFloat(vertexIndex, 1))
                    : Vector2.Zero;
                Vertices.Add(new ModelVertex(position, normal, color, textureCoordinate));
            }

            var hasIndices = primitive.TryGetProperty("indices", out var indexAccessor);
            var indices = hasIndices ? Accessor(indexAccessor.GetInt32()) : default;
            var indexCount = hasIndices ? indices.Count : positions.Count;
            for ( var cornerIndex = 0; cornerIndex + 2 < indexCount; cornerIndex += 3 )
            {
                var first = IndexAt(indices, hasIndices, cornerIndex, positions.Count);
                var second = IndexAt(indices, hasIndices, cornerIndex + 1, positions.Count);
                var third = IndexAt(indices, hasIndices, cornerIndex + 2, positions.Count);
                Indices.Add(firstVertex + first);
                Indices.Add(firstVertex + ( shouldFlipWinding ? third : second ));
                Indices.Add(firstVertex + ( shouldFlipWinding ? second : third ));
            }
        }

        // Indeks titik ke-n dalam primitive (tanpa accessor indeks = urutan titik apa adanya), dicek agar tidak keluar batas.
        private static int IndexAt(AccessorView indices, bool hasIndices, int cornerIndex, int vertexCount)
        {
            var index = hasIndices ? indices.ReadIndex(cornerIndex) : ( uint )cornerIndex;
            if ( index >= ( uint )vertexCount )
            {
                throw new InvalidDataException("Indeks segitiga melebihi jumlah titik.");
            }

            return ( int )index;
        }

        // Warna dasar material (baseColorFactor RGBA), putih jika primitive tidak punya material (aturan bawaan glTF).
        private Color MaterialColor(JsonElement primitive)
        {
            if ( !primitive.TryGetProperty("material", out var materialIndex ) ||
                 !root.TryGetProperty("materials", out var materials) ||
                 !materials[materialIndex.GetInt32()].TryGetProperty("pbrMetallicRoughness", out var pbr) ||
                 !pbr.TryGetProperty("baseColorFactor", out var factor) )
            {
                return Color.White;
            }

            return new Color(factor[0].GetSingle(), factor[1].GetSingle(), factor[2].GetSingle(), factor[3].GetSingle());
        }

        /**
         * Membuka accessor: posisi awal di potongan BIN, jarak antar elemen (byteStride atau rapat), dan cek batas
         * agar file rusak tidak membaca di luar data.
         */
        private AccessorView Accessor(int accessorIndex)
        {
            var accessor = root.GetProperty("accessors")[accessorIndex];
            if ( accessor.TryGetProperty("sparse", out _) )
            {
                throw new InvalidDataException("Sparse accessor belum didukung.");
            }

            if ( !accessor.TryGetProperty("bufferView", out var bufferViewIndex) )
            {
                throw new InvalidDataException("Accessor tanpa bufferView belum didukung.");
            }

            var bufferView = root.GetProperty("bufferViews")[bufferViewIndex.GetInt32()];
            var buffer = root.GetProperty("buffers")[bufferView.GetProperty("buffer").GetInt32()];
            if ( buffer.TryGetProperty("uri", out _) || binary.Offset < 0 )
            {
                throw new InvalidDataException("Buffer di file luar belum didukung; ekspor sebagai .glb (glTF Binary).");
            }

            var componentType = accessor.GetProperty("componentType").GetInt32();
            var componentCount = accessor.GetProperty("type").GetString() switch
            {
                "SCALAR" => 1,
                "VEC2" => 2,
                "VEC3" => 3,
                "VEC4" => 4,
                var type => throw new InvalidDataException($"Tipe accessor {type} tidak didukung.")
            };
            var componentSize = componentType switch
            {
                UnsignedByteComponent => 1,
                UnsignedShortComponent => 2,
                _ => 4
            };
            var elementSize = componentCount * componentSize;
            var stride = bufferView.TryGetProperty("byteStride", out var byteStride) ? byteStride.GetInt32() : elementSize;
            var start = OptionalInt(bufferView, "byteOffset") + OptionalInt(accessor, "byteOffset");
            var count = accessor.GetProperty("count").GetInt32();
            if ( count > 0 && start + ( ( count - 1 ) * stride ) + elementSize > binary.Length )
            {
                throw new InvalidDataException("Accessor membaca di luar potongan BIN.");
            }

            var isNormalized = accessor.TryGetProperty("normalized", out var normalized) && normalized.GetBoolean();
            return new AccessorView(binary.Data, binary.Offset + start, stride, count, componentType, componentCount, isNormalized);
        }

        private static int OptionalInt(JsonElement element, string name) => element.TryGetProperty(name, out var value) ? value.GetInt32() : 0;

        private static Vector3 ReadVector3(AccessorView view, int elementIndex) =>
            new(view.ReadFloat(elementIndex, 0), view.ReadFloat(elementIndex, 1), view.ReadFloat(elementIndex, 2));

        private static Vector3 ReadVector3(JsonElement values) => new(values[0].GetSingle(), values[1].GetSingle(), values[2].GetSingle());
    }
}

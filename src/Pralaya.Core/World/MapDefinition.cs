using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pralaya.Core.World;

// Jenis permukaan satu sel peta. Water = dasar pasir yang diturunkan + permukaan air (Water.fx) di Engine.
public enum GroundKind : byte
{
    Grass = 0,
    Dirt = 1,
    Sand = 2,
    Asphalt = 3,
    Water = 4
}

// Satu potongan dinding modular pada sel grid DUNIA (origin peta sudah ditambahkan).
public readonly record struct WallPlacement(int GridX, int GridZ, ModularPieceKind Kind, CardinalDirection Facing);

/**
 * Satu prop pada sel grid DUNIA. Model = path di bawah Content/Models tanpa ".glb" (mis. "Props/table").
 * Facing = sisi sel tempat prop menempel (sama dengan dinding); untuk kursi = sisi sandarannya.
 */
public readonly record struct FurniturePlacement(int GridX, int GridZ, string Model, CardinalDirection Facing);

/**
 * Peta buatan tangan dari JSON (Content/Assets/Maps/*.json): tanah ASCII (1 karakter = 1 sel 1m), dinding, dan furnitur.
 *
 * Kenapa dipisah:
 * Dipisah dari SampleTerrainLayout dan SimulationWorld agar pemuatan/validasi format JSON peta buatan tangan
 * terisolasi rapi dan bisa diuji lewat unit test tanpa menyentuh file disk di Core.
 *
 * Konteks:
 * Engine membaca teks JSON dari Content/Assets/Maps/*.json, memanggil MapDefinition.Parse(json), lalu mengirim
 * hasilnya ke constructor SimulationWorld. SimulationWorld memanggil PaintGround(chunk) untuk menimpa tata letak
 * contoh di area peta, memasukkan Walls ke Architecture, dan Engine membaca Furniture serta GroundHeightAt/WaterVertexBounds
 * untuk menggambar prop dan permukaan air. Spawn entitas/loot tidak ada di sini; itu diatur dinamis oleh SimulationWorld.
 *
 * Koordinat x/z di JSON relatif ke pojok peta; Parse langsung menambahkan originX/originZ sehingga semua data
 * yang keluar dari kelas ini sudah memakai koordinat sel dunia. Baris ke-n groundRows = sel Z ke-n (makin ke bawah makin +Z).
 * Data yang salah (karakter tanpa legenda, baris tidak sama panjang, koordinat di luar peta) langsung melempar
 * InvalidDataException, karena peta buatan sendiri lebih baik ketahuan rusak saat dimuat daripada tampil aneh.
 *
 * Contoh:
 * Peta dengan OriginX = 18, OriginZ = 10 dan dinding di JSON (x: 2, z: 3) menghasilkan WallPlacement pada sel dunia (20, 13).
 */
public sealed class MapDefinition
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    // Jenis tanah per sel, disimpan baris demi baris (indeks = localZ * Width + localX).
    private readonly GroundKind[] _ground;

    /**
     * Garis pantai: banyaknya air di satu titik = rata-rata berbobot sel air dalam radius ShoreBlurRadiusMeters
     * (bobot mengecil menjauhi titik), ditambah sedikit noise. Hasilnya kolam dari kotak ASCII berubah bulat di sudut
     * dan tepiannya sedikit berliku, bukan garis lurus mengikuti sel.
     */
    private const float ShoreBlurRadiusMeters = 2.2f;
    // Radius rata-rata jenis tanah per titik sudut (lihat PaintVertex).
    private const float GroundBlurRadiusMeters = 1.5f;
    private const float ShoreNoiseFrequency = 0.35f;
    private const float ShoreNoiseStrength = 0.12f;
    // Banyaknya air tempat dasar mulai turun dan tempat dasar mencapai kedalaman penuh.
    private const float BedStartAmount = 0.25f;
    private const float BedFullAmount = 0.7f;
    // Pasir pantai sudah penuh di banyaknya air ini (sedikit di luar garis air).
    private const float BeachFullAmount = 0.3f;

    private MapDefinition(string name, int originX, int originZ, int width, int depth, GroundKind[] ground, WallPlacement[] walls, FurniturePlacement[] furniture)
    {
        Name = name;
        OriginX = originX;
        OriginZ = originZ;
        Width = width;
        Depth = depth;
        _ground = ground;
        Walls = walls;
        Furniture = furniture;
        WaterVertexBounds = FindWaterVertexBounds();
        DeepWaterRuns = FindDeepWaterRuns();
    }

    public string Name { get; }
    // Sel dunia pojok kiri atas peta dan ukurannya dalam sel (meter).
    public int OriginX { get; }
    public int OriginZ { get; }
    public int Width { get; }
    public int Depth { get; }
    public IReadOnlyList<WallPlacement> Walls { get; }
    public IReadOnlyList<FurniturePlacement> Furniture { get; }

    /**
     * Kotak titik sudut dunia (inklusif) yang perlu ditutup permukaan air: sel air diperlebar selebar radius pantai,
     * dibatasi tepi peta. Null jika peta tidak punya air. Engine membuat mesh air dari titik-titik di kotak ini.
     */
    public (int MinX, int MinZ, int MaxX, int MaxZ)? WaterVertexBounds { get; }

    /**
     * Air dalam yang tidak bisa diseberangi: sel air yang SEMUA 8 tetangganya juga air. Satu lapis sel air di tepi
     * (yang bersebelahan dengan daratan) tetap boleh dipijak, seperti mengarungi air dangkal di pinggir kolam.
     * Disimpan sebagai potongan baris (sel berurutan di satu Z digabung) agar collider-nya sedikit dan tanpa sambungan
     * di dalam baris yang bisa membuat pemain tersangkut.
     */
    public IReadOnlyList<(int GridX, int GridZ, int Length)> DeepWaterRuns { get; }

    public bool Contains(int gridX, int gridZ) =>
        gridX >= OriginX && gridX < OriginX + Width && gridZ >= OriginZ && gridZ < OriginZ + Depth;

    // Jenis tanah di sel dunia; di luar peta dianggap rumput.
    public GroundKind GroundAt(int gridX, int gridZ) =>
        Contains(gridX, gridZ) ? _ground[( ( gridZ - OriginZ ) * Width ) + ( gridX - OriginX )] : GroundKind.Grass;

    /**
     * Menimpa titik chunk yang berada di dalam peta (termasuk tepinya). Titik sudut dipakai bersama oleh 4 sel,
     * jadi bobotnya = rata-rata sel peta di sekelilingnya; hasilnya transisi 1m yang halus antar jenis tanah.
     * Dasar kolam turun mengikuti garis pantai yang dibulatkan (GroundHeightAt), dan pasir pantai mengikutinya.
     */
    public void PaintGround(TerrainChunkData chunk)
    {
        var baseX = chunk.ChunkX * TerrainConstants.ChunkSizeMeters;
        var baseZ = chunk.ChunkZ * TerrainConstants.ChunkSizeMeters;
        for ( var localZ = 0; localZ < TerrainConstants.VerticesPerSide; localZ++ )
        {
            var vertexZ = baseZ + localZ;
            if ( vertexZ < OriginZ || vertexZ > OriginZ + Depth )
            {
                continue;
            }

            for ( var localX = 0; localX < TerrainConstants.VerticesPerSide; localX++ )
            {
                var vertexX = baseX + localX;
                if ( vertexX < OriginX || vertexX > OriginX + Width )
                {
                    continue;
                }

                PaintVertex(chunk, localX, localZ, vertexX, vertexZ);
            }
        }
    }

    private void PaintVertex(TerrainChunkData chunk, int localX, int localZ, int vertexX, int vertexZ)
    {
        var grass = 0f;
        var dirt = 0f;
        var sand = 0f;
        var asphalt = 0f;
        /**
         * Rata-rata berbobot sel di sekitar titik sudut (bobot mengecil sampai 0 di GroundBlurRadiusMeters), bukan hanya
         * 4 sel yang berbagi titik: sudut petak ASCII jadi membulat dan transisi antar jenis tanah selebar ~1.5 m.
         * Hanya sel di dalam peta yang dihitung, jadi tepi peta tetap menyatu dengan tata letak contoh di luarnya.
         */
        var reach = ( int )MathF.Ceiling(GroundBlurRadiusMeters);
        for ( var cellZ = vertexZ - reach; cellZ < vertexZ + reach; cellZ++ )
        {
            for ( var cellX = vertexX - reach; cellX < vertexX + reach; cellX++ )
            {
                var weight = CellWeight(vertexX, vertexZ, cellX, cellZ, GroundBlurRadiusMeters);
                if ( weight <= 0f || !Contains(cellX, cellZ) )
                {
                    continue;
                }

                switch ( GroundAt(cellX, cellZ) )
                {
                    case GroundKind.Grass:
                        grass += weight;
                        break;
                    case GroundKind.Dirt:
                        dirt += weight;
                        break;
                    case GroundKind.Sand:
                        sand += weight;
                        break;
                    case GroundKind.Asphalt:
                        asphalt += weight;
                        break;
                    case GroundKind.Water:
                        // Dasar air = pasir; kerikil sungai ditambahkan shader tanah berdasarkan kedalaman.
                        sand += weight;
                        break;
                }
            }
        }

        // Pantai pasir mengikuti garis air yang sudah dibulatkan, bukan kotak sel "s" di ASCII.
        var beach = HasWaterNearby(vertexX, vertexZ)
            ? SampleTerrainLayout.SmoothStep(0.02f, BeachFullAmount, WaterAmountAt(vertexX, vertexZ))
            : 0f;
        var cellCount = grass + dirt + sand + asphalt;
        var keep = 1f - beach;
        var weights = SplatWeights.Normalize(grass * keep, dirt * keep, ( sand * keep ) + ( cellCount * beach ), asphalt * keep);
        chunk.SetVertex(localX, localZ, GroundHeightAt(vertexX, vertexZ), weights);
    }

    /**
     * Tinggi tanah peta di titik sudut dunia: 0, kecuali di kolam yang turun halus (smoothstep) sampai WaterBedDepthY.
     * Public agar Engine bisa menghitung kedalaman air per titik (permukaan air - tinggi tanah) untuk shader air.
     */
    public float GroundHeightAt(int vertexX, int vertexZ)
    {
        if ( !HasWaterNearby(vertexX, vertexZ) )
        {
            return TerrainConstants.GroundHeightY;
        }

        var bed = SampleTerrainLayout.SmoothStep(BedStartAmount, BedFullAmount, WaterAmountAt(vertexX, vertexZ));
        return TerrainConstants.GroundHeightY + ( ( TerrainConstants.WaterBedDepthY - TerrainConstants.GroundHeightY ) * bed );
    }

    // Banyaknya air 0..1 di titik sudut (lihat ShoreBlurRadiusMeters). Titik tanpa sel air di sekitarnya selalu 0 (noise tidak membuat genangan).
    private float WaterAmountAt(int vertexX, int vertexZ)
    {
        var reach = ( int )MathF.Ceiling(ShoreBlurRadiusMeters);
        var totalWeight = 0f;
        var waterWeight = 0f;
        for ( var cellZ = vertexZ - reach; cellZ < vertexZ + reach; cellZ++ )
        {
            for ( var cellX = vertexX - reach; cellX < vertexX + reach; cellX++ )
            {
                var weight = CellWeight(vertexX, vertexZ, cellX, cellZ, ShoreBlurRadiusMeters);
                totalWeight += weight;
                if ( GroundAt(cellX, cellZ) == GroundKind.Water )
                {
                    waterWeight += weight;
                }
            }
        }

        if ( waterWeight <= 0f )
        {
            return 0f;
        }

        var noise = SampleTerrainLayout.ValueNoise(vertexX * ShoreNoiseFrequency, vertexZ * ShoreNoiseFrequency) - 0.5f;
        return Math.Clamp(( waterWeight / totalWeight ) + ( noise * ShoreNoiseStrength ), 0f, 1f);
    }

    // Bobot sel untuk rata-rata di titik sudut: 1 tepat di titik, turun lurus sampai 0 di radius (jarak ke pusat sel).
    private static float CellWeight(int vertexX, int vertexZ, int cellX, int cellZ, float radius)
    {
        var offsetX = cellX + 0.5f - vertexX;
        var offsetZ = cellZ + 0.5f - vertexZ;
        return MathF.Max(0f, 1f - ( MathF.Sqrt(( offsetX * offsetX ) + ( offsetZ * offsetZ )) / radius ));
    }

    // Ada sel air dalam radius pantai? Jalan pintas agar titik jauh dari air tidak menghitung rata-rata 4x4 sel.
    private bool HasWaterNearby(int vertexX, int vertexZ)
    {
        if ( WaterVertexBounds is not { } bounds )
        {
            return false;
        }

        return vertexX >= bounds.MinX && vertexX <= bounds.MaxX && vertexZ >= bounds.MinZ && vertexZ <= bounds.MaxZ;
    }

    private List<(int GridX, int GridZ, int Length)> FindDeepWaterRuns()
    {
        var runs = new List<(int GridX, int GridZ, int Length)>();
        for ( var gridZ = OriginZ; gridZ < OriginZ + Depth; gridZ++ )
        {
            var runStart = -1;
            // Satu langkah melewati ujung baris supaya potongan terakhir ikut ditutup.
            for ( var gridX = OriginX; gridX <= OriginX + Width; gridX++ )
            {
                var isDeep = gridX < OriginX + Width && IsDeepWater(gridX, gridZ);
                if ( isDeep && runStart < 0 )
                {
                    runStart = gridX;
                }
                else if ( !isDeep && runStart >= 0 )
                {
                    runs.Add((runStart, gridZ, gridX - runStart));
                    runStart = -1;
                }
            }
        }

        return runs;
    }

    private bool IsDeepWater(int gridX, int gridZ)
    {
        for ( var neighborZ = gridZ - 1; neighborZ <= gridZ + 1; neighborZ++ )
        {
            for ( var neighborX = gridX - 1; neighborX <= gridX + 1; neighborX++ )
            {
                if ( GroundAt(neighborX, neighborZ) != GroundKind.Water )
                {
                    return false;
                }
            }
        }

        return true;
    }

    private (int MinX, int MinZ, int MaxX, int MaxZ)? FindWaterVertexBounds()
    {
        var minX = int.MaxValue;
        var minZ = int.MaxValue;
        var maxX = int.MinValue;
        var maxZ = int.MinValue;
        for ( var gridZ = OriginZ; gridZ < OriginZ + Depth; gridZ++ )
        {
            for ( var gridX = OriginX; gridX < OriginX + Width; gridX++ )
            {
                if ( GroundAt(gridX, gridZ) == GroundKind.Water )
                {
                    minX = Math.Min(minX, gridX);
                    minZ = Math.Min(minZ, gridZ);
                    maxX = Math.Max(maxX, gridX);
                    maxZ = Math.Max(maxZ, gridZ);
                }
            }
        }

        if ( minX == int.MaxValue )
        {
            return null;
        }

        // Sel (x) punya titik sudut x dan x + 1; diperlebar radius pantai, lalu dibatasi titik sudut peta.
        var reach = ( int )MathF.Ceiling(ShoreBlurRadiusMeters);
        return (Math.Max(OriginX, minX - reach), Math.Max(OriginZ, minZ - reach),
                Math.Min(OriginX + Width, maxX + 1 + reach), Math.Min(OriginZ + Depth, maxZ + 1 + reach));
    }

    /**
     * Membaca teks JSON peta dan mengubah koordinat lokal peta menjadi koordinat sel dunia.
     * Parameter json dikirim dari Engine (atau unit test); melempar InvalidDataException jika isinya tidak sah.
     */
    public static MapDefinition Parse(string json)
    {
        var record = JsonSerializer.Deserialize<MapRecord>(json, JsonOptions)
            ?? throw new InvalidDataException("File peta kosong.");
        if ( record.GroundRows.Length == 0 || record.GroundRows[0].Length == 0 )
        {
            throw new InvalidDataException("groundRows peta kosong.");
        }

        var legend = new Dictionary<char, GroundKind>();
        foreach ( var (symbol, groundName) in record.GroundLegend )
        {
            if ( symbol.Length != 1 || !Enum.TryParse<GroundKind>(groundName, ignoreCase: true, out var groundKind) || !Enum.IsDefined(groundKind) )
            {
                throw new InvalidDataException($"groundLegend '{symbol}': '{groundName}' tidak sah (butuh 1 karakter -> grass/dirt/sand/asphalt/water).");
            }

            legend[symbol[0]] = groundKind;
        }

        var width = record.GroundRows[0].Length;
        var depth = record.GroundRows.Length;
        var ground = new GroundKind[width * depth];
        for ( var localZ = 0; localZ < depth; localZ++ )
        {
            var row = record.GroundRows[localZ];
            if ( row.Length != width )
            {
                throw new InvalidDataException($"groundRows baris {localZ} panjangnya {row.Length}, harus {width}.");
            }

            for ( var localX = 0; localX < width; localX++ )
            {
                if ( !legend.TryGetValue(row[localX], out var groundKind) )
                {
                    throw new InvalidDataException($"groundRows ({localX}, {localZ}): karakter '{row[localX]}' tidak ada di groundLegend.");
                }

                ground[( localZ * width ) + localX] = groundKind;
            }
        }

        void RequireInside(int localX, int localZ, CardinalDirection facing, string what)
        {
            if ( localX < 0 || localX >= width || localZ < 0 || localZ >= depth )
            {
                throw new InvalidDataException($"{what} di ({localX}, {localZ}) berada di luar peta {width}x{depth}.");
            }

            if ( !Enum.IsDefined(facing) )
            {
                throw new InvalidDataException($"{what} di ({localX}, {localZ}): facing tidak sah.");
            }
        }

        var walls = record.Walls.Select(wall =>
        {
            RequireInside(wall.X, wall.Z, wall.Facing, "Dinding");
            if ( !Enum.IsDefined(wall.Kind) )
            {
                throw new InvalidDataException($"Dinding di ({wall.X}, {wall.Z}): kind tidak sah.");
            }

            return new WallPlacement(record.OriginX + wall.X, record.OriginZ + wall.Z, wall.Kind, wall.Facing);
        }).ToArray();

        var furniture = record.Furniture.Select(item =>
        {
            RequireInside(item.X, item.Z, item.Facing, "Furnitur");
            if ( string.IsNullOrWhiteSpace(item.Model) )
            {
                throw new InvalidDataException($"Furnitur di ({item.X}, {item.Z}) tidak punya model.");
            }

            return new FurniturePlacement(record.OriginX + item.X, record.OriginZ + item.Z, item.Model, item.Facing);
        }).ToArray();

        return new MapDefinition(record.Name, record.OriginX, record.OriginZ, width, depth, ground, walls, furniture);
    }

    // Bentuk mentah JSON (hanya dipakai saat memuat), sama polanya dengan DTO di GameDatabase.
    private sealed class MapRecord
    {
        public string Name { get; set; } = string.Empty;
        public int OriginX { get; set; }
        public int OriginZ { get; set; }
        public Dictionary<string, string> GroundLegend { get; set; } = [];
        public string[] GroundRows { get; set; } = [];
        public WallRecord[] Walls { get; set; } = [];
        public FurnitureRecord[] Furniture { get; set; } = [];
    }

    private sealed class WallRecord
    {
        public int X { get; set; }
        public int Z { get; set; }
        public ModularPieceKind Kind { get; set; }
        public CardinalDirection Facing { get; set; }
    }

    private sealed class FurnitureRecord
    {
        public int X { get; set; }
        public int Z { get; set; }
        public string Model { get; set; } = string.Empty;
        public CardinalDirection Facing { get; set; }
    }
}

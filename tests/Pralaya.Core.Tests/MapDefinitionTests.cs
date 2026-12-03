using System.Numerics;
using Pralaya.Core.Simulation;
using Pralaya.Core.World;

namespace Pralaya.Core.Tests;

/**
 * Pengujian peta JSON (MapDefinition): peta uji asli memuat semua fitur, data rusak ditolak, tanah peta
 * (termasuk dasar air) tercat ke chunk, dan dinding peta benar-benar menghalangi pemain kecuali di kusen pintu.
 *
 * Kenapa dipisah: Dipisah dari TerrainLayoutTests karena MapDefinitionTests menguji parsing/validasi JSON peta
 * dan collider bangunan/perabotnya, sedangkan TerrainLayoutTests menguji tata letak prosedural SampleTerrainLayout.
 * Konteks: MapDefinition.Parse dipanggil saat memuat skenario peta di awal sesi SimulationWorld, lalu PaintGround
 * mengisi ketinggian & bobot tekstur chunk sebelum TerrainChunkMesh dibangun di GPU.
 */
public sealed class MapDefinitionTests
{
    /**
     * Helper pembuat teks JSON peta minimal untuk kebutuhan test agar setiap skenario cukup menulis bagian yang diuji.
     * Parameter:
     * - groundRows: baris teks peta tanah (misal "\"...\", \"...\"").
     * - walls: daftar objek JSON dinding (opsional).
     * - furniture: daftar objek JSON perabot (opsional).
     * - originX, originZ: koordinat sel dunia pojok kiri-atas peta.
     */
    private static string Json(string groundRows, string walls = "", string furniture = "", int originX = 0, int originZ = 0) => $$"""
        {
          "name": "Test", "originX": {{originX}}, "originZ": {{originZ}},
          "groundLegend": { ".": "grass", "d": "dirt", "s": "sand", "a": "asphalt", "w": "water" },
          "groundRows": [ {{groundRows}} ],
          "walls": [ {{walls}} ],
          "furniture": [ {{furniture}} ]
        }
        """;

    /**
     * Peta uji yang disalin ke game: semua jenis tanah, ketiga jenis dinding di 4 arah, dan satu sel berisi dinding + 2 kabinet.
     * Konteks: Menjaga agar file Maps/test_map.json yang ikut dikemas ke build selalu valid dan mencakup semua fitur peta.
     * Contoh: Sel yang sama memiliki Wall + cabinet_lower + cabinet_upper sekaligus untuk menguji tumpukan vertikal.
     */
    [Fact]
    public void ShippedTestMap_ShowcasesEveryFeature()
    {
        var map = MapDefinition.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Maps", "test_map.json")));

        var grounds = new HashSet<GroundKind>();
        for ( var gridZ = map.OriginZ; gridZ < map.OriginZ + map.Depth; gridZ++ )
        {
            for ( var gridX = map.OriginX; gridX < map.OriginX + map.Width; gridX++ )
            {
                grounds.Add(map.GroundAt(gridX, gridZ));
            }
        }

        Assert.Equal(Enum.GetValues<GroundKind>().Length, grounds.Count);
        Assert.Equal(Enum.GetValues<ModularPieceKind>().Length, map.Walls.Select(wall => wall.Kind).Distinct().Count());
        Assert.Equal(Enum.GetValues<CardinalDirection>().Length, map.Walls.Select(wall => wall.Facing).Distinct().Count());
        Assert.Contains(map.Furniture, lower => lower.Model == "Props/cabinet_lower" &&
            map.Furniture.Any(upper => upper.Model == "Props/cabinet_upper" && upper.GridX == lower.GridX && upper.GridZ == lower.GridZ) &&
            map.Walls.Any(wall => wall.GridX == lower.GridX && wall.GridZ == lower.GridZ && wall.Facing == lower.Facing));
        Assert.NotNull(map.WaterVertexBounds);
    }

    /**
     * Karakter tanpa legenda, baris tidak sama panjang, dan dinding di luar peta langsung ditolak (fail-fast).
     * Konteks: Mencegah peta JSON yang salah ketik menghasilkan lubang medan atau indeks di luar batas saat game berjalan.
     * Parameter: groundRows dan walls adalah potongan JSON rusak dari [InlineData].
     * Contoh: Karakter 'x' yang tidak ada di groundLegend, atau dinding di x = 3 pada peta selebar 3 sel (0..2).
     */
    [Theory]
    [InlineData("\"..x\"", "")]
    [InlineData("\"...\", \"..\"", "")]
    [InlineData("\"...\"", "{ \"x\": 3, \"z\": 0, \"kind\": \"WallSolid\", \"facing\": \"North\" }")]
    public void Parse_RejectsInvalidData(string groundRows, string walls)
    {
        Assert.Throws<InvalidDataException>(() => MapDefinition.Parse(Json(groundRows, walls)));
    }

    /**
     * Koordinat JSON relatif ke pojok peta; hasil Parse sudah menjadi koordinat sel dunia.
     * Konteks: Memudahkan desainer level memindahkan posisi seluruh peta cukup dengan mengubah originX/originZ.
     * Contoh: origin (5, 7) + dinding lokal (1, 0) -> koordinat dunia (6, 7); perabot lokal (0, 1) -> dunia (5, 8).
     */
    [Fact]
    public void Parse_AddsOriginToPlacements()
    {
        var map = MapDefinition.Parse(Json("\"..\", \"..\"",
            "{ \"x\": 1, \"z\": 0, \"kind\": \"WallWindow\", \"facing\": \"East\" }",
            "{ \"x\": 0, \"z\": 1, \"model\": \"Props/table\", \"facing\": \"South\" }",
            originX: 5, originZ: 7));

        Assert.Equal(new WallPlacement(6, 7, ModularPieceKind.WallWindow, CardinalDirection.East), map.Walls[0]);
        Assert.Equal(new FurniturePlacement(5, 8, "Props/table", CardinalDirection.South), map.Furniture[0]);
    }

    /**
     * Kolam 3x3 sel di tengah peta 9x9: tengah kolam di bawah permukaan air, sudut kolam lebih dangkal daripada tengah sisinya
     * (garis pantai membulat, bukan kotak), tanah jauh dari air tetap datar, dan bobot tanah selalu berjumlah 255.
     * Konteks: PaintGround dipanggil saat membangun TerrainChunkData dari MapDefinition agar tepi kolam terlihat alami
     * dan total bobot splat tekstur selalu 255 untuk shader terrain.
     * Contoh: Titik (4, 4) di bawah WaterPlaneHeightY, sudut (3, 3) lebih tinggi dari sisi (4, 3), dan WaterVertexBounds = (0, 0, 9, 9).
     */
    [Fact]
    public void PaintGround_RoundsPondCornersAndKeepsDryGroundFlat()
    {
        var map = MapDefinition.Parse(Json(
            "\".........\", \".........\", \".........\", \"...www...\", \"...www...\", \"...www...\", \".........\", \".........\", \"aaaaaaaaa\""));
        var chunk = new TerrainChunkData(0, 0);
        map.PaintGround(chunk);
        float HeightAt(int x, int z) => chunk.Heights[chunk.GetVertexIndex(x, z)];

        Assert.True(HeightAt(4, 4) < TerrainConstants.WaterPlaneHeightY);
        Assert.True(HeightAt(3, 3) > HeightAt(4, 3), "Sudut kolam harus lebih dangkal dari tengah sisinya.");
        Assert.Equal(TerrainConstants.GroundHeightY, HeightAt(0, 0));
        Assert.Equal(TerrainConstants.GroundHeightY, map.GroundHeightAt(8, 9));
        for ( var vertexIndex = 0; vertexIndex < chunk.Weights.Length; vertexIndex++ )
        {
            var weights = chunk.Weights[vertexIndex];
            Assert.Equal(255, weights.Grass + weights.Dirt + weights.Sand + weights.Asphalt);
        }

        // Tengah kolam = pasir (pantai), baris bawah = aspal.
        Assert.True(chunk.Weights[chunk.GetVertexIndex(4, 4)].Sand > 200);
        Assert.True(chunk.Weights[chunk.GetVertexIndex(4, 9)].Asphalt > 200);
        // Sel air 3..5 diperlebar jangkauan pantai 3 sel, dibatasi titik sudut peta 0..9.
        Assert.Equal((0, 0, 9, 9), map.WaterVertexBounds);
    }

    /**
     * Pemain (mulai di 12.5, 12.5) berjalan ke -Z menuju dinding padat: berhenti di muka dinding (sel 12, 11, sisi North).
     * Konteks: Memastikan definisi dinding di peta JSON otomatis menghasilkan StaticCollider padat di SimulationWorld.
     * Contoh: Dinding North di sel Z = 11 dengan ketebalan WallThicknessMeters menahan pemain di Z = 11 + tebal + Radius.
     */
    [Fact]
    public void MapWall_BlocksPlayer()
    {
        var world = WorldWithNorthWall("WallSolid");
        WalkTowardMinusZ(world);

        Assert.Equal(11f + TerrainConstants.WallThicknessMeters + world.Player.Radius, world.Player.Position.Z, 1e-3f);
    }

    /**
     * Meja (0.9 x 0.9 m di tengah sel 12, 11) padat: pemain yang berjalan ke -Z berhenti di sisi meja.
     * Konteks: Memastikan perabot lantai berukuran penuh ikut mendaftarkan collider kotak ke SimulationWorld.
     * Contoh: Pusat sel 11.5 + setengah lebar meja 0.45 m = 11.95 m, sehingga pemain berhenti di Z = 11.95 + Radius.
     */
    [Fact]
    public void MapTable_BlocksPlayer()
    {
        var world = new SimulationWorld(map: MapDefinition.Parse(Json("\"......\", \"......\"", furniture: "{ \"x\": 2, \"z\": 1, \"model\": \"Props/table\", \"facing\": \"North\" }", originX: 10, originZ: 10)));
        WalkTowardMinusZ(world);

        Assert.Equal(11.95f + world.Player.Radius, world.Player.Position.Z, 1e-3f);
    }

    /**
     * Kabinet bawah menghadap South: tapaknya menempel ke sisi +Z sel (di depan dinding), lampu dinding tidak padat.
     * Konteks: Memverifikasi orientasi collider perabot mengikuti arah hadap (Facing) dan prop tempel dinding tidak menghalangi jalan.
     * Contoh: Kabinet di sel (1, 1) facing South berada di Z 1.30..1.85 (pusat Z = 1.575, HalfExtents = 0.45 x 0.275); wall_lamp di (0, 0) tanpa collider.
     */
    [Fact]
    public void FurnitureFootprint_FollowsFacingAndSkipsWallMountedProps()
    {
        var world = new SimulationWorld(map: MapDefinition.Parse(Json("\"...\", \"...\"",
            furniture: "{ \"x\": 1, \"z\": 1, \"model\": \"Props/cabinet_lower\", \"facing\": \"South\" }, { \"x\": 0, \"z\": 0, \"model\": \"Props/wall_lamp\", \"facing\": \"West\" }")));
        var cabinet = Assert.Single(world.StaticColliders, collider => collider.Height == 0.85f);

        Assert.Equal(1.5f, cabinet.Center.X, 1e-4f);
        // Sel Z 1..2: muka depan dinding di Z = 1.85, kabinet sedalam 0.55 m -> Z 1.30..1.85.
        Assert.Equal(1.575f, cabinet.Center.Y, 1e-4f);
        Assert.Equal(new System.Numerics.Vector2(0.45f, 0.275f), cabinet.HalfExtents);
        Assert.DoesNotContain(world.StaticColliders, collider => collider.Center.X < 1f);
    }

    /**
     * Kusen pintu di sel yang sama: pemain lewat di tengah ruang pintu tanpa tertahan.
     * Konteks: WallDoorFrame harus memecah collider dinding menjadi dua tiang kiri-kanan agar bukaan pintu bisa dilewati.
     * Contoh: Pemain berjalan ke -Z melewati Z = 11 hingga < 11f, dan terdapat 2 collider tiang setinggi WallHeightMeters.
     */
    [Fact]
    public void MapDoorFrame_LetsPlayerThrough()
    {
        var world = WorldWithNorthWall("WallDoorFrame");
        WalkTowardMinusZ(world);

        Assert.True(world.Player.Position.Z < 11f);
        Assert.Equal(2, world.StaticColliders.Count(collider => collider.Height == TerrainConstants.WallHeightMeters));
    }

    // Helper pembuat SimulationWorld berisi peta 6x2 sel (mulai origin 10, 10) dengan 1 dinding North di sel (12, 11).
    // Parameter: kind adalah jenis piece dinding (misal "WallSolid" atau "WallDoorFrame").
    private static SimulationWorld WorldWithNorthWall(string kind) =>
        new(map: MapDefinition.Parse(Json("\"......\", \"......\"", $"{{ \"x\": 2, \"z\": 1, \"kind\": \"{kind}\", \"facing\": \"North\" }}", originX: 10, originZ: 10)));

    // Helper menggerakkan pemain ke arah -Z (Utara) selama 90 frame (1.5 detik @ 60 FPS) menuju dinding/perabot uji.
    // Parameter: world adalah SimulationWorld tempat pemain berjalan.
    private static void WalkTowardMinusZ(SimulationWorld world)
    {
        for ( var step = 0; step < 90; step++ )
        {
            world.Update(1f / 60f, new Vector2(0f, -1f), isPaused: false);
        }
    }

    /**
     * Kolam 5x3: hanya 3 sel tengah (semua tetangganya air) yang tidak bisa dilewati, digabung jadi satu potongan baris.
     * Pemain boleh masuk satu sel ke dalam air di tepi, lalu tertahan di tepi air dalam.
     */
    [Fact]
    public void DeepWater_BlocksPlayer_ButEdgeRingIsWalkable()
    {
        var map = MapDefinition.Parse(Json("\".......\", \".wwwww.\", \".wwwww.\", \".wwwww.\", \".......\"", originX: 10, originZ: 7));
        Assert.Equal((12, 9, 3), Assert.Single(map.DeepWaterRuns));

        // Pemain mulai di (12.5, 12.5) lalu berjalan ke -Z: melewati sel tepi Z = 10 dan berhenti di tepi sel dalam Z = 9.
        var world = new SimulationWorld(map: map);
        WalkTowardMinusZ(world);
        Assert.Equal(10f + world.Player.Radius, world.Player.Position.Z, 1e-3f);
    }

    // Lampu dinding menghadap West di sel (3, 10): menempel di sisi -X, titik cahayanya di depan dinding dan menghadap +X.
    [Fact]
    public void WallLampLight_SitsInFrontOfItsWall()
    {
        var (position, forward) = FurnitureFootprints.WallLampLight(new FurniturePlacement(3, 10, FurnitureFootprints.WallLampModel, CardinalDirection.West));

        Assert.True(position.X > 3f + TerrainConstants.WallThicknessMeters && position.X < 3.5f);
        Assert.Equal(10.5f, position.Z, 1e-4f);
        Assert.InRange(position.Y, 1.6f, 1.9f);
        Assert.Equal(1f, forward.X, 1e-4f);
        Assert.Equal(0f, forward.Y, 1e-4f);
    }

    /**
     * Ambient occlusion tanah: di bawah kotak 1 m paling gelap, tepat di sampingnya masih gelap,
     * jauh darinya 0; collider rendah (garis air dalam) tidak ikut.
     */
    [Fact]
    public void GroundOcclusion_DarkensNearCasters_AndFadesAway()
    {
        var colliders = new[]
        {
            Pralaya.Core.Physics.StaticCollider.Box(5f, 5f, 0.5f, 0.5f, 2f),
            Pralaya.Core.Physics.StaticCollider.Box(8f, 8f, 0.5f, 0.5f, 0.1f),
        };
        var occlusion = GroundOcclusion.Bake(colliders, 0f, 0f, 10, 10);
        const int width = 10 * GroundOcclusion.TexelsPerMeter;
        byte At(float x, float z) => occlusion[( ( int )( z * GroundOcclusion.TexelsPerMeter ) * width ) + ( int )( x * GroundOcclusion.TexelsPerMeter )];

        Assert.Equal(255, At(5f, 5f));
        // 0.1 m dari tepi kotak: masih gelap (~77%); 1.5 m dari tepi: sudah 0.
        Assert.InRange(At(5.6f, 5f), 150, 230);
        Assert.Equal(0, At(7f, 5f));
        Assert.Equal(0, At(8f, 8f));
    }
}

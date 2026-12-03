using System.Numerics;
using Pralaya.Core.Entities;
using Pralaya.Core.Interaction;
using Pralaya.Core.Physics;
using Pralaya.Core.Spatial;
using Pralaya.Core.Survival;
using Pralaya.Core.World;

namespace Pralaya.Core.Simulation;

/**
 * Dunia simulasi yang terpisah sepenuhnya dari proses menggambar MonoGame,
 * dan berhenti bersih saat game sedang di-pause.
 *
 * Kenapa dipisah:
 * Kelas ini hanya mengurus logika (posisi, gerak, tabrakan, survival, jam dunia, animasi) tanpa menyentuh
 * kartu grafis atau pembacaan tombol langsung. Dengan begitu logika game bisa diuji otomatis tanpa layar
 * di Pralaya.Core.Tests, dan fitur pause cukup menghentikan pemanggilan Update().
 *
 * Konteks:
 * Dibuat satu kali di SurvivalGame (Engine), lalu setiap frame SurvivalGame.Update() memanggil world.Update(...),
 * sementara renderer & HUD di Engine membaca Entities, Chunks, Architecture, Containers, Clock, dan Survival.
 * Dibuat "sealed" karena hanya ada satu pusat simulasi dunia, tidak dirancang untuk diwariskan.
 *
 * Contoh:
 * world.Update(elapsedSeconds: 0.016f, playerMoveInput: new Vector2(1, 0), isPaused: false, isSprinting: true)
 * memajukan pemain ke arah +X dengan kecepatan lari, memperbarui stamina, dan menghitung ulang pose tulang.
 */
public sealed class SimulationWorld
{
    // Daftar semua karakter; diberi kapasitas awal 64 agar tidak perlu memperbesar memori di awal.
    private readonly List<SimEntity> _entities = new(64);
    // Penghitung ID berikutnya; mulai dari 1 agar angka 0 bisa dianggap "kosong".
    private int _nextEntityId = 1;

    // Grid pencari tetangga cepat: ukuran kotak 4 meter dengan 128 wadah siap pakai.
    public SpatialHashGrid SpatialGrid { get; } = new(cellSize: 4.0f, initialBucketCapacity: 128);
    /**
     * Jumlah chunk dari pusat ke tepi world. Radius 2 = grid 5x5 chunk (chunk -2..2 di X dan Z),
     * sehingga luas world 5 x 32m = 160m x 160m dengan chunk (0, 0) di tengah.
     */
    public const int WorldRadiusChunks = 2;

    // Batas world dalam meter: chunk -2 mulai di -64m, chunk 2 berakhir di 3 x 32 = 96m.
    public const float WorldMinMeters = -WorldRadiusChunks * TerrainConstants.ChunkSizeMeters;
    public const float WorldMaxMeters = ( WorldRadiusChunks + 1 ) * TerrainConstants.ChunkSizeMeters;

    // Semua chunk world; dibuat dan diisi tata letak tanah sekali di constructor, tidak berubah saat main.
    public IReadOnlyList<TerrainChunkData> Chunks => _chunks;
    private readonly List<TerrainChunkData> _chunks = new(( ( WorldRadiusChunks * 2 ) + 1 ) * ( ( WorldRadiusChunks * 2 ) + 1 ));
    // Daftar bangunan modular seperti dinding dan pintu.
    public ModularGrid Architecture { get; } = new();
    // Peta buatan tangan yang dimuat (tanah, dinding, furnitur), atau null jika dunia hanya memakai tata letak contoh.
    public MapDefinition? Map { get; }

    // Daftar karakter yang hanya boleh dibaca dari luar (untuk digambar atau ditampilkan di UI).
    public IReadOnlyList<SimEntity> Entities => _entities;
    // Simpan referensi langsung ke pemain agar tidak perlu mencarinya berulang kali tiap frame.
    public SimEntity Player { get; }

    // Jam dunia (siang-malam), maju bersama simulasi dan berhenti saat jeda.
    public WorldClock Clock { get; } = new();
    // Total waktu simulasi berjalan (detik); tidak ikut bertambah saat game di-pause.
    public float ElapsedSimulationSeconds { get; private set; }
    // Kecepatan jalan/lari pemain dalam meter per detik (3.4 = batas mulai berlari).
    public float PlayerMoveSpeed { get; set; } = 3.4f;
    // Kecepatan saat lari (sprint), menghabiskan stamina.
    public float PlayerSprintSpeed { get; set; } = 5.6f;

    /**
     * Jangkauan tangan pemain dalam kotak grid (jarak Chebyshev): 1 = kotak pemain + 8 kotak di sekelilingnya.
     * Semua peti/tumpukan lantai dalam jangkauan bisa dibuka dan bahannya ikut dipakai crafting.
     */
    public const int AccessRadiusTiles = 1;

    // Data item dan resep dari JSON.
    public GameDatabase Database { get; }
    // Inventory, vitals, dan antrean aksi pemain.
    public PlayerSurvival Survival { get; }

    // Semua peti dan tumpukan lantai di dunia (tumpukan kosong disimpan untuk dipakai ulang).
    public IReadOnlyList<WorldContainer> Containers => _containers;
    private readonly List<WorldContainer> _containers = new(32);

    /**
     * Hasil pencarian jangkauan, diisi ulang tiap Update tanpa memori baru:
     * NearbyContainers = wadah dalam jangkauan yang berisi (tanpa tumpukan di kotak pemain sendiri),
     * PlayerTilePile = tumpukan lantai tepat di kotak pemain (null jika belum ada),
     * CraftSources = inventory + tumpukan kotak pemain + NearbyContainers, urutan prioritas pengambilan bahan.
     */
    public IReadOnlyList<WorldContainer> NearbyContainers => _nearbyContainers;
    private readonly List<WorldContainer> _nearbyContainers = new(16);
    public WorldContainer? PlayerTilePile { get; private set; }
    public IReadOnlyList<ItemContainer> CraftSources => _craftSources;
    private readonly List<ItemContainer> _craftSources = new(18);

    // Kotak grid tempat pemain berdiri (Floor agar posisi negatif tetap benar, mis. -0.3 -> -1).
    public int PlayerTileX => ( int )MathF.Floor(Player.Position.X);
    public int PlayerTileZ => ( int )MathF.Floor(Player.Position.Z);

    // Posisi awal pemain (meter), juga dipakai saat mulai ulang setelah mati.
    private static readonly Vector3 PlayerStartPosition = new(12.5f, 0f, 12.5f);
    // Boneka diam untuk mencoba tabrakan antar entitas (didorong saat ditabrak pemain); belum punya AI.
    private static readonly Vector3 TrainingDummyPosition = new(16.5f, 0f, 12.5f);

    /**
     * Penghalang diam (peti, dll.) untuk tabrakan. Dibangun ulang bersama isi dunia di ResetSurvival.
     * Tumpukan barang di lantai sengaja TIDAK padat supaya pemain bisa berdiri di atasnya dan memungutnya.
     */
    public IReadOnlyList<StaticCollider> StaticColliders => _staticColliders;
    private readonly List<StaticCollider> _staticColliders = new(64);
    // Penampung hasil pencarian tetangga di SpatialHashGrid, dipakai ulang tiap langkah (tanpa memori baru).
    private readonly List<int> _neighborIndices = new(32);
    // Dua putaran pemisahan: dorongan dari satu tabrakan bisa membuat tumpang tindih baru dengan tetangga lain.
    private const int CollisionIterations = 2;
    // Tinggi garis collider air dalam di DevTools (F3); tabrakan tetap 2D.
    private const float DeepWaterColliderHeight = 0.1f;
    // Tinggi pemain saat duduk (meter); Engine mengecilkan model sesuai Height.
    public const float SittingHeightMeters = 1.0f;

    /**
     * WALK HERE / RUN HERE (menu konteks): pemain berjalan lurus ke titik ini sampai tiba, terhalang, atau ada input gerak.
     * Belum ada pencarian jalan (pathfinding): jika terhalang peti, pemain berhenti di depannya.
     */
    public bool HasMoveTarget { get; private set; }
    public Vector2 MoveTarget { get; private set; }
    private bool _isMoveTargetRunning;
    private float _moveTargetStuckSeconds;
    private const float MoveTargetArriveDistance = 0.1f;
    private const float MoveTargetStuckLimitSeconds = 0.3f;

    /**
     * Menyiapkan dunia awal: tanah contoh, peta (jika ada), karakter pemain, serta peti dan barang di lantai.
     * Parameter database bersifat opsional agar unit test bisa menyuntikkan data item/resep buatan sendiri,
     * sedangkan saat bermain normal otomatis memakai JSON bawaan (GameDatabase.BuiltIn) yang ditanam di Pralaya.Core.dll.
     * Parameter map (opsional) dibaca Engine dari Content/Maps; tanah peta menimpa tata letak contoh di area peta,
     * dinding masuk ke Architecture (lengkap dengan collider), dan furnitur dibaca Engine dari Map.Furniture.
     */
    public SimulationWorld(GameDatabase? database = null, MapDefinition? map = null)
    {
        Database = database ?? GameDatabase.BuiltIn;
        Map = map;
        // DropToGround dikirim sebagai callback agar PlayerSurvival bisa menjatuhkan barang tanpa bergantung penuh ke SimulationWorld.
        Survival = new PlayerSurvival(DropToGround);
        /**
         * Susun grid chunk world baris demi baris, lalu isi tinggi dan jenis tanah dari tata letak contoh
         * (rumput, jalan aspal, jalan setapak, sungai kering dengan kolam). Tata letak dihitung dari koordinat dunia,
         * jadi tepi chunk yang bersebelahan selalu tersambung.
         */
        for ( var chunkZ = -WorldRadiusChunks; chunkZ <= WorldRadiusChunks; chunkZ++ )
        {
            for ( var chunkX = -WorldRadiusChunks; chunkX <= WorldRadiusChunks; chunkX++ )
            {
                var chunk = new TerrainChunkData(chunkX, chunkZ);
                SampleTerrainLayout.Paint(chunk);
                map?.PaintGround(chunk);
                _chunks.Add(chunk);
            }
        }

        // Dinding modular 1 meter dari peta (koordinat sudah sel dunia).
        if ( map is not null )
        {
            foreach ( var wall in map.Walls )
            {
                Architecture.AddPiece(wall.GridX, wall.GridZ, wall.Kind, wall.Facing);
            }
        }

        // Munculkan pemain di tengah kotak (12, 12) dengan tampilan penyintas bawaan.
        Player = SpawnEntity(EntityKind.Player, PlayerStartPosition, CharacterAppearance.DefaultSurvivor());
        SpawnEntity(EntityKind.Zombie, TrainingDummyPosition, CharacterAppearance.DefaultZombie());
        ResetSurvival();
    }

    /**
     * Mulai ulang bagian survival (dipakai saat dunia dibuat dan setelah pemain mati): nyawa penuh, posisi awal,
     * inventory awal, dan isi peti/lantai disebar ulang. Isi loot masih ditulis langsung di sini (konsep awal).
     */
    public void ResetSurvival()
    {
        SetPlayerSitting(false);
        ClearMoveTarget();
        Player.Health = Player.MaxHealth;
        Player.Position = PlayerStartPosition;
        Player.Velocity = Vector3.Zero;
        Survival.Reset();
        Survival.Inventory.Add(Database.Item("water_bottle"), 1);
        Survival.Inventory.Add(Database.Item("apple"), 1);
        Survival.Pins.Pin(0, Database.Item("water_bottle"));
        Survival.Pins.Pin(1, Database.Item("apple"));

        _containers.Clear();
        AddCrate(14, 12, ("apple", 3), ("water_bottle", 2), ("torn_shirt", 2));
        AddCrate(10, 14, ("canned_beans", 2), ("stick", 4), ("stone", 3));
        AddCrate(16, 16, ("log", 2), ("green_tea", 2), ("rice_ball", 2));
        AddGroundPile(13, 10, ("stick", 2), ("stone", 1));
        AddGroundPile(11, 11, ("rag", 2));
        RebuildStaticColliders();
        RefreshNearby();
    }

    // Duduk / berdiri. Duduk menghentikan jalan otomatis; tinggi collider ikut berubah.
    public void SetPlayerSitting(bool isSitting)
    {
        Player.IsSitting = isSitting;
        Player.Height = isSitting ? SittingHeightMeters : SimEntity.StandingHeightMeters;
        if ( isSitting )
        {
            ClearMoveTarget();
        }
    }

    public void SetMoveTarget(Vector2 groundPoint, bool isRunning)
    {
        MoveTarget = groundPoint;
        HasMoveTarget = true;
        _isMoveTargetRunning = isRunning;
        _moveTargetStuckSeconds = 0f;
    }

    public void ClearMoveTarget() => HasMoveTarget = false;

    /**
     * Benda pertama yang terkena sinar klik (origin + direction * jarak): karakter (tabung setinggi Height) atau peti (kotak).
     * Jika tidak ada, titik lantai (Y = 0) yang dipakai: tumpukan barang di kotak itu, atau lantai kosong.
     * Mengembalikan false jika sinar tidak mengenai lantai (mis. menunjuk ke langit).
     */
    public bool TryPickContextTarget(Vector3 rayOrigin, Vector3 rayDirection, out ContextTarget target)
    {
        target = default;
        var nearestDistance = float.MaxValue;
        for ( var entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            var entity = _entities[entityIndex];
            var center = new Vector2(entity.Position.X, entity.Position.Z);
            if ( entity.IsAlive &&
                 RayPicking.HitsCylinder(rayOrigin, rayDirection, center, entity.Radius, entity.Position.Y, entity.Position.Y + entity.Height, out var distance) &&
                 distance < nearestDistance )
            {
                nearestDistance = distance;
                var kind = ReferenceEquals(entity, Player) ? ContextTargetKind.Self : ContextTargetKind.Character;
                target = new ContextTarget(kind, center, entity, null);
            }
        }

        const float halfWidth = WorldContainer.CrateWidthMeters * 0.5f;
        for ( var containerIndex = 0; containerIndex < _containers.Count; containerIndex++ )
        {
            var container = _containers[containerIndex];
            if ( container.Kind != WorldContainerKind.Crate )
            {
                continue;
            }

            var center = new Vector2(container.TileX + 0.5f, container.TileZ + 0.5f);
            var minimum = new Vector3(center.X - halfWidth, 0f, center.Y - halfWidth);
            var maximum = new Vector3(center.X + halfWidth, WorldContainer.CrateHeightMeters, center.Y + halfWidth);
            if ( RayPicking.HitsBox(rayOrigin, rayDirection, minimum, maximum, out var distance) && distance < nearestDistance )
            {
                nearestDistance = distance;
                target = new ContextTarget(ContextTargetKind.Container, center, null, container);
            }
        }

        if ( nearestDistance < float.MaxValue )
        {
            return true;
        }

        if ( !RayPicking.HitsGround(rayOrigin, rayDirection, 0f, out var groundPoint) )
        {
            return false;
        }

        var point = new Vector2(groundPoint.X, groundPoint.Z);
        var pile = FindGroundPile(( int )MathF.Floor(point.X), ( int )MathF.Floor(point.Y));
        target = pile is null
            ? new ContextTarget(ContextTargetKind.Floor, point, null, null)
            : new ContextTarget(ContextTargetKind.Container, new Vector2(pile.TileX + 0.5f, pile.TileZ + 0.5f), null, pile);
        return true;
    }

    /**
     * Sasaran menu konteks untuk keyboard/gamepad (tanpa kursor): wadah berisi terdekat dalam jangkauan, atau diri sendiri.
     */
    public ContextTarget NearestContextTarget()
    {
        WorldContainer? nearest = PlayerTilePile is { Items.IsEmpty: false } ? PlayerTilePile : null;
        var nearestDistance = nearest is null ? float.MaxValue : 0f;
        var player = new Vector2(Player.Position.X, Player.Position.Z);
        for ( var containerIndex = 0; containerIndex < _nearbyContainers.Count; containerIndex++ )
        {
            var container = _nearbyContainers[containerIndex];
            var distance = Vector2.DistanceSquared(player, new Vector2(container.TileX + 0.5f, container.TileZ + 0.5f));
            if ( distance < nearestDistance )
            {
                nearestDistance = distance;
                nearest = container;
            }
        }

        return nearest is null
            ? new ContextTarget(ContextTargetKind.Self, player, Player, null)
            : new ContextTarget(ContextTargetKind.Container, new Vector2(nearest.TileX + 0.5f, nearest.TileZ + 0.5f), null, nearest);
    }

    // Tumpukan barang berisi di kotak ini, atau null.
    private WorldContainer? FindGroundPile(int tileX, int tileZ)
    {
        for ( var containerIndex = 0; containerIndex < _containers.Count; containerIndex++ )
        {
            var container = _containers[containerIndex];
            if ( container.Kind == WorldContainerKind.GroundPile && container.TileX == tileX && container.TileZ == tileZ && !container.Items.IsEmpty )
            {
                return container;
            }
        }

        return null;
    }

    // Menambah penghalang diam (dipakai saat menyusun dunia dan oleh test).
    public void AddStaticCollider(StaticCollider collider) => _staticColliders.Add(collider);

    // Satu kotak collider per peti (seukuran kubus yang digambar Engine), per potongan dinding, dan per furnitur padat.
    private void RebuildStaticColliders()
    {
        _staticColliders.Clear();
        var pieces = Architecture.Pieces;
        for ( var pieceIndex = 0; pieceIndex < pieces.Count; pieceIndex++ )
        {
            AddWallColliders(pieces[pieceIndex]);
        }

        if ( Map is not null )
        {
            // Air dalam: satu kotak per potongan baris, setinggi permukaan air (hanya untuk garis F3).
            foreach ( var (gridX, gridZ, length) in Map.DeepWaterRuns )
            {
                AddStaticCollider(StaticCollider.Box(gridX + ( length * 0.5f ), gridZ + 0.5f, length * 0.5f, 0.5f, DeepWaterColliderHeight));
            }

            foreach ( var furniture in Map.Furniture )
            {
                if ( FurnitureFootprints.TryGet(furniture.Model, out var footprint) )
                {
                    AddCellBoxCollider(furniture.GridX, furniture.GridZ, furniture.Facing, 0f, footprint.HalfWidth, footprint.BackOffset, footprint.HalfDepth, footprint.Height);
                }
            }
        }

        const float halfWidth = WorldContainer.CrateWidthMeters * 0.5f;
        for ( var containerIndex = 0; containerIndex < _containers.Count; containerIndex++ )
        {
            var container = _containers[containerIndex];
            if ( container.Kind == WorldContainerKind.Crate )
            {
                AddStaticCollider(StaticCollider.Box(container.TileX + 0.5f, container.TileZ + 0.5f, halfWidth, halfWidth, WorldContainer.CrateHeightMeters));
            }
        }
    }

    /**
     * Dinding padat sepanjang sel; kusen pintu hanya dua tiang di kiri-kanan ruang lewat (daun pintu belum ada).
     * Jendela dianggap padat karena tidak bisa dilewati.
     */
    private void AddWallColliders(ModularCellPiece piece)
    {
        const float halfCell = TerrainConstants.ModularGridMeters * 0.5f;
        if ( piece.Kind != ModularPieceKind.WallDoorFrame )
        {
            AddWallCollider(piece, -halfCell, halfCell);
            return;
        }

        AddWallCollider(piece, -halfCell, -TerrainConstants.DoorPassageHalfWidthMeters);
        AddWallCollider(piece, TerrainConstants.DoorPassageHalfWidthMeters, halfCell);
    }

    // Pita dinding setebal WallThicknessMeters di sisi belakang sel, dari alongStart sampai alongEnd meter sepanjang dinding.
    private void AddWallCollider(ModularCellPiece piece, float alongStart, float alongEnd)
    {
        const float halfThickness = TerrainConstants.WallThicknessMeters * 0.5f;
        const float backOffset = ( TerrainConstants.ModularGridMeters * 0.5f ) - halfThickness;
        AddCellBoxCollider(piece.GridX, piece.GridZ, piece.Facing, ( alongStart + alongEnd ) * 0.5f, ( alongEnd - alongStart ) * 0.5f, backOffset, halfThickness, TerrainConstants.WallHeightMeters);
    }

    /**
     * Kotak collider di sel (gridX, gridZ) dalam ukuran model sebelum diputar: alongCenter/alongHalf sepanjang sisi belakang,
     * backOffset/halfDepth ke arah sisi belakang. Sisi belakang = sisi Facing (North = -Z), dan arah "sepanjang" ikut berputar
     * 90 derajat searah jarum jam dilihat dari atas: North = +X, East = +Z, South = -X, West = -Z (sama dengan putaran model di Engine).
     */
    private void AddCellBoxCollider(int gridX, int gridZ, CardinalDirection facing, float alongCenter, float alongHalf, float backOffset, float halfDepth, float height)
    {
        var cellCenterX = gridX + ( TerrainConstants.ModularGridMeters * 0.5f );
        var cellCenterZ = gridZ + ( TerrainConstants.ModularGridMeters * 0.5f );
        var collider = facing switch
        {
            CardinalDirection.North => StaticCollider.Box(cellCenterX + alongCenter, cellCenterZ - backOffset, alongHalf, halfDepth, height),
            CardinalDirection.East => StaticCollider.Box(cellCenterX + backOffset, cellCenterZ + alongCenter, halfDepth, alongHalf, height),
            CardinalDirection.South => StaticCollider.Box(cellCenterX - alongCenter, cellCenterZ + backOffset, alongHalf, halfDepth, height),
            _ => StaticCollider.Box(cellCenterX - backOffset, cellCenterZ - alongCenter, halfDepth, alongHalf, height),
        };
        AddStaticCollider(collider);
    }

    /**
     * Tumpukan lantai di kotak (tileX, tileZ): yang sudah ada, tumpukan kosong yang dipakai ulang, atau baru (jarang).
     * Dipanggil saat pemain menaruh barang ke GROUND.
     */
    public WorldContainer GetOrCreateGroundPile(int tileX, int tileZ)
    {
        WorldContainer? emptyPile = null;
        for ( var containerIndex = 0; containerIndex < _containers.Count; containerIndex++ )
        {
            var container = _containers[containerIndex];
            if ( container.Kind != WorldContainerKind.GroundPile )
            {
                continue;
            }

            if ( container.TileX == tileX && container.TileZ == tileZ )
            {
                return container;
            }

            emptyPile ??= container.Items.IsEmpty ? container : null;
        }

        if ( emptyPile is null )
        {
            emptyPile = new WorldContainer(WorldContainerKind.GroundPile, tileX, tileZ);
            _containers.Add(emptyPile);
        }

        emptyPile.TileX = tileX;
        emptyPile.TileZ = tileZ;
        RefreshNearby();
        return emptyPile;
    }

    // Menaruh item di lantai kotak pemain (mis. hasil crafting yang tidak muat). Sisa yang tidak muat di tumpukan pun hilang.
    public void DropToGround(ItemDefinition item, int count) =>
        GetOrCreateGroundPile(PlayerTileX, PlayerTileZ).Items.Add(item, count);

    /**
     * Aksi DROP dari menu radial: seluruh tumpukan slot inventory dipindah ke lantai kotak pemain.
     * Berbeda dari DropToGround, yang tidak muat tetap di inventory (tidak hilang). Mengembalikan jumlah yang pindah.
     */
    public int DropFromInventory(int slotIndex)
    {
        var stack = Survival.Inventory[slotIndex];
        if ( stack.IsEmpty )
        {
            return 0;
        }

        var moved = ItemContainer.Transfer(Survival.Inventory, slotIndex, GetOrCreateGroundPile(PlayerTileX, PlayerTileZ).Items, stack.Count);
        if ( moved == 0 )
        {
            Survival.ShowMessage(SurvivalMessage.InventoryFull);
        }

        return moved;
    }

    /**
     * Mengisi ulang NearbyContainers, PlayerTilePile, dan CraftSources dari posisi pemain sekarang.
     * Jumlah wadah sedikit, jadi cukup diperiksa satu per satu (nanti bisa pakai SpatialHashGrid jika ribuan).
     */
    public void RefreshNearby()
    {
        var tileX = PlayerTileX;
        var tileZ = PlayerTileZ;
        _nearbyContainers.Clear();
        PlayerTilePile = null;
        for ( var containerIndex = 0; containerIndex < _containers.Count; containerIndex++ )
        {
            var container = _containers[containerIndex];
            var isGround = container.Kind == WorldContainerKind.GroundPile;
            if ( isGround && container.TileX == tileX && container.TileZ == tileZ )
            {
                PlayerTilePile = container;
            }
            else if ( container.TileDistanceTo(tileX, tileZ) <= AccessRadiusTiles && !( isGround && container.Items.IsEmpty ) )
            {
                _nearbyContainers.Add(container);
            }
        }

        _craftSources.Clear();
        _craftSources.Add(Survival.Inventory);
        if ( PlayerTilePile is not null )
        {
            _craftSources.Add(PlayerTilePile.Items);
        }

        for ( var containerIndex = 0; containerIndex < _nearbyContainers.Count; containerIndex++ )
        {
            _craftSources.Add(_nearbyContainers[containerIndex].Items);
        }
    }

    // Membuat peti berisi item awal (hanya saat menyiapkan dunia).
    private void AddCrate(int tileX, int tileZ, params (string ItemId, int Count)[] contents) =>
        AddContainer(new WorldContainer(WorldContainerKind.Crate, tileX, tileZ), contents);

    private void AddGroundPile(int tileX, int tileZ, params (string ItemId, int Count)[] contents) =>
        AddContainer(new WorldContainer(WorldContainerKind.GroundPile, tileX, tileZ), contents);

    private void AddContainer(WorldContainer container, (string ItemId, int Count)[] contents)
    {
        foreach ( var (itemId, count) in contents )
        {
            container.Items.Add(Database.Item(itemId), count);
        }

        _containers.Add(container);
    }

    /**
     * Jalan otomatis yang terhalang (jarak ke tujuan hampir tidak berkurang selama 0.3 detik, mis. menabrak peti) dihentikan,
     * supaya pemain tidak terus mendorong penghalang. Tujuan di dalam peti (WALK HERE pada peti) berakhir di sini juga.
     */
    private void UpdateMoveTargetProgress(float elapsedSeconds, float distanceBefore, bool isSprintActive)
    {
        if ( !HasMoveTarget )
        {
            return;
        }

        var distanceAfter = Vector2.Distance(MoveTarget, new Vector2(Player.Position.X, Player.Position.Z));
        var expectedProgress = ( isSprintActive ? PlayerSprintSpeed : PlayerMoveSpeed ) * elapsedSeconds;
        _moveTargetStuckSeconds = distanceBefore - distanceAfter < expectedProgress * 0.25f ? _moveTargetStuckSeconds + elapsedSeconds : 0f;
        if ( _moveTargetStuckSeconds >= MoveTargetStuckLimitSeconds )
        {
            ClearMoveTarget();
        }
    }

    /**
     * Pemisahan tabrakan setelah semua entitas bergerak. Pasangan entitas dicari lewat SpatialHashGrid (hanya tetangga dekat,
     * bukan semua pasangan), dan tiap pasangan diproses sekali (indeks tetangga > indeks sendiri).
     * Penghalang diam diperiksa satu per satu karena jumlahnya kecil (nanti bisa dimasukkan ke grid jika ribuan).
     * Terakhir semua posisi dijepit ke batas world (gerak maupun dorongan bisa membawa entitas keluar tepi).
     */
    private void ResolveCollisions()
    {
        for ( var iteration = 0; iteration < CollisionIterations; iteration++ )
        {
            for ( var entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
            {
                var entity = _entities[entityIndex];
                if ( !entity.IsAlive )
                {
                    continue;
                }

                // Jangkauan cari = jari-jari sendiri + 1 m, cukup untuk tetangga berjari-jari sampai 1 m.
                SpatialGrid.QueryAABB(entity.Position.X, entity.Position.Z, entity.Radius + 1f, _neighborIndices);
                for ( var neighborSlot = 0; neighborSlot < _neighborIndices.Count; neighborSlot++ )
                {
                    var neighborIndex = _neighborIndices[neighborSlot];
                    if ( neighborIndex > entityIndex )
                    {
                        CollisionResolver.SeparateEntities(entity, _entities[neighborIndex]);
                    }
                }

                for ( var colliderIndex = 0; colliderIndex < _staticColliders.Count; colliderIndex++ )
                {
                    CollisionResolver.PushOutOfStatic(entity, _staticColliders[colliderIndex]);
                }
            }
        }

        for ( var entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            var entity = _entities[entityIndex];
            entity.Position = new Vector3(
                Math.Clamp(entity.Position.X, WorldMinMeters + entity.Radius, WorldMaxMeters - entity.Radius),
                entity.Position.Y,
                Math.Clamp(entity.Position.Z, WorldMinMeters + entity.Radius, WorldMaxMeters - entity.Radius)
            );
        }
    }

    /**
     * Membuat karakter baru dengan ID unik dan memasukkannya ke dunia game.
     * Panggil fungsi ini hanya saat memunculkan karakter, bukan di setiap frame.
     */
    public SimEntity SpawnEntity(EntityKind kind, Vector3 position, CharacterAppearance appearance)
    {
        // Memakai nilai ID saat ini lalu langsung menaikkan angkanya untuk entitas berikutnya.
        var entity = new SimEntity(_nextEntityId++, kind, position, appearance);
        _entities.Add(entity);
        return entity;
    }

    /**
     * Memajukan simulasi sebesar elapsedSeconds detik; tidak melakukan apa pun jika isPaused bernilai true.
     * Semua input (waktu, arah gerak, pause, sprint) dikirim dari luar oleh Engine agar Core tetap
     * terpisah dari polling keyboard/gamepad MonoGame dan mudah diuji dengan nilai buatan.
     * Input gerak pemain sudah disesuaikan dengan arah kamera isometrik oleh pemanggil.
     * isSprinting = tombol lari ditahan (hanya berlaku jika stamina cukup). Pemain yang mati tidak bisa bergerak.
     * Fungsi ini berjalan setiap frame sehingga tidak boleh memesan memori baru.
     */
    public void Update(float elapsedSeconds, Vector2 playerMoveInput, bool isPaused, bool isSprinting = false)
    {
        // Berhenti langsung jika game sedang pause atau waktu berlalu tidak valid (nol/negatif).
        if ( isPaused || elapsedSeconds <= 0f )
        {
            return;
        }

        ElapsedSimulationSeconds += elapsedSeconds;
        Clock.Advance(elapsedSeconds);

        /**
         * 1. Perbarui gerak pemain berdasarkan input arah.
         * LengthSquared lebih ringan daripada Length karena tanpa akar kuadrat.
         * Ambang 0.001 menyaring getaran kecil stik analog dan mencegah pembagian nol.
         */
        var hasManualInput = playerMoveInput.LengthSquared() > 0.001f;
        // Input gerak manual membatalkan WALK HERE; tanpa input, arah gerak diambil dari titik tujuan.
        var distanceToTarget = 0f;
        if ( hasManualInput || !Player.IsAlive )
        {
            ClearMoveTarget();
        }
        else if ( HasMoveTarget )
        {
            var toTarget = MoveTarget - new Vector2(Player.Position.X, Player.Position.Z);
            distanceToTarget = toTarget.Length();
            if ( distanceToTarget <= MoveTargetArriveDistance )
            {
                ClearMoveTarget();
            }
            else
            {
                playerMoveInput = toTarget;
                isSprinting = _isMoveTargetRunning;
            }
        }

        var isMoving = Player.IsAlive && playerMoveInput.LengthSquared() > 0.001f;
        // Bergerak (manual atau jalan otomatis) membuat pemain berdiri dulu.
        if ( isMoving && Player.IsSitting )
        {
            SetPlayerSitting(false);
        }

        var isSprintActive = isMoving && isSprinting && Survival.Vitals.CanSprint;
        if ( isMoving )
        {
            var moveSpeed = isSprintActive ? PlayerSprintSpeed : PlayerMoveSpeed;
            // Ubah panjang vektor menjadi 1 agar gerak diagonal tidak lebih cepat dari gerak lurus.
            Vector2 moveDirection = Vector2.Normalize(playerMoveInput);
            // Petakan input 2D ke bidang tanah 3D: Y input menjadi sumbu Z dunia, tinggi Y tetap 0.
            Player.Forward = new Vector3(moveDirection.X, 0f, moveDirection.Y);
            Player.Velocity = new Vector3(moveDirection.X * moveSpeed, 0f, moveDirection.Y * moveSpeed);
            /**
             * Posisi baru = posisi lama + (kecepatan * waktu). Mengalikan dengan elapsedSeconds
             * membuat kecepatan jalan tetap sama baik di layar 30 fps maupun 144 fps.
             */
            Player.Position += Player.Velocity * elapsedSeconds;
        }
        else
        {
            // Tanpa input: berhenti bergerak, tetapi arah hadap terakhir tetap dipertahankan.
            Player.Velocity = Vector3.Zero;
        }

        /**
         * 2. Isi ulang grid pencari tetangga tanpa memesan memori baru.
         * Dibangun ulang tiap langkah karena caranya sederhana dan sangat cepat.
         */
        SpatialGrid.Clear();
        for ( var entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            var entity = _entities[entityIndex];
            // Karakter yang sudah mati tidak dimasukkan agar tidak ikut terdeteksi saat mencari tetangga.
            if ( entity.IsAlive )
            {
                // Simpan nomor urut di daftar saja (bukan objeknya) agar tetap ringan.
                SpatialGrid.Insert(entityIndex, entity.Position.X, entity.Position.Z);
            }
        }

        // 3. Tabrakan: pisahkan entitas yang saling tumpang tindih, lalu dorong keluar dari penghalang diam.
        ResolveCollisions();
        UpdateMoveTargetProgress(elapsedSeconds, distanceToTarget, isSprintActive);

        // 4. Survival: jangkauan wadah dari posisi baru, lalu vitals dan antrean aksi (bergerak membatalkan antrean).
        RefreshNearby();
        Survival.Update(elapsedSeconds, Player, isMoving, isSprintActive, _craftSources);

        // 5. Perbarui gerakan pintu modular dan hitung ulang pose tulang semua karakter.
        Architecture.UpdateDoors(elapsedSeconds);
        // Pose animasi tetap dihitung untuk semua karakter agar posisinya selalu rapi.
        for ( var entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            _entities[entityIndex].UpdateAnimationAndSkeleton(elapsedSeconds);
        }
    }
}

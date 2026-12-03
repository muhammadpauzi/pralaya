using System.Numerics;
using Pralaya.Core.Interaction;
using Pralaya.Core.Physics;
using Pralaya.Core.Simulation;
using Pralaya.Core.Survival;

namespace Pralaya.Core.Tests;

/**
 * Pengujian interaksi tanpa grafis: drag & drop antar slot, klik sinar ke dunia (karakter, peti, lantai),
 * menu konteks (pilihan per sasaran + menjalankannya), duduk, dan jalan otomatis WALK HERE.
 *
 * Kenapa dipisah: Interaksi menjembatani input kursor/tombol dengan dunia simulasi dan inventory,
 * sehingga dipisahkan dari SurvivalTests (aturan item/crafting) dan CollisionTests (fisika tabrakan murni).
 * Konteks: Dipanggil oleh layar gameplay saat pemain menggeser item di UI atau mengklik objek 3D di dunia.
 */
public sealed class InteractionTests
{
    private static readonly GameDatabase Database = GameDatabase.BuiltIn;
    // Sinar lurus ke bawah dari ketinggian 10 m: klik tepat di atas titik (x, z).
    private static readonly Vector3 Down = new(0f, -1f, 0f);

    // Helper membuat titik asal sinar 10 meter di atas koordinat (x, z) agar mudah mensimulasikan klik dari atas.
    // Parameter: x dan z adalah koordinat dunia yang ingin diklik.
    private static Vector3 Above(float x, float z) => new(x, 10f, z);

    // Helper mencari peti (Crate) tertentu pada koordinat petak (tileX, tileZ) di dalam SimulationWorld.
    // Parameter: world adalah dunia simulasi aktif; tileX dan tileZ adalah indeks petak peti tersebut.
    private static WorldContainer CrateAt(SimulationWorld world, int tileX, int tileZ) =>
        world.Containers.First(container => container.Kind == WorldContainerKind.Crate && container.TileX == tileX && container.TileZ == tileZ);

    /**
     * Drag ke slot kosong memindah utuh, ke item sejenis menggabung sampai MaxStack, ke item lain menukar.
     * Konteks: Dipanggil oleh InventoryScreen saat pemain melepas drag-and-drop item di antara dua slot.
     * Contoh: 3 apel digeser ke slot kosong -> pindah utuh; 3 apel digeser ke slot berisi (MaxStack - 1) apel ->
     * slot tujuan penuh (MaxStack) dan 2 apel tersisa di asal; apel digeser ke batu -> posisi keduanya bertukar.
     */
    [Fact]
    public void MoveToSlot_MovesMergesAndSwaps()
    {
        var apple = Database.Item("apple");
        var stone = Database.Item("stone");
        var left = new ItemContainer("LEFT", 4);
        var right = new ItemContainer("RIGHT", 4);
        left.Add(apple, 3);
        right.Add(apple, apple.MaxStack - 1);
        right.Add(stone, 1);

        Assert.True(ItemContainer.MoveToSlot(left, 0, left, 2));
        Assert.True(left[0].IsEmpty);
        Assert.Equal(3, left[2].Count);

        Assert.True(ItemContainer.MoveToSlot(left, 2, right, 0));
        Assert.Equal(apple.MaxStack, right[0].Count);
        Assert.Equal(2, left[2].Count);

        Assert.True(ItemContainer.MoveToSlot(left, 2, right, 1));
        Assert.Equal(stone, left[2].Item);
        Assert.Equal(apple, right[1].Item);
        Assert.False(ItemContainer.MoveToSlot(left, 2, left, 2));
    }

    /**
     * Sinar mengenai tutup atas dan sisi tabung, serta kotak; sinar yang meleset tidak.
     * Konteks: RayPicking dipakai oleh kamera isometrik untuk mengubah klik mouse 2D menjadi sinar 3D ke collider objek.
     * Contoh: Sinar ke bawah dari Y = 10 mengenai tutup tabung tinggi 1.75 m pada jarak 8.25 m; sinar dari X = -5
     * ke +X mengenai sisi tabung radius 0.25 m pada jarak 4.75 m.
     */
    [Fact]
    public void RayPicking_HitsCylinderCapSideAndBox()
    {
        Assert.True(RayPicking.HitsCylinder(Above(0f, 0f), Down, Vector2.Zero, 0.25f, 0f, 1.75f, out var capDistance));
        Assert.Equal(10f - 1.75f, capDistance, 1e-4f);

        Assert.True(RayPicking.HitsCylinder(new Vector3(-5f, 1f, 0f), Vector3.UnitX, Vector2.Zero, 0.25f, 0f, 1.75f, out var sideDistance));
        Assert.Equal(4.75f, sideDistance, 1e-4f);
        Assert.False(RayPicking.HitsCylinder(Above(1f, 0f), Down, Vector2.Zero, 0.25f, 0f, 1.75f, out _));

        Assert.True(RayPicking.HitsBox(Above(0f, 0f), Down, new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0.7f, 0.5f), out var boxDistance));
        Assert.Equal(10f - 0.7f, boxDistance, 1e-4f);
        Assert.False(RayPicking.HitsBox(Above(2f, 0f), Down, new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0.7f, 0.5f), out _));
    }

    /**
     * Klik di pemain = Self, di peti = peti itu, di tumpukan lantai = tumpukan itu, di tempat kosong = lantai.
     * Konteks: Menentukan sasaran menu konteks saat pemain mengklik kanan di layar gameplay.
     * Contoh: Klik di (14.5, 12.5) mengenai peti di petak (14, 12); klik di (20.5, 3.5) tanpa objek jatuh ke lantai.
     */
    [Fact]
    public void PickContextTarget_FindsSelfCrateGroundPileAndFloor()
    {
        var world = new SimulationWorld();
        var player = world.Player.Position;

        Assert.True(world.TryPickContextTarget(Above(player.X, player.Z), Down, out var self));
        Assert.Equal(ContextTargetKind.Self, self.Kind);

        Assert.True(world.TryPickContextTarget(Above(14.5f, 12.5f), Down, out var crate));
        Assert.Equal(ContextTargetKind.Container, crate.Kind);
        Assert.Same(CrateAt(world, 14, 12), crate.Container);

        Assert.True(world.TryPickContextTarget(Above(11.5f, 11.5f), Down, out var pile));
        Assert.Equal(WorldContainerKind.GroundPile, pile.Container!.Kind);

        Assert.True(world.TryPickContextTarget(Above(20.5f, 3.5f), Down, out var floor));
        Assert.Equal(ContextTargetKind.Floor, floor.Kind);
        Assert.Equal(new Vector2(20.5f, 3.5f), floor.GroundPoint);
    }

    /**
     * Peti berisi minuman: DRINK muncul; di luar jangkauan semua aksi kecuali WALK HERE dikunci "TOO FAR".
     * Konteks: ContextActions.Build menyusun opsi menu konteks berdasarkan isi wadah dan jarak pemain ke sasaran.
     * Contoh: Pemain jauh dari peti (14, 12) -> opsi Drink terkunci (TooFar) sedangkan WalkHere aktif;
     * setelah pemain digeser ke (13.5, 12.5) dan RefreshNearby() dipanggil -> opsi Drink aktif.
     */
    [Fact]
    public void ContextActions_CrateOffersDrinkOnlyInReach()
    {
        var world = new SimulationWorld();
        var target = new ContextTarget(ContextTargetKind.Container, new Vector2(14.5f, 12.5f), null, CrateAt(world, 14, 12));
        var options = new ContextOption[ContextActions.MaxOptions];

        var count = ContextActions.Build(world, target, options);
        var drink = options.Take(count).Single(option => option.Action == ContextAction.Drink);
        Assert.Equal(Database.Item("water_bottle"), drink.Item);
        Assert.Equal(ContextBlockReason.TooFar, drink.BlockReason);
        Assert.True(options.Take(count).Single(option => option.Action == ContextAction.WalkHere).IsEnabled);
        Assert.DoesNotContain(options.Take(count), option => option.Action == ContextAction.Treat);

        world.Player.Position = new Vector3(13.5f, 0f, 12.5f);
        world.RefreshNearby();
        count = ContextActions.Build(world, target, options);
        drink = options.Take(count).Single(option => option.Action == ContextAction.Drink);
        Assert.True(drink.IsEnabled);
    }

    /**
     * DRINK dari peti: satu botol pindah ke inventory lalu masuk antrean pakai.
     * Konteks: Menguji eksekusi aksi konteks yang mengambil 1 item dari wadah dunia dan langsung memicu penggunaannya.
     * Contoh: Peti di (14, 12) punya 2 botol air; setelah ContextActions.Execute(Drink), peti sisa 1 botol,
     * inventory bertambah 1, dan antrean aksi aktif berisi water_bottle.
     */
    [Fact]
    public void ContextActions_DrinkFromCrateMovesOneAndQueuesUse()
    {
        var world = new SimulationWorld();
        world.Player.Position = new Vector3(13.5f, 0f, 12.5f);
        world.RefreshNearby();
        var crate = CrateAt(world, 14, 12);
        var water = Database.Item("water_bottle");
        var target = new ContextTarget(ContextTargetKind.Container, new Vector2(14.5f, 12.5f), null, crate);
        var waterInInventory = world.Survival.Inventory.CountOf(water);

        var result = ContextActions.Execute(world, target, new ContextOption(ContextAction.Drink, water, ContextBlockReason.None));

        Assert.Equal(ContextResult.Done, result);
        Assert.Equal(1, crate.Items.CountOf(water));
        Assert.Equal(waterInInventory + 1, world.Survival.Inventory.CountOf(water));
        Assert.Equal(water, world.Survival.Actions.Current.Item);
    }

    /**
     * Duduk: tinggi turun, stamina pulih 2x lebih cepat; bergerak membuat berdiri lagi.
     * Konteks: Aksi konteks Sit pada Self mengubah postur pemain untuk mempercepat pemulihan stamina di PlayerVitals.
     * Contoh: Saat duduk tinggi menjadi SittingHeightMeters; istirahat 1 detik memulihkan stamina sebesar
     * StaminaRegenPerSecond * RestingRegenMultiplier; input gerak (1, 0) otomatis membatalkan status duduk.
     */
    [Fact]
    public void Sitting_RestsFasterAndStandsUpWhenMoving()
    {
        var world = new SimulationWorld();
        var self = new ContextTarget(ContextTargetKind.Self, Vector2.Zero, world.Player, null);
        ContextActions.Execute(world, self, new ContextOption(ContextAction.Sit, null, ContextBlockReason.None));
        Assert.True(world.Player.IsSitting);
        Assert.Equal(SimulationWorld.SittingHeightMeters, world.Player.Height);

        var vitals = new PlayerVitals();
        vitals.Update(3f, isSprinting: true);
        var tired = vitals.Stamina;
        vitals.Update(1f, isSprinting: false, isResting: true);
        Assert.Equal(tired + ( PlayerVitals.StaminaRegenPerSecond * PlayerVitals.RestingRegenMultiplier ), vitals.Stamina, 1e-3f);

        world.Update(0.1f, new Vector2(1f, 0f), isPaused: false);
        Assert.False(world.Player.IsSitting);
    }

    /**
     * Tanpa kursor (keyboard/gamepad): sasaran = wadah berisi terdekat dalam jangkauan, atau diri sendiri jika tidak ada.
     * Konteks: Dipakai saat pemain menekan tombol interaksi di keyboard/gamepad tanpa mengarahkan mouse.
     * Contoh: Di posisi awal ada wadah terdekat di TileX = 11 -> dipilih Container; di (30.5, 30.5) tidak ada wadah -> Self.
     */
    [Fact]
    public void NearestContextTarget_PrefersReachableContainerElseSelf()
    {
        var world = new SimulationWorld();
        var nearest = world.NearestContextTarget();
        Assert.Equal(ContextTargetKind.Container, nearest.Kind);
        Assert.Equal(11, nearest.Container!.TileX);

        world.Player.Position = new Vector3(30.5f, 0f, 30.5f);
        world.RefreshNearby();
        Assert.Equal(ContextTargetKind.Self, world.NearestContextTarget().Kind);
    }

    /**
     * WALK HERE ke lantai: tiba di titik tujuan. WALK HERE ke peti: berhenti di depan peti (terhalang), tujuan dihapus.
     * Konteks: Menguji navigasi klik-untuk-jalan (SetMoveTarget) yang dijalankan di SimulationWorld.Update.
     * Contoh: Jalan ke lantai (12.5, 9.5) berhenti di Z ~ 9.5; jalan ke peti (14.5, 12.5) berhenti di sisi kiri peti
     * (14.5 - setengah lebar peti - radius pemain) tanpa terjebak loop selamanya.
     */
    [Fact]
    public void WalkHere_ArrivesOrStopsWhenBlocked()
    {
        var world = new SimulationWorld();
        world.SetMoveTarget(new Vector2(12.5f, 9.5f), isRunning: false);
        for ( var step = 0; step < 120 && world.HasMoveTarget; step++ )
        {
            world.Update(1f / 60f, Vector2.Zero, isPaused: false);
        }

        Assert.False(world.HasMoveTarget);
        Assert.Equal(9.5f, world.Player.Position.Z, 0.15f);

        world.Player.Position = new Vector3(12.5f, 0f, 12.5f);
        world.SetMoveTarget(new Vector2(14.5f, 12.5f), isRunning: false);
        for ( var step = 0; step < 180 && world.HasMoveTarget; step++ )
        {
            world.Update(1f / 60f, Vector2.Zero, isPaused: false);
        }

        Assert.False(world.HasMoveTarget);
        Assert.Equal(14.5f - ( WorldContainer.CrateWidthMeters * 0.5f ) - world.Player.Radius, world.Player.Position.X, 1e-2f);
    }
}

using System.Numerics;
using Pralaya.Core.Simulation;
using Pralaya.Core.Survival;
using Pralaya.Core.UI;

namespace Pralaya.Core.Tests;

/**
 * Pengujian sistem survival tanpa grafis: data JSON, aturan tumpukan dan pindah item, crafting dari beberapa wadah,
 * antrean aksi (makan, batal saat bergerak), vitals, jangkauan wadah di dunia, dan navigasi layar inventory.
 *
 * Kenapa dipisah dari SimulationAndEntitiesTests? File ini fokus pada aturan gameplay survival
 * (inventory, crafting, kebutuhan hidup), sedangkan SimulationAndEntitiesTests menguji fisika/gerak dasar,
 * kerangka 19 tulang, dan data medan.
 */
public sealed class SurvivalTests
{
    // Dibuat static readonly agar database JSON bawaan hanya dibaca sekali dan dipakai ulang
    // oleh semua test di kelas ini, sehingga eksekusi test tetap cepat.
    private static readonly GameDatabase Database = GameDatabase.BuiltIn;

    /**
     * JSON bawaan termuat, nama terisi, dan semua id di resep sudah menjadi referensi item.
     * Konteks: GameDatabase.BuiltIn dipanggil saat game mulai agar semua item dan resep siap dipakai SimulationWorld.
     * Contoh: Resep "plank" menunjuk langsung objek Item "stone_axe" pada Tools[0]; "apple" IsUsable = true, "stick" = false.
     */
    [Fact]
    public void BuiltInDatabase_LoadsItemsAndResolvesRecipes()
    {
        Assert.NotEmpty(Database.Items);
        Assert.All(Database.Items, item => Assert.False(string.IsNullOrWhiteSpace(item.Name)));
        var plank = Database.Recipes.Single(recipe => recipe.Id == "plank");
        Assert.Same(Database.Item("stone_axe"), plank.Tools[0]);
        Assert.True(Database.Item("apple").IsUsable);
        Assert.False(Database.Item("stick").IsUsable);
    }

    // Resep dengan id item yang salah ditolak saat dimuat (fail-fast), bukan baru ketahuan saat pemain mencoba crafting.
    [Fact]
    public void Load_RejectsUnknownItemInRecipe()
    {
        const string items = """[{ "id": "stick", "name": "STICK" }]""";
        const string recipes = """[{ "id": "bad", "name": "BAD", "result": "missing", "ingredients": [] }]""";
        Assert.Throws<InvalidDataException>(() => GameDatabase.Load(items, recipes));
    }

    // Add mengisi tumpukan sejenis dulu, lalu slot kosong, dan mengembalikan sisa yang tidak muat.
    [Fact]
    public void Container_AddStacksThenOverflows()
    {
        var apple = Database.Item("apple");
        var container = new ItemContainer("TEST", 2);

        // MaxStack apel = 10: 12 buah menjadi 10 + 2.
        Assert.Equal(0, container.Add(apple, 12));
        Assert.Equal(new ItemStack(apple, 10), container[0]);
        Assert.Equal(new ItemStack(apple, 2), container[1]);
        // 8 buah melengkapi slot kedua, lalu wadah penuh sehingga 5 buah berikutnya dikembalikan.
        Assert.Equal(0, container.Add(apple, 8));
        Assert.Equal(20, container.CountOf(apple));
        Assert.Equal(5, container.Add(apple, 5));
    }

    // Transfer hanya memindah yang muat (sisanya tetap di asal agar item tidak pernah hilang saat tujuan penuh);
    // memindah ke wadah yang sama ditolak supaya tidak menggandakan atau mengosongkan item.
    [Fact]
    public void Transfer_MovesOnlyWhatFits()
    {
        var axe = Database.Item("stone_axe");
        var stick = Database.Item("stick");
        var from = new ItemContainer("FROM", 3);
        var to = new ItemContainer("TO", 1);
        from.Add(stick, 5);
        from.Add(axe, 1);

        Assert.Equal(0, ItemContainer.Transfer(from, 0, from, 5));
        Assert.Equal(5, ItemContainer.Transfer(from, 0, to, 5));
        Assert.True(from[0].IsEmpty);
        // Slot tujuan sudah berisi stick, kapak tidak muat dan tetap di asal.
        Assert.Equal(0, ItemContainer.TransferAll(from, to));
        Assert.Equal(1, from.CountOf(axe));
    }

    /**
     * Crafting mengambil bahan dari inventory lalu peti, butuh alat yang tidak ikut habis.
     * Konteks: Dipanggil oleh InventoryScreen tab Crafting saat pemain menekan tombol CRAFT.
     * Contoh: Resep "plank" butuh 1 "log" (di peti) dan alat "stone_axe" (di inventory); setelah TryCraft,
     * log habis (0), inventory bertambah 2 "plank", dan "stone_axe" tetap utuh (1).
     */
    [Fact]
    public void Crafting_UsesSeveralSources_AndRequiresTool()
    {
        var plank = Database.Recipes.Single(recipe => recipe.Id == "plank");
        var inventory = new ItemContainer("INVENTORY", 4);
        var crate = new ItemContainer("CRATE", 4);
        crate.Add(Database.Item("log"), 1);
        var sources = new[] { inventory, crate };

        Assert.False(CraftingRules.CanCraft(plank, sources));
        inventory.Add(Database.Item("stone_axe"), 1);
        Assert.True(CraftingRules.TryCraft(plank, sources, inventory, out var leftover));
        Assert.Equal(0, leftover);
        Assert.Equal(0, crate.CountOf(Database.Item("log")));
        Assert.Equal(2, inventory.CountOf(Database.Item("plank")));
        Assert.Equal(1, inventory.CountOf(Database.Item("stone_axe")));
    }

    // Makan masuk antrean dan baru berefek setelah UseSeconds (mencegah spam makan instan saat bertarung);
    // bergerak membatalkan antrean dan memicu pesan pembatalan.
    [Fact]
    public void UseItem_CompletesAfterDuration_AndMovingCancels()
    {
        var world = new SimulationWorld();
        var survival = world.Survival;
        var apple = Database.Item("apple");

        world.Update(60f, Vector2.Zero, isPaused: false);
        var hungerBefore = survival.Vitals.Hunger;
        Assert.True(survival.QueueUse(apple));
        world.Update(apple.UseSeconds * 0.5f, Vector2.Zero, isPaused: false);
        Assert.Equal(1, survival.Inventory.CountOf(apple));
        world.Update(apple.UseSeconds, Vector2.Zero, isPaused: false);
        Assert.Equal(0, survival.Inventory.CountOf(apple));
        Assert.True(survival.Vitals.Hunger > hungerBefore);

        survival.QueueUse(Database.Item("water_bottle"));
        world.Update(0.1f, new Vector2(1f, 0f), isPaused: false);
        Assert.True(survival.Actions.IsEmpty);
        Assert.Equal(SurvivalMessage.ActionCancelled, survival.Message);
    }

    /**
     * Lapar dan haus habis mengurangi nyawa; lari menghabiskan stamina lalu pemain kelelahan.
     * Konteks: PlayerVitals.Update dipanggil setiap frame simulasi untuk menghitung pengurasan kebutuhan dan kelelahan sprint.
     * Contoh: Setelah 1000 detik (lapar & haus 0), 1 detik berikutnya mengurangi nyawa sebesar -2 * StarvingDamagePerSecond;
     * lari 10 detik membuat CanSprint = false, baru pulih kembali menjadi true setelah istirahat 5 detik.
     */
    [Fact]
    public void Vitals_StarvationHurts_AndSprintExhausts()
    {
        var vitals = new PlayerVitals();
        // 1000 detik menghabiskan kenyang dan minum; satu detik berikutnya kedua kebutuhan sama-sama melukai.
        vitals.Update(1000f, isSprinting: false);
        var healthDelta = vitals.Update(1f, isSprinting: false);
        Assert.Equal(-2 * PlayerVitals.StarvingDamagePerSecond, healthDelta, precision: 3);

        vitals.Reset();
        vitals.Update(10f, isSprinting: true);
        Assert.False(vitals.CanSprint);
        vitals.Update(1f, isSprinting: false);
        Assert.False(vitals.CanSprint);
        vitals.Update(5f, isSprinting: false);
        Assert.True(vitals.CanSprint);
    }

    /**
     * Peti dalam radius 1 kotak terjangkau; menaruh barang di lantai membuat tumpukan di kotak pemain.
     * Konteks: RefreshNearby dipanggil saat pemain berpindah posisi agar panel wadah terdekat dan sumber crafting selalu akurat.
     * Contoh: Pemain di (13.5, 12.5) menjangkau peti di TileX = 14; DropToGround("stone", 2) membuat PlayerTilePile berisi 2 batu.
     */
    [Fact]
    public void World_NearbyContainers_AndGroundPile()
    {
        var world = new SimulationWorld();
        world.Player.Position = new Vector3(13.5f, 0f, 12.5f);
        world.RefreshNearby();

        Assert.Contains(world.NearbyContainers, container => container.Kind == WorldContainerKind.Crate && container.TileX == 14);
        Assert.Null(world.PlayerTilePile);

        world.DropToGround(Database.Item("stone"), 2);
        Assert.NotNull(world.PlayerTilePile);
        Assert.Equal(2, world.PlayerTilePile!.Items.CountOf(Database.Item("stone")));
        Assert.Contains(world.PlayerTilePile.Items, world.CraftSources);
    }

    /**
     * Navigasi grid inventory: kanan dari kolom terakhir pindah ke panel kanan, kiri kembali ke kolom terakhir.
     * Konteks: InventoryMenuState mengatur sorotan kursor keyboard/gamepad antara panel kiri (inventory) dan kanan (wadah sekitar).
     * Contoh: Geser ke kolom terakhir baris 1, tekan kanan (+1, 0) -> pindah ke Panel.Right di indeks baris 1 kolom 0; tekan kiri (-1, 0) -> kembali ke Left.
     */
    [Fact]
    public void InventoryMenu_MovesAcrossPanels()
    {
        var state = new InventoryMenuState();
        state.Move(InventoryMenuState.Columns - 1, 1, rightCount: 12, sourceCount: 2);
        Assert.Equal(InventoryPanel.Left, state.Panel);
        Assert.Equal(InventoryMenuState.Columns * 1 + ( InventoryMenuState.Columns - 1 ), state.LeftIndex);

        state.Move(1, 0, rightCount: 12, sourceCount: 2);
        Assert.Equal(InventoryPanel.Right, state.Panel);
        Assert.Equal(InventoryMenuState.Columns, state.RightIndex);

        state.Move(-1, 0, rightCount: 12, sourceCount: 2);
        Assert.Equal(InventoryPanel.Left, state.Panel);
    }

    // Atas dari baris pertama grid kanan = pemilih sumber; kiri/kanan di sana mengganti sumber, bawah kembali ke grid.
    [Fact]
    public void InventoryMenu_SourceHeaderCyclesSources()
    {
        var state = new InventoryMenuState();
        state.Move(InventoryMenuState.Columns, 0, rightCount: 12, sourceCount: 3);
        state.Move(0, -1, rightCount: 12, sourceCount: 3);
        Assert.Equal(InventoryPanel.SourceHeader, state.Panel);

        state.Move(-1, 0, rightCount: 12, sourceCount: 3);
        Assert.Equal(2, state.SourceIndex);

        state.Move(0, 1, rightCount: 12, sourceCount: 3);
        Assert.Equal(InventoryPanel.Right, state.Panel);
        Assert.Equal(0, state.RightIndex);

        state.NextTab();
        Assert.Equal(InventoryTab.Crafting, state.Tab);
        state.MoveRecipe(9, recipeCount: 5);
        Assert.Equal(4, state.RecipeIndex);
    }

    /**
     * Satu jenis item hanya di satu pin; memasang ulang memindahkannya. UsePin memakai item lewat antrean.
     * Konteks: Quick-bar pin (slot 1..9) memungkinkan pemain memakai makanan/minuman cepat tanpa membuka menu inventory.
     * Contoh: Apel awalnya di pin 1; Pin(5, apple) memindahkannya ke pin 5 (pin 1 jadi null); UsePin(5) mengantrekan apel ke Actions.
     */
    [Fact]
    public void ItemPins_MoveItemAndUseQueuesAction()
    {
        var world = new SimulationWorld();
        var survival = world.Survival;
        var apple = Database.Item("apple");
        Assert.Equal(1, survival.Pins.IndexOf(apple));

        survival.Pins.Pin(5, apple);
        Assert.Null(survival.Pins[1]);
        Assert.Equal(5, survival.Pins.IndexOf(apple));

        Assert.True(survival.UsePin(5));
        Assert.Equal(apple, survival.Actions.Current.Item);
        Assert.False(survival.UsePin(9));
    }

    // DROP dari inventory memindah satu tumpukan ke lantai kotak pemain.
    [Fact]
    public void DropFromInventory_MovesStackToPlayerTile()
    {
        var world = new SimulationWorld();
        var water = Database.Item("water_bottle");
        var slotIndex = world.Survival.Inventory.FirstSlotOf(water);

        Assert.Equal(1, world.DropFromInventory(slotIndex));
        Assert.Equal(0, world.Survival.Inventory.CountOf(water));
        Assert.Equal(1, world.PlayerTilePile!.Items.CountOf(water));
    }

    /**
     * Arah menu radial: entri 0 di atas, searah jarum jam, sektor berpusat di arah entri.
     * Konteks: Dipakai oleh menu radial gamepad (stick kanan) dan mouse untuk memilih aksi cepat di sekeliling lingkaran.
     * Parameter:
     * - x, y: vektor arah input stick/kursor.
     * - count: jumlah total sektor pada menu radial.
     * - expected: indeks sektor yang diharapkan (-1 jika vektor di tengah/deadzone).
     * Contoh: Untuk 4 sektor, arah atas (0, -1) = 0, kanan (1, 0) = 1, bawah (0, 1) = 2, kiri (-1, 0) = 3; pusat (0, 0) = -1.
     */
    [Theory]
    [InlineData(0f, -1f, 4, 0)]
    [InlineData(1f, 0f, 4, 1)]
    [InlineData(0f, 1f, 4, 2)]
    [InlineData(-1f, 0f, 4, 3)]
    [InlineData(-0.1f, -1f, 10, 0)]
    [InlineData(0f, 0f, 10, -1)]
    public void RadialMenu_IndexFromDirection(float x, float y, int count, int expected)
    {
        Assert.Equal(expected, RadialMenuState.IndexFromDirection(x, y, count));
    }

    /**
     * Arah tiap entri dari DirectionOf kembali ke entri yang sama, dan Step berputar di ujung.
     * Konteks: Menjamin konsistensi antara posisi ikon menu radial (DirectionOf) dan pemilihan input (IndexFromDirection),
     * serta navigasi submenu bertingkat (EnterChild / Back).
     * Contoh: Untuk 10 entri, Step(-1) dari 0 berputar ke 9; EnterChild menaikkan Depth ke 1 lalu Back mengembalikan ke 0.
     */
    [Fact]
    public void RadialMenu_DirectionRoundTripAndStepWraps()
    {
        for ( var index = 0; index < 10; index++ )
        {
            var (x, y) = RadialMenuState.DirectionOf(index, 10);
            Assert.Equal(index, RadialMenuState.IndexFromDirection(x, y, 10));
        }

        var state = new RadialMenuState();
        state.Open();
        state.Step(-1, 10);
        Assert.Equal(9, state.HoveredIndex);
        state.Step(1, 10);
        Assert.Equal(0, state.HoveredIndex);

        state.EnterChild();
        Assert.Equal(1, state.Depth);
        Assert.True(state.Back());
        Assert.False(state.Back());
    }
}

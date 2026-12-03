using System.Numerics;
using Pralaya.Core.Entities;
using Pralaya.Core.Simulation;
using Pralaya.Core.Survival;

namespace Pralaya.Core.Interaction;

// Apa yang diklik kanan (atau yang paling dekat saat memakai keyboard/gamepad).
public enum ContextTargetKind : byte
{
    Self = 0,
    Character = 1,
    Container = 2,
    Floor = 3
}

/**
 * Sasaran menu konteks. GroundPoint = titik di lantai (X, Z dunia) untuk WALK HERE.
 * Entity diisi untuk Self/Character, Container untuk peti/tumpukan lantai.
 */
public readonly record struct ContextTarget(ContextTargetKind Kind, Vector2 GroundPoint, SimEntity? Entity, WorldContainer? Container);

public enum ContextAction : byte
{
    Sit = 0,
    StandUp,
    Eat,
    Drink,
    Treat,
    Open,
    TakeAll,
    WalkHere,
    RunHere
}

// Alasan pilihan tidak bisa dipakai (teksnya dipetakan di Engine).
public enum ContextBlockReason : byte
{
    None = 0,
    TooFar,
    Empty,
    NotHurt
}

// Satu pilihan menu konteks. Item = item yang dipakai EAT/DRINK/TREAT (null untuk aksi lain).
public readonly record struct ContextOption(ContextAction Action, ItemDefinition? Item, ContextBlockReason BlockReason)
{
    public bool IsEnabled => BlockReason == ContextBlockReason.None;
}

// Hasil menjalankan pilihan: sebagian aksi (OPEN) perlu ditangani Engine karena membuka layar.
public enum ContextResult : byte
{
    Done = 0,
    Failed,
    OpenInventory
}

/**
 * Aturan menu konteks (klik kanan di dunia) tanpa kode grafis, jadi bisa diuji di Pralaya.Core.
 *
 * Kenapa dipisah:
 * Aturan opsi apa saja yang muncul dan bagaimana mengeksekusinya dipisah dari komponen UI menu konteks
 * di Engine agar logika gameplay (cek jarak, pilih item terbaik, transfer item) tetap murni di Core.
 *
 * Konteks:
 * Saat pemain klik kanan di dunia (atau tekan tombol konteks di keyboard/gamepad), Engine meminta target
 * lewat SimulationWorld.TryPickContextTarget/NearestContextTarget, lalu memanggil ContextActions.Build(...)
 * untuk mengisi daftar pilihan di layar, dan memanggil ContextActions.Execute(...) saat opsi dipilih.
 *
 * Ringkasan aturan:
 * - Diri sendiri: SIT / STAND UP, lalu EAT / DRINK / TREAT dari inventory jika ada itemnya.
 * - Peti / tumpukan lantai: OPEN, TAKE ALL, EAT / DRINK / TREAT langsung dari wadah itu (jika ada), WALK HERE.
 *   Selain WALK HERE, semuanya butuh wadah dalam jangkauan (SimulationWorld.AccessRadiusTiles).
 * - Karakter lain: WALK HERE. Lantai kosong: WALK HERE, RUN HERE.
 * Item EAT / DRINK / TREAT dipilih yang efeknya terbesar (paling mengenyangkan, dst.).
 *
 * Contoh:
 * Pemain klik kanan pada peti berjarak 1 kotak berisi apel dan air -> Build() mengisi output dengan
 * [Open, TakeAll, Eat(apple), Drink(water_bottle), WalkHere] dan mengembalikan 5.
 */
public static class ContextActions
{
    public const int MaxOptions = 8;

    /**
     * Mengisi array output milik pemanggil (tanpa alokasi baru) dengan opsi yang cocok untuk target;
     * mengembalikan jumlah opsi yang terisi (0..MaxOptions).
     * Parameter world memberi akses ke posisi pemain, inventory, dan survival.
     */
    public static int Build(SimulationWorld world, in ContextTarget target, ContextOption[] output)
    {
        var count = 0;
        switch ( target.Kind )
        {
            case ContextTargetKind.Self:
                output[count++] = new ContextOption(world.Player.IsSitting ? ContextAction.StandUp : ContextAction.Sit, null, ContextBlockReason.None);
                count = AddConsumables(world, world.Survival.Inventory, ContextBlockReason.None, output, count);
                break;
            case ContextTargetKind.Container:
                var reach = IsInReach(world, target.Container!) ? ContextBlockReason.None : ContextBlockReason.TooFar;
                var items = target.Container!.Items;
                output[count++] = new ContextOption(ContextAction.Open, null, reach);
                output[count++] = new ContextOption(ContextAction.TakeAll, null, reach != ContextBlockReason.None ? reach : items.IsEmpty ? ContextBlockReason.Empty : ContextBlockReason.None);
                count = AddConsumables(world, items, reach, output, count);
                output[count++] = new ContextOption(ContextAction.WalkHere, null, ContextBlockReason.None);
                break;
            case ContextTargetKind.Character:
                output[count++] = new ContextOption(ContextAction.WalkHere, null, ContextBlockReason.None);
                break;
            default:
                output[count++] = new ContextOption(ContextAction.WalkHere, null, ContextBlockReason.None);
                output[count++] = new ContextOption(ContextAction.RunHere, null, ContextBlockReason.None);
                break;
        }

        return count;
    }

    /**
     * Menjalankan satu pilihan menu konteks yang dipilih pemain.
     * Parameter world, target, dan option dikirim dari UI Engine. Pilihan yang sudah tidak berlaku
     * (mis. pemain menjauh > AccessRadiusTiles saat menu masih terbuka) mengembalikan ContextResult.Failed tanpa efek.
     * Contoh: memilih WalkHere pada titik (15.0, 12.5) memanggil world.SetMoveTarget dan mengembalikan ContextResult.Done.
     */
    public static ContextResult Execute(SimulationWorld world, in ContextTarget target, in ContextOption option)
    {
        var survival = world.Survival;
        switch ( option.Action )
        {
            case ContextAction.Sit:
            case ContextAction.StandUp:
                world.SetPlayerSitting(option.Action == ContextAction.Sit);
                return ContextResult.Done;
            case ContextAction.WalkHere:
            case ContextAction.RunHere:
                world.SetMoveTarget(target.GroundPoint, isRunning: option.Action == ContextAction.RunHere);
                return ContextResult.Done;
        }

        var container = target.Kind == ContextTargetKind.Container ? target.Container!.Items : survival.Inventory;
        if ( target.Kind == ContextTargetKind.Container && !IsInReach(world, target.Container!) )
        {
            return ContextResult.Failed;
        }

        if ( option.Action == ContextAction.Open )
        {
            return ContextResult.OpenInventory;
        }

        if ( option.Action == ContextAction.TakeAll )
        {
            if ( ItemContainer.TransferAll(container, survival.Inventory) == 0 )
            {
                survival.ShowMessage(SurvivalMessage.InventoryFull);
                return ContextResult.Failed;
            }

            return ContextResult.Done;
        }

        // EAT / DRINK / TREAT: item dari wadah lain diambil 1 buah ke inventory dulu, karena aksi pakai selalu dari inventory.
        var item = option.Item!;
        if ( !ReferenceEquals(container, survival.Inventory) )
        {
            var slotIndex = container.FirstSlotOf(item);
            if ( slotIndex < 0 || ItemContainer.Transfer(container, slotIndex, survival.Inventory, 1) == 0 )
            {
                survival.ShowMessage(slotIndex < 0 ? SurvivalMessage.CannotUse : SurvivalMessage.InventoryFull);
                return ContextResult.Failed;
            }
        }

        return survival.QueueUse(item) ? ContextResult.Done : ContextResult.Failed;
    }

    /**
     * Item terbaik kategori ini di wadah: makanan dengan Hunger terbesar, minuman dengan Thirst terbesar,
     * obat dengan Health terbesar. null jika tidak ada.
     */
    public static ItemDefinition? BestConsumable(ItemContainer container, ItemCategory category)
    {
        ItemDefinition? best = null;
        for ( var slotIndex = 0; slotIndex < container.SlotCount; slotIndex++ )
        {
            var item = container[slotIndex].Item;
            if ( item is not null && item.Category == category && ( best is null || EffectOf(item) > EffectOf(best) ) )
            {
                best = item;
            }
        }

        return best;
    }

    public static bool IsInReach(SimulationWorld world, WorldContainer container) =>
        container.TileDistanceTo(world.PlayerTileX, world.PlayerTileZ) <= SimulationWorld.AccessRadiusTiles;

    private static int AddConsumables(SimulationWorld world, ItemContainer container, ContextBlockReason reach, ContextOption[] output, int count)
    {
        count = AddConsumable(container, ItemCategory.Food, ContextAction.Eat, reach, output, count);
        count = AddConsumable(container, ItemCategory.Drink, ContextAction.Drink, reach, output, count);
        var player = world.Player;
        var treatReason = reach != ContextBlockReason.None ? reach : player.Health >= player.MaxHealth ? ContextBlockReason.NotHurt : ContextBlockReason.None;
        return AddConsumable(container, ItemCategory.Medical, ContextAction.Treat, treatReason, output, count);
    }

    private static int AddConsumable(ItemContainer container, ItemCategory category, ContextAction action, ContextBlockReason reason, ContextOption[] output, int count)
    {
        var item = BestConsumable(container, category);
        if ( item is null || count >= output.Length )
        {
            return count;
        }

        output[count] = new ContextOption(action, item, reason);
        return count + 1;
    }

    private static float EffectOf(ItemDefinition item) => item.Category switch
    {
        ItemCategory.Food => item.Hunger,
        ItemCategory.Drink => item.Thirst,
        _ => item.Health
    };
}

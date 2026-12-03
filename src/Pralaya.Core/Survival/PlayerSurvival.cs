using Pralaya.Core.Entities;

// Semua tipe di file ini masuk ke namespace Pralaya.Core.Survival.
namespace Pralaya.Core.Survival;

// Pesan singkat untuk HUD setelah aksi pemain. Dipisah sebagai `enum : byte` agar Core cukup mengirim kode ringan
// (teksnya dipetakan di Engine, jadi tidak ada alokasi string baru di sini dan Core tetap bebas dari urusan UI/bahasa).
public enum SurvivalMessage : byte
{
    None = 0,
    InventoryFull,
    MissingIngredients,
    QueueFull,
    ActionCancelled,
    CannotUse,
    DroppedToGround,
    Crafted
}

/**
 * Orkestrator semua sistem survival milik pemain: menggabungkan inventory (ItemContainer), kondisi tubuh (PlayerVitals),
 * dan antrean aksi (ActionQueue).
 * Kenapa dipisah: dipisah dari SimulationWorld agar logika survival pemain tidak bercampur dengan simulasi dunia/zombie.
 * Konteks: dimiliki oleh `SimulationWorld.Survival`; di-update tiap frame oleh `SimulationWorld.Update`,
 * dipicu dari `InventoryScreen` / `RadialMenu` / hotbar di Engine, dan statusnya digambar oleh `HudRenderer`.
 * Aturannya: memakai item dan crafting masuk antrean dan baru berefek saat selesai (bahan dicek ulang saat itu);
 * bergerak membatalkan antrean; memindah barang antar wadah TIDAK masuk antrean (instan, supaya cepat dengan gamepad).
 * Contoh: pemain menekan USE pada apel -> `QueueUse(apple)` masuk `Actions`; jika diam 2 detik, apel dikonsumsi & `Vitals.Restore` jalan; jika bergerak sebelum 2 detik, antrean batal dan muncul `SurvivalMessage.ActionCancelled`.
 */
public sealed class PlayerSurvival
{
    public const int InventorySlots = 20;
    // Lama pesan HUD tampil (detik).
    public const float MessageSeconds = 2.5f;

    // Dipanggil saat hasil crafting tidak muat di inventory; SimulationWorld menaruhnya di lantai.
    private readonly Action<ItemDefinition, int> _dropToGround;

    // Callback `dropToGround` disuntikkan dari luar (dependency injection) karena PlayerSurvival tidak memegang
    // koordinat dunia atau daftar WorldContainer — SimulationWorld yang tahu posisi lantai terdekat.
    public PlayerSurvival(Action<ItemDefinition, int> dropToGround)
    {
        _dropToGround = dropToGround;
    }

    public ItemContainer Inventory { get; } = new("INVENTORY", InventorySlots);
    public PlayerVitals Vitals { get; } = new();
    public ActionQueue Actions { get; } = new();
    // Pin cepat 1-10 (hotbar HUD, tombol angka, dan menu radial LB).
    public ItemPins Pins { get; } = new();

    public SurvivalMessage Message { get; private set; }
    public float MessageSecondsLeft { get; private set; }

    // Mulai ulang: inventory, vitals, antrean, dan pesan dikosongkan.
    public void Reset()
    {
        Inventory.Clear();
        Vitals.Reset();
        Actions.Clear();
        Pins.Clear();
        Message = SurvivalMessage.None;
        MessageSecondsLeft = 0f;
    }

    public void ShowMessage(SurvivalMessage message)
    {
        Message = message;
        MessageSecondsLeft = MessageSeconds;
    }

    // Memasukkan "pakai item" ke antrean (dipanggil dari InventoryScreen, menu radial, atau UsePin). `item` harus bisa dipakai (Food/Drink/Medical) dan ada di inventory.
    public bool QueueUse(ItemDefinition item)
    {
        if ( !item.IsUsable || Inventory.CountOf(item) == 0 )
        {
            ShowMessage(SurvivalMessage.CannotUse);
            return false;
        }

        return Enqueue(new TimedAction(TimedActionKind.UseItem, item.UseSeconds, item, null));
    }

    // Memakai item di pin pinIndex (tombol angka / menu radial). Pin kosong diabaikan tanpa pesan.
    public bool UsePin(int pinIndex)
    {
        var item = Pins[pinIndex];
        return item is not null && QueueUse(item);
    }

    // Memasukkan crafting `recipe` ke antrean jika bahan di `sources` (inventory + wadah sekitar) cukup sekarang (dicek ulang saat selesai).
    // Dipanggil dari tab Crafting di InventoryScreen atau menu radial.
    public bool QueueCraft(Recipe recipe, IReadOnlyList<ItemContainer> sources)
    {
        if ( !CraftingRules.CanCraft(recipe, sources) )
        {
            ShowMessage(SurvivalMessage.MissingIngredients);
            return false;
        }

        return Enqueue(new TimedAction(TimedActionKind.Craft, recipe.CraftSeconds, null, recipe));
    }

    /**
     * Satu langkah survival per frame: vitals berjalan, nyawa pemain berubah sesuai lapar/haus, antrean maju.
     * Parameter dikirim dari luar karena PlayerSurvival tidak membaca input atau dunia secara langsung:
     * - elapsedSeconds: delta waktu frame agar perhitungan independen dari FPS.
     * - player: entitas pemain untuk membaca status hidup dan memperbarui Health.
     * - isMoving: jika true, antrean aksi dibatalkan.
     * - isSprinting: hanya menguras stamina bila pemain benar-benar bergerak dan Vitals.CanSprint mengizinkan.
     * - craftSources: daftar wadah (inventory + peti/lantai sekitar) yang disiapkan SimulationWorld tanpa alokasi baru.
     */
    public void Update(float elapsedSeconds, SimEntity player, bool isMoving, bool isSprinting, IReadOnlyList<ItemContainer> craftSources)
    {
        MessageSecondsLeft = Math.Max(0f, MessageSecondsLeft - elapsedSeconds);
        var healthDelta = Vitals.Update(elapsedSeconds, isSprinting && isMoving && Vitals.CanSprint, isResting: player.IsSitting);
        player.Health = Math.Clamp(player.Health + healthDelta, 0f, player.MaxHealth);

        if ( !player.IsAlive )
        {
            Actions.Clear();
            return;
        }

        if ( isMoving && !Actions.IsEmpty )
        {
            Actions.Clear();
            ShowMessage(SurvivalMessage.ActionCancelled);
            return;
        }

        if ( Actions.Update(elapsedSeconds, out var completed) )
        {
            Complete(completed, player, craftSources);
        }
    }

    private bool Enqueue(TimedAction action)
    {
        if ( Actions.TryEnqueue(action) )
        {
            return true;
        }

        ShowMessage(SurvivalMessage.QueueFull);
        return false;
    }

    // Menjalankan efek aksi yang selesai. Item/bahan yang sudah tidak ada (dipindah selama menunggu) membuat aksi gagal tanpa efek.
    private void Complete(TimedAction action, SimEntity player, IReadOnlyList<ItemContainer> craftSources)
    {
        if ( action.Kind == TimedActionKind.UseItem )
        {
            var item = action.Item!;
            if ( Inventory.Remove(item, 1) == 0 )
            {
                ShowMessage(SurvivalMessage.CannotUse);
                return;
            }

            Vitals.Restore(item.Hunger, item.Thirst);
            player.Health = Math.Clamp(player.Health + item.Health, 0f, player.MaxHealth);
            return;
        }

        if ( !CraftingRules.TryCraft(action.Recipe!, craftSources, Inventory, out var leftover) )
        {
            ShowMessage(SurvivalMessage.MissingIngredients);
            return;
        }

        if ( leftover > 0 )
        {
            _dropToGround(action.Recipe!.Result, leftover);
            ShowMessage(SurvivalMessage.DroppedToGround);
            return;
        }

        ShowMessage(SurvivalMessage.Crafted);
    }
}

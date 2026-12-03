// Semua tipe di file ini masuk ke namespace Pralaya.Core.Survival.
namespace Pralaya.Core.Survival;

// Golongan item; menentukan apakah item bisa dipakai (makan/minum/obat) dan teks kategorinya di UI.
// Tipe dasar `: byte` cukup untuk menampung semua kategori dan hemat memori.
public enum ItemCategory : byte
{
    Material = 0,
    Food = 1,
    Drink = 2,
    Medical = 3,
    Tool = 4
}

/**
 * Data tetap satu jenis item (dimuat dari Data/items.json).
 * Kenapa dipisah: dipisah dari ItemStack (pola Flyweight) agar satu objek ItemDefinition dipakai bersama oleh semua tumpukan item sejenis;
 * inventory hanya menyimpan referensi + jumlah, bukan salinan data berulang.
 * Konteks: dibuat oleh GameDatabase saat startup, lalu direferensikan oleh ItemStack, ItemPins, TimedAction, dan dirender di InventoryScreen/HudRenderer.
 * Memakai `init` agar properti tidak bisa diubah lagi setelah dimuat oleh GameDatabase.
 * Hunger/Thirst/Health = jumlah yang dipulihkan saat item dipakai (0 = tidak berpengaruh).
 * Contoh: "CANNED BEANS" punya Category = Food, MaxStack = 5, Weight = 0.4f, Hunger = 35f, UseSeconds = 2f; sedangkan kapak punya Category = Tool, MaxStack = 1.
 */
public sealed class ItemDefinition
{
    public required string Id { get; init; }
    // Nama yang tampil di tooltip dan HUD (huruf besar).
    public required string Name { get; init; }
    public ItemCategory Category { get; init; }
    // Jumlah maksimal dalam satu slot (1 = tidak bisa ditumpuk, mis. kapak).
    public int MaxStack { get; init; } = 1;
    // Berat satu buah (kg).
    public float Weight { get; init; }
    public float Hunger { get; init; }
    public float Thirst { get; init; }
    public float Health { get; init; }
    // Lama aksi memakai item (detik), dijalankan lewat ActionQueue.
    public float UseSeconds { get; init; } = 1f;

    // Hanya makanan, minuman, dan obat yang bisa dipakai langsung dari inventory.
    public bool IsUsable => Category is ItemCategory.Food or ItemCategory.Drink or ItemCategory.Medical;
}

/**
 * Isi satu slot wadah: jenis item (`Item`) + jumlahnya (`Count`).
 * "readonly record struct" = data kecil tanpa memori baru (value type immutable), diganti utuh saat isinya berubah.
 * Slot kosong = Item null atau Count 0 (mis. `default(ItemStack)`).
 * Contoh: `new ItemStack(apple, 3)` berarti satu slot berisi 3 buah apel dengan berat total `3 * apple.Weight`.
 */
public readonly record struct ItemStack(ItemDefinition? Item, int Count)
{
    public bool IsEmpty => Item is null || Count <= 0;
}

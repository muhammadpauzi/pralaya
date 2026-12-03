// Semua tipe di file ini masuk ke namespace Pralaya.Core.Survival.
namespace Pralaya.Core.Survival;

// Jenis wadah di dunia: peti (tetap) atau tumpukan barang di lantai (muncul saat pemain menaruh barang).
// Memakai enum `: byte` alih-alih membuat subclass terpisah agar tipe tetap ringkas dan hemat memori.
public enum WorldContainerKind : byte
{
    Crate = 0,
    GroundPile = 1
}

/**
 * Wadah item yang berada di satu kotak grid dunia (1 kotak = 1 meter, sama dengan grid bangunan modular).
 * Kenapa dipisah: dipisah dari ItemContainer (komposisi): ItemContainer mengurus logika slot/berat, sedangkan WorldContainer
 * menambahkan posisi grid dunia (TileX/TileZ) dan jenis wadahnya.
 * Konteks: dikelola oleh `SimulationWorld`; saat pemain membuka Inventory atau crafting, `SimulationWorld` mencari
 * `WorldContainer` yang berada dalam jangkauan (`TileDistanceTo <= 1`) untuk ditampilkan di panel kanan & sumber crafting.
 * TileX/TileZ bisa diubah supaya tumpukan lantai yang sudah kosong dipakai ulang di kotak lain (tidak membuat objek baru terus).
 * Contoh: peti di kotak `(4, 7)` memiliki `Items` berisi 12 slot; pemain di kotak `(5, 8)` punya `TileDistanceTo(5, 8) == 1`, sehingga peti bisa diakses.
 */
public sealed class WorldContainer
{
    public const int CrateSlots = 12;
    public const int GroundSlots = 16;
    // Ukuran kubus peti (meter): dipakai untuk collider di Core dan ukuran gambar placeholder di Engine supaya selalu sama.
    public const float CrateWidthMeters = 0.8f;
    public const float CrateHeightMeters = 0.7f;

    // `kind` menentukan judul panel dan kapasitas slot, sedangkan `tileX`/`tileZ` menentukan posisi kotak grid awal di dunia.
    public WorldContainer(WorldContainerKind kind, int tileX, int tileZ)
    {
        Kind = kind;
        TileX = tileX;
        TileZ = tileZ;
        Items = kind == WorldContainerKind.Crate ? new ItemContainer("CRATE", CrateSlots) : new ItemContainer("GROUND", GroundSlots);
    }

    public WorldContainerKind Kind { get; }
    public int TileX { get; set; }
    public int TileZ { get; set; }
    public ItemContainer Items { get; }

    /**
     * Jarak "Chebyshev" (langkah raja catur): diagonal dihitung 1, jadi radius 1 = 3x3 kotak di sekitar pemain.
     * Lebih mudah dijangkau dengan stik analog dibanding jarak lurus.
     */
    public int TileDistanceTo(int tileX, int tileZ) => Math.Max(Math.Abs(TileX - tileX), Math.Abs(TileZ - tileZ));
}

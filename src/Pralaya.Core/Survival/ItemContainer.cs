// Semua tipe di file ini masuk ke namespace Pralaya.Core.Survival.
namespace Pralaya.Core.Survival;

/**
 * Wadah item berbasis slot (inventory pemain, peti, tumpukan di lantai). Jumlah slot tetap sejak dibuat,
 * jadi menambah/memindah item tidak pernah memesan memori baru.
 * Kenapa dipisah: dipisah dari PlayerSurvival dan WorldContainer agar logika tumpukan, berat, dan transfer cukup ditulis dan diuji sekali.
 * Konteks: dipakai sebagai `PlayerSurvival.Inventory` (20 slot) dan `WorldContainer.Items` (12/16 slot);
 * semua perpindahan item dari mouse, keyboard, atau gamepad di `InventoryScreen` melewati fungsi yang sama di sini (Add, MoveToSlot, Transfer, TransferAll).
 * Dideklarasikan `sealed` karena tidak ada variasi turunan wadah yang butuh inheritance.
 * Contoh: `inventory.Add(apple, 7)` dengan `MaxStack = 5` mengisi 5 apel di slot kosong pertama dan 2 apel di slot berikutnya, lalu mengembalikan 0.
 */
public sealed class ItemContainer
{
    private readonly ItemStack[] _slots;

    // `name` menentukan judul panel saat wadah ditampilkan di UI, sedangkan `slotCount` dikirim dari luar
    // agar satu class bisa dipakai untuk kapasitas berbeda (mis. inventory 20 slot vs peti 12 slot).
    public ItemContainer(string name, int slotCount)
    {
        Name = name;
        _slots = new ItemStack[slotCount];
    }

    // Nama yang tampil di judul panel (mis. "INVENTORY", "CRATE").
    public string Name { get; }

    public int SlotCount => _slots.Length;

    // Indexer read-only: isi slot ke-i hanya bisa dibaca dari luar, perubahan wajib lewat Add/RemoveFromSlot agar aturan stack terjaga.
    public ItemStack this[int slotIndex] => _slots[slotIndex];

    public bool IsEmpty
    {
        get
        {
            for ( var slotIndex = 0; slotIndex < _slots.Length; slotIndex++ )
            {
                if ( !_slots[slotIndex].IsEmpty )
                {
                    return false;
                }
            }

            return true;
        }
    }

    // Total berat semua isi (kg).
    public float TotalWeight
    {
        get
        {
            var weight = 0f;
            for ( var slotIndex = 0; slotIndex < _slots.Length; slotIndex++ )
            {
                var stack = _slots[slotIndex];
                if ( !stack.IsEmpty )
                {
                    weight += stack.Item!.Weight * stack.Count;
                }
            }

            return weight;
        }
    }

    // Jumlah total item jenis ini di semua slot.
    public int CountOf(ItemDefinition item)
    {
        var count = 0;
        for ( var slotIndex = 0; slotIndex < _slots.Length; slotIndex++ )
        {
            if ( _slots[slotIndex].Item == item )
            {
                count += _slots[slotIndex].Count;
            }
        }

        return count;
    }

    // Slot pertama yang berisi item jenis ini, atau -1.
    public int FirstSlotOf(ItemDefinition item)
    {
        for ( var slotIndex = 0; slotIndex < _slots.Length; slotIndex++ )
        {
            if ( _slots[slotIndex].Item == item && _slots[slotIndex].Count > 0 )
            {
                return slotIndex;
            }
        }

        return -1;
    }

    /**
     * Menambah count buah item: isi dulu tumpukan sejenis yang belum penuh, baru slot kosong.
     * Mengembalikan sisa yang TIDAK muat (0 = semua masuk).
     */
    public int Add(ItemDefinition item, int count)
    {
        var remaining = count;
        for ( var slotIndex = 0; slotIndex < _slots.Length && remaining > 0; slotIndex++ )
        {
            var stack = _slots[slotIndex];
            if ( stack.Item == item && stack.Count < item.MaxStack )
            {
                var added = Math.Min(remaining, item.MaxStack - stack.Count);
                _slots[slotIndex] = stack with { Count = stack.Count + added };
                remaining -= added;
            }
        }

        for ( var slotIndex = 0; slotIndex < _slots.Length && remaining > 0; slotIndex++ )
        {
            if ( _slots[slotIndex].IsEmpty )
            {
                var added = Math.Min(remaining, item.MaxStack);
                _slots[slotIndex] = new ItemStack(item, added);
                remaining -= added;
            }
        }

        return remaining;
    }

    // Mengambil paling banyak count buah dari satu slot; slot yang habis dikosongkan. Mengembalikan jumlah yang terambil.
    public int RemoveFromSlot(int slotIndex, int count)
    {
        var stack = _slots[slotIndex];
        if ( stack.IsEmpty || count <= 0 )
        {
            return 0;
        }

        var removed = Math.Min(count, stack.Count);
        _slots[slotIndex] = removed == stack.Count ? default : stack with { Count = stack.Count - removed };
        return removed;
    }

    // Mengambil paling banyak count buah item jenis ini dari slot mana pun (dimulai dari slot terakhir agar slot depan yang penuh tetap rapi).
    // Mengembalikan jumlah yang terambil.
    public int Remove(ItemDefinition item, int count)
    {
        var removed = 0;
        for ( var slotIndex = _slots.Length - 1; slotIndex >= 0 && removed < count; slotIndex-- )
        {
            if ( _slots[slotIndex].Item == item )
            {
                removed += RemoveFromSlot(slotIndex, count - removed);
            }
        }

        return removed;
    }

    // Mengosongkan semua slot (mis. saat mulai ulang setelah mati).
    public void Clear() => Array.Clear(_slots);

    /**
     * Drag & drop: memindah tumpukan from[fromSlot] ke slot TERTENTU to[toSlot] (wadah sama atau beda).
     * - Slot tujuan kosong: tumpukan pindah utuh.
     * - Item sejenis: digabung sampai MaxStack, sisanya tetap di slot asal.
     * - Item berbeda: kedua tumpukan bertukar tempat.
     * Mengembalikan true jika ada yang berubah.
     */
    public static bool MoveToSlot(ItemContainer from, int fromSlot, ItemContainer to, int toSlot)
    {
        var moving = from[fromSlot];
        if ( moving.IsEmpty || ( ReferenceEquals(from, to) && fromSlot == toSlot ) )
        {
            return false;
        }

        var target = to[toSlot];
        if ( target.IsEmpty )
        {
            to._slots[toSlot] = moving;
            from._slots[fromSlot] = default;
            return true;
        }

        if ( target.Item == moving.Item )
        {
            var merged = Math.Min(moving.Count, moving.Item!.MaxStack - target.Count);
            if ( merged <= 0 )
            {
                return false;
            }

            to._slots[toSlot] = target with { Count = target.Count + merged };
            from.RemoveFromSlot(fromSlot, merged);
            return true;
        }

        to._slots[toSlot] = moving;
        from._slots[fromSlot] = target;
        return true;
    }

    /**
     * Memindah paling banyak count buah dari slot from[slotIndex] ke wadah to. Hanya yang muat yang dipindah;
     * sisanya tetap di slot asal. Mengembalikan jumlah yang benar-benar pindah.
     * Dibuat `static` karena operasi ini melibatkan dua wadah secara simetris (tidak memihak salah satu instance).
     * Wadah yang sama ditolak: Add ke wadah sendiri bisa menumpuk ke slot asal sebelum slot itu dikurangi.
     */
    public static int Transfer(ItemContainer from, int slotIndex, ItemContainer to, int count)
    {
        var stack = from[slotIndex];
        if ( ReferenceEquals(from, to) || stack.IsEmpty || count <= 0 )
        {
            return 0;
        }

        var amount = Math.Min(count, stack.Count);
        var moved = amount - to.Add(stack.Item!, amount);
        from.RemoveFromSlot(slotIndex, moved);
        return moved;
    }

    // Memindah seluruh isi from ke to sebanyak yang muat ("TAKE ALL" / "STORE ALL"). Mengembalikan jumlah item yang pindah.
    public static int TransferAll(ItemContainer from, ItemContainer to)
    {
        var moved = 0;
        for ( var slotIndex = 0; slotIndex < from.SlotCount; slotIndex++ )
        {
            moved += Transfer(from, slotIndex, to, from[slotIndex].Count);
        }

        return moved;
    }
}

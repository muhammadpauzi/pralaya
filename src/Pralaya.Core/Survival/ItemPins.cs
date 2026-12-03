// Semua tipe di file ini masuk ke namespace Pralaya.Core.Survival.
namespace Pralaya.Core.Survival;

/**
 * Pin cepat 1-10 (hotbar). Pin menyimpan JENIS item, bukan nomor slot, jadi pin tetap benar walau barangnya
 * dipindah ke slot lain atau habis lalu diambil lagi (jumlahnya dihitung dari inventory saat dipakai).
 * Kenapa dipisah: dipisah dari ItemContainer agar pintasan hotbar tidak bergantung pada indeks slot fisik inventory yang bisa bergeser.
 * Konteks: dipegang oleh `PlayerSurvival.Pins`; dipasang/dilepas dari layar Inventory (tombol 1-0 atau menu radial),
 * dipakai saat gameplay lewat `PlayerSurvival.UsePin(pinIndex)`, dan digambar di hotbar `HudRenderer`.
 * Satu jenis item hanya menempati satu pin: memasang ulang ke nomor lain memindahkannya.
 * Contoh: `Pin(0, bandage)` menaruh perban di slot hotbar 1; jika nanti dipanggil `Pin(2, bandage)`, pin 0 otomatis kosong dan pin 2 berisi perban.
 */
public sealed class ItemPins
{
    public const int Count = 10;

    private readonly ItemDefinition?[] _items = new ItemDefinition?[Count];

    public ItemDefinition? this[int pinIndex] => _items[pinIndex];

    // Memasang item di pin pinIndex; isi lama pin itu tertimpa dan pin lama item ini dikosongkan.
    public void Pin(int pinIndex, ItemDefinition item)
    {
        var previousIndex = IndexOf(item);
        if ( previousIndex >= 0 )
        {
            _items[previousIndex] = null;
        }

        _items[pinIndex] = item;
    }

    public void Unpin(int pinIndex) => _items[pinIndex] = null;

    // Nomor pin item ini (0..9), atau -1 jika tidak dipasang.
    public int IndexOf(ItemDefinition item) => Array.IndexOf(_items, item);

    public void Clear() => Array.Clear(_items);
}

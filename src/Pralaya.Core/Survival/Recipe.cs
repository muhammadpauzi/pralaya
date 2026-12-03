// Semua tipe di file ini masuk ke namespace Pralaya.Core.Survival.
namespace Pralaya.Core.Survival;

// Satu bahan resep: jenis item dan jumlah yang dibutuhkan.
// `readonly record struct` dipilih agar ringan (value type) dan tidak memicu alokasi heap per elemen di dalam array.
public readonly record struct RecipeIngredient(ItemDefinition Item, int Count);

/**
 * Resep crafting (dimuat dari Data/recipes.json, id item sudah diubah ke referensi ItemDefinition).
 * Kenapa dipisah: model data resep dipisah dari aturan eksekusi (CraftingRules) dan antrean aksi (ActionQueue).
 * Konteks: dimuat oleh `GameDatabase`, ditampilkan di tab Crafting `InventoryScreen`, dan dieksekusi oleh `PlayerSurvival`.
 * Properti memakai `init` agar data resep bersifat immutable (tetap) setelah dimuat oleh GameDatabase.
 * Ingredients habis dipakai; Tools dipisah karena hanya perlu ada (tidak berkurang), mis. kapak untuk menggergaji kayu.
 * Contoh: resep "WOODEN PLANK" menghasilkan `ResultCount = 2` dalam `CraftSeconds = 1.5f` dari 1 log kayu (habis) + 1 kapak (tetap ada).
 */
public sealed class Recipe
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required ItemDefinition Result { get; init; }
    public int ResultCount { get; init; } = 1;
    public float CraftSeconds { get; init; } = 1f;
    public required RecipeIngredient[] Ingredients { get; init; }
    public required ItemDefinition[] Tools { get; init; }
}

/**
 * Aturan crafting.
 * Kenapa dipisah: dipisah sebagai `static class` agar `Recipe` tetap menjadi data murni (tanpa logika eksekusi),
 * sedangkan operasi crafting yang melibatkan banyak wadah dikumpulkan di sini.
 * Konteks: `CanCraft` dipanggil oleh UI Crafting & `PlayerSurvival.QueueCraft`; `TryCraft` dipanggil oleh `PlayerSurvival.Complete` saat durasi craft selesai.
 * `sources` = semua wadah yang bisa dijangkau (inventory pemain dulu, lalu peti/lantai di dekatnya),
 * jadi bahan tidak perlu dipindah ke inventory sebelum crafting (salah satu sumber lambat di game survival lain).
 * Contoh: `TryCraft(plankRecipe, [inventory, nearbyCrate], inventory, out leftover)` mengambil log dari inventory/peti lalu menaruh hasil ke `inventory`; jika `inventory` penuh, `leftover` berisi sisa yang akan dijatuhkan ke lantai.
 */
public static class CraftingRules
{
    // Jumlah item jenis ini di semua sumber.
    public static int CountAvailable(IReadOnlyList<ItemContainer> sources, ItemDefinition item)
    {
        var count = 0;
        for ( var sourceIndex = 0; sourceIndex < sources.Count; sourceIndex++ )
        {
            count += sources[sourceIndex].CountOf(item);
        }

        return count;
    }

    // True jika semua bahan cukup dan semua alat ada.
    public static bool CanCraft(Recipe recipe, IReadOnlyList<ItemContainer> sources)
    {
        foreach ( var ingredient in recipe.Ingredients )
        {
            if ( CountAvailable(sources, ingredient.Item) < ingredient.Count )
            {
                return false;
            }
        }

        foreach ( var tool in recipe.Tools )
        {
            if ( CountAvailable(sources, tool) < 1 )
            {
                return false;
            }
        }

        return true;
    }

    /**
     * Mengambil bahan dari sources (urutan sumber = prioritas) lalu menaruh hasil ke output.
     * Mengembalikan false tanpa mengubah apa pun jika bahan/alat kurang. leftover = jumlah hasil yang tidak muat di output
     * (pemanggil menaruhnya di lantai, jadi hasil crafting tidak pernah hilang).
     */
    public static bool TryCraft(Recipe recipe, IReadOnlyList<ItemContainer> sources, ItemContainer output, out int leftover)
    {
        leftover = 0;
        if ( !CanCraft(recipe, sources) )
        {
            return false;
        }

        foreach ( var ingredient in recipe.Ingredients )
        {
            var remaining = ingredient.Count;
            for ( var sourceIndex = 0; sourceIndex < sources.Count && remaining > 0; sourceIndex++ )
            {
                remaining -= sources[sourceIndex].Remove(ingredient.Item, remaining);
            }
        }

        leftover = output.Add(recipe.Result, recipe.ResultCount);
        return true;
    }
}

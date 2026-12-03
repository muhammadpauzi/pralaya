using System.Text.Json;
using System.Text.Json.Serialization;

// Semua tipe di file ini masuk ke namespace Pralaya.Core.Survival.
namespace Pralaya.Core.Survival;

/**
 * Data game dari file JSON: daftar item (Data/items.json) dan resep (Data/recipes.json).
 * File JSON ditanam ke dalam Pralaya.Core.dll (EmbeddedResource di Pralaya.Core.csproj), jadi game dan unit test
 * selalu membaca data yang sama tanpa urusan lokasi file. Ubah JSON lalu build ulang untuk menambah item/resep.
 * Kenapa dipisah: memisahkan parsing JSON dan lookup katalog dari ItemDefinition/Recipe agar model domain tetap bersih.
 * Konteks: dimuat sekali lewat `GameDatabase.BuiltIn` saat `SimulationWorld` / UI inventory & crafting disiapkan;
 * id item di resep diubah ke referensi ItemDefinition supaya saat main tidak ada pencarian teks.
 * Id yang salah langsung melempar error (data buatan sendiri, lebih baik ketahuan saat build/test).
 * Contoh: `GameDatabase.BuiltIn.Item("apple")` mengembalikan objek `ItemDefinition` tunggal yang dipakai bersama di seluruh inventory.
 */
public sealed class GameDatabase
{
    private const string ItemsResource = "Pralaya.Core.Data.items.json";
    private const string RecipesResource = "Pralaya.Core.Data.recipes.json";

    // Nama properti JSON memakai camelCase ("maxStack"), enum ditulis sebagai teks ("Food").
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Dictionary<string, ItemDefinition> _itemsById;

    // Constructor dibuat `private` agar objek GameDatabase hanya bisa dibuat lewat factory method `Load(...)`,
    // sehingga validasi JSON dan resolusi referensi ItemDefinition dijamin selalu berjalan.
    // `items` disimpan terpisah dari `_itemsById`: array untuk iterasi berurutan (UI/resep), dictionary untuk lookup O(1).
    private GameDatabase(ItemDefinition[] items, Dictionary<string, ItemDefinition> itemsById, Recipe[] recipes)
    {
        Items = items;
        _itemsById = itemsById;
        Recipes = recipes;
    }

    public ItemDefinition[] Items { get; }
    public Recipe[] Recipes { get; }

    // Data bawaan game (JSON yang ditanam di DLL), dimuat sekali lalu dipakai bersama.
    public static GameDatabase BuiltIn { get; } = Load(ReadResource(ItemsResource), ReadResource(RecipesResource));

    // Mengambil item berdasarkan `id` (mis. "apple"); melempar error jika id tidak dikenal (dipakai saat menyiapkan dunia, bukan tiap frame).
    public ItemDefinition Item(string id) =>
        _itemsById.TryGetValue(id, out var item) ? item : throw new KeyNotFoundException($"Item '{id}' tidak ada di items.json");

    /**
     * Membaca teks JSON item (`itemsJson`) dan resep (`recipesJson`) menjadi GameDatabase.
     * Public agar unit test bisa memberi JSON sendiri tanpa menyentuh file bawaan.
     * Nilai yang tidak masuk akal dirapikan (MaxStack minimal 1, berat tidak negatif).
     */
    public static GameDatabase Load(string itemsJson, string recipesJson)
    {
        var itemRecords = JsonSerializer.Deserialize<ItemRecord[]>(itemsJson, JsonOptions) ?? [];
        var items = itemRecords.Select(record => new ItemDefinition
        {
            Id = record.Id,
            Name = record.Name,
            Category = record.Category,
            MaxStack = Math.Max(1, record.MaxStack),
            Weight = Math.Max(0f, record.Weight),
            Hunger = record.Hunger,
            Thirst = record.Thirst,
            Health = record.Health,
            UseSeconds = Math.Max(0.1f, record.UseSeconds)
        }).ToArray();
        var itemsById = items.ToDictionary(item => item.Id);

        ItemDefinition Resolve(string id, string recipeId) =>
            itemsById.TryGetValue(id, out var item) ? item : throw new InvalidDataException($"Resep '{recipeId}' memakai item '{id}' yang tidak ada");

        var recipeRecords = JsonSerializer.Deserialize<RecipeRecord[]>(recipesJson, JsonOptions) ?? [];
        var recipes = recipeRecords.Select(record => new Recipe
        {
            Id = record.Id,
            Name = record.Name,
            Result = Resolve(record.Result, record.Id),
            ResultCount = Math.Max(1, record.ResultCount),
            CraftSeconds = Math.Max(0.1f, record.CraftSeconds),
            Ingredients = record.Ingredients.Select(ingredient => new RecipeIngredient(Resolve(ingredient.Item, record.Id), Math.Max(1, ingredient.Count))).ToArray(),
            Tools = record.Tools.Select(tool => Resolve(tool, record.Id)).ToArray()
        }).ToArray();

        return new GameDatabase(items, itemsById, recipes);
    }

    private static string ReadResource(string resourceName)
    {
        using var stream = typeof(GameDatabase).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Data '{resourceName}' tidak ditanam di Pralaya.Core.dll");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    // Bentuk mentah JSON (hanya dipakai saat memuat). Dipisah sebagai DTO private di sini agar model domain
    // (ItemDefinition & Recipe) tetap bersih memakai referensi objek langsung, bukan string ID.
    private sealed class ItemRecord
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public ItemCategory Category { get; set; }
        public int MaxStack { get; set; } = 1;
        public float Weight { get; set; }
        public float Hunger { get; set; }
        public float Thirst { get; set; }
        public float Health { get; set; }
        public float UseSeconds { get; set; } = 1f;
    }

    private sealed class RecipeRecord
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Result { get; set; } = string.Empty;
        public int ResultCount { get; set; } = 1;
        public float CraftSeconds { get; set; } = 1f;
        public IngredientRecord[] Ingredients { get; set; } = [];
        public string[] Tools { get; set; } = [];
    }

    private sealed class IngredientRecord
    {
        public string Item { get; set; } = string.Empty;
        public int Count { get; set; } = 1;
    }
}

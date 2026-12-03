// Semua tipe di file ini masuk ke namespace Pralaya.Core.Survival.
namespace Pralaya.Core.Survival;

// Jenis aksi berdurasi: memakai item (makan/minum/obat) atau crafting resep.
// Tipe dasar `: byte` menghemat memori karena hanya butuh 1 byte saat disimpan di dalam struct/array.
public enum TimedActionKind : byte
{
    UseItem = 0,
    Craft = 1
}

/**
 * Satu aksi yang butuh waktu. Hanya menyimpan referensi data (item atau resep) tanpa teks gabungan,
 * jadi membuatnya tidak memesan string baru; HUD menggambar kata kerja + nama secara terpisah.
 * Dipilih `readonly record struct` agar menjadi value type yang immutable (tidak bisa diubah setelah dibuat)
 * dan tersimpan langsung di array tanpa alokasi heap (zero-allocation).
 * Item dan Recipe dibuat nullable (`?`) karena satu aksi hanya memakai salah satunya sesuai `Kind`.
 */
public readonly record struct TimedAction(TimedActionKind Kind, float DurationSeconds, ItemDefinition? Item, Recipe? Recipe)
{
    // Nama yang ditampilkan (nama item atau nama resep).
    public string Name => Kind == TimedActionKind.Craft ? Recipe!.Name : Item!.Name;
}

/**
 * Antrean aksi berdurasi seperti di Project Zomboid: aksi dikerjakan satu per satu, progress aksi pertama berjalan
 * setiap Update. Kapasitas tetap (array) agar tidak memesan memori saat main. Bergerak membatalkan antrean (diatur PlayerSurvival).
 * Kenapa dipisah: logika antrean waktu dipisah dari PlayerSurvival agar mekanik antrean FIFO dan progress-nya
 * bisa diuji terpisah tanpa bergantung pada inventory, vitals, atau simulasi entitas.
 * Konteks: dipegang oleh PlayerSurvival.Actions; diisi saat pemain memakai item/crafting, dimajukan tiap frame di
 * PlayerSurvival.Update, dan dibaca oleh HudRenderer di Engine untuk menggambar progress bar aksi.
 * Dideklarasikan `sealed` karena tidak dirancang untuk diwariskan, sehingga runtime bisa melakukan optimasi pemanggilan method.
 * Contoh: antre makan apel (2.0s) lalu minum air (1.5s) -> Count = 2, Current = apel; setelah 2.0s apel selesai dan air mulai dari 0%.
 */
public sealed class ActionQueue
{
    // `const` membuat nilai diketahui saat compile-time dan dipakai untuk ukuran array tetap.
    public const int Capacity = 6;

    // `readonly` memastikan referensi array tidak terganti setelah konstruksi, meski isi elemennya bisa berubah.
    private readonly TimedAction[] _actions = new TimedAction[Capacity];

    public int Count { get; private set; }

    // Detik yang sudah berjalan untuk aksi pertama.
    public float CurrentElapsedSeconds { get; private set; }

    public bool IsEmpty => Count == 0;

    // Aksi yang sedang dikerjakan (hanya valid jika Count > 0).
    public TimedAction Current => _actions[0];

    // Progress aksi pertama 0..1.
    public float CurrentProgress => Count == 0 ? 0f : Math.Clamp(CurrentElapsedSeconds / Current.DurationSeconds, 0f, 1f);

    // Indexer read-only agar HUD bisa membaca daftar aksi yang sedang mengantre tanpa menyalin array.
    public TimedAction this[int index] => _actions[index];

    // Menambah aksi (`action` dari PlayerSurvival.QueueUse / QueueCraft) ke belakang antrean; false jika antrean penuh (Count == 6).
    public bool TryEnqueue(TimedAction action)
    {
        if ( Count >= Capacity )
        {
            return false;
        }

        _actions[Count++] = action;
        return true;
    }

    // Mengosongkan antrean (mis. pemain bergerak atau mati).
    public void Clear()
    {
        Array.Clear(_actions);
        Count = 0;
        CurrentElapsedSeconds = 0f;
    }

    /**
     * Memajukan aksi pertama sebesar `elapsedSeconds` (delta waktu frame dari SimulationWorld).
     * Jika selesai, aksi itu dikeluarkan dari antrean dan dikembalikan lewat `completed` (return true);
     * sisa waktu tidak dibawa ke aksi berikutnya agar tiap aksi terlihat mulai dari 0%.
     * Memakai parameter `out` agar status selesai (bool) dan datanya bisa dikembalikan sekaligus tanpa alokasi tuple/objek baru.
     */
    public bool Update(float elapsedSeconds, out TimedAction completed)
    {
        completed = default;
        if ( Count == 0 )
        {
            return false;
        }

        CurrentElapsedSeconds += elapsedSeconds;
        if ( CurrentElapsedSeconds < Current.DurationSeconds )
        {
            return false;
        }

        completed = Current;
        // Geser sisa antrean satu langkah ke depan (paling banyak 5 elemen, tanpa memori baru).
        Array.Copy(_actions, 1, _actions, 0, Count - 1);
        _actions[--Count] = default;
        CurrentElapsedSeconds = 0f;
        return true;
    }
}

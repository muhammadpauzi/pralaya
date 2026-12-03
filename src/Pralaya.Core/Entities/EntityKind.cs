/**
 * Penulisan namespace satu baris ini membuat seluruh isi file otomatis masuk ke dalamnya,
 * sehingga tidak perlu kurung kurawal tambahan dan kode lebih rapi.
 */
namespace Pralaya.Core.Entities;

/**
 * Jenis makhluk atau entitas di dunia game (pemain, zombie, dan lainnya).
 * Dipakai oleh logika game dan bagian gambar untuk menentukan perilaku serta model 3D.
 *
 * Kenapa dipisah:
 * Dipisah ke file tersendiri dari SimEntity agar sistem lain (seperti AI, UI, atau renderer)
 * bisa mengenali jenis entitas tanpa harus bergantung pada seluruh definisi SimEntity.
 *
 * Konteks:
 * Dikirim ke SimulationWorld.SpawnEntity(kind, ...) dan disimpan di SimEntity.Kind.
 * Contoh: SimulationWorld memanggil SpawnEntity(EntityKind.Zombie, ...) untuk boneka latihan.
 *
 * ": byte" membuat setiap nilai hanya memakai 1 byte memori (bukan 4 byte seperti biasa),
 * jadi lebih hemat saat menyimpan banyak karakter. Angkanya ditulis manual agar tidak
 * bergeser jika nanti kita menambah jenis baru. Angka 1 sengaja dilewati sebagai cadangan.
 */
public enum EntityKind : byte
{
    // Karakter yang dikendalikan langsung oleh pemain.
    Player = 0,
    // Musuh zombie; memakai kerangka 19 tulang yang sama dengan pemain.
    Zombie = 2
}

/**
 * Pilihan bentuk tubuh dasar karakter. Keduanya memakai kerangka 19 tulang yang sama;
 * perbedaan tinggi badan diatur lewat faktor skala di Skeleton19.GetHeightScale.
 *
 * Sengaja dipisah dari EntityKind karena peran di game berbeda dengan bentuk tubuh:
 * misalnya Zombie (EntityKind) tetap bisa memakai tubuh Male maupun Female (BaseBodyType).
 */
public enum BaseBodyType : byte
{
    // Model acuan dengan tinggi sekitar 1.75 meter (skala normal 1.0).
    Male = 0,   // ~1.75m
    // Model yang dikecilkan menjadi 1.66 / 1.75 (sekitar 0.949 dari Male).
    Female = 1  // ~1.66m
}

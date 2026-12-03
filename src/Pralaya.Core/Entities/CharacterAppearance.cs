namespace Pralaya.Core.Entities;

/**
 * Pengaturan tampilan karakter dengan gaya "ganti kulit" (livery): gambar tekstur
 * berukuran 256x256 atau 512x512 ditukar di atas 2 model tubuh dasar (Male/Female),
 * lalu perlengkapan 3D kaku ditempelkan ke titik tulang (Head, Chest, Socket_Hand_L/R).
 *
 * Cara ini dipilih agar kita tidak perlu membuat model 3D baru untuk setiap baju.
 * Cukup ganti gambarnya dan tempelkan benda kaku mengikuti gerakan tulang, sehingga
 * satu set animasi bisa dipakai untuk semua variasi tampilan.
 *
 * Tipe "struct" ini hanya menyimpan teks ID aset (bukan gambar/model asli), sehingga
 * Pralaya.Core tetap bersih dari dependensi MonoGame. Nanti bagian grafis di Pralaya.Engine
 * yang menerjemahkan ID ini menjadi gambar dan model 3D di layar.
 *
 * Kenapa dipisah:
 * Dipisah dari SimEntity agar urusan visual (baju/perlengkapan) tidak bercampur dengan
 * data fisik/logika (posisi, nyawa), dan mudah dibuat preset atau ditukar sekaligus.
 *
 * Konteks:
 * Dikirim ke SimEntity saat SimulationWorld.SpawnEntity(...) dipanggil, lalu dibaca oleh
 * renderer karakter di Pralaya.Engine untuk memilih tekstur livery dan menempelkan model 3D
 * ke matriks tulang dari SimEntity.WorldBoneMatrices.
 *
 * Contoh:
 * CharacterAppearance.DefaultSurvivor(BaseBodyType.Female) menghasilkan penyintas wanita
 * dengan topi beanie ("gear_beanie"), ransel ("gear_backpack"), dan linggis di tangan kanan ("weapon_crowbar").
 */
public struct CharacterAppearance
{
    // Model tubuh dasar yang dipakai; juga menentukan skala tinggi kerangka.
    public BaseBodyType BodyType;
    // ID gambar tekstur pakaian/luka yang membungkus model tubuh dasar.
    public string LiveryTextureId;
    /**
     * ID perlengkapan yang menempel ke tulang. Tanda tanya pada "string?" berarti
     * nilainya boleh kosong (null) jika karakter tidak memakai perlengkapan di bagian itu.
     */
    // Perlengkapan yang dipasang di tulang kepala (seperti topi atau helm).
    public string? HeadAttachmentId;
    // Perlengkapan yang dipasang di tulang dada (seperti tas atau rompi).
    public string? ChestAttachmentId;
    // Perlengkapan yang dipegang di tangan kanan (seperti senjata).
    public string? RightHandAttachmentId;
    // Perlengkapan yang dipegang di tangan kiri.
    public string? LeftHandAttachmentId;

    /**
     * Membuat preset tampilan bawaan untuk karakter penyintas (pemain).
     * Dibuat "static" sebagai pabrik preset agar pemanggil tidak perlu mengisi 6 field satu per satu.
     * Parameter bodyType bersifat opsional (otomatis memilih Male jika tidak diisi).
     * Mengembalikan tampilan lengkap dengan topi beanie, tas ransel, dan linggis.
     */
    public static CharacterAppearance DefaultSurvivor(BaseBodyType bodyType = BaseBodyType.Male) => new()
    {
        BodyType = bodyType,
        // Memilih tekstur pakaian sesuai jenis model tubuh yang digunakan.
        LiveryTextureId = bodyType == BaseBodyType.Male ? "livery_survivor_male_01" : "livery_survivor_female_01",
        HeadAttachmentId = "gear_beanie",
        ChestAttachmentId = "gear_backpack",
        RightHandAttachmentId = "weapon_crowbar",
        // Sengaja diisi null agar jelas tangan kiri memang kosong.
        LeftHandAttachmentId = null
    };

    /**
     * Membuat preset tampilan untuk zombie: hanya tekstur berdarah, tanpa perlengkapan.
     * Semua slot perlengkapan otomatis bernilai kosong (null).
     */
    public static CharacterAppearance DefaultZombie(BaseBodyType bodyType = BaseBodyType.Male) => new()
    {
        BodyType = bodyType,
        // Bagian yang tidak diisi di sini otomatis bernilai kosong (null untuk teks).
        LiveryTextureId = "livery_zombie_bloodied_01"
    };
}

// File-scoped namespace (C# 10+): seluruh isi file otomatis masuk namespace ini,
// jadi tidak perlu kurung kurawal tambahan dan indentasi lebih hemat.
namespace Matek.Core.Entities;

/// <summary>
/// Jenis entitas di dunia simulasi (pemain, zombie, dst).
/// Dipakai simulasi/AI dan renderer untuk memutuskan perilaku dan mesh yang digambar.
/// </summary>
/// <remarks>
/// <c>: byte</c> menetapkan tipe dasar enum menjadi 1 byte (default-nya <c>int</c> 4 byte).
/// Lebih hemat memori bila disimpan di banyak entitas atau dikirim lewat jaringan/save file.
/// Nilai angka ditulis eksplisit agar stabil: menambah anggota baru tidak menggeser nilai lama
/// (penting untuk data yang tersimpan). Celah nilai 1 sengaja dibiarkan kosong (cadangan).
/// </remarks>
public enum EntityKind : byte
{
    // Karakter yang dikendalikan input pemain.
    Player = 0,
    // Musuh humanoid; memakai Skeleton19 yang sama dengan pemain.
    Zombie = 2
}

/// <summary>
/// Tipe tubuh dasar (base mesh) karakter. Keduanya berbagi satu kerangka 19-bone;
/// perbedaan tinggi ditangani lewat skala (lihat <see cref="Skeleton19.GetHeightScale"/>).
/// </summary>
public enum BaseBodyType : byte
{
    // Rig referensi: tinggi ~1.75 meter (skala 1.0).
    Male = 0,   // ~1.75m
    // Rig yang diskalakan 1.66 / 1.75 ≈ 0.949 dari Male.
    Female = 1  // ~1.66m
}

/**
 * System.Numerics menyediakan tipe vektor, matriks, dan rotasi (quaternion) bawaan .NET.
 * Kita memakai ini di Matek.Core agar logika game tetap terpisah dari MonoGame.
 */
using System.Numerics;

namespace Matek.Core.Entities;

/**
 * Mewakili satu karakter di dunia simulasi (pemain atau zombie), lengkap dengan posisi,
 * kecepatan, nyawa, tampilan, pengatur animasi, serta wadah pose kerangka 19 tulang.
 *
 * Kelas ini memakai "sealed" (tidak bisa diwariskan) dan variabel fisik langsung (field)
 * agar nilai seperti posisi bisa diubah cepat tanpa banyak perantara.
 */
public sealed class SimEntity
{
    /**
     * Identitas entitas yang hanya bisa diisi sekali saat objek dibuat.
     */
    // ID unik yang diberikan oleh SimulationWorld.
    public int Id { get; }
    // Jenis entitas (Player atau Zombie).
    public EntityKind Kind { get; }
    // Keadaan fisik di dunia game (satuan meter, sumbu Y ke atas, permukaan tanah di bidang XZ).
    public Vector3 Position;
    // Kecepatan gerak dalam satuan meter per detik.
    public Vector3 Velocity;
    // Arah hadap karakter (vektor panjang 1). Awalnya menghadap ke arah +Z.
    public Vector3 Forward = Vector3.UnitZ;
    // Nyawa saat ini dan batas nyawa maksimum.
    public float Health = 100f;
    public float MaxHealth = 100f;
    // Jari-jari lingkaran tabrakan 0.35 meter (kira-kira setengah lebar bahu manusia).
    public float Radius = 0.35f;

    // Nilai yang dihitung otomatis setiap kali dibaca (tidak disimpan di memori terpisah).
    public bool IsAlive => Health > 0f;
    // Persentase nyawa (0 sampai 1) untuk tampilan bar darah; dijaga agar tidak membagi dengan 0.
    public float HealthRatio => MaxHealth > 0f ? Health / MaxHealth : 0f;

    // Pengaturan tampilan (pakaian dan perlengkapan yang menempel).
    public CharacterAppearance Appearance;
    // Pengatur animasi gerak milik karakter ini; dibuat sekali bersama entitas.
    public LocomotionAnimator Animator { get; } = new();

    /**
     * Wadah pose kerangka 19 tulang.
     * Array ini dipesan SEKALI saja saat karakter dibuat lalu isinya ditimpa setiap frame,
     * agar game tidak lambat karena terus-menerus memesan memori baru saat layar digambar.
     * Kata "readonly" berarti daftar array-nya tetap, tetapi isi angkanya boleh diubah.
     */
    // Rotasi lokal tiap tulang terhadap tulang induknya (diisi oleh animator).
    public readonly Quaternion[] LocalBoneRotations = new Quaternion[Skeleton19.BoneCount];
    // Posisi dan rotasi akhir tiap tulang di dunia 3D untuk menggerakkan model dan menempelkan barang.
    public readonly Matrix4x4[] WorldBoneMatrices = new Matrix4x4[Skeleton19.BoneCount];

    /**
     * Membuat entitas baru dengan pose awal berdiri netral.
     * Parameter: id unik, jenis entitas, posisi awal (meter), dan tampilan awal.
     */
    public SimEntity(int id, EntityKind kind, Vector3 position, CharacterAppearance appearance)
    {
        Id = id;
        Kind = kind;
        Position = position;
        Appearance = appearance;

        /**
         * Array yang baru dibuat berisi angka nol semua. Rotasi dan matriks nol tidak valid
         * (bisa membuat model 3D gepeng), jadi kita isi Identity yang berarti "posisi netral".
         */
        for ( int boneIndex = 0; boneIndex < Skeleton19.BoneCount; boneIndex++ )
        {
            LocalBoneRotations[boneIndex] = Quaternion.Identity;
            WorldBoneMatrices[boneIndex] = Matrix4x4.Identity;
        }
    }

    /**
     * Memajukan animasi dan menghitung ulang posisi akhir semua tulang di dunia 3D.
     * Dipanggil sekali setiap langkah simulasi tanpa memesan memori baru.
     */
    public void UpdateAnimationAndSkeleton(float elapsedSeconds)
    {
        /**
         * Kita hanya menghitung kecepatan mendatar (X dan Z) karena gerakan naik-turun
         * tidak memengaruhi langkah kaki. Vector2 adalah tipe nilai kecil, jadi tidak membebani memori.
         */
        float planarSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
        // Pilih animasi dan majukan siklus langkah sesuai kecepatan agar kaki tidak meluncur.
        Animator.Update(elapsedSeconds, planarSpeed);
        // Tulis rotasi lokal tiap tulang ke dalam array yang sudah disiapkan.
        Animator.EvaluatePose(LocalBoneRotations);

        /**
         * Hitung sudut hadap (putaran di sumbu Y) dari arah Forward.
         * Atan2(X, Z) menghasilkan 0 saat menghadap ke arah +Z.
         */
        float yawRadians = MathF.Atan2(Forward.X, Forward.Z);
        /**
         * Matriks akar menggabungkan putaran badan lalu perpindahan posisi di dunia.
         * Di System.Numerics, A * B berarti terapkan A lebih dulu, baru B.
         */
        Matrix4x4 rootWorldMatrix = Matrix4x4.CreateRotationY(yawRadians) * Matrix4x4.CreateTranslation(Position);
        // Hitung posisi akhir seluruh tulang dari pangkal hingga ujung jari ke dalam WorldBoneMatrices.
        Skeleton19.ComputeWorldMatrices(
            rootWorldMatrix,
            Appearance.BodyType,
            LocalBoneRotations,
            WorldBoneMatrices
        );
    }
}

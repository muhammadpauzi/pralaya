// System.Numerics: tipe vektor/matriks/quaternion bawaan .NET yang dipercepat SIMD.
// Dipakai di Matek.Core (bukan Microsoft.Xna.Framework) agar Core bebas dependensi MonoGame.
using System.Numerics;

namespace Matek.Core.Entities;

/// <summary>
/// Satu entitas simulasi (pemain atau zombie): posisi, gerak, nyawa, tampilan,
/// animator, dan buffer pose kerangka 19-bone.
/// </summary>
/// <remarks>
/// <c>sealed</c> mencegah pewarisan; selain menegaskan desain, JIT bisa melakukan devirtualisasi.
/// Data fisik memakai public field (bukan property) agar bisa diubah langsung
/// (misal <c>Position += ...</c>) tanpa overhead getter/setter dan tanpa salinan struct.
/// </remarks>
public sealed class SimEntity
{
    // --- Identitas (read-only setelah dibuat; property get-only hanya bisa di-set di constructor) ---
    // ID unik yang diberikan SimulationWorld.
    public int Id { get; }
    // Jenis entitas (Player/Zombie).
    public EntityKind Kind { get; }
    // --- Keadaan fisik di dunia (meter, sumbu Y ke atas, bidang tanah = XZ) ---
    // Posisi akar karakter (titik di kaki) dalam meter.
    public Vector3 Position;
    // Kecepatan dalam meter/detik.
    public Vector3 Velocity;
    // Arah hadap (vektor satuan). Default UnitZ = (0, 0, 1) menghadap +Z.
    public Vector3 Forward = Vector3.UnitZ;
    // Nyawa saat ini dan maksimum.
    public float Health = 100f;
    public float MaxHealth = 100f;
    // Radius tabrakan 0.35 m (kira-kira setengah lebar bahu manusia).
    public float Radius = 0.35f;

    // --- Nilai turunan (computed property, dihitung tiap kali dibaca, tidak disimpan) ---
    // Hidup selama nyawa di atas nol.
    public bool IsAlive => Health > 0f;
    // Rasio 0..1 untuk health bar; dijaga dari pembagian dengan nol bila MaxHealth = 0.
    public float HealthRatio => MaxHealth > 0f ? Health / MaxHealth : 0f;

    // Tampilan (livery + gear bolt-on). Field struct agar bisa diubah per anggota.
    public CharacterAppearance Appearance;
    // Animator lokomosi milik entitas ini; dibuat sekali bersama entitas.
    public LocomotionAnimator Animator { get; } = new();

    // --- Buffer pose kerangka ---
    // Dialokasikan SEKALI saat entitas dibuat lalu ditimpa tiap frame (zero-allocation di hot loop).
    // "readonly" di sini berarti referensi array tidak bisa diganti, isinya tetap boleh diubah.
    // Rotasi lokal tiap tulang relatif terhadap tulang induknya (hasil animator).
    public readonly Quaternion[] LocalBoneRotations = new Quaternion[Skeleton19.BoneCount];
    // Matriks dunia tiap tulang (hasil akhir) untuk skinning dan menempel gear.
    public readonly Matrix4x4[] WorldBoneMatrices = new Matrix4x4[Skeleton19.BoneCount];

    /// <summary>
    /// Membuat entitas baru dengan pose awal netral.
    /// </summary>
    /// <param name="id">ID unik dari <c>SimulationWorld</c>.</param>
    /// <param name="kind">Jenis entitas.</param>
    /// <param name="position">Posisi awal dalam meter.</param>
    /// <param name="appearance">Livery dan gear awal.</param>
    public SimEntity(int id, EntityKind kind, Vector3 position, CharacterAppearance appearance)
    {
        Id = id;
        Kind = kind;
        Position = position;
        Appearance = appearance;

        // Array baru berisi nol semua. Quaternion nol dan matriks nol TIDAK valid
        // (akan menggepengkan mesh), jadi diisi Identity = "tanpa rotasi/tanpa transform".
        for ( int boneIndex = 0; boneIndex < Skeleton19.BoneCount; boneIndex++ )
        {
            LocalBoneRotations[boneIndex] = Quaternion.Identity;
            WorldBoneMatrices[boneIndex] = Matrix4x4.Identity;
        }
    }

    /// <summary>
    /// Memajukan animasi lalu menghitung ulang matriks dunia semua tulang.
    /// Dipanggil sekali per tick simulasi; tidak mengalokasikan memori.
    /// </summary>
    /// <param name="elapsedSeconds">Durasi tick dalam detik.</param>
    public void UpdateAnimationAndSkeleton(float elapsedSeconds)
    {
        // Kecepatan horizontal (bidang XZ) saja; gerak vertikal (Y) tidak memengaruhi langkah kaki.
        // Vector2 adalah struct, jadi "new" di sini tidak mengalokasikan heap.
        float planarSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
        // Pilih clip dan majukan fase animasi sesuai kecepatan (anti foot sliding).
        Animator.Update(elapsedSeconds, planarSpeed);
        // Tulis rotasi lokal tiap tulang ke buffer yang sudah ada (array otomatis jadi Span).
        Animator.EvaluatePose(LocalBoneRotations);

        // Sudut yaw (putaran di sumbu Y) dari arah hadap. Atan2(X, Z) memberi 0 saat menghadap +Z,
        // cocok dengan Forward default UnitZ.
        float yawRadians = MathF.Atan2(Forward.X, Forward.Z);
        // Matriks akar = rotasi dulu, lalu translasi. System.Numerics memakai konvensi row-vector,
        // sehingga A * B berarti "terapkan A, lalu B" (urutan baca kiri ke kanan).
        Matrix4x4 rootWorldMatrix = Matrix4x4.CreateRotationY(yawRadians) * Matrix4x4.CreateTranslation(Position);
        // Turunkan transform dari akar ke seluruh hierarki tulang, ditulis in-place ke WorldBoneMatrices.
        Skeleton19.ComputeWorldMatrices(
            rootWorldMatrix,
            Appearance.BodyType,
            LocalBoneRotations,
            WorldBoneMatrices
        );
    }
}

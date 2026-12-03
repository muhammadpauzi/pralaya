using System.Numerics;

namespace Pralaya.Core.Entities;

/**
 * Susunan kerangka 19 tulang bersama untuk karakter pria (~1.75m), wanita (~1.66m), dan zombie
 * supaya cukup satu set animasi untuk semua karakter manusia.
 *
 * Data kerangka disimpan dalam beberapa array sejajar (nama, tulang induk, dan jarak offset)
 * dengan nomor urut yang sama. Tulang induk selalu punya nomor urut lebih kecil dari anaknya,
 * sehingga posisi akhir semua tulang bisa dihitung berurutan dari atas ke bawah dalam satu loop.
 *
 * Kenapa dipisah:
 * Dibuat "static class" tersendiri karena struktur 19 tulang ini bersifat tetap dan dipakai
 * bersama oleh semua karakter tanpa perlu membuat objek kerangka baru untuk tiap entitas.
 *
 * Konteks:
 * Dipakai oleh LocomotionAnimator.EvaluatePose() (mengisi indeks tulang seperti Thigh_L/Head),
 * dipanggil oleh SimEntity.UpdateAnimationAndSkeleton() lewat ComputeWorldMatrices(), lalu hasilnya
 * (WorldBoneMatrices) dibaca oleh renderer Engine untuk menggambar tulang & menempelkan senjata di Socket_Hand_R.
 *
 * Contoh:
 * Untuk BaseBodyType.Female, GetHeightScale() mengembalikan 1.66 / 1.75 (~0.949) sehingga tinggi
 * Pelvis (0.92m) otomatis diskalakan menjadi ~0.873m.
 */
public static class Skeleton19
{
    // Jumlah total tulang; dipakai sebagai ukuran tetap untuk semua wadah pose.
    public const int BoneCount = 19;

    /**
     * Daftar nomor urut tulang (dibuat sebagai angka tetap agar bisa langsung dipakai
     * sebagai indeks array tanpa konversi). Pelvis adalah pangkal utama seluruh kerangka.
     */
    public const int Pelvis = 0;
    public const int Spine = 1;
    public const int Chest = 2;
    public const int Neck = 3;
    public const int Head = 4;
    // Bagian lengan (_L = kiri, _R = kanan).
    public const int UpperArm_L = 5;
    public const int UpperArm_R = 6;
    public const int Forearm_L = 7;
    public const int Forearm_R = 8;
    public const int Hand_L = 9;
    public const int Hand_R = 10;
    // Titik tempel (socket) tanpa bentuk 3D, khusus untuk pegangan senjata atau barang.
    public const int Socket_Hand_L = 11;
    public const int Socket_Hand_R = 12;
    // Bagian kaki.
    public const int Thigh_L = 13;
    public const int Thigh_R = 14;
    public const int Calf_L = 15;
    public const int Calf_R = 16;
    public const int Foot_L = 17;
    public const int Foot_R = 18;

    /**
     * Nama setiap tulang sesuai urutan indeksnya. Nama ini harus sama persis dengan
     * nama tulang di file model .glb dari Blender agar bisa dicocokkan saat dimuat.
     */
    public static readonly string[] BoneNames =
    [
        "Pelvis",
        "Spine",
        "Chest",
        "Neck",
        "Head",
        "UpperArm_L",
        "UpperArm_R",
        "Forearm_L",
        "Forearm_R",
        "Hand_L",
        "Hand_R",
        "Socket_Hand_L",
        "Socket_Hand_R",
        "Thigh_L",
        "Thigh_R",
        "Calf_L",
        "Calf_R",
        "Foot_L",
        "Foot_R"
    ];

    /**
     * Nomor urut tulang induk untuk masing-masing tulang; -1 berarti tulang pangkal (tidak punya induk).
     * Setiap induk selalu bernomor lebih kecil dari anaknya agar hitungan di ComputeWorldMatrices berurutan.
     */
    public static readonly int[] ParentIndices =
    [
        -1,         // Pelvis
        Pelvis,     // Spine
        Spine,      // Chest
        Chest,      // Neck
        Neck,       // Head
        Chest,      // UpperArm_L
        Chest,      // UpperArm_R
        UpperArm_L, // Forearm_L
        UpperArm_R, // Forearm_R
        Forearm_L,  // Hand_L
        Forearm_R,  // Hand_R
        Hand_L,     // Socket_Hand_L
        Hand_R,     // Socket_Hand_R
        Pelvis,     // Thigh_L
        Pelvis,     // Thigh_R
        Thigh_L,    // Calf_L
        Thigh_R,    // Calf_R
        Calf_L,     // Foot_L
        Calf_R      // Foot_R
    ];

    /**
     * Jarak posisi awal tiap tulang (dalam meter) untuk model pria setinggi 1.75m.
     * Setiap angka menunjukkan posisi pangkal tulang relatif terhadap induknya (X kanan, Y atas, Z depan).
     */
    public static readonly Vector3[] DefaultLocalOffsets =
    [
        // Pangkal utama: pinggul berada 0.92 m di atas tanah.
        new(0.00f, 0.92f, 0.00f),   // Pelvis
        // Tulang belakang naik bertahap ke atas hingga kepala.
        new(0.00f, 0.16f, 0.00f),   // Spine
        new(0.00f, 0.22f, 0.00f),   // Chest
        new(0.00f, 0.20f, 0.00f),   // Neck
        new(0.00f, 0.10f, 0.00f),   // Head
        // Bahu: 19 cm ke samping kiri/kanan dan 16 cm di atas dada.
        new(-0.19f, 0.16f, 0.00f),  // UpperArm_L
        new(0.19f, 0.16f, 0.00f),   // UpperArm_R
        // Lengan menggantung ke bawah (Y negatif): lengan atas 28 cm, lengan bawah 25 cm.
        new(0.00f, -0.28f, 0.00f),  // Forearm_L
        new(0.00f, -0.28f, 0.00f),  // Forearm_R
        new(0.00f, -0.25f, 0.00f),  // Hand_L
        new(0.00f, -0.25f, 0.00f),  // Hand_R
        // Titik genggaman: 6 cm di bawah dan 4 cm di depan pergelangan (tengah telapak).
        new(0.00f, -0.06f, 0.04f),  // Socket_Hand_L
        new(0.00f, -0.06f, 0.04f),  // Socket_Hand_R
        // Sendi pinggul: 10 cm ke samping, 6 cm di bawah Pelvis.
        new(-0.10f, -0.06f, 0.00f), // Thigh_L
        new(0.10f, -0.06f, 0.00f),  // Thigh_R
        // Panjang paha 42 cm dan betis 40 cm ke bawah.
        new(0.00f, -0.42f, 0.00f),  // Calf_L
        new(0.00f, -0.42f, 0.00f),  // Calf_R
        new(0.00f, -0.40f, 0.00f),  // Foot_L
        new(0.00f, -0.40f, 0.00f)   // Foot_R
    ];

    /**
     * Mengembalikan faktor pengali tinggi kerangka berdasarkan tipe tubuh.
     * Model wanita dikalikan 1.66 / 1.75 (sekitar 0.949), sedangkan model acuan pria bernilai 1.0.
     */
    public static float GetHeightScale(BaseBodyType bodyType) =>
        bodyType == BaseBodyType.Female ? 1.66f / 1.75f : 1.0f;

    /**
     * Menghitung posisi dan rotasi akhir tiap tulang di dunia 3D langsung ke wadah hasil
     * milik pemanggil (tanpa memesan memori baru).
     * - rootWorldMatrix: posisi/arah karakter di dunia ("in" = referensi baca-saja agar tidak menyalin 64 byte).
     * - bodyType: menentukan skala tinggi badan (Male vs Female).
     * - localRotations: ReadOnlySpan agar fungsi ini hanya membaca rotasi tanpa bisa mengubahnya.
     * - outputWorldMatrices: Span wadah hasil milik pemanggil tempat matriks akhir ditulis.
     */
    public static void ComputeWorldMatrices(
        in Matrix4x4 rootWorldMatrix,
        BaseBodyType bodyType,
        ReadOnlySpan<Quaternion> localRotations,
        Span<Matrix4x4> outputWorldMatrices)
    {
        // Hitung skala tinggi sekali saja di luar loop agar lebih hemat.
        var heightScale = GetHeightScale(bodyType);

        // Loop maju aman karena tulang induk selalu bernomor lebih kecil dan sudah dihitung duluan.
        for ( var boneIndex = 0; boneIndex < BoneCount; boneIndex++ )
        {
            // Panjang tulang disesuaikan dengan tinggi badan; sudut putaran tidak perlu diubah.
            var scaledOffset = DefaultLocalOffsets[boneIndex] * heightScale;
            /**
             * Matriks lokal memutar tulang di pangkalnya dulu, lalu menggesernya ke posisi relatif induk.
             * Di System.Numerics, A * B berarti terapkan A lebih dulu, baru B.
             */
            var localMatrix = Matrix4x4.CreateFromQuaternion(localRotations[boneIndex])
                                  * Matrix4x4.CreateTranslation(scaledOffset);

            var parentIndex = ParentIndices[boneIndex];
            /**
             * Transformasi anak mengikuti transformasi induknya, sehingga memutar paha otomatis
             * ikut menggerakkan betis dan kaki. Tulang pangkal (parentIndex -1) mengikuti posisi karakter.
             */
            outputWorldMatrices[boneIndex] = parentIndex < 0
                ? localMatrix * rootWorldMatrix
                : localMatrix * outputWorldMatrices[parentIndex];
        }
    }
}

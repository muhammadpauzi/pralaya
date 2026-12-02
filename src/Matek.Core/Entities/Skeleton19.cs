using System.Numerics;

namespace Matek.Core.Entities;

/// <summary>
/// Hierarki kerangka 19-bone bersama untuk Male (~1.75m), Female (~1.66m), dan Zombie
/// agar cukup 1 set animasi untuk semua karakter humanoid.
/// </summary>
/// <remarks>
/// Kerangka disimpan sebagai beberapa array paralel (nama, induk, offset) yang diindeks
/// dengan nomor tulang yang sama. Gaya data-oriented ini cache-friendly dan tanpa objek per tulang.
/// Urutan tulang dijamin "induk selalu lebih dulu dari anak", sehingga matriks dunia
/// bisa dihitung dengan satu loop maju tanpa rekursi.
/// </remarks>
public static class Skeleton19
{
    // Jumlah total tulang; dipakai untuk ukuran semua buffer pose.
    public const int BoneCount = 19;

    // --- Indeks tulang (konstanta, bukan enum, agar bisa langsung dipakai sebagai indeks array tanpa cast) ---
    // Batang tubuh: Pelvis adalah akar seluruh hierarki.
    public const int Pelvis = 0;
    public const int Spine = 1;
    public const int Chest = 2;
    public const int Neck = 3;
    public const int Head = 4;
    // Lengan; _L = kiri, _R = kanan.
    public const int UpperArm_L = 5;
    public const int UpperArm_R = 6;
    public const int Forearm_L = 7;
    public const int Forearm_R = 8;
    public const int Hand_L = 9;
    public const int Hand_R = 10;
    // Socket: tulang "tempel" tanpa geometri, titik pegangan untuk senjata/prop bolt-on.
    public const int Socket_Hand_L = 11;
    public const int Socket_Hand_R = 12;
    // Kaki.
    public const int Thigh_L = 13;
    public const int Thigh_R = 14;
    public const int Calf_L = 15;
    public const int Calf_R = 16;
    public const int Foot_L = 17;
    public const int Foot_R = 18;

    /// <summary>
    /// Nama tulang sesuai indeks; harus sama persis dengan nama bone di file .glb dari Blender
    /// agar importer bisa mencocokkan tulang.
    /// </summary>
    /// <remarks>
    /// Ditulis dengan collection expression <c>[ ... ]</c> (C# 12). <c>static readonly</c>
    /// berarti array dibuat sekali saat kelas pertama dipakai.
    /// </remarks>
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

    /// <summary>
    /// Indeks tulang induk untuk setiap tulang; -1 berarti akar (tidak punya induk).
    /// </summary>
    /// <remarks>
    /// Setiap induk memiliki indeks lebih kecil dari anaknya, syarat agar loop di
    /// <see cref="ComputeWorldMatrices"/> selalu menemukan matriks induk yang sudah dihitung.
    /// </remarks>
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

    /// <summary>
    /// Offset lokal rest-pose dalam satuan meter (1 unit = 1 meter) untuk rig Male 1.75m.
    /// </summary>
    /// <remarks>
    /// Tiap offset adalah posisi pangkal tulang relatif terhadap pangkal induknya (X kanan, Y atas, Z depan).
    /// Contoh: Pelvis 0.92 m di atas tanah; kaki: 0.92 - 0.06 - 0.42 - 0.40 ≈ 0.04 m (pergelangan kaki).
    /// X negatif = sisi kiri, X positif = sisi kanan; bahu 0.19 m dan pinggul 0.10 m dari garis tengah.
    /// </remarks>
    public static readonly Vector3[] DefaultLocalOffsets =
    [
        // Akar: pinggul 0.92 m dari tanah.
        new(0.00f, 0.92f, 0.00f),   // Pelvis
        // Tulang belakang naik bertahap: total pinggul ke kepala 0.16 + 0.22 + 0.20 + 0.10 = 0.68 m.
        new(0.00f, 0.16f, 0.00f),   // Spine
        new(0.00f, 0.22f, 0.00f),   // Chest
        new(0.00f, 0.20f, 0.00f),   // Neck
        new(0.00f, 0.10f, 0.00f),   // Head
        // Bahu: 19 cm ke samping dan 16 cm di atas Chest.
        new(-0.19f, 0.16f, 0.00f),  // UpperArm_L
        new(0.19f, 0.16f, 0.00f),   // UpperArm_R
        // Lengan menggantung ke bawah (Y negatif): lengan atas 28 cm, lengan bawah 25 cm.
        new(0.00f, -0.28f, 0.00f),  // Forearm_L
        new(0.00f, -0.28f, 0.00f),  // Forearm_R
        new(0.00f, -0.25f, 0.00f),  // Hand_L
        new(0.00f, -0.25f, 0.00f),  // Hand_R
        // Socket genggaman: 6 cm di bawah dan 4 cm di depan pergelangan (tengah telapak).
        new(0.00f, -0.06f, 0.04f),  // Socket_Hand_L
        new(0.00f, -0.06f, 0.04f),  // Socket_Hand_R
        // Sendi pinggul: 10 cm ke samping, 6 cm di bawah Pelvis.
        new(-0.10f, -0.06f, 0.00f), // Thigh_L
        new(0.10f, -0.06f, 0.00f),  // Thigh_R
        // Paha 42 cm, betis 40 cm.
        new(0.00f, -0.42f, 0.00f),  // Calf_L
        new(0.00f, -0.42f, 0.00f),  // Calf_R
        new(0.00f, -0.40f, 0.00f),  // Foot_L
        new(0.00f, -0.40f, 0.00f)   // Foot_R
    ];

    /// <summary>
    /// Faktor skala tinggi kerangka untuk tipe tubuh tertentu.
    /// </summary>
    /// <param name="bodyType">Tipe tubuh dasar.</param>
    /// <returns>Female: 1.66 / 1.75 ≈ 0.949; selain itu 1.0 (ukuran rig referensi Male).</returns>
    /// <remarks>
    /// Satu set offset diskalakan seragam, sehingga animasi yang sama tetap cocok untuk tubuh lebih pendek.
    /// </remarks>
    public static float GetHeightScale(BaseBodyType bodyType) =>
        bodyType == BaseBodyType.Female ? 1.66f / 1.75f : 1.0f;

    /// <summary>
    /// Menghitung matriks dunia tiap tulang secara in-place (tanpa alokasi) untuk skinning dan gear bolt-on.
    /// </summary>
    /// <param name="rootWorldMatrix">
    /// Transform akar karakter (rotasi yaw + posisi). Modifier <c>in</c> mengoper struct 64 byte
    /// ini lewat referensi read-only, jadi tidak disalin.
    /// </param>
    /// <param name="bodyType">Menentukan skala tinggi offset tulang.</param>
    /// <param name="localRotations">Rotasi lokal tiap tulang dari animator (hanya dibaca).</param>
    /// <param name="outputWorldMatrices">Buffer tujuan milik pemanggil; ditimpa seluruhnya.</param>
    public static void ComputeWorldMatrices(
        in Matrix4x4 rootWorldMatrix,
        BaseBodyType bodyType,
        ReadOnlySpan<Quaternion> localRotations,
        Span<Matrix4x4> outputWorldMatrices)
    {
        // Dihitung sekali di luar loop, bukan 19 kali.
        float heightScale = GetHeightScale(bodyType);

        // Loop maju aman karena induk selalu berindeks lebih kecil (sudah dihitung lebih dulu).
        for ( int boneIndex = 0; boneIndex < BoneCount; boneIndex++ )
        {
            // Panjang tulang diskalakan sesuai tinggi tubuh; rotasi tidak perlu diskalakan.
            Vector3 scaledOffset = DefaultLocalOffsets[boneIndex] * heightScale;
            // Matriks lokal = putar di pangkal tulang, lalu geser ke posisinya relatif terhadap induk.
            // (Konvensi row-vector System.Numerics: A * B = terapkan A dulu, lalu B.)
            Matrix4x4 localMatrix = Matrix4x4.CreateFromQuaternion(localRotations[boneIndex])
                                  * Matrix4x4.CreateTranslation(scaledOffset);

            int parentIndex = ParentIndices[boneIndex];
            // Matriks dunia = lokal * dunia induk: transform anak "menumpang" pada transform induk,
            // sehingga memutar paha ikut memutar betis dan kaki.
            // Akar (parentIndex -1) menumpang pada rootWorldMatrix (posisi dan arah karakter di dunia).
            outputWorldMatrices[boneIndex] = parentIndex < 0
                ? localMatrix * rootWorldMatrix
                : localMatrix * outputWorldMatrices[parentIndex];
        }
    }
}

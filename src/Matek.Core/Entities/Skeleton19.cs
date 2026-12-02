using System.Numerics;

namespace Matek.Core.Entities;

/// <summary>
/// Hierarki kerangka 19-bone bersama untuk Male (~1.75m), Female (~1.66m), dan Zombie
/// agar cukup 1 set animasi untuk semua karakter humanoid.
/// </summary>
public static class Skeleton19
{
    public const int BoneCount = 19;

    public const int Pelvis = 0;
    public const int Spine = 1;
    public const int Chest = 2;
    public const int Neck = 3;
    public const int Head = 4;
    public const int UpperArm_L = 5;
    public const int UpperArm_R = 6;
    public const int Forearm_L = 7;
    public const int Forearm_R = 8;
    public const int Hand_L = 9;
    public const int Hand_R = 10;
    public const int Socket_Hand_L = 11;
    public const int Socket_Hand_R = 12;
    public const int Thigh_L = 13;
    public const int Thigh_R = 14;
    public const int Calf_L = 15;
    public const int Calf_R = 16;
    public const int Foot_L = 17;
    public const int Foot_R = 18;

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
    public static readonly Vector3[] DefaultLocalOffsets =
    [
        new(0.00f, 0.92f, 0.00f),   // Pelvis
        new(0.00f, 0.16f, 0.00f),   // Spine
        new(0.00f, 0.22f, 0.00f),   // Chest
        new(0.00f, 0.20f, 0.00f),   // Neck
        new(0.00f, 0.10f, 0.00f),   // Head
        new(-0.19f, 0.16f, 0.00f),  // UpperArm_L
        new(0.19f, 0.16f, 0.00f),   // UpperArm_R
        new(0.00f, -0.28f, 0.00f),  // Forearm_L
        new(0.00f, -0.28f, 0.00f),  // Forearm_R
        new(0.00f, -0.25f, 0.00f),  // Hand_L
        new(0.00f, -0.25f, 0.00f),  // Hand_R
        new(0.00f, -0.06f, 0.04f),  // Socket_Hand_L
        new(0.00f, -0.06f, 0.04f),  // Socket_Hand_R
        new(-0.10f, -0.06f, 0.00f), // Thigh_L
        new(0.10f, -0.06f, 0.00f),  // Thigh_R
        new(0.00f, -0.42f, 0.00f),  // Calf_L
        new(0.00f, -0.42f, 0.00f),  // Calf_R
        new(0.00f, -0.40f, 0.00f),  // Foot_L
        new(0.00f, -0.40f, 0.00f)   // Foot_R
    ];

    public static float GetHeightScale(BaseBodyType bodyType) =>
        bodyType == BaseBodyType.Female ? 1.66f / 1.75f : 1.0f;

    /// <summary>
    /// Menghitung matriks dunia tiap tulang secara in-place (tanpa alokasi) untuk skinning dan gear bolt-on.
    /// </summary>
    public static void ComputeWorldMatrices(
        in Matrix4x4 rootWorldMatrix,
        BaseBodyType bodyType,
        ReadOnlySpan<Quaternion> localRotations,
        Span<Matrix4x4> outputWorldMatrices)
    {
        float heightScale = GetHeightScale(bodyType);

        for ( int boneIndex = 0; boneIndex < BoneCount; boneIndex++ )
        {
            Vector3 scaledOffset = DefaultLocalOffsets[boneIndex] * heightScale;
            Matrix4x4 localMatrix = Matrix4x4.CreateFromQuaternion(localRotations[boneIndex])
                                  * Matrix4x4.CreateTranslation(scaledOffset);

            int parentIndex = ParentIndices[boneIndex];
            outputWorldMatrices[boneIndex] = parentIndex < 0
                ? localMatrix * rootWorldMatrix
                : localMatrix * outputWorldMatrices[parentIndex];
        }
    }
}

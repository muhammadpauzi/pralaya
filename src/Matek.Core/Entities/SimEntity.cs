using System.Numerics;

namespace Matek.Core.Entities;

public sealed class SimEntity
{
    public int Id { get; }
    public EntityKind Kind { get; }
    public Vector3 Position;
    public Vector3 Velocity;
    public Vector3 Forward = Vector3.UnitZ;
    public float Health = 100f;
    public float MaxHealth = 100f;
    public float Radius = 0.35f;

    public bool IsAlive => Health > 0f;
    public float HealthRatio => MaxHealth > 0f ? Health / MaxHealth : 0f;

    public CharacterAppearance Appearance;
    public LocomotionAnimator Animator { get; } = new();

    public readonly Quaternion[] LocalBoneRotations = new Quaternion[Skeleton19.BoneCount];
    public readonly Matrix4x4[] WorldBoneMatrices = new Matrix4x4[Skeleton19.BoneCount];

    public SimEntity(int id, EntityKind kind, Vector3 position, CharacterAppearance appearance)
    {
        Id = id;
        Kind = kind;
        Position = position;
        Appearance = appearance;

        for ( int boneIndex = 0; boneIndex < Skeleton19.BoneCount; boneIndex++ )
        {
            LocalBoneRotations[boneIndex] = Quaternion.Identity;
            WorldBoneMatrices[boneIndex] = Matrix4x4.Identity;
        }
    }

    public void UpdateAnimationAndSkeleton(float elapsedSeconds)
    {
        float planarSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
        Animator.Update(elapsedSeconds, planarSpeed);
        Animator.EvaluatePose(LocalBoneRotations);

        float yawRadians = MathF.Atan2(Forward.X, Forward.Z);
        Matrix4x4 rootWorldMatrix = Matrix4x4.CreateRotationY(yawRadians) * Matrix4x4.CreateTranslation(Position);
        Skeleton19.ComputeWorldMatrices(
            rootWorldMatrix,
            Appearance.BodyType,
            LocalBoneRotations,
            WorldBoneMatrices
        );
    }
}

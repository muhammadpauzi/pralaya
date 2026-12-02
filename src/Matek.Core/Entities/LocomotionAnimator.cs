using System.Numerics;

namespace Matek.Core.Entities;

public enum LocomotionClip : byte
{
    Idle = 0,
    Walk = 1,
    Run = 2
}

/// <summary>
/// Pengontrol animasi lokomosi in-place yang menyinkronkan
/// PlaybackSpeed = currentMoveSpeed / baseWalkSpeed agar kaki tidak meluncur (foot sliding).
/// </summary>
public sealed class LocomotionAnimator
{
    public const float DefaultBaseWalkSpeed = 2.2f;
    public const float RunThresholdSpeed = 3.4f;

    public LocomotionClip CurrentClip { get; private set; } = LocomotionClip.Idle;
    public float BaseWalkSpeed { get; set; } = DefaultBaseWalkSpeed;
    public float PlaybackSpeed { get; private set; } = 1.0f;
    public float Phase { get; private set; }
    public float HeadYawOffset { get; set; }

    public void Update(float elapsedSeconds, float currentMoveSpeed)
    {
        if ( currentMoveSpeed < 0.05f )
        {
            CurrentClip = LocomotionClip.Idle;
            PlaybackSpeed = 1.0f;
            Phase = ( Phase + elapsedSeconds * 1.2f ) % MathF.Tau;
            return;
        }

        CurrentClip = currentMoveSpeed >= RunThresholdSpeed
            ? LocomotionClip.Run
            : LocomotionClip.Walk;

        // Skala kecepatan animasi mengikuti kecepatan gerak nyata di dunia 3D
        PlaybackSpeed = currentMoveSpeed / MathF.Max(0.01f, BaseWalkSpeed);
        Phase = ( Phase + elapsedSeconds * PlaybackSpeed * 4.5f ) % MathF.Tau;
    }

    public void EvaluatePose(Span<Quaternion> outputLocalRotations)
    {
        for ( int boneIndex = 0; boneIndex < Skeleton19.BoneCount; boneIndex++ )
        {
            outputLocalRotations[boneIndex] = Quaternion.Identity;
        }

        if ( CurrentClip == LocomotionClip.Idle )
        {
            float breathingAngle = MathF.Sin(Phase) * 0.02f;
            outputLocalRotations[Skeleton19.Chest] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, breathingAngle);
        }
        else
        {
            float strideAmplitude = CurrentClip == LocomotionClip.Run ? 0.65f : 0.40f;
            float swingAngle = MathF.Sin(Phase) * strideAmplitude;
            float leftKneeBend = MathF.Max(0f, -MathF.Sin(Phase)) * 0.55f;
            float rightKneeBend = MathF.Max(0f, MathF.Sin(Phase)) * 0.55f;

            outputLocalRotations[Skeleton19.Thigh_L] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, swingAngle);
            outputLocalRotations[Skeleton19.Thigh_R] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -swingAngle);
            outputLocalRotations[Skeleton19.Calf_L] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, leftKneeBend);
            outputLocalRotations[Skeleton19.Calf_R] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, rightKneeBend);
            outputLocalRotations[Skeleton19.UpperArm_L] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -swingAngle * 0.7f);
            outputLocalRotations[Skeleton19.UpperArm_R] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, swingAngle * 0.7f);
        }

        // Putaran kepala prosedural (dipakai misalnya saat bot IdleWatch mengawasi belakang)
        if ( MathF.Abs(HeadYawOffset) > 0.001f )
        {
            outputLocalRotations[Skeleton19.Head] = Quaternion.CreateFromAxisAngle(Vector3.UnitY, HeadYawOffset);
        }
    }
}

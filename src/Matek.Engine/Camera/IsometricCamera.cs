using Microsoft.Xna.Framework;

namespace Matek.Engine.Camera;

/// <summary>
/// Kamera 3D isometrik yang mengikuti titik fokus pemain secara halus.
/// </summary>
public sealed class IsometricCamera
{
    public Vector3 Target { get; set; } = new(12f, 0f, 12f);
    public float Distance { get; set; } = 16.0f;
    public float PitchRadians { get; set; } = MathHelper.ToRadians(42f);
    public float YawRadians { get; set; } = MathHelper.ToRadians(45f);
    public float FieldOfViewRadians { get; set; } = MathHelper.ToRadians(35f);
    public float NearPlane { get; set; } = 0.5f;
    public float FarPlane { get; set; } = 150.0f;

    public Matrix View { get; private set; }
    public Matrix Projection { get; private set; }
    public Vector3 Position { get; private set; }

    public void Update(
        float aspectRatio,
        System.Numerics.Vector3 focusPoint,
        float elapsedSeconds,
        float followLerpSpeed = 8.0f)
    {
        var desiredTarget = new Vector3(focusPoint.X, focusPoint.Y, focusPoint.Z);

        // Exponential decay lerp agar pergerakan kamera mulus dan independen terhadap FPS
        float blendFactor = 1f - MathF.Exp(-followLerpSpeed * elapsedSeconds);
        Target = Vector3.Lerp(Target, desiredTarget, blendFactor);

        float horizontalDistance = Distance * MathF.Cos(PitchRadians);
        float verticalOffset = Distance * MathF.Sin(PitchRadians);

        Position = new Vector3(
            Target.X + ( MathF.Sin(YawRadians) * horizontalDistance ),
            Target.Y + verticalOffset,
            Target.Z + ( MathF.Cos(YawRadians) * horizontalDistance )
        );

        View = Matrix.CreateLookAt(Position, Target, Vector3.Up);
        Projection = Matrix.CreatePerspectiveFieldOfView(
            FieldOfViewRadians,
            MathF.Max(0.1f, aspectRatio),
            NearPlane,
            FarPlane
        );
    }
}

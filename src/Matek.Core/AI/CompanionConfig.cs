namespace Matek.Core.AI;

/// <summary>
/// Tuning parameters for the deterministic Companion Priority FSM.
/// </summary>
public readonly record struct CompanionConfig(
    float DecisionIntervalSeconds,
    float MinStateLockSeconds,
    float EngageEnterRadius,
    float EngageExitRadius,
    float FollowStartDistance,
    float FollowStopDistance,
    float ShoulderBackOffset,
    float ShoulderRightOffset,
    float RetreatHealthRatioEnter,
    float RetreatHealthRatioExit,
    float MoveSpeed,
    float FriendlyFireConeDot,
    float FriendlyFireClearanceRadius)
{
    public static CompanionConfig Default => new(
        DecisionIntervalSeconds: 0.15f,
        MinStateLockSeconds: 0.40f,
        EngageEnterRadius: 6.0f,
        EngageExitRadius: 7.5f,
        FollowStartDistance: 2.6f,
        FollowStopDistance: 0.75f,
        ShoulderBackOffset: 2.0f,
        ShoulderRightOffset: 1.2f,
        RetreatHealthRatioEnter: 0.25f,
        RetreatHealthRatioExit: 0.40f,
        MoveSpeed: 3.2f,
        FriendlyFireConeDot: 0.94f,
        FriendlyFireClearanceRadius: 0.65f);

    public CompanionConfig()
        : this(
            DecisionIntervalSeconds: 0.15f,
            MinStateLockSeconds: 0.40f,
            EngageEnterRadius: 6.0f,
            EngageExitRadius: 7.5f,
            FollowStartDistance: 2.6f,
            FollowStopDistance: 0.75f,
            ShoulderBackOffset: 2.0f,
            ShoulderRightOffset: 1.2f,
            RetreatHealthRatioEnter: 0.25f,
            RetreatHealthRatioExit: 0.40f,
            MoveSpeed: 3.2f,
            FriendlyFireConeDot: 0.94f,
            FriendlyFireClearanceRadius: 0.65f)
    {
    }
}

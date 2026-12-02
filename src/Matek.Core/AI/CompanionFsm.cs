using System.Numerics;
using Matek.Core.Entities;
using Matek.Core.Spatial;

namespace Matek.Core.AI;

/// <summary>
/// AI Companion berbasis Priority FSM deterministik dengan hysteresis, evaluasi bertahap (0.15s),
/// lock timer minimum 0.4s, follow offset di bahu pemain, dan pengecekan garis tembak friendly-fire.
/// Nol alokasi heap per-tick.
/// </summary>
public sealed class CompanionFsm
{
    private readonly CompanionConfig _configuration;
    private readonly List<int> _queryBuffer = new(32);

    private float _decisionAccumulator;
    private float _stateLockRemaining;

    public CompanionState CurrentState { get; private set; } = CompanionState.IdleWatch;
    public int TargetEnemyIndex { get; private set; } = -1;
    public bool CanFireSafely { get; private set; }
    public string? LastCallout { get; private set; }

    public Action<CompanionState, CompanionState>? OnEnterState;
    public Action<CompanionState, CompanionState>? OnExitState;

    public CompanionFsm(CompanionConfig? configuration = null, float staggerPhaseSeconds = 0f)
    {
        _configuration = configuration ?? CompanionConfig.Default;
        _decisionAccumulator = staggerPhaseSeconds;
    }

    public void Update(
        float elapsedSeconds,
        SimEntity companion,
        SimEntity player,
        IReadOnlyList<SimEntity> allEntities,
        SpatialHashGrid spatialGrid)
    {
        if ( !companion.IsAlive )
        {
            companion.Velocity = Vector3.Zero;
            return;
        }

        if ( _stateLockRemaining > 0f )
        {
            _stateLockRemaining = MathF.Max(0f, _stateLockRemaining - elapsedSeconds);
        }

        // Staggered evaluation: hanya evaluasi ulang keputusan tiap 0.15s untuk hemat CPU
        _decisionAccumulator += elapsedSeconds;
        if ( _decisionAccumulator >= _configuration.DecisionIntervalSeconds )
        {
            _decisionAccumulator -= _configuration.DecisionIntervalSeconds;
            EvaluateDecisions(companion, player, allEntities, spatialGrid);
        }

        ExecuteStateSteering(elapsedSeconds, companion, player, allEntities);
    }

    private void EvaluateDecisions(
        SimEntity companion,
        SimEntity player,
        IReadOnlyList<SimEntity> allEntities,
        SpatialHashGrid spatialGrid)
    {
        // Hysteresis radius: masuk 6.0m, keluar 7.5m agar bot tidak ragu-ragu di batas jarak
        float searchRadius = CurrentState == CompanionState.EngageEnemy
            ? _configuration.EngageExitRadius
            : _configuration.EngageEnterRadius;

        TargetEnemyIndex = FindNearestLivingZombie(companion.Position, searchRadius, allEntities, spatialGrid);

        if ( _stateLockRemaining > 0f )
        {
            return;
        }

        CompanionState desiredState = DetermineDesiredState(companion, player);
        if ( desiredState != CurrentState )
        {
            TransitionTo(desiredState);
        }
    }

    private CompanionState DetermineDesiredState(SimEntity companion, SimEntity player)
    {
        // Prioritas 1: Retreating (dengan hysteresis rasio HP)
        bool shouldRetreat = CurrentState == CompanionState.Retreating
            ? companion.HealthRatio < _configuration.RetreatHealthRatioExit
            : companion.HealthRatio <= _configuration.RetreatHealthRatioEnter;

        if ( shouldRetreat )
        {
            return CompanionState.Retreating;
        }

        // Prioritas 2: EngageEnemy
        if ( TargetEnemyIndex >= 0 )
        {
            return CompanionState.EngageEnemy;
        }

        // Prioritas 3: FollowPlayer menuju offset di belakang bahu pemain
        Vector3 shoulderTarget = ComputeFollowShoulderTarget(player);
        float distanceToShoulder = DistanceXZ(companion.Position, shoulderTarget);

        bool shouldFollow = CurrentState == CompanionState.FollowPlayer
            ? distanceToShoulder > _configuration.FollowStopDistance
            : distanceToShoulder > _configuration.FollowStartDistance;

        return shouldFollow ? CompanionState.FollowPlayer : CompanionState.IdleWatch;
    }

    private void TransitionTo(CompanionState nextState)
    {
        CompanionState previousState = CurrentState;
        OnExitState?.Invoke(previousState, nextState);
        CurrentState = nextState;
        _stateLockRemaining = _configuration.MinStateLockSeconds;

        LastCallout = nextState switch
        {
            CompanionState.EngageEnemy => "CONTACT!",
            CompanionState.Retreating => "FALLING BACK!",
            CompanionState.FollowPlayer => "ON YOUR SIX.",
            CompanionState.IdleWatch => "COVERING REAR.",
            _ => null
        };

        OnEnterState?.Invoke(previousState, nextState);
    }

    private void ExecuteStateSteering(
        float elapsedSeconds,
        SimEntity companion,
        SimEntity player,
        IReadOnlyList<SimEntity> allEntities)
    {
        CanFireSafely = false;
        companion.Animator.HeadYawOffset = 0f;

        switch ( CurrentState )
        {
            case CompanionState.Retreating:
                {
                    Vector3 retreatDirection = TargetEnemyIndex >= 0 && TargetEnemyIndex < allEntities.Count
                        ? NormalizeXZ(companion.Position - allEntities[TargetEnemyIndex].Position)
                        : NormalizeXZ(player.Position - companion.Position);

                    MoveInDirection(companion, retreatDirection, _configuration.MoveSpeed, elapsedSeconds);
                    break;
                }

            case CompanionState.EngageEnemy:
                {
                    companion.Velocity = Vector3.Zero;
                    if ( TargetEnemyIndex >= 0 && TargetEnemyIndex < allEntities.Count )
                    {
                        SimEntity targetEnemy = allEntities[TargetEnemyIndex];
                        Vector3 aimDirection = NormalizeXZ(targetEnemy.Position - companion.Position);
                        if ( aimDirection.LengthSquared() > 0.0001f )
                        {
                            companion.Forward = aimDirection;
                        }

                        CanFireSafely = HasClearLineOfFire(companion.Position, targetEnemy.Position, player.Position);
                    }

                    break;
                }

            case CompanionState.FollowPlayer:
                {
                    Vector3 shoulderTarget = ComputeFollowShoulderTarget(player);
                    Vector3 toTarget = shoulderTarget - companion.Position;
                    toTarget.Y = 0f;
                    float remainingDistance = toTarget.Length();

                    if ( remainingDistance > 0.1f )
                    {
                        MoveInDirection(companion, toTarget / remainingDistance, _configuration.MoveSpeed, elapsedSeconds);
                    }
                    else
                    {
                        companion.Velocity = Vector3.Zero;
                    }

                    break;
                }

            case CompanionState.IdleWatch:
            default:
                {
                    companion.Velocity = Vector3.Zero;
                    // Menghadap arah berlawanan pemain ("covering six") sambil menoleh kiri-kanan prosedural
                    Vector3 coverRearDirection = NormalizeXZ(-player.Forward);
                    if ( coverRearDirection.LengthSquared() > 0.0001f )
                    {
                        companion.Forward = coverRearDirection;
                    }

                    companion.Animator.HeadYawOffset = MathF.Sin(companion.Animator.Phase * 0.5f) * 0.35f;
                    break;
                }
        }
    }

    /// <summary>
    /// Menghitung titik ikuti di belakang bahu pemain: -Forward * 2.0m + Right * 1.2m.
    /// </summary>
    public Vector3 ComputeFollowShoulderTarget(SimEntity player)
    {
        Vector3 forwardDirection = NormalizeXZ(player.Forward);
        if ( forwardDirection.LengthSquared() < 0.0001f )
        {
            forwardDirection = Vector3.UnitZ;
        }

        Vector3 rightDirection = NormalizeXZ(Vector3.Cross(forwardDirection, Vector3.UnitY));
        return player.Position
            - ( forwardDirection * _configuration.ShoulderBackOffset )
            + ( rightDirection * _configuration.ShoulderRightOffset );
    }

    /// <summary>
    /// Pengecekan anti friendly-fire berbasis dot-product dan jarak tegak lurus ke garis tembak.
    /// </summary>
    public bool HasClearLineOfFire(Vector3 shooterPosition, Vector3 targetPosition, Vector3 allyPosition)
    {
        Vector2 toTarget = new(targetPosition.X - shooterPosition.X, targetPosition.Z - shooterPosition.Z);
        float targetDistanceSquared = toTarget.LengthSquared();
        if ( targetDistanceSquared < 0.0001f )
        {
            return false;
        }

        Vector2 toAlly = new(allyPosition.X - shooterPosition.X, allyPosition.Z - shooterPosition.Z);
        float allyDistanceSquared = toAlly.LengthSquared();

        // Jika teman berada lebih jauh dari musuh, garis tembak aman
        if ( allyDistanceSquared >= targetDistanceSquared || allyDistanceSquared < 0.0001f )
        {
            return true;
        }

        float targetDistance = MathF.Sqrt(targetDistanceSquared);
        Vector2 fireDirection = toTarget / targetDistance;
        float projection = Vector2.Dot(toAlly, fireDirection);
        if ( projection <= 0f )
        {
            return true;
        }

        float allyDistance = MathF.Sqrt(allyDistanceSquared);
        float cosineAngle = projection / allyDistance;
        if ( cosineAngle >= _configuration.FriendlyFireConeDot )
        {
            return false;
        }

        Vector2 closestPointOnRay = fireDirection * projection;
        float perpendicularDistanceSquared = Vector2.DistanceSquared(toAlly, closestPointOnRay);
        float clearance = _configuration.FriendlyFireClearanceRadius;
        return perpendicularDistanceSquared > ( clearance * clearance );
    }

    private int FindNearestLivingZombie(
        Vector3 originPosition,
        float radius,
        IReadOnlyList<SimEntity> allEntities,
        SpatialHashGrid spatialGrid)
    {
        spatialGrid.QueryAABB(originPosition.X, originPosition.Z, radius, _queryBuffer);

        float bestDistanceSquared = radius * radius;
        int bestEntityIndex = -1;

        for ( int bufferIndex = 0; bufferIndex < _queryBuffer.Count; bufferIndex++ )
        {
            int entityIndex = _queryBuffer[bufferIndex];
            if ( ( uint )entityIndex >= ( uint )allEntities.Count )
            {
                continue;
            }

            SimEntity candidate = allEntities[entityIndex];
            if ( candidate.Kind != EntityKind.Zombie || !candidate.IsAlive )
            {
                continue;
            }

            float deltaX = candidate.Position.X - originPosition.X;
            float deltaZ = candidate.Position.Z - originPosition.Z;
            float distanceSquared = ( deltaX * deltaX ) + ( deltaZ * deltaZ );
            if ( distanceSquared <= bestDistanceSquared )
            {
                bestDistanceSquared = distanceSquared;
                bestEntityIndex = entityIndex;
            }
        }

        return bestEntityIndex;
    }

    private static void MoveInDirection(SimEntity entity, Vector3 direction, float speed, float elapsedSeconds)
    {
        if ( direction.LengthSquared() < 0.0001f )
        {
            entity.Velocity = Vector3.Zero;
            return;
        }

        entity.Forward = direction;
        entity.Velocity = direction * speed;
        entity.Position += entity.Velocity * elapsedSeconds;
    }

    private static float DistanceXZ(Vector3 pointA, Vector3 pointB)
    {
        float deltaX = pointA.X - pointB.X;
        float deltaZ = pointA.Z - pointB.Z;
        return MathF.Sqrt(( deltaX * deltaX ) + ( deltaZ * deltaZ ));
    }

    private static Vector3 NormalizeXZ(Vector3 vector)
    {
        vector.Y = 0f;
        float lengthSquared = vector.LengthSquared();
        return lengthSquared > 0.00001f ? vector / MathF.Sqrt(lengthSquared) : Vector3.Zero;
    }
}

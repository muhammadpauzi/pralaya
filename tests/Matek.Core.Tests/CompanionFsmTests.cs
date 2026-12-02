using System.Numerics;
using Matek.Core.AI;
using Matek.Core.Entities;
using Matek.Core.Spatial;

namespace Matek.Core.Tests;

public sealed class CompanionFsmTests
{
    [Fact]
    public void Hysteresis_EntersEngageAt6m_AndStaysEngagedUntil7_5m()
    {
        // Arrange
        var spatialGrid = new SpatialHashGrid(4.0f);
        var player = new SimEntity(1, EntityKind.Player, Vector3.Zero, CharacterAppearance.DefaultSurvivor());
        var companion = new SimEntity(2, EntityKind.Companion, new Vector3(0f, 0f, -2f), CharacterAppearance.DefaultCompanion());
        var zombie = new SimEntity(3, EntityKind.Zombie, new Vector3(5.5f, 0f, -2f), CharacterAppearance.DefaultZombie());

        List<SimEntity> entities = [player, companion, zombie];
        var companionFsm = new CompanionFsm();

        RebuildGrid(spatialGrid, entities);

        // Act: decision interval is 0.15s
        companionFsm.Update(0.16f, companion, player, entities, spatialGrid);

        // Assert
        Assert.Equal(CompanionState.EngageEnemy, companionFsm.CurrentState);

        // Act: move zombie to 6.8m (between 6.0m enter and 7.5m exit hysteresis) and pass lock timer
        zombie.Position = new Vector3(6.8f, 0f, -2f);
        RebuildGrid(spatialGrid, entities);
        companionFsm.Update(0.50f, companion, player, entities, spatialGrid);
        companionFsm.Update(0.16f, companion, player, entities, spatialGrid);

        // Assert: stays engaged
        Assert.Equal(CompanionState.EngageEnemy, companionFsm.CurrentState);

        // Act: move zombie beyond 7.5m exit radius
        zombie.Position = new Vector3(8.5f, 0f, -2f);
        RebuildGrid(spatialGrid, entities);
        companionFsm.Update(0.50f, companion, player, entities, spatialGrid);
        companionFsm.Update(0.16f, companion, player, entities, spatialGrid);

        // Assert: exits EngageEnemy
        Assert.NotEqual(CompanionState.EngageEnemy, companionFsm.CurrentState);
    }

    [Fact]
    public void FriendlyFireCheck_BlocksShotWhenPlayerIsInLineOfFire()
    {
        // Arrange
        var companionFsm = new CompanionFsm();
        var shooterPosition = new Vector3(0f, 0f, 0f);
        var playerInLine = new Vector3(3f, 0f, 0f);
        var enemyBehindPlayer = new Vector3(6f, 0f, 0f);
        var playerToSide = new Vector3(3f, 0f, 3f);

        // Act & Assert
        Assert.False(companionFsm.HasClearLineOfFire(shooterPosition, enemyBehindPlayer, playerInLine));
        Assert.True(companionFsm.HasClearLineOfFire(shooterPosition, enemyBehindPlayer, playerToSide));
    }

    [Fact]
    public void FollowShoulderTarget_ComputesBehindAndRightOffset()
    {
        // Arrange
        var companionFsm = new CompanionFsm();
        var player = new SimEntity(1, EntityKind.Player, Vector3.Zero, CharacterAppearance.DefaultSurvivor())
        {
            Forward = Vector3.UnitZ,
        };

        // Act
        Vector3 shoulderTarget = companionFsm.ComputeFollowShoulderTarget(player);

        // Assert
        Assert.Equal(-1.2f, shoulderTarget.X, precision: 3);
        Assert.Equal(-2.0f, shoulderTarget.Z, precision: 3);
    }

    private static void RebuildGrid(SpatialHashGrid spatialGrid, List<SimEntity> entities)
    {
        spatialGrid.Clear();
        for ( int entityIndex = 0; entityIndex < entities.Count; entityIndex++ )
        {
            spatialGrid.Insert(entityIndex, entities[entityIndex].Position.X, entities[entityIndex].Position.Z);
        }
    }
}

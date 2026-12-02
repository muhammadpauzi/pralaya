using System.Numerics;
using System.Text;
using Matek.Core.Entities;
using Matek.Core.Simulation;
using Matek.Core.UI;
using Matek.Core.World;

namespace Matek.Core.Tests;

public sealed class SimulationAndEntitiesTests
{
    [Fact]
    public void Skeleton19_HasExact19Bones_AndComputesWorldMatrices()
    {
        // Arrange
        var localRotations = new Quaternion[Skeleton19.BoneCount];
        Array.Fill(localRotations, Quaternion.Identity);
        var worldBoneMatrices = new Matrix4x4[Skeleton19.BoneCount];

        // Act
        Skeleton19.ComputeWorldMatrices(Matrix4x4.Identity, BaseBodyType.Male, localRotations, worldBoneMatrices);

        // Assert
        Assert.Equal(19, Skeleton19.BoneCount);
        Assert.Equal(19, Skeleton19.BoneNames.Length);
        Assert.Equal(19, Skeleton19.ParentIndices.Length);
        Assert.Equal("Socket_Hand_R", Skeleton19.BoneNames[Skeleton19.Socket_Hand_R]);
        Assert.Equal(1.60f, worldBoneMatrices[Skeleton19.Head].Translation.Y, precision: 3);
    }

    [Fact]
    public void LocomotionAnimator_ScalesPlaybackSpeedByBaseWalkSpeed()
    {
        // Arrange
        var locomotionAnimator = new LocomotionAnimator
        {
            BaseWalkSpeed = 2.0f,
        };

        // Act
        locomotionAnimator.Update(0.016f, currentMoveSpeed: 3.0f);

        // Assert
        Assert.Equal(LocomotionClip.Walk, locomotionAnimator.CurrentClip);
        Assert.Equal(1.5f, locomotionAnimator.PlaybackSpeed, precision: 3);
    }

    [Fact]
    public void SimulationWorld_PausesCleanlyWhenIsPausedIsTrue()
    {
        // Arrange
        var simulationWorld = new SimulationWorld();
        Vector3 initialPosition = simulationWorld.Player.Position;

        // Act & Assert: paused
        simulationWorld.Update(0.5f, new Vector2(1f, 0f), isPaused: true);
        Assert.Equal(initialPosition, simulationWorld.Player.Position);
        Assert.Equal(0f, simulationWorld.ElapsedSimulationSeconds);

        // Act & Assert: unpaused
        simulationWorld.Update(0.5f, new Vector2(1f, 0f), isPaused: false);
        Assert.True(simulationWorld.Player.Position.X > initialPosition.X);
        Assert.Equal(0.5f, simulationWorld.ElapsedSimulationSeconds, precision: 3);
    }

    [Fact]
    public void TerrainChunkData_Has33x33Vertices_AndRecessedWaterBasin()
    {
        // Arrange
        var terrainChunk = new TerrainChunkData(0, 0);

        // Act
        terrainChunk.CarveWaterBasin(16, 16, 3.0f);

        // Assert
        Assert.Equal(33 * 33, terrainChunk.Heights.Length);
        Assert.Equal(TerrainConstants.WaterBedDepthY, terrainChunk.Heights[terrainChunk.GetVertexIndex(16, 16)]);
    }

    [Fact]
    public void TerminalLayout_FormatsProgressBar_AndCentersRect()
    {
        // Arrange
        var stringBuilder = new StringBuilder();

        // Act
        TerminalLayout.AppendProgressBar(stringBuilder, 0.5f, totalCells: 8);
        RectI centeredRectangle = TerminalLayout.CenterRect(1280, 720, 360, 220);

        // Assert
        Assert.Equal("[████░░░░]", stringBuilder.ToString());
        Assert.Equal(new RectI(460, 250, 360, 220), centeredRectangle);
    }

    [Fact]
    public void TerminalLayout_ComputeCoverRectangle_FillsDifferentAspectRatiosWithoutStretching()
    {
        // Arrange: 1280x718 landscape image on a tall 4:3 (800x600) and ultrawide 21:9 (2560x1080) viewport
        RectI coverTall = TerminalLayout.ComputeCoverRectangle(800, 600, 1280, 718);
        RectI coverUltrawide = TerminalLayout.ComputeCoverRectangle(2560, 1080, 1280, 718);

        // Assert: covers full viewport width & height and centers the overflow axis
        Assert.True(coverTall.Width >= 800 && coverTall.Height >= 600);
        Assert.True(coverTall.X <= 0 && coverTall.Y <= 0);
        Assert.True(coverUltrawide.Width >= 2560 && coverUltrawide.Height >= 1080);
        Assert.True(coverUltrawide.X <= 0 && coverUltrawide.Y <= 0);
    }
}

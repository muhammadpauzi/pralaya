using System.Numerics;
using Matek.Core.AI;
using Matek.Core.Entities;
using Matek.Core.Spatial;
using Matek.Core.World;

namespace Matek.Core.Simulation;

/// <summary>
/// Dunia simulasi deterministik yang sepenuhnya terpisah dari rendering MonoGame.
/// Berhenti bersih saat <c>isPaused</c> bernilai true.
/// </summary>
public sealed class SimulationWorld
{
    private readonly List<SimEntity> _entities = new(64);
    private int _nextEntityId = 1;

    public SpatialHashGrid SpatialGrid { get; } = new(cellSize: 4.0f, initialBucketCapacity: 128);
    public TerrainChunkData StartingChunk { get; } = new(0, 0);
    public ModularGrid Architecture { get; } = new();
    public CompanionFsm CompanionAi { get; } = new();

    public IReadOnlyList<SimEntity> Entities => _entities;
    public SimEntity Player { get; }
    public SimEntity Companion { get; }

    public float ElapsedSimulationSeconds { get; private set; }
    public float PlayerMoveSpeed { get; set; } = 3.4f;

    public SimulationWorld()
    {
        // Buat cekungan air awal di chunk 32x32m
        StartingChunk.CarveWaterBasin(centerX: 22, centerZ: 20, radiusMeters: 4.0f);

        // Pasang contoh dinding modular 1.0m + pintu berengsel
        Architecture.AddPiece(8, 8, ModularPieceKind.WallSolid, CardinalDirection.North);
        Architecture.AddPiece(9, 8, ModularPieceKind.WallDoorFrame, CardinalDirection.North);
        Architecture.AddPiece(10, 8, ModularPieceKind.WallSolid, CardinalDirection.North);

        Player = SpawnEntity(EntityKind.Player, new Vector3(12f, 0f, 12f), CharacterAppearance.DefaultSurvivor());
        Companion = SpawnEntity(EntityKind.Companion, new Vector3(10.8f, 0f, 10f), CharacterAppearance.DefaultCompanion());
    }

    public SimEntity SpawnEntity(EntityKind kind, Vector3 position, CharacterAppearance appearance)
    {
        var entity = new SimEntity(_nextEntityId++, kind, position, appearance);
        _entities.Add(entity);
        return entity;
    }

    /// <summary>
    /// Memajukan simulasi sebesar <paramref name="elapsedSeconds"/>.
    /// Tidak melakukan apa pun saat <paramref name="isPaused"/> bernilai true.
    /// </summary>
    public void Update(float elapsedSeconds, Vector2 playerMoveInput, bool isPaused)
    {
        if ( isPaused || elapsedSeconds <= 0f )
        {
            return;
        }

        ElapsedSimulationSeconds += elapsedSeconds;

        // 1. Perbarui gerak pemain berdasarkan input arah isometrik
        if ( playerMoveInput.LengthSquared() > 0.001f )
        {
            Vector2 moveDirection = Vector2.Normalize(playerMoveInput);
            Player.Forward = new Vector3(moveDirection.X, 0f, moveDirection.Y);
            Player.Velocity = new Vector3(moveDirection.X * PlayerMoveSpeed, 0f, moveDirection.Y * PlayerMoveSpeed);
            Player.Position += Player.Velocity * elapsedSeconds;
        }
        else
        {
            Player.Velocity = Vector3.Zero;
        }

        // 2. Bangun ulang SpatialHashGrid tanpa alokasi baru
        SpatialGrid.Clear();
        for ( int entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            SimEntity entity = _entities[entityIndex];
            if ( entity.IsAlive )
            {
                SpatialGrid.Insert(entityIndex, entity.Position.X, entity.Position.Z);
            }
        }

        // 3. Perbarui AI Companion
        CompanionAi.Update(elapsedSeconds, Companion, Player, _entities, SpatialGrid);

        // 4. Perbarui pintu modular & pose 19-bone seluruh entitas
        Architecture.UpdateDoors(elapsedSeconds);
        for ( int entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            _entities[entityIndex].UpdateAnimationAndSkeleton(elapsedSeconds);
        }
    }
}

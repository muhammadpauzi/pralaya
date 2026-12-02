using System.Numerics;

namespace Matek.Core.World;

public enum ModularPieceKind : byte
{
    WallSolid = 0,     // Lebar 1.0m x Tinggi 2.8m dengan plinth dasar 0.25m
    WallDoorFrame = 1, // Kusen statis berpasangan dengan Door_Leaf berengsel kiri
    WallWindow = 2
}

public enum CardinalDirection : byte
{
    North = 0, // 0 deg
    East = 1,  // 90 deg
    South = 2, // 180 deg
    West = 3   // 270 deg
}

public struct ModularCellPiece
{
    public int GridX;
    public int GridZ;
    public ModularPieceKind Kind;
    public CardinalDirection Facing;
    public bool IsDoorOpen;
    public float DoorOpenAngleRadians;

    public readonly Vector3 WorldOrigin =>
        new(GridX * TerrainConstants.ModularGridMeters, 0f, GridZ * TerrainConstants.ModularGridMeters);

    public readonly float FacingRadians => ( int )Facing * ( MathF.PI * 0.5f );
}

/// <summary>
/// Registri arsitektur grid modular 1.0m untuk dinding, kusen pintu, dan daun pintu berengsel.
/// </summary>
public sealed class ModularGrid
{
    private readonly List<ModularCellPiece> _pieces = new(64);
    public IReadOnlyList<ModularCellPiece> Pieces => _pieces;

    public void AddPiece(int gridX, int gridZ, ModularPieceKind kind, CardinalDirection facing)
    {
        _pieces.Add(new ModularCellPiece
        {
            GridX = gridX,
            GridZ = gridZ,
            Kind = kind,
            Facing = facing,
        });
    }

    public void ToggleDoor(int pieceIndex)
    {
        if ( ( uint )pieceIndex >= ( uint )_pieces.Count )
        {
            return;
        }

        ModularCellPiece piece = _pieces[pieceIndex];
        if ( piece.Kind != ModularPieceKind.WallDoorFrame )
        {
            return;
        }

        piece.IsDoorOpen = !piece.IsDoorOpen;
        _pieces[pieceIndex] = piece;
    }

    public void UpdateDoors(float elapsedSeconds, float angularSpeed = 5.0f)
    {
        for ( int pieceIndex = 0; pieceIndex < _pieces.Count; pieceIndex++ )
        {
            ModularCellPiece piece = _pieces[pieceIndex];
            if ( piece.Kind != ModularPieceKind.WallDoorFrame )
            {
                continue;
            }

            float targetAngle = piece.IsDoorOpen ? MathF.PI * 0.5f : 0f;
            float angleDelta = targetAngle - piece.DoorOpenAngleRadians;
            float maxStep = angularSpeed * elapsedSeconds;

            if ( MathF.Abs(angleDelta) <= maxStep )
            {
                piece.DoorOpenAngleRadians = targetAngle;
            }
            else
            {
                piece.DoorOpenAngleRadians += MathF.Sign(angleDelta) * maxStep;
            }

            _pieces[pieceIndex] = piece;
        }
    }
}

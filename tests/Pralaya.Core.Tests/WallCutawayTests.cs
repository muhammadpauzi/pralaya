using System.Numerics;
using Pralaya.Core.World;

namespace Pralaya.Core.Tests;

/**
 * Pengujian potong dinding (WallCutaway): hanya dinding yang menghalangi kamera ke pemain/area sekitarnya yang dipotong.
 * Ruangan uji 6 x 5 sel di pojok (0, 0); kamera di arah +X +Z seperti IsometricCamera (yaw 45°, pitch 42°, jarak 16 m).
 */
public class WallCutawayTests
{
    private static readonly Vector3 CameraOffset = new(8.41f, 10.71f, 8.41f);

    private static ModularGrid BuildRoom()
    {
        var grid = new ModularGrid();
        for ( var cellX = 0; cellX < 6; cellX++ )
        {
            grid.AddPiece(cellX, 0, ModularPieceKind.WallSolid, CardinalDirection.North);
            grid.AddPiece(cellX, 4, ModularPieceKind.WallSolid, CardinalDirection.South);
        }

        for ( var cellZ = 0; cellZ < 5; cellZ++ )
        {
            grid.AddPiece(0, cellZ, ModularPieceKind.WallSolid, CardinalDirection.West);
            grid.AddPiece(5, cellZ, ModularPieceKind.WallSolid, CardinalDirection.East);
        }

        return grid;
    }

    private static List<CardinalDirection> CutFacings(Vector3 player)
    {
        var pieces = BuildRoom().Pieces;
        var cut = new bool[pieces.Count];
        WallCutaway.FindCutWalls(pieces, player, player + CameraOffset, cut);
        return pieces.Where(( _, index ) => cut[index]).Select(piece => piece.Facing).ToList();
    }

    [Fact]
    public void PlayerInsideRoom_CutsOnlyCameraFacingWalls()
    {
        var facings = CutFacings(new Vector3(2.5f, 0f, 2.5f));

        Assert.Contains(CardinalDirection.South, facings);
        Assert.Contains(CardinalDirection.East, facings);
        Assert.DoesNotContain(CardinalDirection.North, facings);
        Assert.DoesNotContain(CardinalDirection.West, facings);
        // Sisi depan terpotong rata sepanjang garisnya: 6 dinding selatan + 5 dinding timur.
        Assert.Equal(6, facings.Count(facing => facing == CardinalDirection.South));
        Assert.Equal(5, facings.Count(facing => facing == CardinalDirection.East));
    }

    [Fact]
    public void PlayerBehindHouse_CutsTheWallBlockingTheView()
    {
        var facings = CutFacings(new Vector3(2.5f, 0f, -1.5f));

        Assert.Equal(6, facings.Count(facing => facing == CardinalDirection.North));
        Assert.DoesNotContain(CardinalDirection.West, facings);
    }

    [Fact]
    public void PlayerInFrontOfHouse_CutsNothing()
    {
        Assert.Empty(CutFacings(new Vector3(2.5f, 0f, 7.5f)));
    }
}

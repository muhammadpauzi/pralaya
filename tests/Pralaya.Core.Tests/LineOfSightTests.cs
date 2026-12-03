using System.Numerics;
using Pralaya.Core.World;

namespace Pralaya.Core.Tests;

/**
 * Pengujian garis pandang (LineOfSight): dinding padat menghalangi, jendela tidak, area di belakang pemain tidak terlihat
 * (kerucut 140 derajat berujung tumpul tepat di tengah badan). Ruangan uji 6 x 5 sel di pojok (0, 0); pemain di tengah menghadap +Z (selatan).
 */
public class LineOfSightTests
{
    private static LineOfSight LookFromRoomCenter(ModularPieceKind southWallAtX2)
    {
        var grid = new ModularGrid();
        for ( var cellX = 0; cellX < 6; cellX++ )
        {
            grid.AddPiece(cellX, 0, ModularPieceKind.WallSolid, CardinalDirection.North);
            grid.AddPiece(cellX, 4, cellX == 2 ? southWallAtX2 : ModularPieceKind.WallSolid, CardinalDirection.South);
        }

        for ( var cellZ = 0; cellZ < 5; cellZ++ )
        {
            grid.AddPiece(0, cellZ, ModularPieceKind.WallSolid, CardinalDirection.West);
            grid.AddPiece(5, cellZ, ModularPieceKind.WallSolid, CardinalDirection.East);
        }

        var sight = new LineOfSight();
        sight.Update(grid.Pieces, new Vector2(2.5f, 2.5f), Vector2.UnitY, 1f);
        return sight;
    }

    [Fact]
    public void SolidWall_HidesWhatIsBehindIt()
    {
        var sight = LookFromRoomCenter(ModularPieceKind.WallSolid);

        Assert.True(sight.CanSee(new Vector2(2.5f, 4.5f)));
        // Permukaan dalam dinding selatan sendiri masih terlihat, halaman di baliknya tidak.
        Assert.True(sight.CanSee(new Vector2(2.5f, 4.9f)));
        Assert.False(sight.CanSee(new Vector2(2.5f, 7f)));
    }

    [Fact]
    public void Window_LetsThePlayerSeeOutside()
    {
        Assert.True(LookFromRoomCenter(ModularPieceKind.WallWindow).CanSee(new Vector2(2.5f, 7f)));
    }

    [Fact]
    public void ConeStartsAtTheBody_AndHidesWhatIsBehind()
    {
        var sight = LookFromRoomCenter(ModularPieceKind.WallSolid);

        // Tepat di depan kaki terlihat, tepat di belakang kaki tidak (tidak ada lingkaran terang di sekitar badan).
        Assert.True(sight.CanSee(new Vector2(2.5f, 2.9f)));
        Assert.False(sight.CanSee(new Vector2(2.5f, 2.3f)));
        Assert.False(sight.CanSee(new Vector2(2.5f, 1.5f)));
        // Tepat di samping (90 derajat dari arah hadap): di luar kerucut 140 derajat.
        Assert.False(sight.CanSee(new Vector2(4.5f, 2.5f)));
    }
}

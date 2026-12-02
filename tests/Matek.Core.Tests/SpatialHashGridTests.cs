using Matek.Core.Spatial;

namespace Matek.Core.Tests;

public sealed class SpatialHashGridTests
{
    [Fact]
    public void QueryAABB_FindsEntitiesInNearbyCells_AndReusesBuffer()
    {
        // Arrange
        var spatialGrid = new SpatialHashGrid(cellSize: 4.0f);
        spatialGrid.Insert(0, 1.0f, 1.0f);
        spatialGrid.Insert(1, 5.0f, 1.0f);
        spatialGrid.Insert(2, 50.0f, 50.0f);

        var queryResults = new List<int>(8);

        // Act
        spatialGrid.QueryAABB(2.0f, 1.0f, 4.0f, queryResults);

        // Assert
        Assert.Contains(0, queryResults);
        Assert.Contains(1, queryResults);
        Assert.DoesNotContain(2, queryResults);

        // Act: clear and query again reusing the same list buffer
        spatialGrid.Clear();
        spatialGrid.QueryAABB(2.0f, 1.0f, 4.0f, queryResults);

        // Assert
        Assert.Empty(queryResults);
    }
}

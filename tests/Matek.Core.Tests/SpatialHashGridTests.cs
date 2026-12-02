using Matek.Core.Spatial;

namespace Matek.Core.Tests;

/// <summary>
/// Unit test untuk <c>SpatialHashGrid</c>: struktur data "broad phase" yang membagi dunia
/// menjadi sel-sel persegi (bucket) agar pencarian entitas terdekat tidak perlu mengecek semua entitas.
/// Kelas ini murni logika di Matek.Core (tanpa MonoGame/GPU), jadi bisa dites cepat di CI tanpa layar.
/// </summary>
public sealed class SpatialHashGridTests
{
    // [Fact] = test tunggal tanpa parameter; xUnit menjalankannya tepat satu kali.
    /// <summary>
    /// Memastikan QueryAABB menemukan entitas di sel sekitar, mengabaikan entitas jauh,
    /// dan memakai ulang (reuse) List hasil tanpa alokasi baru (aturan zero-allocation di hot loop).
    /// </summary>
    [Fact]
    public void QueryAABB_FindsEntitiesInNearbyCells_AndReusesBuffer()
    {
        // Arrange: siapkan grid dengan sel 4x4 meter dan tiga entitas di posisi berbeda.
        var spatialGrid = new SpatialHashGrid(cellSize: 4.0f);
        // Entitas 0 di (1, 1) -> sel (0, 0): dekat titik query.
        spatialGrid.Insert(0, 1.0f, 1.0f);
        // Entitas 1 di (5, 1) -> sel (1, 0): sel tetangga, harus ikut terdeteksi.
        spatialGrid.Insert(1, 5.0f, 1.0f);
        // Entitas 2 di (50, 50) -> sel (12, 12): sangat jauh, tidak boleh ikut.
        spatialGrid.Insert(2, 50.0f, 50.0f);

        // Buffer hasil dialokasikan SEKALI di luar loop (kapasitas awal 8) lalu dipakai ulang.
        var queryResults = new List<int>(8);

        // Act: cari dalam kotak AABB berpusat (x=2, z=1) dengan radius 4 -> x dari -2 s/d 6.
        // Rentang itu menyentuh sel X -1, 0, dan 1, jadi entitas 0 dan 1 masuk.
        spatialGrid.QueryAABB(2.0f, 1.0f, 4.0f, queryResults);

        // Assert: Assert.Contains lolos jika item ada di koleksi (urutan tidak penting).
        Assert.Contains(0, queryResults);
        Assert.Contains(1, queryResults);
        // Assert.DoesNotContain menjaga agar grid tidak bocor mengembalikan entitas dari sel jauh.
        Assert.DoesNotContain(2, queryResults);

        // Act: clear and query again reusing the same list buffer
        // Clear() mengosongkan semua sel (dipanggil tiap frame sebelum Insert ulang).
        spatialGrid.Clear();
        // Query kedua memakai List yang SAMA; QueryAABB wajib mengosongkan buffer dulu.
        spatialGrid.QueryAABB(2.0f, 1.0f, 4.0f, queryResults);

        // Assert: Assert.Empty membuktikan sisa hasil query pertama tidak tertinggal di buffer.
        Assert.Empty(queryResults);
    }
}

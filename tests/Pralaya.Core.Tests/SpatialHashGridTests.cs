using Pralaya.Core.Spatial;

namespace Pralaya.Core.Tests;

/**
 * Pengujian untuk SpatialHashGrid, yaitu sistem pembagi peta menjadi petak-petak persegi
 * agar game bisa mencari objek terdekat dengan cepat (menghindari pengecekan satu-per-satu O(N^2)
 * terhadap seluruh objek di dunia saat entitas bertambah banyak).
 * Karena murni logika matematika, kelas ini bisa diuji seketika tanpa layar atau GPU.
 *
 * Kenapa dipisah: Dipisah dari CollisionTests agar struktur data partisi spasial (Insert, QueryAABB, Clear)
 * teruji terisolasi dari aturan fisika tabrakan.
 * Konteks: Dipanggil setiap frame oleh SimulationWorld sebelum pengecekan interaksi/tabrakan entitas
 * dengan buffer hasil yang dialokasikan sekali di awal (zero-allocation hot loop).
 */
public sealed class SpatialHashGridTests
{
    /**
     * Memastikan QueryAABB menemukan objek di petak sekitar, mengabaikan objek yang jauh,
     * dan memakai ulang daftar hasil (List) tanpa memesan memori baru agar performa game tetap lancar.
     */
    [Fact]
    public void QueryAABB_FindsEntitiesInNearbyCells_AndReusesBuffer()
    {
        // Siapkan grid dengan ukuran tiap petak 4x4 meter, lalu masukkan tiga objek di posisi berbeda.
        var spatialGrid = new SpatialHashGrid(cellSize: 4.0f);
        // Objek 0 di (1, 1) -> masuk petak (0, 0), dekat dengan area pencarian.
        spatialGrid.Insert(0, 1.0f, 1.0f);
        // Objek 1 di (5, 1) -> masuk petak (1, 0), petak tetangga yang harus ikut ditemukan.
        spatialGrid.Insert(1, 5.0f, 1.0f);
        // Objek 2 di (50, 50) -> masuk petak (12, 12), sangat jauh sehingga tidak boleh ikut.
        spatialGrid.Insert(2, 50.0f, 50.0f);

        // Siapkan penampung hasil sekali saja (kapasitas awal 8) untuk dipakai berulang kali.
        var queryResults = new List<int>(8);

        /**
         * Cari objek di dalam kotak yang berpusat di (x=2, z=1) dengan radius 4 meter (x dari -2 sampai 6).
         * Rentang ini menyentuh petak X bernomor -1, 0, dan 1 sehingga objek 0 dan 1 harus masuk hasil.
         */
        spatialGrid.QueryAABB(2.0f, 1.0f, 4.0f, queryResults);

        // Pastikan objek 0 dan 1 ditemukan di dalam daftar hasil.
        Assert.Contains(0, queryResults);
        Assert.Contains(1, queryResults);
        // Pastikan objek 2 yang jauh tidak ikut terbawa ke hasil pencarian.
        Assert.DoesNotContain(2, queryResults);

        // Kosongkan semua petak grid (biasanya dilakukan setiap frame sebelum mengisi ulang posisi objek).
        spatialGrid.Clear();
        // Cari lagi memakai List yang sama; fungsi QueryAABB wajib mengosongkan daftar lama lebih dulu.
        spatialGrid.QueryAABB(2.0f, 1.0f, 4.0f, queryResults);

        // Daftar hasil harus benar-benar kosong, membuktikan sisa pencarian pertama tidak tertinggal.
        Assert.Empty(queryResults);
    }
}

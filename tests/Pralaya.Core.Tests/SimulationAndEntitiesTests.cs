using System.Numerics;
using Pralaya.Core.Entities;
using Pralaya.Core.Simulation;
using Pralaya.Core.World;

namespace Pralaya.Core.Tests;

/**
 * Kumpulan pengujian untuk logika inti Pralaya.Core: kerangka karakter 19 tulang, animator gerak,
 * SimulationWorld, dan data medan (terrain). Semua memakai System.Numerics
 * sehingga pengujian berjalan cepat di latar belakang tanpa perlu GPU, jendela game, atau aset grafis.
 *
 * Kenapa dipisah: Menjadi suite pondasi inti yang terpisah dari SurvivalTests (item/crafting),
 * CollisionTests (resolusi tumbukan detail), dan TimeOfDayTests (siklus siang-malam).
 * Konteks: Skeleton19 dan LocomotionAnimator dipakai saat merender karakter 3D, sedangkan SimulationWorld
 * dan TerrainChunkData menjadi inti loop simulasi dan pembangun mesh tanah.
 */
public sealed class SimulationAndEntitiesTests
{
    /**
     * Memastikan Skeleton19 benar-benar memiliki 19 tulang dengan daftar nama dan induk yang konsisten,
     * serta hitungan matriks dunia menempatkan kepala karakter Male pada ketinggian yang tepat (1.60 meter).
     */
    [Fact]
    public void Skeleton19_HasExact19Bones_AndComputesWorldMatrices()
    {
        // Siapkan pose dasar: semua rotasi tulang disetel netral (tanpa putaran).
        var localRotations = new Quaternion[Skeleton19.BoneCount];
        Array.Fill(localRotations, Quaternion.Identity);
        // Penampung hasil disiapkan oleh pemanggil agar fungsi tidak memesan memori baru sendiri.
        var worldBoneMatrices = new Matrix4x4[Skeleton19.BoneCount];

        // Hitung posisi dunia semua tulang untuk tubuh Male yang berdiri di titik pusat (0, 0, 0).
        Skeleton19.ComputeWorldMatrices(Matrix4x4.Identity, BaseBodyType.Male, localRotations, worldBoneMatrices);

        // Jumlah tulang dan panjang semua tabel harus tepat 19 agar indeks tidak pernah meleset.
        Assert.Equal(19, Skeleton19.BoneCount);
        Assert.Equal(19, Skeleton19.BoneNames.Length);
        Assert.Equal(19, Skeleton19.ParentIndices.Length);
        // Pastikan indeks Socket_Hand_R benar-benar menunjuk ke tulang tempat menempel senjata di tangan kanan.
        Assert.Equal("Socket_Hand_R", Skeleton19.BoneNames[Skeleton19.Socket_Hand_R]);
        // Tinggi posisi kepala harus 1.60 m (dibulatkan 3 angka di belakang koma karena perkalian matriks desimal).
        Assert.Equal(1.60f, worldBoneMatrices[Skeleton19.Head].Translation.Y, precision: 3);
    }

    /**
     * Memastikan kecepatan putar animasi disesuaikan dengan kecepatan gerak karakter
     * agar kaki tidak terlihat meluncur di tanah (PlaybackSpeed = currentMoveSpeed / BaseWalkSpeed),
     * serta memilih animasi jalan (Walk) saat karakter berjalan.
     */
    [Fact]
    public void LocomotionAnimator_ScalesPlaybackSpeedByBaseWalkSpeed()
    {
        // Animasi jalan dibuat untuk kecepatan dasar 2 meter per detik.
        var locomotionAnimator = new LocomotionAnimator
        {
            BaseWalkSpeed = 2.0f,
        };

        // Majukan satu frame (~0.016 detik) saat karakter bergerak dengan kecepatan 3 meter per detik.
        locomotionAnimator.Update(0.016f, currentMoveSpeed: 3.0f);

        // Animasi yang aktif harus berupa Walk.
        Assert.Equal(LocomotionClip.Walk, locomotionAnimator.CurrentClip);
        // Karena bergerak 3 m/s dari dasar 2 m/s, kecepatan animasi harus menjadi 1.5 kali lebih cepat.
        Assert.Equal(1.5f, locomotionAnimator.PlaybackSpeed, precision: 3);
    }

    /**
     * Memastikan SimulationWorld berhenti total saat isPaused bernilai true (posisi dan waktu simulasi diam),
     * lalu berjalan normal kembali saat isPaused bernilai false. Ini menjaga simulasi tetap patuh pada status jeda.
     */
    [Fact]
    public void SimulationWorld_PausesCleanlyWhenIsPausedIsTrue()
    {
        // Buat dunia simulasi baru dan salin posisi awal pemain sebagai pembanding.
        var simulationWorld = new SimulationWorld();
        // Vector3 bertipe nilai, jadi nilainya disalin langsung dan tidak ikut berubah saat pemain bergerak.
        var initialPosition = simulationWorld.Player.Position;

        // Coba beri input gerak ke kanan (+X) selama 0.5 detik dalam keadaan jeda (pause).
        simulationWorld.Update(0.5f, new Vector2(1f, 0f), isPaused: true);
        // Posisi pemain harus tetap sama persis karena simulasi sedang dijeda.
        Assert.Equal(initialPosition, simulationWorld.Player.Position);
        // Jam simulasi juga tidak boleh bertambah selama jeda.
        Assert.Equal(0f, simulationWorld.ElapsedSimulationSeconds);

        // Sekarang jalankan lagi dengan input yang sama, tetapi tanpa jeda (isPaused: false).
        simulationWorld.Update(0.5f, new Vector2(1f, 0f), isPaused: false);
        // Pastikan pemain benar-benar bergeser ke kanan (koordinat X bertambah).
        Assert.True(simulationWorld.Player.Position.X > initialPosition.X);
        // Jam simulasi harus bertambah tepat sebesar 0.5 detik.
        Assert.Equal(0.5f, simulationWorld.ElapsedSimulationSeconds, precision: 3);
    }

    /**
     * Memastikan satu potongan tanah (chunk) memiliki grid 33x33 titik sudut untuk 32x32 kotak tanah.
     * Kenapa 33, bukan 32? Karena 32 petak membutuhkan 33 titik sudut (titik ke-33 berhimpitan dengan
     * titik ke-0 chunk tetangga agar permukaan tanah tersambung mulus tanpa celah).
     */
    [Fact]
    public void TerrainChunkData_Has33x33Vertices()
    {
        var terrainChunk = new TerrainChunkData(0, 0);

        Assert.Equal(33 * 33, terrainChunk.Heights.Length);
        Assert.Equal(33 * 33, terrainChunk.Weights.Length);
    }
}

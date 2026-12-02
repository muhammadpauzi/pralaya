using System.Numerics;
using System.Text;
using Matek.Core.Entities;
using Matek.Core.Simulation;
using Matek.Core.UI;
using Matek.Core.World;

namespace Matek.Core.Tests;

/**
 * Kumpulan pengujian untuk logika inti Matek.Core: kerangka karakter 19 tulang, animator gerak,
 * SimulationWorld, data medan (terrain), dan tata letak terminal. Semua memakai System.Numerics
 * sehingga pengujian berjalan cepat di latar belakang tanpa perlu GPU, jendela game, atau aset grafis.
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
        Vector3 initialPosition = simulationWorld.Player.Position;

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
     * Memastikan satu potongan tanah (chunk) memiliki grid 33x33 titik sudut (32x32 kotak tanah,
     * di mana titik tepi dibagi bersama chunk tetangga) dan CarveWaterBasin menurunkan titik pusat ke dasar air.
     */
    [Fact]
    public void TerrainChunkData_Has33x33Vertices_AndRecessedWaterBasin()
    {
        // Buat satu potongan data tanah (chunk) di koordinat (0, 0).
        var terrainChunk = new TerrainChunkData(0, 0);

        // Gali cekungan kolam di titik tengah (16, 16) dengan jari-jari 3 satuan.
        terrainChunk.CarveWaterBasin(16, 16, 3.0f);

        // Total titik ketinggian harus 33 * 33 = 1089 titik yang disimpan dalam satu daftar memanjang.
        Assert.Equal(33 * 33, terrainChunk.Heights.Length);
        // Titik pusat kolam harus turun tepat ke kedalaman dasar air (WaterBedDepthY).
        Assert.Equal(TerrainConstants.WaterBedDepthY, terrainChunk.Heights[terrainChunk.GetVertexIndex(16, 16)]);
    }

    /**
     * Memastikan fungsi bantu TerminalLayout membentuk batang progres ASCII dengan jumlah kotak terisi
     * yang tepat, serta menghitung posisi kotak agar berada tepat di tengah layar.
     */
    [Fact]
    public void TerminalLayout_FormatsProgressBar_AndCentersRect()
    {
        // Siapkan penampung teks StringBuilder (di dalam game, penampung ini dipakai ulang tiap frame).
        var stringBuilder = new StringBuilder();

        // Buat batang progres 50% sepanjang 8 sel, lalu hitung posisi kotak 360x220 di layar 1280x720.
        TerminalLayout.AppendProgressBar(stringBuilder, 0.5f, totalCells: 8);
        RectI centeredRectangle = TerminalLayout.CenterRect(1280, 720, 360, 220);

        // 50% dari 8 sel berarti 4 blok penuh (█) dan 4 blok kosong (░) di dalam kurung siku.
        Assert.Equal("[████░░░░]", stringBuilder.ToString());
        // Posisi tengah: X = (1280 - 360) / 2 = 460, Y = (720 - 220) / 2 = 250.
        Assert.Equal(new RectI(460, 250, 360, 220), centeredRectangle);
    }

    /**
     * Memastikan ComputeCoverRectangle menskalakan gambar secara proporsional sampai menutupi
     * seluruh layar (tanpa garis hitam kosong dan tanpa gambar gepeng), dengan bagian berlebih terpotong rata.
     */
    [Fact]
    public void TerminalLayout_ComputeCoverRectangle_FillsDifferentAspectRatiosWithoutStretching()
    {
        /**
         * Uji gambar 1280x718 pada dua ukuran layar ekstrem:
         * layar 4:3 (800x600) yang lebih tinggi sehingga melebar di sumbu X,
         * dan layar ultrawide 21:9 (2560x1080) yang lebih lebar sehingga berlebih di sumbu Y.
         */
        RectI coverTall = TerminalLayout.ComputeCoverRectangle(800, 600, 1280, 718);
        RectI coverUltrawide = TerminalLayout.ComputeCoverRectangle(2560, 1080, 1280, 718);

        // Ukuran hasil harus minimal sebesar layar agar tidak ada bagian layar yang kosong.
        Assert.True(coverTall.Width >= 800 && coverTall.Height >= 600);
        // Koordinat X dan Y bernilai 0 atau negatif artinya bagian gambar yang berlebih dibagi rata di kedua sisi.
        Assert.True(coverTall.X <= 0 && coverTall.Y <= 0);
        Assert.True(coverUltrawide.Width >= 2560 && coverUltrawide.Height >= 1080);
        Assert.True(coverUltrawide.X <= 0 && coverUltrawide.Y <= 0);
    }
}

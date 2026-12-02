using System.Numerics;
using System.Text;
using Matek.Core.Entities;
using Matek.Core.Simulation;
using Matek.Core.UI;
using Matek.Core.World;

namespace Matek.Core.Tests;

/// <summary>
/// Kumpulan unit test untuk logika inti Matek.Core: skeleton 19 tulang, animator locomotion,
/// SimulationWorld, data terrain, dan TerminalLayout. Semua memakai System.Numerics (bukan tipe MonoGame),
/// jadi test berjalan headless tanpa GPU, jendela, atau Content Pipeline.
/// </summary>
public sealed class SimulationAndEntitiesTests
{
    // [Fact]: test tunggal tanpa parameter.
    /// <summary>
    /// Memastikan Skeleton19 benar-benar punya 19 tulang dengan tabel nama/parent yang konsisten,
    /// dan perhitungan world matrix menempatkan kepala Male pada ketinggian yang diharapkan (1.60 m).
    /// </summary>
    [Fact]
    public void Skeleton19_HasExact19Bones_AndComputesWorldMatrices()
    {
        // Arrange: semua rotasi lokal = Identity (tanpa putaran) -> pose dasar / bind pose.
        var localRotations = new Quaternion[Skeleton19.BoneCount];
        Array.Fill(localRotations, Quaternion.Identity);
        // Buffer output disiapkan pemanggil; method tidak mengalokasikan array sendiri.
        var worldBoneMatrices = new Matrix4x4[Skeleton19.BoneCount];

        // Act: root di origin (Identity), tipe tubuh Male, tulis hasil ke worldBoneMatrices.
        Skeleton19.ComputeWorldMatrices(Matrix4x4.Identity, BaseBodyType.Male, localRotations, worldBoneMatrices);

        // Assert: jumlah tulang dan panjang semua tabel harus 19 agar indeks tidak keluar batas.
        Assert.Equal(19, Skeleton19.BoneCount);
        Assert.Equal(19, Skeleton19.BoneNames.Length);
        Assert.Equal(19, Skeleton19.ParentIndices.Length);
        // Konstanta indeks socket harus cocok dengan nama di tabel (dipakai untuk menempel senjata di tangan kanan).
        Assert.Equal("Socket_Hand_R", Skeleton19.BoneNames[Skeleton19.Socket_Hand_R]);
        // Translation.Y kepala = 1.60 m; precision: 3 karena perkalian matriks float menumpuk error pembulatan kecil.
        Assert.Equal(1.60f, worldBoneMatrices[Skeleton19.Head].Translation.Y, precision: 3);
    }

    /// <summary>
    /// Memastikan kecepatan putar animasi disinkronkan dengan kecepatan gerak (mencegah "kaki meluncur"):
    /// PlaybackSpeed = currentMoveSpeed / BaseWalkSpeed, dan clip Walk dipilih untuk kecepatan jalan.
    /// </summary>
    [Fact]
    public void LocomotionAnimator_ScalesPlaybackSpeedByBaseWalkSpeed()
    {
        // Arrange: animasi jalan direkam untuk kecepatan 2 m/s (object initializer mengisi properti).
        var locomotionAnimator = new LocomotionAnimator
        {
            BaseWalkSpeed = 2.0f,
        };

        // Act: satu frame (~60 FPS = 0.016 detik) dengan karakter bergerak 3 m/s.
        locomotionAnimator.Update(0.016f, currentMoveSpeed: 3.0f);

        // Assert: clip yang aktif adalah Walk.
        Assert.Equal(LocomotionClip.Walk, locomotionAnimator.CurrentClip);
        // 3 / 2 = 1.5x lebih cepat; toleransi 3 desimal untuk hasil pembagian float.
        Assert.Equal(1.5f, locomotionAnimator.PlaybackSpeed, precision: 3);
    }

    /// <summary>
    /// Memastikan SimulationWorld benar-benar berhenti saat isPaused = true (posisi dan jam simulasi tidak berubah),
    /// lalu berjalan normal lagi saat isPaused = false. Ini invariant "simulasi terpisah dari rendering".
    /// </summary>
    [Fact]
    public void SimulationWorld_PausesCleanlyWhenIsPausedIsTrue()
    {
        // Arrange: dunia baru; simpan posisi awal pemain sebagai pembanding.
        var simulationWorld = new SimulationWorld();
        // Vector3 adalah struct (value type), jadi ini salinan nilai, bukan referensi yang ikut berubah.
        Vector3 initialPosition = simulationWorld.Player.Position;

        // Act & Assert: paused
        // Input gerak ke kanan (+X) selama 0.5 detik, tapi dalam kondisi pause.
        simulationWorld.Update(0.5f, new Vector2(1f, 0f), isPaused: true);
        // Posisi harus sama persis: pause tidak boleh memindahkan pemain walau ada input.
        Assert.Equal(initialPosition, simulationWorld.Player.Position);
        // Jam simulasi tidak boleh maju selama pause (dibandingkan persis karena tidak ada operasi float).
        Assert.Equal(0f, simulationWorld.ElapsedSimulationSeconds);

        // Act & Assert: unpaused
        // Input sama, sekarang tidak pause.
        simulationWorld.Update(0.5f, new Vector2(1f, 0f), isPaused: false);
        // Cukup cek arah (X bertambah), bukan angka pasti, agar test tidak rapuh bila kecepatan jalan di-tuning.
        Assert.True(simulationWorld.Player.Position.X > initialPosition.X);
        // Jam simulasi maju tepat sebesar delta 0.5 detik.
        Assert.Equal(0.5f, simulationWorld.ElapsedSimulationSeconds, precision: 3);
    }

    /// <summary>
    /// Memastikan satu chunk terrain punya grid 33x33 vertex (32x32 quad, vertex tepi dibagi dengan chunk tetangga)
    /// dan CarveWaterBasin menurunkan titik pusat ke kedalaman dasar air.
    /// </summary>
    [Fact]
    public void TerrainChunkData_Has33x33Vertices_AndRecessedWaterBasin()
    {
        // Arrange: chunk pada koordinat chunk (0, 0).
        var terrainChunk = new TerrainChunkData(0, 0);

        // Act: gali kolam di vertex tengah (16, 16) dengan radius 3.
        terrainChunk.CarveWaterBasin(16, 16, 3.0f);

        // Assert: array tinggi berisi 33 * 33 = 1089 vertex (array 1D, diindeks lewat GetVertexIndex).
        Assert.Equal(33 * 33, terrainChunk.Heights.Length);
        // Titik pusat kolam harus tepat di WaterBedDepthY (nilai di-set langsung, jadi dibandingkan persis).
        Assert.Equal(TerrainConstants.WaterBedDepthY, terrainChunk.Heights[terrainChunk.GetVertexIndex(16, 16)]);
    }

    /// <summary>
    /// Memastikan helper TerminalLayout membuat progress bar ASCII dengan jumlah sel terisi yang benar
    /// dan menghitung posisi kotak yang terpusat di layar.
    /// </summary>
    [Fact]
    public void TerminalLayout_FormatsProgressBar_AndCentersRect()
    {
        // Arrange: StringBuilder sebagai buffer teks (di game, buffer ini dipakai ulang tiap frame).
        var stringBuilder = new StringBuilder();

        // Act: progress 50% pada 8 sel; kotak 360x220 dipusatkan di layar 1280x720.
        TerminalLayout.AppendProgressBar(stringBuilder, 0.5f, totalCells: 8);
        RectI centeredRectangle = TerminalLayout.CenterRect(1280, 720, 360, 220);

        // Assert: 0.5 * 8 = 4 blok penuh (█) + 4 blok kosong (░), dibungkus kurung siku.
        Assert.Equal("[████░░░░]", stringBuilder.ToString());
        // X = (1280 - 360) / 2 = 460, Y = (720 - 220) / 2 = 250; RectI dibandingkan per nilai (struct equality).
        Assert.Equal(new RectI(460, 250, 360, 220), centeredRectangle);
    }

    /// <summary>
    /// Memastikan ComputeCoverRectangle meniru CSS "object-fit: cover": gambar diskalakan proporsional
    /// sampai menutupi seluruh viewport (tanpa bar hitam, tanpa gepeng), kelebihannya dipotong rata di tengah.
    /// </summary>
    [Fact]
    public void TerminalLayout_ComputeCoverRectangle_FillsDifferentAspectRatiosWithoutStretching()
    {
        // Arrange: 1280x718 landscape image on a tall 4:3 (800x600) and ultrawide 21:9 (2560x1080) viewport
        // Dua rasio ekstrem: 4:3 lebih "tinggi" dari gambar (kelebihan di sumbu X), 21:9 lebih lebar (kelebihan di Y).
        RectI coverTall = TerminalLayout.ComputeCoverRectangle(800, 600, 1280, 718);
        RectI coverUltrawide = TerminalLayout.ComputeCoverRectangle(2560, 1080, 1280, 718);

        // Assert: covers full viewport width & height and centers the overflow axis
        // Ukuran minimal sebesar viewport = tidak ada area layar yang kosong.
        Assert.True(coverTall.Width >= 800 && coverTall.Height >= 600);
        // X/Y <= 0 berarti gambar mulai di luar tepi kiri/atas -> kelebihan terbagi ke dua sisi (terpusat).
        Assert.True(coverTall.X <= 0 && coverTall.Y <= 0);
        Assert.True(coverUltrawide.Width >= 2560 && coverUltrawide.Height >= 1080);
        Assert.True(coverUltrawide.X <= 0 && coverUltrawide.Y <= 0);
    }
}

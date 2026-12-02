using Matek.Core.UI;

namespace Matek.Core.Tests;

/// <summary>
/// Unit test untuk <c>SplashScreenState</c>: timeline splash (fade-in, hold, fade-out) berbasis waktu.
/// Waktu disuntikkan lewat parameter <c>Update(deltaSeconds)</c>, bukan dibaca dari jam sistem,
/// sehingga test deterministik, instan, dan tidak butuh GPU untuk menggambar apa pun.
/// </summary>
public sealed class SplashScreenStateTests
{
    // [Fact]: satu skenario tetap yang menelusuri seluruh timeline secara berurutan.
    /// <summary>
    /// Memastikan Alpha naik saat fade-in, penuh saat hold, turun saat fade-out,
    /// lalu 0 dengan IsFinished = true setelah total durasi terlewati.
    /// </summary>
    [Fact]
    public void Update_FadesInHoldsFadesOut_AndFinishes()
    {
        // Arrange: timeline total 2 detik = fade-in 0.5 + hold 1.0 + fade-out 0.5.
        var splashState = new SplashScreenState(fadeInSeconds: 0.5f, holdSeconds: 1.0f, fadeOutSeconds: 0.5f);

        // Act & Assert: fade-in
        // Waktu total 0.25 detik = setengah fade-in -> Alpha 0.5 (interpolasi linear).
        splashState.Update(0.25f);
        // precision: 3 = bandingkan setelah dibulatkan 3 desimal; float tidak selalu persis (0.1f + 0.2f != 0.3f).
        Assert.Equal(0.5f, splashState.Alpha, precision: 3);
        Assert.False(splashState.IsFinished);

        // Act & Assert: hold
        // Waktu total 0.75 detik -> sudah masuk fase hold, Alpha harus tepat penuh (1.0).
        splashState.Update(0.50f);
        Assert.Equal(1.0f, splashState.Alpha, precision: 3);
        Assert.False(splashState.IsFinished);

        // Act & Assert: fade-out
        // Waktu total 1.75 detik -> 0.25 detik ke dalam fade-out 0.5 detik -> Alpha turun ke 0.5.
        splashState.Update(1.00f);
        Assert.Equal(0.5f, splashState.Alpha, precision: 3);
        Assert.False(splashState.IsFinished);

        // Act & Assert: finished
        // Waktu total 2.05 detik melewati akhir timeline -> Alpha dijepit (clamp) ke 0, bukan negatif.
        splashState.Update(0.30f);
        Assert.Equal(0.0f, splashState.Alpha, precision: 3);
        Assert.True(splashState.IsFinished);
    }

    /// <summary>
    /// Memastikan Skip (pemain menekan tombol) langsung mengakhiri splash di frame itu juga,
    /// tanpa menunggu timeline, dan Alpha langsung 0 agar tidak ada sisa gambar yang berkedip.
    /// </summary>
    [Fact]
    public void Skip_ImmediatelyFinishesSplash()
    {
        // Arrange: konstruktor default memakai durasi bawaan.
        var splashState = new SplashScreenState();

        // Act: lewati splash tanpa memanggil Update sekali pun.
        splashState.Skip();

        // Assert: Assert.True gagal bila nilai false; Alpha dibandingkan persis karena 0 di-set langsung, bukan hasil hitungan.
        Assert.True(splashState.IsFinished);
        Assert.Equal(0f, splashState.Alpha);
    }
}

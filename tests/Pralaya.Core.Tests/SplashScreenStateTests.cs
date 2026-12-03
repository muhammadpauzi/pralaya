using Pralaya.Core.UI;

namespace Pralaya.Core.Tests;

/**
 * Pengujian untuk SplashScreenState yang mengatur alur waktu layar pembuka
 * (muncul perlahan, bertahan sejenak, lalu memudar). Karena waktu diberikan lewat
 * parameter Update, pengujian berjalan instan tanpa menunggu waktu nyata atau memakai GPU.
 *
 * Kenapa dipisah: Terpisah dari MainMenuStateTests karena layar pembuka hanya mengatur timer animasi Alpha,
 * bukan daftar pilihan menu.
 * Konteks: Dipanggil oleh SplashScreen.Update setiap frame di awal peluncuran game sebelum berpindah ke MainMenu.
 */
public sealed class SplashScreenStateTests
{
    /**
     * Memastikan tingkat kecerahan (Alpha) naik saat muncul, penuh saat bertahan,
     * turun saat memudar, lalu menjadi 0 dengan status selesai setelah seluruh durasi lewat.
     */
    [Fact]
    public void Update_FadesInHoldsFadesOut_AndFinishes()
    {
        // Atur durasi total 2 detik: 0.5 detik muncul, 1.0 detik diam, dan 0.5 detik memudar.
        var splashState = new SplashScreenState(fadeInSeconds: 0.5f, holdSeconds: 1.0f, fadeOutSeconds: 0.5f);

        /**
         * Uji fase muncul perlahan: di detik 0.25 (setengah dari 0.5 detik),
         * kecerahan harus berada di tengah-tengah yaitu 0.5 dan layar belum selesai.
         * Nilai dibandingkan sampai 3 angka di belakang koma untuk menghindari selisih kecil hitungan desimal.
         */
        splashState.Update(0.25f);
        Assert.Equal(0.5f, splashState.Alpha, precision: 3);
        Assert.False(splashState.IsFinished);

        // Uji fase diam: tambah 0.50 detik (total 0.75 detik), kecerahan harus penuh (1.0).
        splashState.Update(0.50f);
        Assert.Equal(1.0f, splashState.Alpha, precision: 3);
        Assert.False(splashState.IsFinished);

        // Uji fase memudar: tambah 1.00 detik (total 1.75 detik), kecerahan turun kembali ke 0.5.
        splashState.Update(1.00f);
        Assert.Equal(0.5f, splashState.Alpha, precision: 3);
        Assert.False(splashState.IsFinished);

        // Uji selesai: tambah 0.30 detik (total 2.05 detik), kecerahan dibatasi tepat 0 dan status selesai aktif.
        splashState.Update(0.30f);
        Assert.Equal(0.0f, splashState.Alpha, precision: 3);
        Assert.True(splashState.IsFinished);
    }

    /**
     * Memastikan fungsi Skip (saat pemain menekan tombol untuk melewati pembukaan)
     * langsung menyelesaikan layar seketika dan membuat kecerahan 0 agar gambar tidak berkedip.
     */
    [Fact]
    public void Skip_ImmediatelyFinishesSplash()
    {
        // Buat state layar pembuka dengan durasi bawaan.
        var splashState = new SplashScreenState();

        // Langsung lewati layar pembuka tanpa memajukan waktu sedikit pun.
        splashState.Skip();

        // Status harus langsung selesai dan kecerahan tepat 0.
        Assert.True(splashState.IsFinished);
        Assert.Equal(0f, splashState.Alpha);
    }
}

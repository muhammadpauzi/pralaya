using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Media;
using Pralaya.Core.Settings;

namespace Pralaya.Engine.Settings;

/**
 * Menerapkan GameSettings (data murni dari Core) ke MonoGame: mode layar, resolusi, VSync, batas FPS, dan volume.
 * Dipisah dari GameSettings di Pralaya.Core karena Core tidak boleh bergantung pada MonoGame (GraphicsDeviceManager,
 * SoundEffect, MediaPlayer), sehingga data pengaturan tetap bisa diuji tanpa jendela grafis.
 * Dibuat "static class" karena kelas ini hanya berfungsi sebagai jembatan penerjemah tanpa menyimpan state sendiri.
 * Pengaturan kontrol (zoom, area mati stik) tidak perlu diterapkan di sini karena dibaca langsung tiap frame.
 */
public static class GameSettingsApplier
{
    /**
     * Menerapkan pengaturan grafis ke jendela dan kartu grafis MonoGame.
     * Parameter:
     * - game: dibutuhkan untuk mengatur IsFixedTimeStep dan TargetElapsedTime (batas FPS milik kelas Game).
     * - graphics: pengatur kanvas layar dan mode fullscreen/VSync milik MonoGame.
     * - settings: data pengaturan murni hasil muat file atau pilihan pemain di layar Settings.
     * - applyNow: false dipakai di constructor game (kartu grafis belum dibuat, cukup isi nilai yang diinginkan);
     *   true memanggil ApplyChanges untuk membuat ulang kanvas layar saat pengaturan diubah di tengah permainan.
     * Contoh: saat tombol Apply ditekan di Settings, SurvivalGame.ApplySettings memanggil ini dengan applyNow: true.
     */
    public static void ApplyGraphics(Game game, GraphicsDeviceManager graphics, GameSettings settings, bool applyNow)
    {
        graphics.SynchronizeWithVerticalRetrace = settings.VSync;

        // Unlimited: game tidak menunggu, Update/Draw berjalan secepat mungkin. Selain itu, MonoGame menunggu sampai jatah waktu frame habis.
        game.IsFixedTimeStep = settings.FrameRateLimit != FrameRateLimit.Unlimited;
        if ( game.IsFixedTimeStep )
        {
            game.TargetElapsedTime = TimeSpan.FromSeconds(1.0 / FramesPerSecond(settings.FrameRateLimit));
        }

        /**
         * Kanvas layar (back buffer) dibuat di ukuran yang aman; RESOLUTION dipakai SurvivalGame untuk ukuran gambar dunia 3D.
         * Layar penuh (Borderless dan Fullscreen) selalu seukuran desktop: di MonoGame DesktopVK Linux, kanvas layar penuh
         * dengan ukuran lain membuat game crash. Bedanya hanya HardwareModeSwitch: false = jendela tanpa bingkai
         * seukuran layar (Alt+Tab cepat), true = layar penuh eksklusif. Jendela diperkecil jika tidak muat di layar.
         */
        if ( settings.WindowMode == WindowMode.Windowed )
        {
            var resolution = settings.Resolution;
            var (windowWidth, windowHeight) = DisplayResolutions.FitWindow(resolution.Width, resolution.Height);
            graphics.IsFullScreen = false;
            graphics.PreferredBackBufferWidth = windowWidth;
            graphics.PreferredBackBufferHeight = windowHeight;
        }
        else
        {
            var desktop = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            graphics.HardwareModeSwitch = settings.WindowMode == WindowMode.Fullscreen;
            graphics.IsFullScreen = true;
            graphics.PreferredBackBufferWidth = desktop.Width;
            graphics.PreferredBackBufferHeight = desktop.Height;
        }

        if ( applyNow )
        {
            graphics.ApplyChanges();
        }
    }

    /**
     * Menerapkan volume: efek suara = master x effects, musik = master x music (0..1).
     * Jika komputer tidak punya perangkat audio, MonoGame melempar NoAudioHardwareException; game tetap jalan tanpa suara.
     * Contoh: MasterVolume = 80 dan EffectsVolume = 50 menghasilkan SoundEffect.MasterVolume = 0.4f (40%).
     */
    public static void ApplyAudio(GameSettings settings)
    {
        var master = settings.MasterVolume / 100f;
        try
        {
            SoundEffect.MasterVolume = master * ( settings.EffectsVolume / 100f );
            MediaPlayer.Volume = master * ( settings.MusicVolume / 100f );
        }
        catch ( NoAudioHardwareException )
        {
            // Tidak ada perangkat audio: tidak ada yang perlu diatur.
        }
    }

    // Menerjemahkan enum FrameRateLimit dari Core menjadi angka FPS bulat untuk menghitung TargetElapsedTime.
    private static int FramesPerSecond(FrameRateLimit limit) => limit switch
    {
        FrameRateLimit.Fps30 => 30,
        FrameRateLimit.Fps120 => 120,
        FrameRateLimit.Fps144 => 144,
        _ => 60
    };
}

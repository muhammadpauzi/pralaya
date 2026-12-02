using Matek.Core.Settings;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Media;

namespace Matek.Engine.Settings;

/**
 * Menerapkan GameSettings (data murni dari Core) ke MonoGame: mode layar, resolusi, VSync, batas FPS, dan volume.
 * Pengaturan kontrol (zoom, area mati stik) tidak perlu diterapkan di sini karena dibaca langsung tiap frame.
 */
public static class GameSettingsApplier
{
    /**
     * Menerapkan pengaturan grafis. applyNow = false dipakai di constructor game (kartu grafis belum dibuat,
     * cukup isi nilai yang diinginkan); applyNow = true memanggil ApplyChanges untuk membuat ulang kanvas layar.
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

        var resolution = settings.Resolution;
        switch ( settings.WindowMode )
        {
            // Borderless: layar penuh tanpa mengganti resolusi monitor (HardwareModeSwitch = false), seukuran desktop.
            case WindowMode.Borderless:
                var desktop = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                graphics.HardwareModeSwitch = false;
                graphics.IsFullScreen = true;
                graphics.PreferredBackBufferWidth = desktop.Width;
                graphics.PreferredBackBufferHeight = desktop.Height;
                break;
            // Fullscreen eksklusif: monitor berganti ke resolusi yang dipilih.
            case WindowMode.Fullscreen:
                graphics.HardwareModeSwitch = true;
                graphics.IsFullScreen = true;
                graphics.PreferredBackBufferWidth = resolution.Width;
                graphics.PreferredBackBufferHeight = resolution.Height;
                break;
            default:
                graphics.IsFullScreen = false;
                graphics.PreferredBackBufferWidth = resolution.Width;
                graphics.PreferredBackBufferHeight = resolution.Height;
                break;
        }

        if ( applyNow )
        {
            graphics.ApplyChanges();
        }
    }

    /**
     * Menerapkan volume: efek suara = master x effects, musik = master x music (0..1).
     * Jika komputer tidak punya perangkat audio, MonoGame melempar NoAudioHardwareException; game tetap jalan tanpa suara.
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

    private static int FramesPerSecond(FrameRateLimit limit) => limit switch
    {
        FrameRateLimit.Fps30 => 30,
        FrameRateLimit.Fps120 => 120,
        FrameRateLimit.Fps144 => 144,
        _ => 60
    };
}

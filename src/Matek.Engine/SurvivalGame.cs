using Matek.Core.Simulation;
using Matek.Core.UI;
using Matek.Engine.Camera;
using Matek.Engine.Input;
using Matek.Engine.Rendering;
using Matek.Engine.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine;

/// <summary>
/// Kelas Game utama lintas-platform yang memisahkan simulasi murni (Matek.Core) dari rendering GPU.
/// </summary>
public sealed class SurvivalGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly SimulationWorld _simulationWorld = new();
    private readonly IsometricCamera _camera = new();
    private readonly InputRouter _inputRouter = new();
    private readonly SplashScreen _splashScreen = new();
    private readonly MainMenuScreen _mainMenuScreen = new();
    private readonly PauseMenuScreen _pauseMenuScreen = new();
    private readonly AsciiHudRenderer _hudRenderer = new();

    private GameScreenId _activeScreen;

    private SpriteBatch _spriteBatch = null!;
    private Texture2D _pixelTexture = null!;
    private BasicEffect _fallbackTerrainEffect = null!;
    private TerrainChunkMesh _startingChunkMesh = null!;
    private RenderTarget2D? _uiRenderTarget;
    private SpriteFont? _terminalFont;
    private SpriteFont? _terminalSmallFont;
    private SpriteFont? _splashTitleFont;
    private int _swapchainWorkaroundFrame;

    // True jika window sudah di-resize tapi back buffer belum disesuaikan
    private bool _hasPendingResize;
    private float _pendingResizeQuietSeconds;
    private const float ResizeSettleSeconds = 0.15f;

    public SurvivalGame(GameScreenId startScreen = GameScreenId.Splash)
    {
        _activeScreen = startScreen;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720,
            PreferMultiSampling = true,
        };

        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Matek // Isometric Survival";

        // Tanpa ini back buffer tetap 1280x720 walau window di-resize. Handler hanya MENCATAT ukuran baru;
        // ApplyChanges ditunda ke Update sampai ukuran stabil (drag selesai). Memanggil ApplyChanges di sini
        // langsung ikut mengubah ukuran window, sehingga game dan window manager saling tarik saat drag.
        Window.ClientSizeChanged += (_, _) =>
        {
            Rectangle clientBounds = Window.ClientBounds;
            if ( clientBounds.Width <= 0 || clientBounds.Height <= 0 )
            {
                return;
            }

            _hasPendingResize = true;
            _pendingResizeQuietSeconds = 0f;
        };
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);

        // Tekstur 1x1 putih dipakai ulang untuk menggambar semua kotak & bingkai UI tanpa PNG eksternal
        _pixelTexture = new Texture2D(GraphicsDevice, 1, 1);
        _pixelTexture.SetData([Color.White]);

        _fallbackTerrainEffect = new BasicEffect(GraphicsDevice)
        {
            VertexColorEnabled = true,
            LightingEnabled = false,
        };

        _startingChunkMesh = new TerrainChunkMesh(GraphicsDevice, _simulationWorld.StartingChunk);

        _terminalFont = TryLoadContent<SpriteFont>("Fonts/TerminalFont");
        _terminalSmallFont = TryLoadContent<SpriteFont>("Fonts/TerminalSmallFont");
        _splashTitleFont = TryLoadContent<SpriteFont>("Fonts/SplashTitleFont");
    }

    protected override void Update(GameTime gameTime)
    {
        ApplySwapchainSizeWorkaround();
        ApplyPendingResize(( float )gameTime.ElapsedGameTime.TotalSeconds);
        float elapsedSeconds = ( float )gameTime.ElapsedGameTime.TotalSeconds;
        _inputRouter.Update();

        // 1. Pre-Screen Logo: selesai -> masuk ke Main Menu
        if ( _activeScreen == GameScreenId.Splash )
        {
            if ( _splashScreen.Update(elapsedSeconds, _inputRouter) )
            {
                _activeScreen = GameScreenId.MainMenu;
            }

            base.Update(gameTime);
            return;
        }

        // 2. Main Menu: pilih START NEW GAME -> masuk Gameplay, atau QUIT -> keluar
        if ( _activeScreen == GameScreenId.MainMenu )
        {
            MainMenuOption? chosenOption = _mainMenuScreen.Update(_inputRouter, GraphicsDevice.Viewport);
            if ( chosenOption == MainMenuOption.StartNewGame )
            {
                _activeScreen = GameScreenId.Gameplay;
            }
            else if ( chosenOption == MainMenuOption.Quit )
            {
                Exit();
                return;
            }

            base.Update(gameTime);
            return;
        }

        // 3. Gameplay & Pause Menu
        PauseMenuOption? pauseAction = _pauseMenuScreen.Update(_inputRouter, GraphicsDevice.Viewport);
        if ( pauseAction == PauseMenuOption.QuitToDesktop )
        {
            Exit();
            return;
        }

        // Simulasi berhenti bersih saat PauseMenuScreen.IsVisible bernilai true
        _simulationWorld.Update(elapsedSeconds, _inputRouter.GetIsometricMoveVector(), isPaused: _pauseMenuScreen.IsVisible);

        if ( !_pauseMenuScreen.IsVisible )
        {
            _camera.Update(GraphicsDevice.Viewport.AspectRatio, _simulationWorld.Player.Position, elapsedSeconds);
        }

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        if ( _activeScreen == GameScreenId.Splash )
        {
            _splashScreen.Draw(GraphicsDevice, _spriteBatch, _splashTitleFont ?? _terminalFont, GraphicsDevice.Viewport);
            base.Draw(gameTime);
            return;
        }

        float totalSeconds = ( float )gameTime.TotalGameTime.TotalSeconds;

        if ( _activeScreen == GameScreenId.MainMenu )
        {
            _mainMenuScreen.Draw(
                GraphicsDevice,
                _spriteBatch,
                _pixelTexture,
                _terminalFont,
                _terminalSmallFont,
                GraphicsDevice.Viewport,
                totalSeconds
            );
            base.Draw(gameTime);
            return;
        }

        // Pass 3D Dunia Gameplay
        DrawWorld();

        // Pass 2D HUD & Menu Jeda. HUD disembunyikan saat jeda agar bar hint tidak dobel di bawah menu.
        if ( !_pauseMenuScreen.IsVisible )
        {
            _hudRenderer.Draw(
                _spriteBatch,
                _pixelTexture,
                _terminalFont,
                _terminalSmallFont,
                _simulationWorld,
                GraphicsDevice.Viewport,
                _inputRouter.ActiveDevice,
                totalSeconds
            );
        }

        _pauseMenuScreen.Draw(
            _spriteBatch,
            _pixelTexture,
            _terminalFont,
            _terminalSmallFont,
            GraphicsDevice.Viewport,
            totalSeconds
        );

        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        _uiRenderTarget?.Dispose();
        _startingChunkMesh?.Dispose();
        _fallbackTerrainEffect?.Dispose();
        _pixelTexture?.Dispose();
        _spriteBatch?.Dispose();
        base.UnloadContent();
    }

    /// <summary>
    /// Workaround bug MonoGame DesktopVK 3.8.6 di Linux (X11/XWayland): swapchain Vulkan pertama dibuat
    /// di ukuran default 800x480 sebelum window benar-benar tampil. MonoGame melaporkan back buffer
    /// 1280x720, tapi hanya area 800x480 di pojok kiri atas yang terlihat. Setelah beberapa frame
    /// (window sudah tampil), ukuran back buffer diubah 1px lalu dikembalikan. Setiap ApplyChanges
    /// dengan perubahan nyata memaksa swapchain dibuat ulang mengikuti ukuran window sebenarnya.
    /// shortcut: frame ke-5 dipilih secara empiris, hapus workaround ini jika MonoGame sudah memperbaikinya.
    /// </summary>
    private void ApplySwapchainSizeWorkaround()
    {
        const int nudgeFrame = 5;
        // Bug hanya muncul di Linux (X11/XWayland); di Windows/macOS ukuran window langsung berlaku
        if ( !OperatingSystem.IsLinux() || _swapchainWorkaroundFrame > nudgeFrame )
        {
            return;
        }

        if ( _swapchainWorkaroundFrame == nudgeFrame - 1 )
        {
            _graphics.PreferredBackBufferWidth += 1;
            _graphics.ApplyChanges();
        }
        else if ( _swapchainWorkaroundFrame == nudgeFrame )
        {
            _graphics.PreferredBackBufferWidth -= 1;
            _graphics.ApplyChanges();
        }

        _swapchainWorkaroundFrame++;
    }

    /// <summary>
    /// Terapkan ukuran window ke back buffer hanya setelah tidak ada event resize selama
    /// <see cref="ResizeSettleSeconds"/> (debounce). Selama drag, gambar lama sementara di-stretch,
    /// lalu swapchain dibuat ulang sekali saat mouse dilepas/berhenti.
    /// </summary>
    private void ApplyPendingResize(float elapsedSeconds)
    {
        if ( !_hasPendingResize )
        {
            return;
        }

        _pendingResizeQuietSeconds += elapsedSeconds;
        if ( _pendingResizeQuietSeconds < ResizeSettleSeconds )
        {
            return;
        }

        // Baca ukuran window SAAT INI (bukan dari event) agar event yang datang terlambat tidak menimpa ukuran final
        _hasPendingResize = false;
        Rectangle clientBounds = Window.ClientBounds;
        if ( clientBounds.Width <= 0 || clientBounds.Height <= 0 )
        {
            return;
        }

        if ( _graphics.PreferredBackBufferWidth != clientBounds.Width || _graphics.PreferredBackBufferHeight != clientBounds.Height )
        {
            _graphics.PreferredBackBufferWidth = clientBounds.Width;
            _graphics.PreferredBackBufferHeight = clientBounds.Height;
            _graphics.ApplyChanges();
        }
    }

    private void DrawWorld()
    {
        GraphicsDevice.Clear(new Color(18, 22, 24));
        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

        _fallbackTerrainEffect.World = Matrix.Identity;
        _fallbackTerrainEffect.View = _camera.View;
        _fallbackTerrainEffect.Projection = _camera.Projection;
        _startingChunkMesh.Draw(GraphicsDevice, _fallbackTerrainEffect);
    }

    private void EnsureUiRenderTarget()
    {
        int viewportWidth = Math.Max(1, GraphicsDevice.Viewport.Width);
        int viewportHeight = Math.Max(1, GraphicsDevice.Viewport.Height);

        if ( _uiRenderTarget is null || _uiRenderTarget.Width != viewportWidth || _uiRenderTarget.Height != viewportHeight )
        {
            _uiRenderTarget?.Dispose();
            _uiRenderTarget = new RenderTarget2D(GraphicsDevice, viewportWidth, viewportHeight);
        }
    }

    private T? TryLoadContent<T>(string assetName) where T : class
    {
        try
        {
            return Content.Load<T>(assetName);
        }
        catch
        {
            return null;
        }
    }
}

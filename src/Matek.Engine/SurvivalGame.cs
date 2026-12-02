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
    private RenderTarget2D? _menuBackdropTarget;
    private SpriteFont? _terminalFont;
    private SpriteFont? _splashTitleFont;
    private Effect? _pauseButtonEffect;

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
        _splashTitleFont = TryLoadContent<SpriteFont>("Fonts/SplashTitleFont");
        _pauseButtonEffect = TryLoadContent<Effect>("Shaders/PauseButton");
    }

    protected override void Update(GameTime gameTime)
    {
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
            // Kamera tetap di-update agar latar dunia 3D di belakang menu punya View/Projection yang valid
            _camera.Update(GraphicsDevice.Viewport.AspectRatio, _simulationWorld.Player.Position, elapsedSeconds);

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
            // Dunia 3D dirender ke target beresolusi rendah lalu di-upscale linear oleh menu => latar blur murah
            // shortcut: blur via downsample 1/8 + bilinear upscale, ganti ke shader Gaussian jika tampak kotak-kotak
            RenderTarget2D menuBackdrop = EnsureMenuBackdropTarget();
            GraphicsDevice.SetRenderTarget(menuBackdrop);
            DrawWorld();
            GraphicsDevice.SetRenderTarget(null);

            _mainMenuScreen.Draw(
                GraphicsDevice,
                _spriteBatch,
                _pixelTexture,
                menuBackdrop,
                _splashTitleFont,
                _terminalFont,
                GraphicsDevice.Viewport
            );
            base.Draw(gameTime);
            return;
        }

        // Pass 3D Dunia Gameplay
        DrawWorld();

        // Pass 2D HUD & Menu Jeda
        _hudRenderer.Draw(_spriteBatch, _terminalFont, _simulationWorld);
        _pauseMenuScreen.Draw(
            _spriteBatch,
            _pixelTexture,
            _terminalFont,
            GraphicsDevice.Viewport,
            _pauseButtonEffect,
            totalSeconds
        );

        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        _uiRenderTarget?.Dispose();
        _menuBackdropTarget?.Dispose();
        _startingChunkMesh?.Dispose();
        _fallbackTerrainEffect?.Dispose();
        _pixelTexture?.Dispose();
        _spriteBatch?.Dispose();
        base.UnloadContent();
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

    private RenderTarget2D EnsureMenuBackdropTarget()
    {
        int backdropWidth = Math.Max(1, GraphicsDevice.Viewport.Width / 8);
        int backdropHeight = Math.Max(1, GraphicsDevice.Viewport.Height / 8);

        if ( _menuBackdropTarget is null || _menuBackdropTarget.Width != backdropWidth || _menuBackdropTarget.Height != backdropHeight )
        {
            _menuBackdropTarget?.Dispose();
            _menuBackdropTarget = new RenderTarget2D(
                GraphicsDevice,
                backdropWidth,
                backdropHeight,
                false,
                SurfaceFormat.Color,
                DepthFormat.Depth24
            );
        }

        return _menuBackdropTarget;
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

using Matek.Core.Simulation;
using Matek.Core.UI;
using Matek.Engine.Camera;
using Matek.Engine.Input;
using Matek.Engine.Rendering;
using Matek.Engine.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

// File-scoped namespace (C# 10+): seluruh isi file otomatis masuk namespace ini tanpa kurung kurawal tambahan.
namespace Matek.Engine;

/// <summary>
/// Kelas Game utama lintas-platform yang memisahkan simulasi murni (Matek.Core) dari rendering GPU.
/// <para>
/// Mewarisi <see cref="Game"/> milik MonoGame. Urutan lifecycle yang dipanggil MonoGame:
/// constructor -&gt; Initialize -&gt; LoadContent -&gt; (loop: Update -&gt; Draw) -&gt; UnloadContent.
/// Constructor menyiapkan window &amp; GraphicsDeviceManager, LoadContent membuat resource GPU,
/// Update menjalankan logika (input, simulasi, kamera), Draw hanya menggambar hasilnya.
/// </para>
/// <para>
/// <c>sealed</c> berarti kelas ini tidak boleh diturunkan lagi; ini membuat niat desain jelas
/// dan memberi JIT peluang optimasi pemanggilan method virtual.
/// </para>
/// </summary>
public sealed class SurvivalGame : Game
{
    // GraphicsDeviceManager mengatur pembuatan GraphicsDevice, ukuran back buffer, fullscreen, dan multisampling.
    // Wajib dibuat di constructor (sebelum Initialize) karena MonoGame membuat device dari pengaturan ini.
    private readonly GraphicsDeviceManager _graphics;
    // Dunia simulasi murni (tanpa GPU). Engine hanya membaca state-nya untuk digambar.
    private readonly SimulationWorld _simulationWorld = new();
    // Kamera isometrik yang menghasilkan matriks View & Projection setiap frame.
    private readonly IsometricCamera _camera = new();
    // Satu titik baca input (keyboard, mouse, gamepad) supaya semua layar memakai state yang sama per frame.
    private readonly InputRouter _inputRouter = new();
    // Layar-layar UI. Semuanya dibuat sekali di sini (readonly) agar tidak ada alokasi saat ganti layar.
    private readonly SplashScreen _splashScreen = new();
    private readonly MainMenuScreen _mainMenuScreen = new();
    private readonly PauseMenuScreen _pauseMenuScreen = new();
    private readonly AsciiHudRenderer _hudRenderer = new();

    // Layar yang sedang aktif (state machine sederhana: Splash -> MainMenu -> Gameplay).
    private GameScreenId _activeScreen;

    // Resource GPU dibuat di LoadContent, bukan di constructor, karena GraphicsDevice belum ada saat constructor.
    // "= null!" adalah null-forgiving operator: memberi tahu compiler "pasti diisi nanti" agar tidak muncul warning nullable.
    // SpriteBatch menggambar sprite/teks 2D secara batch (banyak gambar digabung jadi sedikit draw call).
    private SpriteBatch _spriteBatch = null!;
    // Tekstur 1x1 putih, diwarnai ulang saat digambar untuk membuat kotak/garis UI.
    private Texture2D _pixelTexture = null!;
    // BasicEffect = shader bawaan MonoGame (transformasi + warna/lighting sederhana), dipakai sementara untuk terrain.
    private BasicEffect _fallbackTerrainEffect = null!;
    // Mesh GPU (vertex + index buffer) untuk chunk terrain awal.
    private TerrainChunkMesh _startingChunkMesh = null!;
    // RenderTarget2D = tekstur yang bisa dijadikan tujuan gambar (offscreen). Tanda "?" berarti boleh null (dibuat lazy).
    private RenderTarget2D? _uiRenderTarget;
    // Font boleh null: jika file content gagal dimuat, game tetap jalan (UI menangani font null).
    private SpriteFont? _terminalFont;
    private SpriteFont? _terminalSmallFont;
    private SpriteFont? _splashTitleFont;
    // Penghitung frame untuk workaround swapchain Linux (lihat ApplySwapchainSizeWorkaround).
    private int _swapchainWorkaroundFrame;

    // True jika window sudah di-resize tapi back buffer belum disesuaikan
    private bool _hasPendingResize;
    // Lama waktu (detik) sejak event resize terakhir; dipakai untuk debounce.
    private float _pendingResizeQuietSeconds;
    // Batas "tenang" 0.15 detik: jika tidak ada resize baru selama ini, drag dianggap selesai.
    private const float ResizeSettleSeconds = 0.15f;

    /// <summary>
    /// Constructor: menyiapkan GraphicsDeviceManager, folder Content, dan pengaturan window.
    /// Belum boleh menyentuh GraphicsDevice di sini karena device baru dibuat setelah constructor selesai.
    /// </summary>
    /// <param name="startScreen">Layar awal; default Splash, bisa diganti (misal langsung Gameplay untuk debug).</param>
    public SurvivalGame(GameScreenId startScreen = GameScreenId.Splash)
    {
        _activeScreen = startScreen;
        // Object initializer: set properti langsung setelah new. "this" = Game yang dikelola manager ini.
        _graphics = new GraphicsDeviceManager(this)
        {
            // Ukuran back buffer awal (gambar yang dirender sebelum ditampilkan ke layar) = 1280x720 (HD 16:9).
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720,
            // MSAA: menghaluskan tepi bergerigi geometri 3D.
            PreferMultiSampling = true,
        };

        // Folder relatif tempat file .xnb hasil Content Builder dicari oleh Content.Load.
        Content.RootDirectory = "Content";
        // Tampilkan kursor OS karena menu mendukung mouse.
        IsMouseVisible = true;
        // Izinkan pemain mengubah ukuran window; resize ditangani lewat event di bawah.
        Window.AllowUserResizing = true;
        Window.Title = "Matek // Isometric Survival";

        // Tanpa ini back buffer tetap 1280x720 walau window di-resize. Handler hanya MENCATAT ukuran baru;
        // ApplyChanges ditunda ke Update sampai ukuran stabil (drag selesai). Memanggil ApplyChanges di sini
        // langsung ikut mengubah ukuran window, sehingga game dan window manager saling tarik saat drag.
        // Lambda "(_, _) =>" mengabaikan dua parameter event (sender dan EventArgs) memakai discard "_".
        Window.ClientSizeChanged += (_, _) =>
        {
            Rectangle clientBounds = Window.ClientBounds;
            // Saat window diminimize ukurannya bisa 0; back buffer 0x0 tidak valid, jadi abaikan.
            if ( clientBounds.Width <= 0 || clientBounds.Height <= 0 )
            {
                return;
            }

            // Tandai ada resize tertunda dan reset timer debounce setiap kali event datang.
            _hasPendingResize = true;
            _pendingResizeQuietSeconds = 0f;
        };
    }

    /// <summary>
    /// Dipanggil MonoGame sekali setelah GraphicsDevice siap. Tempat membuat semua resource GPU
    /// (SpriteBatch, tekstur, effect, buffer) dan memuat asset dari folder Content.
    /// Membuat resource di sini (bukan di Update/Draw) menjaga loop utama bebas alokasi.
    /// </summary>
    protected override void LoadContent()
    {
        // SpriteBatch butuh GraphicsDevice, karena itu dibuat di LoadContent.
        _spriteBatch = new SpriteBatch(GraphicsDevice);

        // Tekstur 1x1 putih dipakai ulang untuk menggambar semua kotak & bingkai UI tanpa PNG eksternal
        _pixelTexture = new Texture2D(GraphicsDevice, 1, 1);
        // Collection expression [Color.White] membuat array 1 elemen; SetData menyalin piksel ke GPU.
        _pixelTexture.SetData([Color.White]);

        _fallbackTerrainEffect = new BasicEffect(GraphicsDevice)
        {
            // Pakai warna per-vertex (VertexColor) sebagai warna akhir piksel.
            VertexColorEnabled = true,
            // Matikan lighting: mesh terrain belum punya normal, jadi lighting akan salah/gelap.
            LightingEnabled = false,
        };

        // Upload data chunk dari simulasi (CPU) menjadi vertex/index buffer di GPU, sekali saja.
        _startingChunkMesh = new TerrainChunkMesh(GraphicsDevice, _simulationWorld.StartingChunk);

        // Nama asset tanpa ekstensi, relatif ke Content.RootDirectory. Gagal muat -> null (bukan crash).
        _terminalFont = TryLoadContent<SpriteFont>("Fonts/TerminalFont");
        _terminalSmallFont = TryLoadContent<SpriteFont>("Fonts/TerminalSmallFont");
        _splashTitleFont = TryLoadContent<SpriteFont>("Fonts/SplashTitleFont");
    }

    /// <summary>
    /// Dipanggil MonoGame setiap frame (default fixed timestep 60x/detik) untuk logika game:
    /// baca input, jalankan state machine layar, update simulasi dan kamera. Tidak menggambar apa pun.
    /// </summary>
    /// <param name="gameTime">Info waktu: ElapsedGameTime = durasi frame ini, TotalGameTime = total sejak mulai.</param>
    protected override void Update(GameTime gameTime)
    {
        // Workaround swapchain & resize harus jalan di semua layar, jadi diletakkan paling awal.
        ApplySwapchainSizeWorkaround();
        ApplyPendingResize(( float )gameTime.ElapsedGameTime.TotalSeconds);
        // Delta time dalam detik (float). Mengalikan kecepatan dengan ini membuat gerak tidak bergantung FPS.
        float elapsedSeconds = ( float )gameTime.ElapsedGameTime.TotalSeconds;
        // Baca input SEKALI per frame agar deteksi "just pressed" (previous vs current) konsisten di semua layar.
        _inputRouter.Update();

        // 1. Pre-Screen Logo: selesai -> masuk ke Main Menu
        if ( _activeScreen == GameScreenId.Splash )
        {
            // Update mengembalikan true saat animasi splash selesai atau dilewati pemain.
            if ( _splashScreen.Update(elapsedSeconds, _inputRouter) )
            {
                _activeScreen = GameScreenId.MainMenu;
            }

            // base.Update tetap dipanggil agar komponen bawaan MonoGame (GameComponent) ikut ter-update.
            base.Update(gameTime);
            // Early return: layar lain tidak diproses pada frame ini.
            return;
        }

        // 2. Main Menu: pilih START NEW GAME -> masuk Gameplay, atau QUIT -> keluar
        if ( _activeScreen == GameScreenId.MainMenu )
        {
            // Nullable enum (MainMenuOption?): null berarti belum ada pilihan yang dikonfirmasi frame ini.
            // Viewport dikirim agar menu bisa menghitung posisi tombol untuk hover/klik mouse.
            MainMenuOption? chosenOption = _mainMenuScreen.Update(_inputRouter, GraphicsDevice.Viewport);
            if ( chosenOption == MainMenuOption.StartNewGame )
            {
                _activeScreen = GameScreenId.Gameplay;
            }
            else if ( chosenOption == MainMenuOption.Quit )
            {
                // Exit() meminta MonoGame menutup loop; return agar tidak lanjut memproses frame ini.
                Exit();
                return;
            }

            base.Update(gameTime);
            return;
        }

        // 3. Gameplay & Pause Menu
        // Pause menu selalu di-update (menangani toggle Esc/Start), lalu mengembalikan aksi yang dipilih atau null.
        PauseMenuOption? pauseAction = _pauseMenuScreen.Update(_inputRouter, GraphicsDevice.Viewport);
        if ( pauseAction == PauseMenuOption.QuitToDesktop )
        {
            Exit();
            return;
        }

        // Simulasi berhenti bersih saat PauseMenuScreen.IsVisible bernilai true
        // Simulasi hanya menerima angka (dt, vektor gerak, flag pause), tidak tahu soal GPU atau perangkat input.
        // "isPaused:" adalah named argument agar arti nilai bool jelas saat dibaca.
        _simulationWorld.Update(elapsedSeconds, _inputRouter.GetIsometricMoveVector(), isPaused: _pauseMenuScreen.IsVisible);

        // Kamera dibekukan saat jeda supaya tampilan tidak bergeser di belakang menu.
        if ( !_pauseMenuScreen.IsVisible )
        {
            // AspectRatio = lebar/tinggi viewport, dibutuhkan projection agar gambar tidak gepeng.
            _camera.Update(GraphicsDevice.Viewport.AspectRatio, _simulationWorld.Player.Position, elapsedSeconds);
        }

        base.Update(gameTime);
    }

    /// <summary>
    /// Dipanggil MonoGame setelah Update untuk menggambar frame ke back buffer. Setelah Draw selesai,
    /// MonoGame menukar (present) back buffer ke layar lewat swapchain. Draw tidak boleh mengubah state game.
    /// </summary>
    /// <param name="gameTime">Info waktu frame; di sini dipakai TotalGameTime untuk animasi UI (kedip, scanline).</param>
    protected override void Draw(GameTime gameTime)
    {
        if ( _activeScreen == GameScreenId.Splash )
        {
            // Operator "??" (null-coalescing): pakai font judul, jika null fallback ke font terminal.
            _splashScreen.Draw(GraphicsDevice, _spriteBatch, _splashTitleFont ?? _terminalFont, GraphicsDevice.Viewport);
            base.Draw(gameTime);
            return;
        }

        // Total detik sejak game mulai, untuk efek animasi berbasis waktu di UI.
        float totalSeconds = ( float )gameTime.TotalGameTime.TotalSeconds;

        if ( _activeScreen == GameScreenId.MainMenu )
        {
            // Main menu menggambar sendiri seluruh layar (termasuk Clear), jadi dunia 3D tidak digambar.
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
        // Urutan penting: 3D dulu, lalu UI 2D di atasnya (painter's algorithm untuk overlay).
        DrawWorld();

        // Pass 2D HUD & Menu Jeda. HUD disembunyikan saat jeda agar bar hint tidak dobel di bawah menu.
        if ( !_pauseMenuScreen.IsVisible )
        {
            // ActiveDevice menentukan label petunjuk kontrol (keyboard vs gamepad Xbox/PlayStation).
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

        // Pause menu selalu dipanggil; ia sendiri tidak menggambar apa pun jika sedang tidak terlihat.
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

    /// <summary>
    /// Dipanggil MonoGame saat game ditutup. Resource GPU (IDisposable) harus dilepas manual
    /// karena memori GPU tidak dikelola garbage collector .NET.
    /// </summary>
    protected override void UnloadContent()
    {
        // Operator "?." (null-conditional): Dispose hanya dipanggil jika objek tidak null.
        // Urutan kira-kira kebalikan dari pembuatan (yang dibuat terakhir dilepas lebih dulu).
        _uiRenderTarget?.Dispose();
        _startingChunkMesh?.Dispose();
        _fallbackTerrainEffect?.Dispose();
        _pixelTexture?.Dispose();
        _spriteBatch?.Dispose();
        // Asset dari Content.Load dilepas oleh ContentManager lewat base.UnloadContent.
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
        // const = nilai tetap saat compile; frame ke-4 lebar +1px, frame ke-5 lebar dikembalikan.
        const int nudgeFrame = 5;
        // Bug hanya muncul di Linux (X11/XWayland); di Windows/macOS ukuran window langsung berlaku
        // Setelah frame ke-5 lewat, method langsung keluar sehingga biayanya hampir nol tiap frame.
        if ( !OperatingSystem.IsLinux() || _swapchainWorkaroundFrame > nudgeFrame )
        {
            return;
        }

        // Frame ke-4: tambah 1px lalu ApplyChanges -> swapchain dibuat ulang di ukuran window nyata.
        if ( _swapchainWorkaroundFrame == nudgeFrame - 1 )
        {
            _graphics.PreferredBackBufferWidth += 1;
            _graphics.ApplyChanges();
        }
        // Frame ke-5: kembalikan ke lebar semula (juga perubahan nyata, jadi swapchain dibuat ulang lagi).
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
    /// <param name="elapsedSeconds">Durasi frame ini, ditambahkan ke timer tenang.</param>
    private void ApplyPendingResize(float elapsedSeconds)
    {
        // Tidak ada resize tertunda: keluar cepat (jalur umum setiap frame).
        if ( !_hasPendingResize )
        {
            return;
        }

        // Akumulasi waktu tenang; event resize baru akan me-reset nilai ini ke 0 di handler constructor.
        _pendingResizeQuietSeconds += elapsedSeconds;
        if ( _pendingResizeQuietSeconds < ResizeSettleSeconds )
        {
            return;
        }

        // Baca ukuran window SAAT INI (bukan dari event) agar event yang datang terlambat tidak menimpa ukuran final
        _hasPendingResize = false;
        Rectangle clientBounds = Window.ClientBounds;
        // Ukuran 0 (minimize) bukan ukuran back buffer yang valid.
        if ( clientBounds.Width <= 0 || clientBounds.Height <= 0 )
        {
            return;
        }

        // ApplyChanges mahal (membuat ulang swapchain), jadi hanya dipanggil jika ukurannya memang berbeda.
        if ( _graphics.PreferredBackBufferWidth != clientBounds.Width || _graphics.PreferredBackBufferHeight != clientBounds.Height )
        {
            _graphics.PreferredBackBufferWidth = clientBounds.Width;
            _graphics.PreferredBackBufferHeight = clientBounds.Height;
            _graphics.ApplyChanges();
        }
    }

    /// <summary>
    /// Menggambar dunia 3D: bersihkan layar, set state GPU untuk 3D, lalu gambar mesh terrain
    /// memakai matriks World/View/Projection.
    /// </summary>
    private void DrawWorld()
    {
        // Clear mengisi back buffer dengan warna latar (abu-hijau gelap) dan mereset depth buffer.
        GraphicsDevice.Clear(new Color(18, 22, 24));
        // SpriteBatch mengubah state GPU ke mode 2D, jadi state 3D harus di-set ulang setiap frame.
        // Depth test aktif: piksel yang lebih jauh tidak menimpa piksel yang lebih dekat.
        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        // Backface culling: segitiga yang urutan vertex-nya berlawanan jarum jam di layar dibuang (sisi belakang).
        GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

        // World = Identity karena posisi vertex terrain sudah dalam koordinat dunia.
        _fallbackTerrainEffect.World = Matrix.Identity;
        // View: memindah dunia ke sudut pandang kamera. Projection: perspektif 3D -> 2D layar.
        _fallbackTerrainEffect.View = _camera.View;
        _fallbackTerrainEffect.Projection = _camera.Projection;
        _startingChunkMesh.Draw(GraphicsDevice, _fallbackTerrainEffect);
    }

    /// <summary>
    /// Memastikan render target UI ada dan ukurannya sama dengan viewport. Dibuat ulang hanya jika
    /// ukuran berubah, sehingga tidak ada alokasi GPU setiap frame.
    /// </summary>
    private void EnsureUiRenderTarget()
    {
        // Math.Max(1, ...) mencegah ukuran 0 yang membuat RenderTarget2D gagal dibuat.
        int viewportWidth = Math.Max(1, GraphicsDevice.Viewport.Width);
        int viewportHeight = Math.Max(1, GraphicsDevice.Viewport.Height);

        // Belum ada atau ukurannya beda (setelah resize) -> lepas yang lama, buat yang baru.
        if ( _uiRenderTarget is null || _uiRenderTarget.Width != viewportWidth || _uiRenderTarget.Height != viewportHeight )
        {
            _uiRenderTarget?.Dispose();
            _uiRenderTarget = new RenderTarget2D(GraphicsDevice, viewportWidth, viewportHeight);
        }
    }

    /// <summary>
    /// Memuat asset lewat ContentManager tanpa melempar exception jika file tidak ada atau rusak.
    /// </summary>
    /// <typeparam name="T">Tipe asset (misal SpriteFont). Constraint "class" agar hasil boleh null.</typeparam>
    /// <param name="assetName">Nama asset relatif ke folder Content, tanpa ekstensi .xnb.</param>
    /// <returns>Asset yang dimuat, atau null jika gagal.</returns>
    private T? TryLoadContent<T>(string assetName) where T : class
    {
        try
        {
            return Content.Load<T>(assetName);
        }
        // Tangkap semua error (file hilang, format salah) agar game tetap bisa jalan dengan fallback.
        catch
        {
            return null;
        }
    }
}

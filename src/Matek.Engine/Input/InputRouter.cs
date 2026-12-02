using Matek.Core.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
// Alias: Matek.Core memakai System.Numerics.Vector2 (bukan Vector2 milik MonoGame) karena Core bebas MonoGame.
using NumericVector2 = System.Numerics.Vector2;

namespace Matek.Engine.Input;

/// <summary>
/// Router input terpadu tanpa alokasi GC yang mendukung Keyboard (WASD/Panah + Enter/Esc),
/// Mouse (hover/klik), dan GamePad.
/// <para>
/// Pola utamanya: simpan state frame sebelumnya (previous) dan frame ini (current).
/// "Just pressed" = tombol ditekan sekarang TAPI belum ditekan di frame sebelumnya, sehingga
/// satu tekanan hanya memicu aksi sekali walau tombol ditahan beberapa frame.
/// </para>
/// <para>
/// KeyboardState, MouseState, dan GamePadState adalah struct (value type), jadi menyalinnya
/// tidak membuat objek baru di heap. Inilah alasan router ini bebas alokasi GC per frame.
/// </para>
/// </summary>
public sealed class InputRouter
{
    // Pasangan previous/current untuk tiap perangkat. Selisih keduanya = transisi tombol (tekan/lepas).
    private KeyboardState _previousKeyboardState;
    private KeyboardState _currentKeyboardState;
    private MouseState _previousMouseState;
    private MouseState _currentMouseState;
    private GamePadState _previousGamePadState;
    private GamePadState _currentGamePadState;
    // Merek gamepad yang tersambung (Xbox/PlayStation/dll); default Xbox sampai terdeteksi.
    private InputDeviceKind _connectedGamePadKind = InputDeviceKind.Xbox;

    /// <summary>Posisi kursor mouse dalam piksel window (0,0 = pojok kiri atas).</summary>
    public Point MousePosition => _currentMouseState.Position;

    /// <summary>
    /// True hanya pada frame mouse bergeser. Hover memakai ini supaya kursor yang diam di atas tombol
    /// tidak terus-menerus merebut pilihan dari keyboard/GamePad.
    /// </summary>
    public bool HasMouseMoved => _currentMouseState.Position != _previousMouseState.Position;

    /// <summary>Perangkat yang terakhir disentuh pemain; dipakai UI untuk memilih label petunjuk kontrol.</summary>
    public InputDeviceKind ActiveDevice { get; private set; } = InputDeviceKind.KeyboardMouse;

    /// <summary>
    /// True hanya pada frame tombol kiri mouse mulai ditekan (Pressed sekarang, Released frame lalu).
    /// Menahan tombol tidak memicu klik berulang.
    /// </summary>
    public bool IsLeftClickJustPressed =>
        _currentMouseState.LeftButton == ButtonState.Pressed &&
        _previousMouseState.LeftButton == ButtonState.Released;

    /// <summary>
    /// Dipanggil sekali di awal SurvivalGame.Update. Menggeser current ke previous, lalu membaca
    /// state baru dari OS. Harus tepat sekali per frame agar deteksi "just pressed" benar.
    /// </summary>
    public void Update()
    {
        // Langkah 1: state frame ini menjadi "frame sebelumnya" (salinan struct, bukan referensi).
        _previousKeyboardState = _currentKeyboardState;
        _previousMouseState = _currentMouseState;
        _previousGamePadState = _currentGamePadState;

        // Langkah 2: polling state terbaru. PlayerIndex.One = gamepad pertama (game ini single-player).
        _currentKeyboardState = Keyboard.GetState();
        _currentMouseState = Mouse.GetState();
        _currentGamePadState = GamePad.GetState(PlayerIndex.One);

        UpdateActiveDevice();
    }

    /// <summary>
    /// Menentukan perangkat yang sedang dipakai pemain, agar UI menampilkan petunjuk tombol yang cocok
    /// (misal "Enter" untuk keyboard atau "A"/"Cross" untuk gamepad).
    /// </summary>
    private void UpdateActiveDevice()
    {
        // Merek GamePad cukup dibaca sekali saat tersambung, bukan setiap frame
        // Kondisi "baru tersambung" = connected sekarang tapi tidak di frame sebelumnya (pola just-pressed yang sama).
        if ( _currentGamePadState.IsConnected && !_previousGamePadState.IsConnected )
        {
            _connectedGamePadKind = InputDeviceClassifier.FromGamePadName(GamePad.GetCapabilities(PlayerIndex.One).DisplayName);
        }

        // Gamepad dianggap disentuh jika ada perubahan tombol/D-Pad, atau stick kiri didorong cukup jauh.
        // LengthSquared() > 0.25f setara Length() > 0.5 (karena 0.5^2 = 0.25), tanpa operasi akar kuadrat yang lebih mahal.
        // Ambang 0.5 juga mengabaikan drift kecil stick yang sedang dilepas.
        bool isGamePadTouched = _currentGamePadState.IsConnected && (
            _currentGamePadState.Buttons != _previousGamePadState.Buttons ||
            _currentGamePadState.DPad != _previousGamePadState.DPad ||
            _currentGamePadState.ThumbSticks.Left.LengthSquared() > 0.25f
        );

        if ( isGamePadTouched )
        {
            ActiveDevice = _connectedGamePadKind;
        }
        // Keyboard/mouse dianggap aktif jika ada tombol ditekan, kursor bergerak, atau klik kiri ditahan.
        // GetPressedKeyCount() dipakai (bukan GetPressedKeys()) karena tidak membuat array baru.
        else if ( _currentKeyboardState.GetPressedKeyCount() > 0 ||
                  _currentMouseState.Position != _previousMouseState.Position ||
                  _currentMouseState.LeftButton == ButtonState.Pressed )
        {
            ActiveDevice = InputDeviceKind.KeyboardMouse;
        }
    }

    /// <summary>True pada frame Esc (keyboard) atau Start (gamepad) baru ditekan, untuk buka/tutup menu jeda.</summary>
    /// <returns>True jika toggle pause diminta frame ini.</returns>
    public bool IsPauseTogglePressed() =>
        IsKeyJustPressed(Keys.Escape) ||
        IsButtonJustPressed(Buttons.Start);

    /// <summary>
    /// True pada frame navigasi menu ke atas: W, panah atas, D-Pad atas, atau stick kiri baru melewati Y &gt; 0.5.
    /// Stick dicek sebagai "crossing" (sekarang &gt; 0.5, frame lalu &lt;= 0.5) supaya menahan stick
    /// hanya menggeser pilihan satu kali, sama seperti tombol.
    /// </summary>
    /// <returns>True jika pemain meminta pindah ke atas frame ini.</returns>
    public bool IsMenuUpPressed() =>
        IsKeyJustPressed(Keys.W) ||
        IsKeyJustPressed(Keys.Up) ||
        IsButtonJustPressed(Buttons.DPadUp) ||
        ( _currentGamePadState.ThumbSticks.Left.Y > 0.5f && _previousGamePadState.ThumbSticks.Left.Y <= 0.5f );

    /// <summary>
    /// True pada frame navigasi menu ke bawah: S, panah bawah, D-Pad bawah, atau stick kiri baru melewati Y &lt; -0.5.
    /// Di MonoGame, Y stick positif = ke atas, jadi ke bawah adalah nilai negatif.
    /// </summary>
    /// <returns>True jika pemain meminta pindah ke bawah frame ini.</returns>
    public bool IsMenuDownPressed() =>
        IsKeyJustPressed(Keys.S) ||
        IsKeyJustPressed(Keys.Down) ||
        IsButtonJustPressed(Buttons.DPadDown) ||
        ( _currentGamePadState.ThumbSticks.Left.Y < -0.5f && _previousGamePadState.ThumbSticks.Left.Y >= -0.5f );

    /// <summary>True pada frame Enter, Space, atau tombol A gamepad baru ditekan untuk memilih item menu.</summary>
    /// <returns>True jika konfirmasi diminta frame ini.</returns>
    public bool IsMenuConfirmPressed() =>
        IsKeyJustPressed(Keys.Enter) ||
        IsKeyJustPressed(Keys.Space) ||
        IsButtonJustPressed(Buttons.A);

    /// <summary>
    /// Menghasilkan arah gerak pemain di bidang dunia (X, Z), sudah diputar 45 derajat mengikuti kamera isometrik.
    /// Berbeda dengan menu, gerakan memakai IsKeyDown (ditahan), bukan just-pressed, karena pemain terus berjalan selama tombol ditahan.
    /// </summary>
    /// <returns>Vektor gerak dunia; X = sumbu X dunia, Y vektor ini = sumbu Z dunia. Zero jika tidak ada input.</returns>
    public NumericVector2 GetIsometricMoveVector()
    {
        // Koordinat layar: X kanan positif, Y bawah positif (seperti piksel layar).
        float inputX = 0f;
        float inputY = 0f;

        // Atas (W/panah atas) = Y negatif di koordinat layar.
        if ( _currentKeyboardState.IsKeyDown(Keys.W) || _currentKeyboardState.IsKeyDown(Keys.Up) )
        {
            inputY -= 1f;
        }

        // Bawah. Memakai += / -= sehingga menekan W dan S bersamaan saling meniadakan (hasil 0).
        if ( _currentKeyboardState.IsKeyDown(Keys.S) || _currentKeyboardState.IsKeyDown(Keys.Down) )
        {
            inputY += 1f;
        }

        // Kiri = X negatif.
        if ( _currentKeyboardState.IsKeyDown(Keys.A) || _currentKeyboardState.IsKeyDown(Keys.Left) )
        {
            inputX -= 1f;
        }

        // Kanan = X positif.
        if ( _currentKeyboardState.IsKeyDown(Keys.D) || _currentKeyboardState.IsKeyDown(Keys.Right) )
        {
            inputX += 1f;
        }

        if ( _currentGamePadState.IsConnected )
        {
            // Vector2 di sini milik MonoGame (Microsoft.Xna.Framework), nilai tiap sumbu -1..1.
            Vector2 leftStick = _currentGamePadState.ThumbSticks.Left;
            // Dead zone: LengthSquared() > 0.04f setara Length() > 0.2 (0.2^2 = 0.04), tanpa akar kuadrat.
            // Di bawah ambang ini stick dianggap diam agar drift hardware tidak menggerakkan pemain.
            if ( leftStick.LengthSquared() > 0.04f )
            {
                // Stick menimpa keyboard agar gerak analog (pelan/cepat) tetap utuh.
                // Y dibalik karena Y stick positif = atas, sedangkan inputY layar positif = bawah.
                inputX = leftStick.X;
                inputY = -leftStick.Y;
            }
        }

        // Jalur cepat tanpa input: kembalikan nol (struct, tanpa alokasi).
        if ( inputX == 0f && inputY == 0f )
        {
            return NumericVector2.Zero;
        }

        // Putar vektor input layar sebesar 45 derajat agar selaras dengan sudut kamera isometrik
        // 0.70710678f = 1/sqrt(2) = cos(45°) = sin(45°). Ditulis sebagai konstanta agar tidak menghitung akar tiap frame.
        const float inverseSqrt2 = 0.70710678f;
        // Rumus rotasi 2D: komponen layar dicampur sama besar (cos = sin), sehingga "atas" layar
        // menjadi arah diagonal dunia yang terlihat lurus ke atas dari kamera dengan yaw 45 derajat.
        float worldX = ( inputX + inputY ) * inverseSqrt2;
        float worldZ = ( inputY - inputX ) * inverseSqrt2;
        // Catatan: input diagonal keyboard (misal W+D) panjangnya sqrt(2); method ini tidak menormalisasinya.
        return new NumericVector2(worldX, worldZ);
    }

    /// <summary>True jika tombol keyboard ditekan frame ini dan tidak ditekan frame sebelumnya.</summary>
    /// <param name="key">Tombol keyboard yang dicek.</param>
    /// <returns>True hanya pada frame pertama tombol ditekan.</returns>
    private bool IsKeyJustPressed(Keys key) =>
        _currentKeyboardState.IsKeyDown(key) && !_previousKeyboardState.IsKeyDown(key);

    /// <summary>True jika tombol gamepad ditekan frame ini dan tidak ditekan frame sebelumnya.</summary>
    /// <param name="button">Tombol gamepad yang dicek.</param>
    /// <returns>True hanya pada frame pertama tombol ditekan.</returns>
    private bool IsButtonJustPressed(Buttons button) =>
        _currentGamePadState.IsButtonDown(button) && !_previousGamePadState.IsButtonDown(button);
}

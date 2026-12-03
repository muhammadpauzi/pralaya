# Code Craftsmanship, Full Naming & Zero-Allocation Standards (`Pralaya`)

Dokumen ini mengadaptasi standar elegansi kode untuk ekosistem **MonoGame 3.8.6 (.NET 10)**, **HLSL Shader Model 6.0**, dan **Blender Python**. Tujuannya agar setiap kode tetap ringkas secara arsitektur (*high-signal*), nol alokasi di hot loop, dan **bebas dari nama variabel singkatan yang membingungkan**.

---

## 1. Enam Hukum Craftsmanship Game Dev

```text
┌─────────────────────────────────────────────────────────────────────────┐
│                   THE 6 LAWS OF PRALAYA CRAFTSMANSHIP                     │
├─────────────────────────────────────────────────────────────────────────┤
│ 1. ZERO-GC IN HOT LOOPS      │ Pre-alokasi buffer di ctor/LoadContent;  │
│                              │ dilarang `new` / concat di Update/Draw.  │
│ 2. FULL DESCRIPTIVE NAMING   │ Dilarang singkatan kriptik (`sb`, `idx`, │
│                              │ `pos`, `dir`, `cfg`, `curr`, `prev`).    │
│ 3. VERTICAL DENSITY          │ Ringkas tapi jelas: braces wajib `{ }`,  │
│                              │ object initializer satu properti/baris.  │
│ 4. DECOUPLED SIMULATION      │ `Pralaya.Core` 100% bebas GPU & input;    │
│                              │ harus bisa dites headless via xUnit.     │
│ 5. GUARD CLAUSES FIRST       │ Early return di awal fungsi; hindari     │
│                              │ piramida `if` bersarang dalam.           │
│ 6. EDUCATIONAL CLARITY       │ Komentar singkat Bahasa Indonesia (`//`) │
│                              │ menjelaskan *mengapa*, bukan *apa*.      │
└─────────────────────────────────────────────────────────────────────────┘
```

---

## 2. Aturan Penamaan Penuh (*Zero-Abbreviation Policy*)

Nama variabel, parameter, field, dan method harus ditulis utuh agar mudah dipelajari tanpa menebak arti singkatan.

| Kategori | ❌ Dilarang (Singkatan Pendek) | ✅ Wajib (Nama Utuh & Jelas) |
| :--- | :--- | :--- |
| **Buffer & String** | `sb`, `buf`, `str`, `msg` | `stringBuilder`, `lineBuffer`, `queryBuffer`, `statusMessage` |
| **Waktu & Delta** | `dt`, `t`, `elap`, `dur` | `deltaTime` / `elapsedSeconds`, `totalSeconds`, `durationSeconds` |
| **Posisi & Vektor** | `pos`, `dir`, `vel`, `fwd`, `offs` | `position`, `direction`, `velocity`, `forwardDirection`, `shoulderOffset` |
| **Geometri & UI** | `r`, `rect`, `w`, `h`, `pt`, `sz` | `buttonRectangle`, `panelWidth`, `panelHeight`, `mousePoint`, `textSize` |
| **Grafis & Shader** | `gd`, `fx`, `tex`, `rt`, `mat`, `col` | `graphicsDevice`, `effect`, `texture`, `renderTarget`, `worldMatrix`, `color` |
| **Input & State** | `prev`, `curr`, `kb`, `gp`, `cfg` | `previousKeyboardState`, `currentKeyboardState`, `gamePadState`, `configuration` |
| **Index & Koleksi** | `idx`, `cnt`, `len`, `res` | `entityIndex`, `boneIndex`, `vertexCount`, `queryResults` |

> **Pengecualian yang wajar:**
> - Koordinat sumbu matematika standar (`x`, `y`, `z`, `u`, `v`, `width`, `height`) pada rumus vektor/mesh.
> - Indeks loop sederhana (`i`) untuk iterasi pendek 3–5 baris; untuk loop bersarang atau panjang, gunakan nama spesifik (`boneIndex`, `chunkRow`, `chunkColumn`).

---

## 3. Kerapatan Vertikal & Struktur Kontrol (*Vertical Density*)

1. **Wajib Kurung Kurawal `{ }`:** Setiap `if`, `else`, `for`, dan `foreach` wajib memakai blok `{ }` pada baris baru (selaras dengan [`.editorconfig`](../../.editorconfig) `csharp_prefer_braces = true:warning`). Dilarang menulis satu baris seperti `if (isPaused) return;`.
2. **Object Initializer Satu Properti per Baris:**
   ```csharp
   // ❌ Dilarang: menjejalkan semua properti ke satu baris
   var graphics = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 1280, PreferredBackBufferHeight = 720 };

   // ✅ Wajib: satu properti per baris dengan trailing comma
   var graphics = new GraphicsDeviceManager(this)
   {
       PreferredBackBufferWidth = 1280,
       PreferredBackBufferHeight = 720,
       PreferMultiSampling = true,
   };
   ```
3. **Pecah Parameter Panjang:** Pemanggilan method atau konstruktor dengan 3+ argumen yang melewati ~100 kolom dipecah satu argumen per baris.

---

## 4. Perbandingan Pola Kode MonoGame

### Contoh 1: Hot Loop `Update` / `Draw` (Zero-Allocation + Full Naming)

#### ❌ Kode Buruk (Alokasi Tiap Frame + Singkatan Kriptik)
```csharp
public void Draw(SpriteBatch sb, SpriteFont f, SimulationWorld w)
{
    if (f == null) return;
    var s = new StringBuilder(); // Memicu GC setiap frame (60-144x/detik)!
    s.Append("HP: " + w.Player.Health); // String concatenation mengalokasi heap
    sb.Begin();
    sb.DrawString(f, s.ToString(), new Vector2(18, 18), Color.LightGreen);
    sb.End();
}
```

#### ✅ Kode Rapi (Pre-Allocated Buffer + Guard Clause + Nama Utuh)
```csharp
public void Draw(SpriteBatch spriteBatch, SpriteFont? terminalFont, SimulationWorld simulationWorld)
{
    if (terminalFont is null)
    {
        return;
    }

    // Pakai ulang buffer instance agar tidak memicu Garbage Collector di loop 60+ FPS
    _hudBuffer.Clear();
    _hudBuffer.Append("║ HP  ");
    TerminalLayout.AppendProgressBar(_hudBuffer, simulationWorld.Player.HealthRatio, totalCells: 12);

    spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
    spriteBatch.DrawString(terminalFont, _hudBuffer, new Vector2(18f, 18f), new Color(135, 240, 185));
    spriteBatch.End();
}
```

### Contoh 2: Guard Clauses pada Simulasi & AI

#### ❌ Piramida Bersarang
```csharp
public void Update(float dt, Vector2 inp, bool paused)
{
    if (!paused)
    {
        if (dt > 0f)
        {
            // seluruh logika terjebak di indentasi dalam...
        }
    }
}
```

#### ✅ Guard Clause Datar di Awal Method
```csharp
public void Update(float elapsedSeconds, Vector2 playerMoveInput, bool isPaused)
{
    // Hentikan simulasi secara bersih saat menu jeda tampil di layar
    if (isPaused || elapsedSeconds <= 0f)
    {
        return;
    }

    ElapsedSimulationSeconds += elapsedSeconds;
    UpdatePlayerMovement(elapsedSeconds, playerMoveInput);
    RebuildSpatialHashGrid();
    CompanionAi.Update(elapsedSeconds, Companion, Player, _entities, SpatialGrid);
}
```

---

## 5. Standar Shader HLSL (SM 6.0 / DXC) & Blender Python

- **HLSL (`.fx`):** Wajib menargetkan `vs_6_0` / `ps_6_0`, memakai `Texture2D.Sample(SamplerState, uv)`, dan semantik `SV_TARGET`. Hindari default initializer pada variabel eksternal global jika memicu warning `$Globals` DXC.
- **Blender 4.x/5.x (`.py`):** Gunakan nama variabel jelas (`armatureObject`, `meshData`, `vertexGroup`, `principledBsdf`), `bmesh` custom data layers (bukan referensi `BMVert` yang di-cache setelah operasi destruktif), dan pastikan origin `(0, 0, 0)` dengan skala `1 Blender Unit = 1 Meter`.

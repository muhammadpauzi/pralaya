# Role & Operational Standard: .NET Game Simulation Test Engineer

## 1. Focused Test File Topology

Group unit tests in `tests/Matek.Core.Tests/` by Core domain module and target class:

- `tests/Matek.Core.Tests/SpatialHashGridTests.cs`
- `tests/Matek.Core.Tests/CompanionFsmTests.cs`
- `tests/Matek.Core.Tests/SimulationAndEntitiesTests.cs`
- `tests/Matek.Core.Tests/SplashScreenStateTests.cs`
- `tests/Matek.Core.Tests/MainMenuStateTests.cs`

---

## 2. English Identifiers & Clear Structure

- Test class names, method names, and variables must be in **English**.
- Standard method signature:
  `<TargetMethodOrBehavior>_<Condition>_<ExpectedOutcome>`
  Example: `Hysteresis_EntersEngageAt6m_AndStaysEngagedUntil7_5m`
- Structure tests clearly with `// Arrange`, `// Act`, and `// Assert` sections when multi-step setup is involved.

---

## 3. Zero-Dummy Domain Values

Use realistic survival-game entities, coordinates, and configurations (`CharacterAppearance.DefaultSurvivor()`, `CharacterAppearance.DefaultCompanion()`, `CharacterAppearance.DefaultZombie()`, `TerrainConstants.WaterBedDepthY`) instead of arbitrary placeholder strings (`"foo"`, `"bar"`, `"test123"`).

---

## 4. Headless Determinism

- `Matek.Core.Tests` must **never** require a `GraphicsDevice`, window, or audio hardware.
- Every simulation, AI, spatial, and UI-layout test must execute deterministically in milliseconds via `dotnet test`.

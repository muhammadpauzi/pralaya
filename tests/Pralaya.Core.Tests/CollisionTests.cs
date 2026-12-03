using System.Numerics;
using Pralaya.Core.Entities;
using Pralaya.Core.Physics;
using Pralaya.Core.Simulation;

namespace Pralaya.Core.Tests;

/**
 * Pengujian tabrakan tanpa grafis: pemisahan entitas vs entitas (lingkaran vs lingkaran) dan entitas vs penghalang
 * diam (kotak dan tabung), termasuk lewat SimulationWorld.Update agar urutan gerak -> tabrakan ikut teruji.
 *
 * Kenapa dipisah: Fisika tabrakan diuji terpisah dari SimulationAndEntitiesTests (kerangka/animasi/jeda) dan
 * InteractionTests (ray picking/menu konteks) agar kegagalan resolusi tumbukan lebih mudah dilacak.
 * Konteks: CollisionResolver dipanggil di dalam SimulationWorld.Update setelah posisi entitas dimajukan oleh input
 * gerak, sehingga entitas tidak pernah menembus dinding, peti, maupun sesama karakter.
 */
public sealed class CollisionTests
{
    // Toleransi galat floating-point sebesar 0.0001 meter untuk perbandingan jarak dan posisi 3D.
    private const float Precision = 1e-4f;

    // Helper pembuat entitas pemain sementara di koordinat datar (x, z) dengan Y = 0 agar skenario tabrakan ringkas.
    // Parameter: x dan z adalah koordinat pusat entitas dalam satuan meter.
    private static SimEntity CreateEntity(float x, float z) =>
        new(1, EntityKind.Player, new Vector3(x, 0f, z), CharacterAppearance.DefaultSurvivor());

    // Menghitung jarak datar (bidang XZ, mengabaikan tinggi Y) antara dua entitas karena tabrakan karakter bersifat 2D.
    // Parameter: first dan second adalah dua entitas yang jarak pusatnya akan diukur.
    private static float PlanarDistance(SimEntity first, SimEntity second) =>
        Vector2.Distance(new Vector2(first.Position.X, first.Position.Z), new Vector2(second.Position.X, second.Position.Z));

    /**
     * Dua entitas tumpang tindih didorong sama jauh ke arah berlawanan sampai tepat bersentuhan.
     * Konteks: Terjadi saat pemain berjalan menabrak karakter/NPC lain pada frame simulasi yang sama.
     * Contoh: Pemain radius 0.25 m di (0, 0) dan entitas lain di (0.3, 0) berjarak 0.3 m (kurang dari total radius 0.5 m),
     * sehingga masing-masing didorong 0.1 m ke (-0.1, 0) dan (0.4, 0) hingga jaraknya tepat 0.5 m.
     */
    [Fact]
    public void SeparateEntities_PushesBothApartEqually()
    {
        var first = CreateEntity(0f, 0f);
        var second = CreateEntity(0.3f, 0f);

        Assert.True(CollisionResolver.SeparateEntities(first, second));
        Assert.Equal(first.Radius + second.Radius, PlanarDistance(first, second), Precision);
        Assert.Equal(-0.1f, first.Position.X, Precision);
        Assert.Equal(0.4f, second.Position.X, Precision);
    }

    /**
     * Entitas yang tidak bersentuhan tidak digeser; entitas yang berhimpit tepat tetap dipisah (arah tetap +X).
     * Konteks: Mencegah pembagian dengan nol saat dua entitas kebetulan spawn di titik koordinat yang sama persis.
     * Contoh: Jarak 2 m -> tidak digeser (return false); jarak 0 m di (0, 0) -> tetap dipisah sejauh jumlah radius.
     */
    [Fact]
    public void SeparateEntities_IgnoresDistantPairs_AndSplitsCoincidentPairs()
    {
        var first = CreateEntity(0f, 0f);
        var distant = CreateEntity(2f, 0f);
        Assert.False(CollisionResolver.SeparateEntities(first, distant));
        Assert.Equal(2f, distant.Position.X);

        var coincident = CreateEntity(0f, 0f);
        Assert.True(CollisionResolver.SeparateEntities(first, coincident));
        Assert.Equal(first.Radius + coincident.Radius, PlanarDistance(first, coincident), Precision);
    }

    /**
     * Lingkaran yang menyentuh sisi kotak didorong keluar tegak lurus sisi itu.
     * Konteks: Dipakai saat karakter menyentuh dinding, meja, atau peti berbentuk AABB (StaticCollider.Box).
     * Contoh: Kotak setengah-lebar 0.5 m di (0, 0) dan entitas di (0.6, 0.1) didorong ke X = 0.5 + Radius, Z tetap 0.1.
     */
    [Fact]
    public void PushOutOfStatic_Box_PushesAlongNearestFace()
    {
        var box = StaticCollider.Box(0f, 0f, 0.5f, 0.5f, 1f);
        var entity = CreateEntity(0.6f, 0.1f);

        Assert.True(CollisionResolver.PushOutOfStatic(entity, box));
        Assert.Equal(0.5f + entity.Radius, entity.Position.X, Precision);
        Assert.Equal(0.1f, entity.Position.Z, Precision);
    }

    /**
     * Pusat lingkaran yang sudah masuk ke dalam kotak keluar lewat sisi terdekat (bukan menembus ke sisi lain).
     * Konteks: Menjaga karakter yang bergerak sangat cepat dalam satu frame agar tetap keluar ke sisi tempat ia datang.
     * Contoh: Kotak -0.5..0.5, entitas terlanjur di (0, -0.4) -> paling dekat ke sisi -Z (-0.5), keluar ke Z = -0.5 - Radius.
     */
    [Fact]
    public void PushOutOfStatic_Box_ExitsThroughNearestFaceWhenCenterInside()
    {
        var box = StaticCollider.Box(0f, 0f, 0.5f, 0.5f, 1f);
        var entity = CreateEntity(0f, -0.4f);

        Assert.True(CollisionResolver.PushOutOfStatic(entity, box));
        Assert.Equal(-0.5f - entity.Radius, entity.Position.Z, Precision);
        Assert.Equal(0f, entity.Position.X, Precision);
    }

    /**
     * Tabung diam: entitas didorong sampai jarak pusat = jumlah jari-jari; tabung jauh diabaikan.
     * Konteks: Dipakai untuk objek bundar seperti tiang, pohon, atau tong (StaticCollider.Cylinder).
     * Contoh: Tiang radius 0.5 m di (0, 0) dan entitas di (0, 0.6) didorong ke Z = 0.5 + Radius; entitas di (3, 0) diabaikan.
     */
    [Fact]
    public void PushOutOfStatic_Cylinder_PushesToTouchingDistance()
    {
        var pillar = StaticCollider.Cylinder(0f, 0f, 0.5f, 2f);
        var entity = CreateEntity(0f, 0.6f);

        Assert.True(CollisionResolver.PushOutOfStatic(entity, pillar));
        Assert.Equal(0.5f + entity.Radius, entity.Position.Z, Precision);

        var farEntity = CreateEntity(3f, 0f);
        Assert.False(CollisionResolver.PushOutOfStatic(farEntity, pillar));
        Assert.Equal(3f, farEntity.Position.X);
    }

    /**
     * Pemain berjalan lurus ke tiang selama 2 detik (120 frame @ 60 FPS): berhenti di permukaannya, tidak menembus.
     * Konteks: Menguji integrasi penuh urutan gerak -> CollisionResolver di dalam SimulationWorld.Update.
     * Contoh: Tiang radius 0.4 m ditaruh 2 m di depan pemain (-Z); setelah 120 langkah, Z pemain berhenti di pillarZ + 0.4 + Radius.
     */
    [Fact]
    public void SimulationWorld_PlayerStopsAtStaticObstacle()
    {
        var world = new SimulationWorld();
        var player = world.Player;
        var pillarX = player.Position.X;
        var pillarZ = player.Position.Z - 2f;
        world.AddStaticCollider(StaticCollider.Cylinder(pillarX, pillarZ, 0.4f, 2f));

        for ( var step = 0; step < 120; step++ )
        {
            world.Update(1f / 60f, new Vector2(0f, -1f), isPaused: false);
        }

        Assert.Equal(pillarZ + 0.4f + player.Radius, player.Position.Z, 1e-3f);
    }

    /**
     * Pemain berjalan ke boneka latihan: keduanya tidak pernah tumpang tindih, boneka ikut terdorong.
     * Konteks: Memverifikasi resolusi tabrakan antar-entitas berjalan di setiap frame simulasi.
     * Contoh: Pemain ditaruh 1 m di kiri boneka lalu berjalan ke +X selama 60 frame; jarak >= jumlah radius dan dummy bergeser ke +X.
     */
    [Fact]
    public void SimulationWorld_EntitiesNeverOverlap()
    {
        var world = new SimulationWorld();
        var player = world.Player;
        var dummy = world.Entities[1];
        var dummyStartX = dummy.Position.X;
        player.Position = new Vector3(dummy.Position.X - 1f, 0f, dummy.Position.Z);

        for ( var step = 0; step < 60; step++ )
        {
            world.Update(1f / 60f, new Vector2(1f, 0f), isPaused: false);
            Assert.True(PlanarDistance(player, dummy) >= player.Radius + dummy.Radius - 1e-3f);
        }

        Assert.True(dummy.Position.X > dummyStartX);
    }
}

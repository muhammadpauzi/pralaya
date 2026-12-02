namespace Matek.Core.Entities;

/// <summary>
/// "Racing Game Livery" customization: swaps 256x256 or 512x512 livery textures on 2 base meshes
/// and bolts rigid .glb props onto bone sockets (Head, Chest, Socket_Hand_L/R).
/// </summary>
public struct CharacterAppearance
{
    public BaseBodyType BodyType;
    public string LiveryTextureId;
    public string? HeadAttachmentId;
    public string? ChestAttachmentId;
    public string? RightHandAttachmentId;
    public string? LeftHandAttachmentId;

    public static CharacterAppearance DefaultSurvivor(BaseBodyType bodyType = BaseBodyType.Male) => new()
    {
        BodyType = bodyType,
        LiveryTextureId = bodyType == BaseBodyType.Male ? "livery_survivor_male_01" : "livery_survivor_female_01",
        HeadAttachmentId = "gear_beanie",
        ChestAttachmentId = "gear_backpack",
        RightHandAttachmentId = "weapon_crowbar",
        LeftHandAttachmentId = null
    };

    public static CharacterAppearance DefaultCompanion() => new()
    {
        BodyType = BaseBodyType.Female,
        LiveryTextureId = "livery_companion_tactical_01",
        HeadAttachmentId = "gear_helmet",
        ChestAttachmentId = "gear_backpack",
        RightHandAttachmentId = "weapon_carbine",
        LeftHandAttachmentId = null
    };

    public static CharacterAppearance DefaultZombie(BaseBodyType bodyType = BaseBodyType.Male) => new()
    {
        BodyType = bodyType,
        LiveryTextureId = "livery_zombie_bloodied_01"
    };
}

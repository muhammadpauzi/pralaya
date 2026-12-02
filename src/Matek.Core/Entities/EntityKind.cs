namespace Matek.Core.Entities;

public enum EntityKind : byte
{
    Player = 0,
    Companion = 1,
    Zombie = 2
}

public enum BaseBodyType : byte
{
    Male = 0,   // ~1.75m
    Female = 1  // ~1.66m
}

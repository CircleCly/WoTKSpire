using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;

namespace WotkEffects.WotkEffectsCode;

internal enum GiftAction : byte
{
    Flower = 0,
    Egg = 1,
    Wine = 2,
    Shoe = 3
}

internal enum GiftTargetKind : byte
{
    ScreenPosition = 0,
    Player = 1,
    Creature = 2
}

// Plain protocol data only. This type intentionally does not implement INetMessage,
// so the game's global message discovery cannot register it.
internal readonly record struct GiftMessage(
    GiftAction Action,
    byte EffectSeed,
    GiftTargetKind TargetKind,
    ulong TargetPlayerId,
    Vector2 NormalizedPosition,
    NetScreenType SourceScreen,
    uint TargetCombatId = 0,
    ulong TargetCombatScope = 0);

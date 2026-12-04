using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace WotkEffects.WotkEffectsCode;

internal static class GameUiPatches
{
    internal static void AfterGameReady(NGame __instance)
    {
        try
        {
            if (__instance.GetNodeOrNull<GiftController>("WotkGiftController") is null)
            {
                __instance.AddChild(new GiftController { Name = "WotkGiftController" });
            }

            __instance.GetNode<GiftController>("WotkGiftController").RegisterExistingTargets();
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Could not create the gift UI: {exception}");
        }
    }

    internal static void AfterPlayerStateReady(NMultiplayerPlayerState __instance)
    {
        try
        {
            GetGiftController()?.RegisterPlayerButtons(__instance);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Could not create player gift buttons: {exception}");
        }
    }

    internal static void AfterPlayerStateExit(NMultiplayerPlayerState __instance) =>
        GetGiftController()?.UnregisterTargetButtons(__instance);

    internal static void AfterCreatureReady(NCreature __instance)
    {
        try
        {
            GetGiftController()?.RegisterCreatureButtons(__instance);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Could not create creature gift buttons: {exception}");
        }
    }

    internal static void AfterCreatureExit(NCreature __instance) =>
        GetGiftController()?.UnregisterTargetButtons(__instance);

    internal static void AfterCreatureBoundsUpdated(NCreatureStateDisplay __instance) =>
        GetGiftController()?.RefreshCreatureButtonLayout(__instance);

    private static GiftController? GetGiftController() =>
        NGame.Instance?.GetNodeOrNull<GiftController>("WotkGiftController");

    internal static void AfterInputEntryReady(NInputSettingsEntry __instance)
    {
        try
        {
            HotkeyIntegration.ApplyEntryLabel(__instance);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Could not label a gift hotkey entry: {exception}");
        }
    }

    internal static void AfterInputDefaultsReset(NInputManager __instance)
    {
        try
        {
            HotkeyIntegration.RestoreCustomDefaults(__instance);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Could not restore gift hotkey defaults: {exception}");
        }
    }
}

using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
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
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Could not create the gift UI: {exception}");
        }
    }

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

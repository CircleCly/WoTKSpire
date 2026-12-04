using BaseLib.Config;

namespace WotkEffects.WotkEffectsCode;

internal static class ModConfigTitlePatch
{
    private const string DisplayName = "三国杀快捷效果";

    public static bool GetTitle(ModConfig config, ref string __result)
    {
        if (config.ModId != MainFile.ModId)
        {
            return true;
        }

        __result = DisplayName;
        return false;
    }
}

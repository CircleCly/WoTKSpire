using System.Reflection;
using BaseLib.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace WotkEffects.WotkEffectsCode;

[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node
{
    public const string ModId = "WotkEffects";

    internal static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } = new(ModId, LogType.Generic);

    public static void Initialize()
    {
        try
        {
            ModConfigRegistry.Register(ModId, new WotkEffectsConfig());
            VoiceAudio.LoadEmbeddedStream(Assembly.GetExecutingAssembly());
            GiftAssets.Load(Assembly.GetExecutingAssembly());
            HotkeyIntegration.RegisterStaticInputs();

            var harmony = new Harmony(ModId);
            PatchConfigTitle(harmony);
            PatchPostfix(
                harmony,
                typeof(FlavorSynchronizer),
                "CreateEndTurnPingDialogueIfNecessary",
                typeof(EndTurnPingPatch),
                nameof(EndTurnPingPatch.AfterPingDialogueCreated));
            PatchPostfix(harmony, typeof(NGame), nameof(NGame._Ready), typeof(GameUiPatches),
                nameof(GameUiPatches.AfterGameReady));
            PatchPostfix(harmony, typeof(NMultiplayerPlayerState), nameof(NMultiplayerPlayerState._Ready),
                typeof(GameUiPatches), nameof(GameUiPatches.AfterPlayerStateReady));
            PatchPostfix(harmony, typeof(NMultiplayerPlayerState), nameof(NMultiplayerPlayerState._ExitTree),
                typeof(GameUiPatches), nameof(GameUiPatches.AfterPlayerStateExit));
            PatchPostfix(harmony, typeof(NCreature), nameof(NCreature._Ready),
                typeof(GameUiPatches), nameof(GameUiPatches.AfterCreatureReady));
            PatchPostfix(harmony, typeof(NCreature), nameof(NCreature._ExitTree),
                typeof(GameUiPatches), nameof(GameUiPatches.AfterCreatureExit));
            PatchPostfix(harmony, typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.SetCreatureBounds),
                typeof(GameUiPatches), nameof(GameUiPatches.AfterCreatureBoundsUpdated));
            PatchPostfix(harmony, typeof(NInputSettingsEntry), nameof(NInputSettingsEntry._Ready),
                typeof(GameUiPatches), nameof(GameUiPatches.AfterInputEntryReady));
            PatchPostfix(harmony, typeof(NInputManager), nameof(NInputManager.ResetToDefaults),
                typeof(GameUiPatches), nameof(GameUiPatches.AfterInputDefaultsReset));

            // Mod initialization normally happens during NGame startup, which may be after
            // NGame._Ready has already returned. The deferred call covers that load order;
            // the _Ready postfix covers future/recreated NGame instances.
            if (NGame.Instance is { } game)
            {
                Callable.From(() => GameUiPatches.AfterGameReady(game)).CallDeferred();
            }

            Logger.Info("Loaded end-turn ping voice and four synchronized gift reaction features.");
        }
        catch (Exception exception)
        {
            Logger.Error($"Failed to initialize: {exception}");
        }
    }

    private static void PatchConfigTitle(Harmony harmony)
    {
        // BaseLib 3.4.8 falls back to the root namespace when a mod does not provide
        // a WOTKEFFECTS.mod_title localization entry. This mod has no localization
        // PCK, so supply the manifest display name directly in the config list.
        var submenuType = AccessTools.TypeByName("BaseLib.Config.UI.NModConfigSubmenu");
        var target = submenuType is null
            ? null
            : AccessTools.Method(submenuType, "GetModTitle", new[] { typeof(ModConfig) });
        var prefix = AccessTools.Method(typeof(ModConfigTitlePatch), nameof(ModConfigTitlePatch.GetTitle));

        if (target is null || prefix is null)
        {
            Logger.Warn("Could not patch BaseLib's mod config title; the config page will use BaseLib's fallback name.");
            return;
        }

        harmony.Patch(target, prefix: new HarmonyMethod(prefix));
    }

    private static void PatchPostfix(
        Harmony harmony,
        Type targetType,
        string targetMethod,
        Type patchType,
        string patchMethod)
    {
        var target = AccessTools.Method(targetType, targetMethod)
            ?? throw new MissingMethodException(targetType.FullName, targetMethod);
        var postfix = AccessTools.Method(patchType, patchMethod)
            ?? throw new MissingMethodException(patchType.FullName, patchMethod);
        harmony.Patch(target, postfix: new HarmonyMethod(postfix));
    }
}

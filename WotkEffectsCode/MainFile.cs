using System.Reflection;
using BaseLib.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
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
            PatchPostfix(
                harmony,
                typeof(FlavorSynchronizer),
                "CreateEndTurnPingDialogueIfNecessary",
                typeof(EndTurnPingPatch),
                nameof(EndTurnPingPatch.AfterPingDialogueCreated));
            PatchPostfix(harmony, typeof(NGame), nameof(NGame._Ready), typeof(GameUiPatches),
                nameof(GameUiPatches.AfterGameReady));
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

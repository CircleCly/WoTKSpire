using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Multiplayer.Game;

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
            VoiceAudio.LoadEmbeddedStream(Assembly.GetExecutingAssembly());

            var target = AccessTools.Method(
                typeof(FlavorSynchronizer),
                "CreateEndTurnPingDialogueIfNecessary");
            var postfix = AccessTools.Method(
                typeof(EndTurnPingPatch),
                nameof(EndTurnPingPatch.AfterPingDialogueCreated));

            if (target is null || postfix is null)
            {
                Logger.Error("Could not find the end-turn ping patch target. The game API may have changed.");
                return;
            }

            var harmony = new Harmony(ModId);
            harmony.Patch(target, postfix: new HarmonyMethod(postfix));
            Logger.Info("Loaded end-turn ping voice patch.");
        }
        catch (Exception exception)
        {
            Logger.Error($"Failed to initialize: {exception}");
        }
    }
}

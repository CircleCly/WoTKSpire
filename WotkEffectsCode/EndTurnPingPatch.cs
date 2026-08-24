using MegaCrit.Sts2.Core.Entities.Players;

namespace WotkEffects.WotkEffectsCode;

internal static class EndTurnPingPatch
{
    // This method is the shared path for both the local sender and remote receivers.
    internal static void AfterPingDialogueCreated(Player player)
    {
        try
        {
            VoiceAudio.Play(player.Character);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Could not play an end-turn ping voice: {exception}");
        }
    }
}

using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace WotkEffects.WotkEffectsCode;

internal static class VoiceAudio
{
    private const string AudioResource = "WotkEffects.Assets.Audio.end_turn_ping.mp3";

    private static AudioStreamMP3? _voice;
    private static AudioStreamPlayer? _player;

    internal static void LoadEmbeddedStream(Assembly assembly)
    {
        using var resource = assembly.GetManifestResourceStream(AudioResource)
            ?? throw new InvalidOperationException($"Missing embedded resource '{AudioResource}'.");
        using var memory = new MemoryStream();
        resource.CopyTo(memory);

        _voice = AudioStreamMP3.LoadFromBuffer(memory.ToArray())
            ?? throw new InvalidDataException($"'{AudioResource}' is not a valid MP3 stream.");
        _voice.Loop = false;
    }

    internal static void Play()
    {
        if (!WotkEffectsConfig.EndTurnPingVoiceEnabled)
        {
            return;
        }

        if (_voice is null)
        {
            MainFile.Logger.Error("The ping voice asset was not loaded.");
            return;
        }

        if (_player is null || !GodotObject.IsInstanceValid(_player))
        {
            var game = NGame.Instance;
            if (game is null)
            {
                MainFile.Logger.Error("NGame is not ready; skipping the ping voice.");
                return;
            }

            _player = new AudioStreamPlayer
            {
                Name = "WotkEffectsPingVoice",
                Bus = "Master"
            };
            game.AddChild(_player);
        }

        _player.Stop();
        _player.Stream = _voice;
        _player.Play();
    }
}

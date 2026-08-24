using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;

namespace WotkEffects.WotkEffectsCode;

internal static class VoiceAudio
{
    private const string MaleAudioResource = "WotkEffects.Assets.Audio.end_turn_ping_male.mp3";
    private const string FemaleAudioResource = "WotkEffects.Assets.Audio.end_turn_ping_female.mp3";

    private static AudioStreamMP3? _maleVoice;
    private static AudioStreamMP3? _femaleVoice;
    private static AudioStreamPlayer? _player;
    private static ulong? _lastPlayedAtMilliseconds;

    internal static void LoadEmbeddedStream(Assembly assembly)
    {
        _maleVoice = LoadEmbeddedStream(assembly, MaleAudioResource);
        _femaleVoice = LoadEmbeddedStream(assembly, FemaleAudioResource);
    }

    private static AudioStreamMP3 LoadEmbeddedStream(Assembly assembly, string resourceName)
    {
        using var resource = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource '{resourceName}'.");
        using var memory = new MemoryStream();
        resource.CopyTo(memory);

        var voice = AudioStreamMP3.LoadFromBuffer(memory.ToArray())
            ?? throw new InvalidDataException($"'{resourceName}' is not a valid MP3 stream.");
        voice.Loop = false;
        return voice;
    }

    internal static void Play(CharacterModel character)
    {
        if (!WotkEffectsConfig.EndTurnPingVoiceEnabled)
        {
            return;
        }

        var voice = WotkEffectsConfig.UsesFemaleVoice(character) ? _femaleVoice : _maleVoice;
        if (voice is null)
        {
            MainFile.Logger.Error("The selected ping voice asset was not loaded.");
            return;
        }

        var now = Time.GetTicksMsec();
        if (_lastPlayedAtMilliseconds is { } lastPlayedAt
            && now >= lastPlayedAt
            && now - lastPlayedAt < WotkEffectsConfig.VoiceCooldownMilliseconds)
        {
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
        _player.Stream = voice;
        _player.Play();
        _lastPlayedAtMilliseconds = now;
    }
}

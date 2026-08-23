using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace WotkEffects.WotkEffectsCode;

internal static class GiftAssets
{
    private const string ResourcePrefix = "WotkEffects.Assets";

    private static readonly List<AudioStreamPlayer> AudioPlayers = [];

    internal static Texture2D FlowerIcon { get; private set; } = null!;
    internal static Texture2D EggIcon { get; private set; } = null!;
    internal static Texture2D FlowerStar { get; private set; } = null!;
    internal static IReadOnlyList<Texture2D> FlowerFrames { get; private set; } = [];
    internal static IReadOnlyList<Texture2D> EggFrames { get; private set; } = [];

    private static IReadOnlyList<AudioStreamMP3> FlowerAudio { get; set; } = [];
    private static IReadOnlyList<AudioStreamMP3> EggAudio { get; set; } = [];

    internal static void Load(Assembly assembly)
    {
        FlowerIcon = LoadTexture(assembly, $"{ResourcePrefix}.Image.flower.egg.png");
        EggIcon = LoadTexture(assembly, $"{ResourcePrefix}.Image.egg.egg.png");
        FlowerStar = LoadTexture(assembly, $"{ResourcePrefix}.Image.flower.star.png");
        FlowerFrames = LoadFrames(assembly, "flower");
        EggFrames = LoadFrames(assembly, "egg");
        FlowerAudio =
        [
            LoadAudio(assembly, $"{ResourcePrefix}.Audio.flower1.mp3"),
            LoadAudio(assembly, $"{ResourcePrefix}.Audio.flower2.mp3")
        ];
        EggAudio =
        [
            LoadAudio(assembly, $"{ResourcePrefix}.Audio.egg1.mp3"),
            LoadAudio(assembly, $"{ResourcePrefix}.Audio.egg2.mp3")
        ];
    }

    internal static Texture2D GetIcon(GiftAction action)
    {
        return action == GiftAction.Flower ? FlowerIcon : EggIcon;
    }

    internal static void PlayAudio(GiftAction action, byte variant)
    {
        if (!WotkEffectsConfig.GiftAudioEnabled)
        {
            return;
        }

        var streams = action == GiftAction.Flower ? FlowerAudio : EggAudio;
        if (streams.Count == 0)
        {
            return;
        }

        var game = NGame.Instance;
        if (game is null)
        {
            return;
        }

        var player = AudioPlayers.FirstOrDefault(candidate =>
            GodotObject.IsInstanceValid(candidate) && !candidate.Playing);

        if (player is null)
        {
            player = new AudioStreamPlayer
            {
                Name = $"WotkEffectsGiftAudio{AudioPlayers.Count + 1}",
                Bus = "SFX"
            };
            game.AddChild(player);
            AudioPlayers.Add(player);
        }

        player.Stream = streams[variant % streams.Count];
        player.Play();
    }

    private static IReadOnlyList<Texture2D> LoadFrames(Assembly assembly, string directory)
    {
        return
        [
            LoadTexture(assembly, $"{ResourcePrefix}.Image.{directory}.egg1.png"),
            LoadTexture(assembly, $"{ResourcePrefix}.Image.{directory}.egg2.png"),
            LoadTexture(assembly, $"{ResourcePrefix}.Image.{directory}.egg3.png")
        ];
    }

    private static Texture2D LoadTexture(Assembly assembly, string resourceName)
    {
        var data = ReadResource(assembly, resourceName);
        var image = new Image();
        var error = image.LoadPngFromBuffer(data);
        if (error != Error.Ok)
        {
            throw new InvalidDataException($"'{resourceName}' is not a valid PNG image ({error}).");
        }

        return ImageTexture.CreateFromImage(image);
    }

    private static AudioStreamMP3 LoadAudio(Assembly assembly, string resourceName)
    {
        var audio = AudioStreamMP3.LoadFromBuffer(ReadResource(assembly, resourceName))
            ?? throw new InvalidDataException($"'{resourceName}' is not a valid MP3 stream.");
        audio.Loop = false;
        return audio;
    }

    private static byte[] ReadResource(Assembly assembly, string resourceName)
    {
        using var resource = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource '{resourceName}'.");
        using var memory = new MemoryStream();
        resource.CopyTo(memory);
        return memory.ToArray();
    }
}

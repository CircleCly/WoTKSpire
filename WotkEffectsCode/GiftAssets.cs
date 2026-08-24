using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace WotkEffects.WotkEffectsCode;

internal enum GiftAudioCue : byte
{
    FlowerImpact,
    EggImpact,
    WinePrelude,
    WineFinale,
    ShoeLaunch,
    ShoeImpact
}

internal static class GiftAssets
{
    private const string ResourcePrefix = "WotkEffects.Assets";
    private static readonly List<AudioStreamPlayer> AudioPlayers = [];

    internal static Texture2D FlowerIcon { get; private set; } = null!;
    internal static Texture2D EggIcon { get; private set; } = null!;
    internal static Texture2D WineIcon { get; private set; } = null!;
    internal static Texture2D ShoeIcon { get; private set; } = null!;
    internal static Texture2D FlowerStar { get; private set; } = null!;
    internal static Texture2D WineRose { get; private set; } = null!;
    internal static Texture2D WineJugSecondary { get; private set; } = null!;
    internal static Texture2D ShoeEgg { get; private set; } = null!;
    internal static Texture2D ShoeSecondary { get; private set; } = null!;
    internal static IReadOnlyList<Texture2D> FlowerFrames { get; private set; } = [];
    internal static IReadOnlyList<Texture2D> EggFrames { get; private set; } = [];
    internal static IReadOnlyList<Texture2D> WineBurstFrames { get; private set; } = [];
    internal static IReadOnlyList<Texture2D> ShoeBreakFrames { get; private set; } = [];
    internal static IReadOnlyList<Texture2D> HitFrames { get; private set; } = [];

    private static IReadOnlyList<AudioStreamMP3> FlowerAudio { get; set; } = [];
    private static IReadOnlyList<AudioStreamMP3> EggAudio { get; set; } = [];
    private static IReadOnlyList<AudioStreamMP3> WineAudio { get; set; } = [];
    private static IReadOnlyList<AudioStreamMP3> ShoeAudio { get; set; } = [];

    internal static void Load(Assembly assembly)
    {
        FlowerIcon = LoadTexture(assembly, $"{ResourcePrefix}.Image.flower.egg.png");
        EggIcon = LoadTexture(assembly, $"{ResourcePrefix}.Image.egg.egg.png");
        WineIcon = LoadTexture(assembly, $"{ResourcePrefix}.Image.wine.shoe.png");
        ShoeIcon = LoadTexture(assembly, $"{ResourcePrefix}.Image.shoe.shoe.png");
        FlowerStar = LoadTexture(assembly, $"{ResourcePrefix}.Image.flower.star.png");
        WineRose = LoadTexture(assembly, $"{ResourcePrefix}.Image.wine.egg.png");
        WineJugSecondary = LoadTexture(assembly, $"{ResourcePrefix}.Image.wine.shoe_s.png");
        ShoeEgg = LoadTexture(assembly, $"{ResourcePrefix}.Image.shoe.egg.png");
        ShoeSecondary = LoadTexture(assembly, $"{ResourcePrefix}.Image.shoe.shoe_s.png");
        FlowerFrames = LoadFrames(assembly, "flower", "egg", 1, 3);
        EggFrames = LoadFrames(assembly, "egg", "egg", 1, 3);
        WineBurstFrames = LoadFrames(assembly, "wine", "egg", 0, 18);
        ShoeBreakFrames = LoadFrames(assembly, "shoe", "egg", 1, 8);
        HitFrames = LoadFrames(assembly, "shoe", "hit", 1, 10);
        FlowerAudio = LoadAudioPair(assembly, "flower");
        EggAudio = LoadAudioPair(assembly, "egg");
        WineAudio = LoadAudioPair(assembly, "wine");
        ShoeAudio = LoadAudioPair(assembly, "shoe");
    }

    internal static Texture2D GetIcon(GiftAction action) => action switch
    {
        GiftAction.Flower => FlowerIcon,
        GiftAction.Egg => EggIcon,
        GiftAction.Wine => WineIcon,
        GiftAction.Shoe => ShoeIcon,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown gift action.")
    };

    internal static void PlayActionAudio(GiftAction action, byte effectSeed)
    {
        var cue = action switch
        {
            GiftAction.Flower => GiftAudioCue.FlowerImpact,
            GiftAction.Egg => GiftAudioCue.EggImpact,
            _ => throw new ArgumentOutOfRangeException(nameof(action), action,
                "Long-form gift actions play audio from their animation timeline.")
        };
        PlayCue(cue, effectSeed);
    }

    internal static void PlayCue(GiftAudioCue cue, byte variant = 0)
    {
        if (!WotkEffectsConfig.GiftAudioEnabled)
        {
            return;
        }

        var (streams, index) = cue switch
        {
            GiftAudioCue.FlowerImpact => (FlowerAudio, variant & 1),
            GiftAudioCue.EggImpact => (EggAudio, variant & 1),
            GiftAudioCue.WinePrelude => (WineAudio, 0),
            GiftAudioCue.WineFinale => (WineAudio, 1),
            GiftAudioCue.ShoeLaunch => (ShoeAudio, 0),
            GiftAudioCue.ShoeImpact => (ShoeAudio, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(cue), cue, "Unknown gift audio cue.")
        };

        if (streams.Count == 0 || NGame.Instance is not { } game)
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

        player.Stream = streams[index % streams.Count];
        player.Play();
    }

    private static IReadOnlyList<Texture2D> LoadFrames(
        Assembly assembly, string directory, string prefix, int first, int last)
    {
        var frames = new List<Texture2D>(last - first + 1);
        for (var index = first; index <= last; index++)
        {
            frames.Add(LoadTexture(assembly,
                $"{ResourcePrefix}.Image.{directory}.{prefix}{index}.png"));
        }
        return frames;
    }

    private static IReadOnlyList<AudioStreamMP3> LoadAudioPair(Assembly assembly, string prefix) =>
    [
        LoadAudio(assembly, $"{ResourcePrefix}.Audio.{prefix}1.mp3"),
        LoadAudio(assembly, $"{ResourcePrefix}.Audio.{prefix}2.mp3")
    ];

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

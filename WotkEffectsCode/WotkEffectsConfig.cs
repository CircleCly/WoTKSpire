using System.Reflection;
using System.Text.Json;
using BaseLib.Config;
using BaseLib.Config.UI;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;

namespace WotkEffects.WotkEffectsCode;

internal sealed class WotkEffectsConfig : SimpleModConfig
{
    private const string MaleVoice = "male";
    private const string FemaleVoice = "female";
    private const string FoolCharacterType = "MegaCrit.Sts2.Core.Models.Characters.Fool";

    private static string? _cachedVoiceProfilesJson;
    private static Dictionary<string, string> _cachedVoiceProfiles = new(StringComparer.Ordinal);

    public static bool GiftAudioEnabled { get; set; } = true;

    public static bool GiftVisualEffectsEnabled { get; set; } = true;

    public static bool EndTurnPingVoiceEnabled { get; set; } = true;

    public static string CharacterVoiceProfilesJson { get; set; } = "{}";

    [ConfigSlider(1000, 10000, 100, Format = "{0:0} ms")]
    public static int EndTurnPingVoiceCooldownMilliseconds { get; set; } = 1000;

    [ConfigSlider(0, 5000, 25, Format = "{0:0} ms")]
    public static int SpamCooldownMilliseconds { get; set; } = 200;

    internal static ulong VoiceCooldownMilliseconds =>
        (ulong)Math.Clamp(EndTurnPingVoiceCooldownMilliseconds, 1000, 10000);

    internal static ulong CooldownMilliseconds =>
        (ulong)Math.Clamp(SpamCooldownMilliseconds, 0, 5000);

    public override void SetupConfigUI(Control optionContainer)
    {
        AddSection(optionContainer, "快捷效果");
        AddToggle(optionContainer, nameof(GiftAudioEnabled), "播放快捷效果音频");
        AddToggle(optionContainer, nameof(GiftVisualEffectsEnabled), "显示快捷效果动画");

        AddSection(optionContainer, "结束回合 Ping");
        AddToggle(optionContainer, nameof(EndTurnPingVoiceEnabled), "播放催促语音");
        AddSlider(optionContainer, nameof(EndTurnPingVoiceCooldownMilliseconds), "催促语音最小间隔");
        AddCharacterVoiceOptions(optionContainer);

        AddSection(optionContainer, "防刷屏");
        AddSlider(optionContainer, nameof(SpamCooldownMilliseconds), "快捷效果发送间隔");

        AddRestoreDefaultsButton(optionContainer);
        SetupFocusNeighbors(optionContainer);
    }

    private void AddToggle(Control container, string propertyName, string label)
    {
        AddOption(container, propertyName, label, CreateRawTickboxControl);
    }

    private void AddSlider(Control container, string propertyName, string label)
    {
        AddOption(container, propertyName, label, CreateRawSliderControl);
    }

    private void AddOption(
        Control container,
        string propertyName,
        string label,
        Func<PropertyInfo, Control> controlFactory)
    {
        var property = typeof(WotkEffectsConfig).GetProperty(
            propertyName,
            BindingFlags.Public | BindingFlags.Static)
            ?? throw new MissingMemberException(typeof(WotkEffectsConfig).FullName, propertyName);
        var row = new NConfigOptionRow(
            ModPrefix,
            propertyName,
            CreateRawLabelControl(label, 28),
            controlFactory(property))
        {
            UniqueNameInOwner = true
        };
        container.AddChild(row);
        row.Owner = container;
    }

    private void AddSection(Control container, string label)
    {
        container.AddChild(CreateSectionHeader(label));
    }

    private void AddCharacterVoiceOptions(Control container)
    {
        AddSection(container, "角色催促声线");

        List<CharacterModel> characters;
        try
        {
            characters = ModelDb.AllCharacters
                .Where(character => character.IsPlayable)
                .OrderBy(GetCharacterDisplayName, StringComparer.CurrentCulture)
                .ThenBy(GetCharacterKey, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Could not enumerate playable characters for voice settings: {exception}");
            return;
        }

        var selectors = new List<(CharacterModel Character, OptionButton Selector)>();
        for (var index = 0; index < characters.Count; index++)
        {
            var character = characters[index];
            var selector = new OptionButton
            {
                CustomMinimumSize = new Vector2(180F, 44F),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            selector.AddItem("男声");
            selector.AddItem("女声");
            selector.Select(UsesFemaleVoice(character) ? 1 : 0);
            selector.ItemSelected += selectedIndex =>
                SetCharacterVoice(character, selectedIndex == 1);

            var row = new NConfigOptionRow(
                ModPrefix,
                $"CharacterVoice{index}",
                CreateRawLabelControl(GetCharacterDisplayName(character), 28),
                selector)
            {
                UniqueNameInOwner = true
            };
            container.AddChild(row);
            row.Owner = container;
            selectors.Add((character, selector));
        }

        _configReloadedHandlers.Add(() =>
        {
            foreach (var (character, selector) in selectors)
            {
                if (GodotObject.IsInstanceValid(selector))
                {
                    selector.Select(UsesFemaleVoice(character) ? 1 : 0);
                }
            }
        });
    }

    internal static bool UsesFemaleVoice(CharacterModel character)
    {
        var profiles = GetVoiceProfiles();
        if (profiles.TryGetValue(GetCharacterKey(character), out var configuredVoice))
        {
            return string.Equals(configuredVoice, FemaleVoice, StringComparison.OrdinalIgnoreCase);
        }

        // Neutral characters retain the original behavior: only explicitly feminine
        // characters use the female voice until the player chooses otherwise. The Fool
        // is a special neutral character and uses the female voice by default.
        if (string.Equals(character.GetType().FullName, FoolCharacterType, StringComparison.Ordinal))
        {
            return true;
        }

        return character.Gender == CharacterGender.Feminine;
    }

    private void SetCharacterVoice(CharacterModel character, bool female)
    {
        var profiles = new Dictionary<string, string>(GetVoiceProfiles(), StringComparer.Ordinal)
        {
            [GetCharacterKey(character)] = female ? FemaleVoice : MaleVoice
        };
        CharacterVoiceProfilesJson = JsonSerializer.Serialize(profiles);
        _cachedVoiceProfilesJson = CharacterVoiceProfilesJson;
        _cachedVoiceProfiles = profiles;
        Changed();
    }

    private static IReadOnlyDictionary<string, string> GetVoiceProfiles()
    {
        if (string.Equals(_cachedVoiceProfilesJson, CharacterVoiceProfilesJson, StringComparison.Ordinal))
        {
            return _cachedVoiceProfiles;
        }

        try
        {
            _cachedVoiceProfiles = JsonSerializer.Deserialize<Dictionary<string, string>>(
                    CharacterVoiceProfilesJson)
                ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (JsonException exception)
        {
            MainFile.Logger.Error(
                $"Could not parse character voice settings; using character defaults: {exception.Message}");
            _cachedVoiceProfiles = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        _cachedVoiceProfilesJson = CharacterVoiceProfilesJson;
        return _cachedVoiceProfiles;
    }

    private static string GetCharacterKey(CharacterModel character) =>
        $"{character.Id.Category}:{character.Id.Entry}";

    private static string GetCharacterDisplayName(CharacterModel character)
    {
        try
        {
            var title = character.Title.GetFormattedText();
            return string.IsNullOrWhiteSpace(title) ? character.Id.Entry : title;
        }
        catch
        {
            return character.Id.Entry;
        }
    }
}

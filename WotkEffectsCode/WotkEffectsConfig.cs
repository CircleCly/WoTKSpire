using System.Reflection;
using BaseLib.Config;
using BaseLib.Config.UI;
using Godot;

namespace WotkEffects.WotkEffectsCode;

internal sealed class WotkEffectsConfig : SimpleModConfig
{
    public static bool GiftAudioEnabled { get; set; } = true;

    public static bool GiftVisualEffectsEnabled { get; set; } = true;

    public static bool EndTurnPingVoiceEnabled { get; set; } = true;

    [ConfigSlider(0, 5000, 25, Format = "{0:0} ms")]
    public static int SpamCooldownMilliseconds { get; set; } = 200;

    internal static ulong CooldownMilliseconds =>
        (ulong)Math.Clamp(SpamCooldownMilliseconds, 0, 5000);

    public override void SetupConfigUI(Control optionContainer)
    {
        AddSection(optionContainer, "送花 / 砸蛋");
        AddToggle(optionContainer, nameof(GiftAudioEnabled), "播放送花和砸蛋音效");
        AddToggle(optionContainer, nameof(GiftVisualEffectsEnabled), "显示送花和砸蛋视觉效果");

        AddSection(optionContainer, "结束回合 Ping");
        AddToggle(optionContainer, nameof(EndTurnPingVoiceEnabled), "播放催促语音");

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
}

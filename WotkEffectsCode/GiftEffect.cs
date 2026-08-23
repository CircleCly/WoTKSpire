using Godot;

namespace WotkEffects.WotkEffectsCode;

internal sealed partial class GiftEffect : Control
{
    private readonly GiftAction _action;
    private readonly Vector2 _start;
    private readonly Vector2 _target;
    private readonly bool _compact;

    private GiftEffect(GiftAction action, Vector2 start, Vector2 target, bool compact)
    {
        _action = action;
        _start = start;
        _target = target;
        _compact = compact;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    internal static void Spawn(Control parent, GiftAction action, Vector2 start, Vector2 target, bool compact)
    {
        var effect = new GiftEffect(action, start, target, compact)
        {
            Name = action == GiftAction.Flower ? "WotkFlowerEffect" : "WotkEggEffect"
        };
        effect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        parent.AddChild(effect);
    }

    public override void _Ready()
    {
        RunAnimation();
    }

    private async void RunAnimation()
    {
        try
        {
            var size = _compact ? new Vector2(56f, 56f) : new Vector2(88f, 88f);
            var icon = CreateTextureRect(GiftAssets.GetIcon(_action), size);
            AddChild(icon);
            icon.GlobalPosition = _start - size * 0.5f;

            var flight = CreateTween();
            flight.TweenProperty(icon, "global_position", _target - size * 0.5f, _compact ? 0.22 : 0.38)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Quad);
            flight.Parallel().TweenProperty(icon, "rotation", _action == GiftAction.Egg ? 5.5f : 0.45f,
                _compact ? 0.22 : 0.38);
            flight.Parallel().TweenProperty(icon, "scale", _compact ? Vector2.One * 0.8f : Vector2.One * 1.08f,
                _compact ? 0.22 : 0.38);
            await ToSignal(flight, Tween.SignalName.Finished);

            var frames = _action == GiftAction.Flower ? GiftAssets.FlowerFrames : GiftAssets.EggFrames;
            foreach (var frame in frames)
            {
                icon.Texture = frame;
                icon.Rotation = 0f;
                await ToSignal(GetTree().CreateTimer(0.095), SceneTreeTimer.SignalName.Timeout);
            }

            if (_action == GiftAction.Flower)
            {
                SpawnStar(size);
            }

            var fade = CreateTween();
            fade.TweenInterval(_compact ? 0.32 : 0.55);
            fade.TweenProperty(icon, "modulate:a", 0f, 0.22);
            fade.Parallel().TweenProperty(icon, "position:y", icon.Position.Y - 24f, 0.22);
            await ToSignal(fade, Tween.SignalName.Finished);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Gift animation failed: {exception}");
        }
        finally
        {
            QueueFree();
        }
    }

    private void SpawnStar(Vector2 iconSize)
    {
        var starSize = _compact ? new Vector2(30f, 30f) : new Vector2(46f, 46f);
        var star = CreateTextureRect(GiftAssets.FlowerStar, starSize);
        AddChild(star);
        star.GlobalPosition = _target + new Vector2(iconSize.X * 0.12f, -iconSize.Y * 0.65f);
        star.Scale = Vector2.Zero;

        var sparkle = CreateTween();
        sparkle.TweenProperty(star, "scale", Vector2.One, 0.16)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Back);
        sparkle.TweenProperty(star, "rotation", 1.4f, 0.28);
        sparkle.Parallel().TweenProperty(star, "modulate:a", 0f, 0.28);
    }

    private static TextureRect CreateTextureRect(Texture2D texture, Vector2 size)
    {
        return new TextureRect
        {
            Texture = texture,
            Size = size,
            PivotOffset = size * 0.5f,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        };
    }
}

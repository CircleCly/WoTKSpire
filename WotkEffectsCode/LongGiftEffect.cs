using Godot;

namespace WotkEffects.WotkEffectsCode;

internal sealed partial class LongGiftEffect : Control
{
    private const double WineCadenceSeconds = 0.32;
    private const double ShoeCadenceSeconds = 0.12;
    private const double PreludeProjectileSeconds = 0.25;
    private const double FinaleProjectileSeconds = 0.66;

    private readonly GiftAction _action;
    private readonly Vector2 _start;
    private readonly Vector2 _target;
    private readonly bool _compact;
    private readonly byte _effectSeed;

    private LongGiftEffect(
        GiftAction action,
        Vector2 start,
        Vector2 target,
        bool compact,
        byte effectSeed)
    {
        _action = action;
        _start = start;
        _target = target;
        _compact = compact;
        _effectSeed = effectSeed;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    internal static void Spawn(
        Control parent,
        GiftAction action,
        Vector2 start,
        Vector2 target,
        bool compact,
        byte effectSeed)
    {
        if (action is not (GiftAction.Wine or GiftAction.Shoe))
        {
            throw new ArgumentOutOfRangeException(nameof(action), action,
                "Only wine and shoe use the long-form animation.");
        }

        var effect = new LongGiftEffect(action, start, target, compact, effectSeed)
        {
            Name = action == GiftAction.Wine ? "WotkWineEffect" : "WotkShoeEffect"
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
            if (_action == GiftAction.Wine)
            {
                await RunWineAnimation();
            }
            else
            {
                await RunShoeAnimation();
            }
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Long gift animation failed: {exception}");
        }
        finally
        {
            QueueFree();
        }
    }

    private async Task RunWineAnimation()
    {
        var random = new SyncedEffectRandom(_effectSeed, _action);
        var preludeTasks = new List<Task>(7);

        GiftAssets.PlayCue(GiftAudioCue.WinePrelude);
        for (var index = 0; index < 7; index++)
        {
            var offset = new Vector2(
                random.NextRange(-35F, 35F),
                random.NextRange(-30F, 40F));
            preludeTasks.Add(RunPreludeProjectile(
                GiftAssets.WineRose,
                GiftAssets.WineBurstFrames,
                offset,
                0.7F,
                1.7F,
                0.37,
                null));
            await Delay(WineCadenceSeconds);
        }

        await Delay(0.2);
        GiftAssets.PlayCue(GiftAudioCue.WineFinale);
        var first = LaunchFinalProjectile(GiftAssets.WineIcon, 0);
        var second = LaunchFinalProjectile(GiftAssets.WineJugSecondary, 0.08);

        await Delay(FinaleProjectileSeconds);
        var hit = RunHitAnimation();
        var projectiles = await Task.WhenAll(first, second);
        await Task.WhenAll(hit, Task.WhenAll(preludeTasks));
        await FadeFinalProjectiles(projectiles);
    }

    private async Task RunShoeAnimation()
    {
        var random = new SyncedEffectRandom(_effectSeed, _action);
        var preludeTasks = new List<Task>(7);

        for (var index = 0; index < 7; index++)
        {
            await Delay(ShoeCadenceSeconds);
            var offset = new Vector2(
                random.NextRange(-35F, 35F),
                random.NextRange(-30F, 40F));
            preludeTasks.Add(RunPreludeProjectile(
                GiftAssets.ShoeEgg,
                GiftAssets.ShoeBreakFrames,
                offset,
                0.7F,
                0.7F,
                0.27,
                (byte)(random.NextUInt() & 1)));
        }

        await Delay(0.2);
        GiftAssets.PlayCue(GiftAudioCue.ShoeLaunch);
        var first = LaunchFinalProjectile(GiftAssets.ShoeIcon, 0);
        var second = LaunchFinalProjectile(GiftAssets.ShoeSecondary, 0.08);

        await Delay(FinaleProjectileSeconds);
        GiftAssets.PlayCue(GiftAudioCue.ShoeImpact);
        var hit = RunHitAnimation();
        var projectiles = await Task.WhenAll(first, second);
        await Task.WhenAll(hit, Task.WhenAll(preludeTasks));
        await FadeFinalProjectiles(projectiles);
    }

    private async Task RunPreludeProjectile(
        Texture2D projectileTexture,
        IReadOnlyList<Texture2D> impactFrames,
        Vector2 offset,
        float projectileScale,
        float impactScale,
        double impactSeconds,
        byte? eggAudioVariant)
    {
        var visualScale = _compact ? 0.65F : 1F;
        offset *= visualScale;
        TextureRect? projectile = null;

        if (WotkEffectsConfig.GiftVisualEffectsEnabled)
        {
            projectile = CreateTextureRect(projectileTexture, projectileScale * visualScale);
            AddChild(projectile);
            projectile.GlobalPosition = _start - projectile.Size * 0.5F + offset;
            if (_action == GiftAction.Wine)
            {
                var direction = _target - _start;
                projectile.Rotation = Mathf.Atan2(direction.Y, direction.X) + Mathf.Pi * 0.5F;
            }

            var flight = CreateTween();
            flight.TweenProperty(
                projectile,
                "global_position",
                _target - projectile.Size * 0.5F + offset,
                PreludeProjectileSeconds);
            await ToSignal(flight, Tween.SignalName.Finished);
            projectile.QueueFree();
        }
        else
        {
            await Delay(PreludeProjectileSeconds);
        }

        if (eggAudioVariant.HasValue)
        {
            GiftAssets.PlayCue(GiftAudioCue.EggImpact, eggAudioVariant.Value);
        }

        if (!WotkEffectsConfig.GiftVisualEffectsEnabled)
        {
            await Delay(impactSeconds);
            return;
        }

        var impact = CreateTextureRect(impactFrames[0], impactScale * visualScale);
        AddChild(impact);
        impact.GlobalPosition = _target - impact.Size * 0.5F + offset;
        var frameSeconds = impactSeconds / impactFrames.Count;
        foreach (var frame in impactFrames)
        {
            impact.Texture = frame;
            await Delay(frameSeconds);
        }
        impact.QueueFree();
    }

    private async Task<TextureRect?> LaunchFinalProjectile(Texture2D texture, double delaySeconds)
    {
        TextureRect? projectile = null;
        if (WotkEffectsConfig.GiftVisualEffectsEnabled)
        {
            projectile = CreateTextureRect(texture, _compact ? 0.65F : 1F);
            AddChild(projectile);
            projectile.GlobalPosition = _start - projectile.Size * 0.5F;
            projectile.Scale = Vector2.Zero;
        }

        if (delaySeconds > 0)
        {
            await Delay(delaySeconds);
        }

        if (projectile is null)
        {
            await Delay(FinaleProjectileSeconds);
            return null;
        }

        var flight = CreateTween();
        flight.TweenProperty(projectile, "scale", Vector2.One, FinaleProjectileSeconds);
        flight.Parallel().TweenProperty(
            projectile,
            "global_position",
            _target - projectile.Size * 0.5F,
            FinaleProjectileSeconds);
        flight.Parallel().TweenProperty(
            projectile,
            "rotation",
            Mathf.Tau * 2F,
            FinaleProjectileSeconds);
        await ToSignal(flight, Tween.SignalName.Finished);
        return projectile;
    }

    private async Task RunHitAnimation()
    {
        if (!WotkEffectsConfig.GiftVisualEffectsEnabled)
        {
            await Delay(0.3);
            return;
        }

        var hit = CreateTextureRect(GiftAssets.HitFrames[0], _compact ? 0.78F : 1.2F);
        AddChild(hit);
        hit.GlobalPosition = _target - hit.Size * 0.5F;
        foreach (var frame in GiftAssets.HitFrames)
        {
            hit.Texture = frame;
            await Delay(0.03);
        }
        hit.QueueFree();
    }

    private async Task FadeFinalProjectiles(IEnumerable<TextureRect?> projectiles)
    {
        var fadeTasks = projectiles
            .Where(projectile => projectile is not null && GodotObject.IsInstanceValid(projectile))
            .Select(projectile => FadeProjectile(projectile!))
            .ToArray();
        if (fadeTasks.Length == 0)
        {
            await Delay(0.1);
            return;
        }
        await Task.WhenAll(fadeTasks);
    }

    private async Task FadeProjectile(TextureRect projectile)
    {
        var fade = CreateTween();
        fade.TweenProperty(projectile, "modulate:a", 0F, 0.1);
        fade.Parallel().TweenProperty(
            projectile,
            "global_position:y",
            projectile.GlobalPosition.Y + 20F,
            0.1);
        await ToSignal(fade, Tween.SignalName.Finished);
        projectile.QueueFree();
    }

    private static TextureRect CreateTextureRect(Texture2D texture, float scale)
    {
        var size = texture.GetSize() * scale;
        return new TextureRect
        {
            Texture = texture,
            Size = size,
            PivotOffset = size * 0.5F,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        };
    }

    private async Task Delay(double seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
    }

    private sealed class SyncedEffectRandom
    {
        private uint _state;

        internal SyncedEffectRandom(byte effectSeed, GiftAction action)
        {
            _state = 0x9E3779B9U ^ ((uint)action << 24) ^ effectSeed;
            if (_state == 0)
            {
                _state = 0xA341316CU;
            }
        }

        internal uint NextUInt()
        {
            var value = _state;
            value ^= value << 13;
            value ^= value >> 17;
            value ^= value << 5;
            _state = value;
            return value;
        }

        internal float NextRange(float minimum, float maximum)
        {
            var unit = (NextUInt() & 0x00FFFFFFU) / 16777216F;
            return minimum + (maximum - minimum) * unit;
        }
    }
}

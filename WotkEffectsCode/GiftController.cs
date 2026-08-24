using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace WotkEffects.WotkEffectsCode;

internal sealed partial class GiftController : Control
{
    private VBoxContainer _dock = null!;
    private Button _flowerButton = null!;
    private Button _eggButton = null!;
    private Button _wineButton = null!;
    private Button _shoeButton = null!;
    private Label _flowerHotkeyLabel = null!;
    private Label _eggHotkeyLabel = null!;
    private Label _wineHotkeyLabel = null!;
    private Label _shoeHotkeyLabel = null!;
    private TargetSelectionOverlay _selectionOverlay = null!;
    private TextureRect _selectionCursor = null!;

    private GiftAction? _pendingAction;
    private INetGameService? _netService;
    private ulong _lastLocalSendAt;
    private bool _hasSentLocally;
    private bool _inputMappingsReady;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 900;

        CreateSelectionOverlay();
        CreateDock();
        SetProcess(true);
        SetProcessInput(true);
    }

    public override void _ExitTree()
    {
        CancelSelection();
        UnbindNetworking();
    }

    public override void _Process(double delta)
    {
        _ = delta;
        EnsureInputBindings();
        UpdateNetworkingBinding();
        UpdateAvailability();

        if (_pendingAction.HasValue)
        {
            _selectionCursor.GlobalPosition = GetViewport().GetMousePosition() + new Vector2(18f, 18f);
        }
    }

    public override void _Input(InputEvent inputEvent)
    {
        if (TryHandleHotkey(inputEvent))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (!_pendingAction.HasValue)
        {
            return;
        }

        if (inputEvent.IsActionPressed(MegaInput.cancel))
        {
            CancelSelection();
            GetViewport().SetInputAsHandled();
        }
    }

    private void CreateDock()
    {
        _dock = new VBoxContainer
        {
            Name = "GiftActionDock",
            AnchorLeft = 0f,
            AnchorTop = 0.5f,
            AnchorRight = 0f,
            AnchorBottom = 0.5f,
            OffsetLeft = 10f,
            OffsetTop = -116f,
            OffsetRight = 118f,
            OffsetBottom = 116f,
            MouseFilter = MouseFilterEnum.Pass,
            Modulate = new Color(1f, 1f, 1f, 0.78f),
            ZIndex = 902
        };
        _dock.AddThemeConstantOverride("separation", 8);
        AddChild(_dock);

        var flowerRow = CreateActionRow(GiftAction.Flower, "送花", out _flowerButton, out _flowerHotkeyLabel);
        var eggRow = CreateActionRow(GiftAction.Egg, "砸蛋", out _eggButton, out _eggHotkeyLabel);
        var wineRow = CreateActionRow(GiftAction.Wine, "送酒杯", out _wineButton, out _wineHotkeyLabel);
        var shoeRow = CreateActionRow(GiftAction.Shoe, "砸拖鞋", out _shoeButton, out _shoeHotkeyLabel);
        _flowerButton.Pressed += BeginFlowerSelection;
        _eggButton.Pressed += BeginEggSelection;
        _wineButton.Pressed += BeginWineSelection;
        _shoeButton.Pressed += BeginShoeSelection;
        _dock.AddChild(flowerRow);
        _dock.AddChild(eggRow);
        _dock.AddChild(wineRow);
        _dock.AddChild(shoeRow);
    }

    private static HBoxContainer CreateActionRow(
        GiftAction action,
        string tooltip,
        out Button button,
        out Label hotkeyLabel)
    {
        var row = new HBoxContainer
        {
            Name = GetActionNodeStem(action) + "Row",
            MouseFilter = MouseFilterEnum.Pass
        };
        row.AddThemeConstantOverride("separation", 6);

        button = CreateActionButton(action, tooltip);
        hotkeyLabel = new Label
        {
            Name = GetActionNodeStem(action) + "HotkeyLabel",
            Text = $"[{HotkeyIntegration.GetDefaultKey(action)}]",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 1f, 1f, 0.9f)
        };
        hotkeyLabel.AddThemeFontSizeOverride("font_size", 18);
        hotkeyLabel.AddThemeConstantOverride("outline_size", 4);
        hotkeyLabel.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.8f));

        row.AddChild(button);
        row.AddChild(hotkeyLabel);
        return row;
    }

    private static Button CreateActionButton(GiftAction action, string tooltip)
    {
        return new Button
        {
            Name = GetActionNodeStem(action) + "Button",
            CustomMinimumSize = new Vector2(52f, 52f),
            Icon = GiftAssets.GetIcon(action),
            ExpandIcon = true,
            TooltipText = tooltip,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
    }

    private static string GetActionNodeStem(GiftAction action) => action switch
    {
        GiftAction.Flower => "SendFlower",
        GiftAction.Egg => "ThrowEgg",
        GiftAction.Wine => "SendWine",
        GiftAction.Shoe => "ThrowShoe",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown gift action.")
    };

    private void CreateSelectionOverlay()
    {
        _selectionOverlay = new TargetSelectionOverlay
        {
            Name = "GiftTargetSelectionOverlay",
            MouseFilter = MouseFilterEnum.Stop,
            Visible = false,
            ZIndex = 901,
            InputHandler = HandleSelectionInput
        };
        _selectionOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_selectionOverlay);

        _selectionCursor = new TextureRect
        {
            Name = "GiftTargetCursor",
            Size = new Vector2(46f, 46f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _selectionOverlay.AddChild(_selectionCursor);
    }

    private void EnsureInputBindings()
    {
        var inputManager = NInputManager.Instance;
        if (!_inputMappingsReady && inputManager is not null)
        {
            _inputMappingsReady = HotkeyIntegration.EnsureRuntimeMappings(inputManager);
        }

        if (_inputMappingsReady && inputManager is not null)
        {
            var flowerKey = inputManager.GetCurrentHotkey(HotkeyIntegration.FlowerAction);
            var eggKey = inputManager.GetCurrentHotkey(HotkeyIntegration.EggAction);
            var wineKey = inputManager.GetCurrentHotkey(HotkeyIntegration.WineAction);
            var shoeKey = inputManager.GetCurrentHotkey(HotkeyIntegration.ShoeAction);
            _flowerButton.TooltipText = FormatTooltip("送花", flowerKey);
            _eggButton.TooltipText = FormatTooltip("砸蛋", eggKey);
            _wineButton.TooltipText = FormatTooltip("送酒杯", wineKey);
            _shoeButton.TooltipText = FormatTooltip("砸拖鞋", shoeKey);
            _flowerHotkeyLabel.Text = FormatHotkeyLabel(flowerKey);
            _eggHotkeyLabel.Text = FormatHotkeyLabel(eggKey);
            _wineHotkeyLabel.Text = FormatHotkeyLabel(wineKey);
            _shoeHotkeyLabel.Text = FormatHotkeyLabel(shoeKey);
        }
    }

    private static string FormatTooltip(string action, Key key)
    {
        return key == Key.None ? action : $"{action}（{key}）";
    }

    private static string FormatHotkeyLabel(Key key)
    {
        return key == Key.None ? "[—]" : $"[{key}]";
    }

    private bool TryHandleHotkey(InputEvent inputEvent)
    {
        if (inputEvent is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo ||
            !_inputMappingsReady || !CanActivate() || NDevConsole.IsConsoleVisible ||
            IsLocalCooldownActive(Time.GetTicksMsec()) || NInputManager.Instance is not { } inputManager)
        {
            return false;
        }

        GiftAction? action = null;
        if (keyEvent.Keycode == inputManager.GetCurrentHotkey(HotkeyIntegration.FlowerAction))
        {
            action = GiftAction.Flower;
        }
        else if (keyEvent.Keycode == inputManager.GetCurrentHotkey(HotkeyIntegration.EggAction))
        {
            action = GiftAction.Egg;
        }
        else if (keyEvent.Keycode == inputManager.GetCurrentHotkey(HotkeyIntegration.WineAction))
        {
            action = GiftAction.Wine;
        }
        else if (keyEvent.Keycode == inputManager.GetCurrentHotkey(HotkeyIntegration.ShoeAction))
        {
            action = GiftAction.Shoe;
        }

        if (!action.HasValue)
        {
            return false;
        }

        SendAtPosition(action.Value, GetViewport().GetMousePosition());
        return true;
    }

    private void UpdateNetworkingBinding()
    {
        INetGameService? current = null;
        if (RunManager.Instance.IsInProgress)
        {
            current = RunManager.Instance.NetService;
        }

        if (ReferenceEquals(current, _netService))
        {
            return;
        }

        UnbindNetworking();
        if (current is null)
        {
            return;
        }

        current.RegisterMessageHandler<GiftMessage>(HandleGiftMessage);
        _netService = current;
    }

    private void UnbindNetworking()
    {
        if (_netService is null)
        {
            return;
        }

        try
        {
            _netService.UnregisterMessageHandler<GiftMessage>(HandleGiftMessage);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"Could not unregister gift network handler cleanly: {exception.Message}");
        }

        _netService = null;
    }

    private void UpdateAvailability()
    {
        var available = CanActivate();
        _dock.Visible = available || _pendingAction.HasValue;
        if (!available && _pendingAction.HasValue)
        {
            CancelSelection();
        }
    }

    private bool CanActivate()
    {
        var game = NGame.Instance;
        var run = NRun.Instance;
        if (game is null || run is null || !RunManager.Instance.IsInProgress || game.Transition.InTransition)
        {
            return false;
        }

        if (run.GlobalUi.TargetManager.IsInSelection || game.ReactionWheel.Visible)
        {
            return false;
        }

        var focusOwner = GetViewport().GuiGetFocusOwner();
        if (focusOwner is LineEdit or TextEdit)
        {
            return false;
        }

        return GetCurrentScreen() switch
        {
            NetScreenType.None => false,
            NetScreenType.Settings => false,
            NetScreenType.PauseMenu => false,
            NetScreenType.Feedback => false,
            NetScreenType.GameOver => false,
            NetScreenType.CardSelection => false,
            _ => true
        };
    }

    private void BeginFlowerSelection()
    {
        BeginSelection(GiftAction.Flower);
    }

    private void BeginEggSelection()
    {
        BeginSelection(GiftAction.Egg);
    }

    private void BeginWineSelection()
    {
        BeginSelection(GiftAction.Wine);
    }

    private void BeginShoeSelection()
    {
        BeginSelection(GiftAction.Shoe);
    }

    private void BeginSelection(GiftAction action)
    {
        if (!CanActivate() || IsLocalCooldownActive(Time.GetTicksMsec()))
        {
            return;
        }

        _pendingAction = action;
        _selectionCursor.Texture = GiftAssets.GetIcon(action);
        _selectionCursor.GlobalPosition = GetViewport().GetMousePosition() + new Vector2(18f, 18f);
        _selectionOverlay.Visible = true;
        _dock.Modulate = Colors.White;
    }

    private void CancelSelection()
    {
        _pendingAction = null;
        if (GodotObject.IsInstanceValid(_selectionOverlay))
        {
            _selectionOverlay.Visible = false;
        }

        if (GodotObject.IsInstanceValid(_dock))
        {
            _dock.Modulate = new Color(1f, 1f, 1f, 0.78f);
        }
    }

    private void HandleSelectionInput(InputEvent inputEvent)
    {
        if (!_pendingAction.HasValue || inputEvent is not InputEventMouseButton mouseButton || !mouseButton.Pressed)
        {
            return;
        }

        if (mouseButton.ButtonIndex == MouseButton.Right)
        {
            CancelSelection();
            return;
        }

        if (mouseButton.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        SendAtPosition(_pendingAction.Value, GetViewport().GetMousePosition());
    }

    private void SendAtPosition(GiftAction action, Vector2 mousePosition)
    {
        if (TryResolvePlayerAt(mousePosition, out var playerId, out var isSelf))
        {
            if (isSelf)
            {
                return;
            }

            CommitSelection(new GiftMessage
            {
                Action = action,
                EffectSeed = (byte)Random.Shared.Next(256),
                TargetKind = GiftTargetKind.Player,
                TargetPlayerId = playerId,
                SourceScreen = GetCurrentScreen()
            });
            return;
        }

        var reactionContainer = NGame.Instance?.ReactionContainer;
        if (reactionContainer is null)
        {
            CancelSelection();
            return;
        }
        CommitSelection(new GiftMessage
        {
            Action = action,
            EffectSeed = (byte)Random.Shared.Next(256),
            TargetKind = GiftTargetKind.ScreenPosition,
            NormalizedPosition = NetCursorHelper.GetNormalizedPosition(mousePosition, reactionContainer),
            SourceScreen = GetCurrentScreen()
        });
    }

    private void CommitSelection(GiftMessage message)
    {
        var now = Time.GetTicksMsec();
        if (IsLocalCooldownActive(now))
        {
            CancelSelection();
            return;
        }

        _lastLocalSendAt = now;
        _hasSentLocally = true;
        CancelSelection();
        PlayMessage(message, _netService?.NetId ?? 0, isLocal: true);

        if (_netService is { Type: not NetGameType.Singleplayer, IsConnected: true })
        {
            try
            {
                _netService.SendMessage(message);
            }
            catch (Exception exception)
            {
                MainFile.Logger.Error($"Could not send a gift message: {exception}");
            }
        }
    }

    private void HandleGiftMessage(GiftMessage message, ulong senderId)
    {
        if (_netService is null || senderId == _netService.NetId ||
            message.Action is < GiftAction.Flower or > GiftAction.Shoe ||
            message.TargetKind is < GiftTargetKind.ScreenPosition or > GiftTargetKind.Player)
        {
            return;
        }

        PlayMessage(message, senderId, isLocal: false);
    }

    private void PlayMessage(GiftMessage message, ulong senderId, bool isLocal)
    {
        var isLongEffect = message.Action is GiftAction.Wine or GiftAction.Shoe;
        if (!isLongEffect)
        {
            GiftAssets.PlayActionAudio(message.Action, message.EffectSeed);
        }

        if (!WotkEffectsConfig.GiftVisualEffectsEnabled &&
            (!isLongEffect || !WotkEffectsConfig.GiftAudioEnabled))
        {
            return;
        }

        var reactionContainer = NGame.Instance?.ReactionContainer;
        if (reactionContainer is null)
        {
            return;
        }

        var start = isLocal ? GetDockCenter() : ResolvePlayerPosition(senderId) ?? GetFallbackPosition();
        Vector2 target;
        var compact = false;

        if (message.TargetKind == GiftTargetKind.Player)
        {
            target = ResolvePlayerPosition(message.TargetPlayerId) ?? start;
            compact = target == start;
        }
        else if (message.SourceScreen == GetCurrentScreen())
        {
            target = NetCursorHelper.GetControlSpacePosition(message.NormalizedPosition, reactionContainer);
        }
        else
        {
            target = ResolvePlayerPosition(senderId) ?? GetFallbackPosition();
            compact = true;
        }

        if (isLongEffect)
        {
            LongGiftEffect.Spawn(
                reactionContainer,
                message.Action,
                start,
                target,
                compact,
                message.EffectSeed);
        }
        else
        {
            GiftEffect.Spawn(reactionContainer, message.Action, start, target, compact);
        }
    }

    private bool IsLocalCooldownActive(ulong now)
    {
        return _hasSentLocally &&
            now - _lastLocalSendAt < WotkEffectsConfig.CooldownMilliseconds;
    }

    private bool TryResolvePlayerAt(Vector2 screenPosition, out ulong playerId, out bool isSelf)
    {
        var localId = _netService?.NetId ?? 0;
        foreach (var creature in NCombatRoom.Instance?.CreatureNodes ?? [])
        {
            if (creature.Entity.IsPlayer && creature.Entity.Player is { } player &&
                creature.Hitbox.GetGlobalRect().HasPoint(screenPosition))
            {
                playerId = player.NetId;
                isSelf = playerId == localId;
                return true;
            }
        }

        var playerContainer = NRun.Instance?.GlobalUi.MultiplayerPlayerContainer;
        if (playerContainer is not null)
        {
            foreach (var state in playerContainer.GetChildren().OfType<NMultiplayerPlayerState>())
            {
                if (state.Hitbox.GetGlobalRect().HasPoint(screenPosition))
                {
                    playerId = state.Player.NetId;
                    isSelf = playerId == localId;
                    return true;
                }
            }
        }

        playerId = 0;
        isSelf = false;
        return false;
    }

    private Vector2? ResolvePlayerPosition(ulong playerId)
    {
        foreach (var creature in NCombatRoom.Instance?.CreatureNodes ?? [])
        {
            if (creature.Entity.IsPlayer && creature.Entity.Player is { } player && player.NetId == playerId)
            {
                return creature.VfxSpawnPosition;
            }
        }

        var playerContainer = NRun.Instance?.GlobalUi.MultiplayerPlayerContainer;
        if (playerContainer is not null)
        {
            var state = playerContainer.GetChildren().OfType<NMultiplayerPlayerState>()
                .FirstOrDefault(candidate => candidate.Player.NetId == playerId && candidate.IsVisibleInTree());
            if (state is not null)
            {
                return state.Hitbox.GlobalPosition + state.Hitbox.Size * 0.5f;
            }
        }

        return null;
    }

    private NetScreenType GetCurrentScreen()
    {
        if (!RunManager.Instance.IsInProgress || NRun.Instance is not { } run)
        {
            return NetScreenType.None;
        }

        var capstoneType = run.GlobalUi.CapstoneContainer.CurrentCapstoneScreen?.ScreenType ?? NetScreenType.None;
        if (capstoneType != NetScreenType.None)
        {
            return capstoneType;
        }

        if (run.GlobalUi.MapScreen.Visible)
        {
            return NetScreenType.Map;
        }

        var overlayType = run.GlobalUi.Overlays.Peek()?.ScreenType ?? NetScreenType.None;
        if (overlayType != NetScreenType.None)
        {
            return overlayType;
        }

        if (_netService is not null)
        {
            try
            {
                var trackedType = RunManager.Instance.InputSynchronizer.GetScreenType(_netService.NetId);
                if (trackedType == NetScreenType.SharedRelicPicking)
                {
                    return trackedType;
                }
            }
            catch
            {
                // The run UI itself is still sufficient to identify a normal room.
            }
        }

        return NetScreenType.Room;
    }

    private Vector2 GetDockCenter()
    {
        return _dock.GlobalPosition + _dock.Size * 0.5f;
    }

    private Vector2 GetFallbackPosition()
    {
        return new Vector2(74f, GetViewportRect().Size.Y * 0.5f);
    }
}

internal sealed partial class TargetSelectionOverlay : Control
{
    internal Action<InputEvent>? InputHandler { get; init; }

    public override void _GuiInput(InputEvent inputEvent)
    {
        InputHandler?.Invoke(inputEvent);
        AcceptEvent();
    }
}

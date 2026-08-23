using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace WotkEffects.WotkEffectsCode;

internal sealed partial class GiftController : Control
{
    private const ulong CooldownMilliseconds = 1000;

    private readonly Dictionary<ulong, ulong> _lastReceivedAt = [];

    private VBoxContainer _dock = null!;
    private Button _flowerButton = null!;
    private Button _eggButton = null!;
    private TargetSelectionOverlay _selectionOverlay = null!;
    private TextureRect _selectionCursor = null!;

    private GiftAction? _pendingAction;
    private INetGameService? _netService;
    private ulong _nextLocalSendAt;
    private bool _inputMappingsReady;
    private bool _hotkeysBound;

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

        if (_hotkeysBound && NHotkeyManager.Instance is { } hotkeyManager)
        {
            hotkeyManager.RemoveHotkeyPressedBinding(HotkeyIntegration.FlowerAction, BeginFlowerSelection);
            hotkeyManager.RemoveHotkeyPressedBinding(HotkeyIntegration.EggAction, BeginEggSelection);
        }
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
            OffsetTop = -57f,
            OffsetRight = 62f,
            OffsetBottom = 57f,
            MouseFilter = MouseFilterEnum.Pass,
            Modulate = new Color(1f, 1f, 1f, 0.78f),
            ZIndex = 902
        };
        _dock.AddThemeConstantOverride("separation", 8);
        AddChild(_dock);

        _flowerButton = CreateActionButton(GiftAction.Flower, "送花");
        _eggButton = CreateActionButton(GiftAction.Egg, "砸蛋");
        _flowerButton.Pressed += BeginFlowerSelection;
        _eggButton.Pressed += BeginEggSelection;
        _dock.AddChild(_flowerButton);
        _dock.AddChild(_eggButton);
    }

    private static Button CreateActionButton(GiftAction action, string tooltip)
    {
        return new Button
        {
            Name = action == GiftAction.Flower ? "SendFlowerButton" : "ThrowEggButton",
            CustomMinimumSize = new Vector2(52f, 52f),
            Icon = GiftAssets.GetIcon(action),
            ExpandIcon = true,
            TooltipText = tooltip,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
    }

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

        if (!_hotkeysBound && _inputMappingsReady && NHotkeyManager.Instance is { } hotkeyManager)
        {
            hotkeyManager.PushHotkeyPressedBinding(HotkeyIntegration.FlowerAction, BeginFlowerSelection);
            hotkeyManager.PushHotkeyPressedBinding(HotkeyIntegration.EggAction, BeginEggSelection);
            _hotkeysBound = true;
        }

        if (_inputMappingsReady && inputManager is not null)
        {
            _flowerButton.TooltipText = FormatTooltip("送花", inputManager.GetShortcutKey(HotkeyIntegration.FlowerAction));
            _eggButton.TooltipText = FormatTooltip("砸蛋", inputManager.GetShortcutKey(HotkeyIntegration.EggAction));
        }
    }

    private static string FormatTooltip(string action, Key key)
    {
        return key == Key.None ? action : $"{action}（{key}）";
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
        _lastReceivedAt.Clear();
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
        _lastReceivedAt.Clear();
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

    private void BeginSelection(GiftAction action)
    {
        if (!CanActivate() || Time.GetTicksMsec() < _nextLocalSendAt)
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

        var mousePosition = GetViewport().GetMousePosition();
        if (TryResolvePlayerAt(mousePosition, out var playerId, out var isSelf))
        {
            if (isSelf)
            {
                return;
            }

            CommitSelection(new GiftMessage
            {
                Action = _pendingAction.Value,
                AudioVariant = (byte)Random.Shared.Next(2),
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
            Action = _pendingAction.Value,
            AudioVariant = (byte)Random.Shared.Next(2),
            TargetKind = GiftTargetKind.ScreenPosition,
            NormalizedPosition = NetCursorHelper.GetNormalizedPosition(mousePosition, reactionContainer),
            SourceScreen = GetCurrentScreen()
        });
    }

    private void CommitSelection(GiftMessage message)
    {
        var now = Time.GetTicksMsec();
        if (now < _nextLocalSendAt)
        {
            CancelSelection();
            return;
        }

        _nextLocalSendAt = now + CooldownMilliseconds;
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
            message.Action is < GiftAction.Flower or > GiftAction.Egg ||
            message.TargetKind is < GiftTargetKind.ScreenPosition or > GiftTargetKind.Player)
        {
            return;
        }

        var now = Time.GetTicksMsec();
        if (_lastReceivedAt.TryGetValue(senderId, out var lastReceivedAt) &&
            now - lastReceivedAt < CooldownMilliseconds)
        {
            return;
        }

        _lastReceivedAt[senderId] = now;
        PlayMessage(message, senderId, isLocal: false);
    }

    private void PlayMessage(GiftMessage message, ulong senderId, bool isLocal)
    {
        var reactionContainer = NGame.Instance?.ReactionContainer;
        if (reactionContainer is null)
        {
            return;
        }

        GiftAssets.PlayAudio(message.Action, message.AudioVariant);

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

        GiftEffect.Spawn(reactionContainer, message.Action, start, target, compact);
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

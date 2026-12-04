using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace WotkEffects.WotkEffectsCode;

internal sealed partial class GiftController
{
    private const float TargetButtonSize = 26f;
    private const float TargetButtonGap = 2f;

    private readonly Dictionary<ulong, TargetButtonGroup> _targetButtonGroups = [];

    internal void RegisterExistingTargets()
    {
        var playerContainer = NRun.Instance?.GlobalUi.MultiplayerPlayerContainer;
        if (playerContainer is not null)
        {
            foreach (var playerState in playerContainer.GetChildren().OfType<NMultiplayerPlayerState>())
            {
                RegisterPlayerButtons(playerState);
            }
        }

        foreach (var creature in NCombatRoom.Instance?.CreatureNodes ?? [])
        {
            RegisterCreatureButtons(creature);
        }
    }

    internal void RegisterPlayerButtons(NMultiplayerPlayerState playerState)
    {
        if (!GodotObject.IsInstanceValid(playerState) || !playerState.IsInsideTree() ||
            LocalContext.IsMe(playerState.Player))
        {
            return;
        }

        var stateId = playerState.GetInstanceId();
        if (_targetButtonGroups.ContainsKey(stateId))
        {
            return;
        }

        var icon = playerState.GetNodeOrNull<TextureRect>("%CharacterIcon");
        if (icon is null)
        {
            MainFile.Logger.Warn("Could not find a remote player's CharacterIcon; gift buttons were not attached.");
            return;
        }

        var targetId = playerState.Player.NetId;
        var row = CreateTargetButtonRow(action => TrySendToPlayer(action, targetId));
        playerState.AddChild(row);
        PlaceBesideControl(playerState, row, icon, verticalCenter: true);
        _targetButtonGroups.Add(stateId, new TargetButtonGroup(
            playerState, row, () => IsPlayerTargetAvailable(playerState), null));
    }

    internal void RegisterCreatureButtons(NCreature creatureNode)
    {
        if (!GodotObject.IsInstanceValid(creatureNode) || !creatureNode.IsInsideTree() ||
            !creatureNode.Entity.IsMonster || !creatureNode.Entity.IsAlive ||
            !creatureNode.Entity.CombatId.HasValue)
        {
            return;
        }

        var stateId = creatureNode.GetInstanceId();
        if (_targetButtonGroups.ContainsKey(stateId))
        {
            return;
        }

        var display = creatureNode.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar");
        var nameplate = display?.GetNodeOrNull<Control>("%NameplateContainer");
        if (display is null || nameplate is null)
        {
            MainFile.Logger.Warn("Could not find a creature nameplate; gift buttons were not attached.");
            return;
        }

        var combatId = creatureNode.Entity.CombatId.Value;
        var combatScope = GetCombatScope(creatureNode.Entity);
        var row = CreateTargetButtonRow(action => TrySendToCreature(action, combatScope, combatId));
        display.AddChild(row);
        PlaceBesideControl(display, row, nameplate, verticalCenter: true);

        Action<Creature> onDied = _ =>
        {
            if (GodotObject.IsInstanceValid(row))
            {
                row.Hide();
            }
        };
        creatureNode.Entity.Died += onDied;
        Action cleanup = () =>
        {
            if (GodotObject.IsInstanceValid(creatureNode))
            {
                creatureNode.Entity.Died -= onDied;
            }
        };
        _targetButtonGroups.Add(stateId, new TargetButtonGroup(
            creatureNode, row,
            () => IsCreatureNodeAvailable(creatureNode, combatId, combatScope),
            cleanup));
    }

    internal void UnregisterTargetButtons(Node target)
    {
        var targetId = target.GetInstanceId();
        if (!_targetButtonGroups.Remove(targetId, out var group))
        {
            return;
        }

        group.Cleanup?.Invoke();
        if (GodotObject.IsInstanceValid(group.ButtonRow))
        {
            group.ButtonRow.QueueFree();
        }
    }

    internal void RefreshCreatureButtonLayout(NCreatureStateDisplay display)
    {
        if (display.GetParent() is not NCreature creatureNode ||
            !_targetButtonGroups.TryGetValue(creatureNode.GetInstanceId(), out var group))
        {
            return;
        }

        var nameplate = display.GetNodeOrNull<Control>("%NameplateContainer");
        if (nameplate is not null)
        {
            PlaceBesideControl(display, group.ButtonRow, nameplate, verticalCenter: true);
        }
    }

    private void UpdateTargetButtonAvailability(bool canActivate)
    {
        var coolingDown = IsLocalCooldownActive(Time.GetTicksMsec());
        List<ulong>? staleTargetIds = null;
        foreach (var (targetId, group) in _targetButtonGroups)
        {
            if (!GodotObject.IsInstanceValid(group.Target) || !GodotObject.IsInstanceValid(group.ButtonRow))
            {
                (staleTargetIds ??= []).Add(targetId);
                continue;
            }

            var valid = group.IsAvailable();
            group.ButtonRow.Visible = canActivate && valid;
            foreach (var button in group.Buttons)
            {
                button.Disabled = !canActivate || !valid || coolingDown;
            }
        }

        if (staleTargetIds is not null)
        {
            foreach (var targetId in staleTargetIds)
            {
                if (_targetButtonGroups.Remove(targetId, out var group))
                {
                    group.Cleanup?.Invoke();
                }
            }
        }
    }

    private bool IsGiftTargetValid(GiftMessage message) => message.TargetKind switch
    {
        GiftTargetKind.ScreenPosition => NGame.Instance?.ReactionContainer is not null,
        GiftTargetKind.Player => IsPlayerIdAvailable(message.TargetPlayerId),
        GiftTargetKind.Creature => TryResolveCreatureTarget(message, out _),
        _ => false
    };

    private bool IsPlayerTargetAvailable(NMultiplayerPlayerState state) =>
        GodotObject.IsInstanceValid(state) && state.IsInsideTree() && state.IsVisibleInTree() &&
        !LocalContext.IsMe(state.Player) && IsPlayerIdAvailable(state.Player.NetId);

    private bool IsPlayerIdAvailable(ulong playerId)
    {
        if (playerId == 0 || _netService is not { IsConnected: true } service || playerId == service.NetId ||
            RunManager.Instance.RunLobby?.PlayerIds.Contains(playerId) != true)
        {
            return false;
        }

        var playerContainer = NRun.Instance?.GlobalUi.MultiplayerPlayerContainer;
        var hasVisiblePlayerState = playerContainer?.GetChildren().OfType<NMultiplayerPlayerState>()
            .Any(state => state.Player.NetId == playerId && state.IsVisibleInTree()) == true;
        var hasCombatPlayer = NCombatRoom.Instance?.CreatureNodes.Any(node =>
            node.Entity.IsPlayer && node.Entity.Player?.NetId == playerId && node.IsVisibleInTree()) == true;
        return hasVisiblePlayerState || hasCombatPlayer;
    }

    private bool IsCreatureNodeAvailable(NCreature node, uint combatId, ulong combatScope) =>
        GodotObject.IsInstanceValid(node) && node.IsInsideTree() && node.Entity.IsMonster && node.Entity.IsAlive &&
        node.Entity.CombatId == combatId && GetCombatScope(node.Entity) == combatScope &&
        NCombatRoom.Instance?.GetCreatureNode(node.Entity) == node;

    private bool TryResolveCreatureTarget(GiftMessage message, out NCreature creatureNode)
    {
        creatureNode = null!;
        if (message.TargetKind != GiftTargetKind.Creature || message.TargetCombatScope == 0 ||
            NCombatRoom.Instance is not { } room)
        {
            return false;
        }

        var match = room.CreatureNodes.FirstOrDefault(candidate =>
            candidate.Entity.IsMonster && candidate.Entity.IsAlive &&
            candidate.Entity.CombatId == message.TargetCombatId &&
            GetCombatScope(candidate.Entity) == message.TargetCombatScope);
        if (match is null)
        {
            return false;
        }

        creatureNode = match;
        return true;
    }

    private void TrySendToPlayer(GiftAction action, ulong playerId)
    {
        if (!CanActivate() || IsLocalCooldownActive(Time.GetTicksMsec()) || !IsPlayerIdAvailable(playerId))
        {
            return;
        }

        CommitSelection(new GiftMessage(action, (byte)Random.Shared.Next(256), GiftTargetKind.Player,
            playerId, default, GetCurrentScreen()));
    }

    private void TrySendToCreature(GiftAction action, ulong combatScope, uint combatId)
    {
        var message = new GiftMessage(action, (byte)Random.Shared.Next(256), GiftTargetKind.Creature,
            0, default, GetCurrentScreen(), combatId, combatScope);
        if (!CanActivate() || IsLocalCooldownActive(Time.GetTicksMsec()) || !IsGiftTargetValid(message))
        {
            return;
        }

        CommitSelection(message);
    }

    private static ulong GetCombatScope(Creature creature)
    {
        var combat = creature.CombatState;
        if (combat is null)
        {
            return 0;
        }

        var run = combat.RunState;
        var coordinate = run.CurrentMapCoord;
        var material = string.Join('|',
            run.Rng.Seed,
            run.CurrentActIndex,
            coordinate?.col ?? -1,
            coordinate?.row ?? -1,
            run.CurrentRoomCount,
            combat.Encounter?.Id.Entry ?? string.Empty);

        const ulong offsetBasis = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;
        var hash = offsetBasis;
        foreach (var value in Encoding.UTF8.GetBytes(material))
        {
            hash = (hash ^ value) * prime;
        }

        return hash == 0 ? 1UL : hash;
    }

    private static HBoxContainer CreateTargetButtonRow(Action<GiftAction> onPressed)
    {
        var row = new HBoxContainer
        {
            Name = "WotkGiftTargetButtons",
            Size = new Vector2(TargetButtonSize * 4 + TargetButtonGap * 3, TargetButtonSize),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 20
        };
        row.AddThemeConstantOverride("separation", (int)TargetButtonGap);
        AddButton(GiftAction.Flower, "送花");
        AddButton(GiftAction.Egg, "砸蛋");
        AddButton(GiftAction.Wine, "送酒杯");
        AddButton(GiftAction.Shoe, "砸拖鞋");
        return row;

        void AddButton(GiftAction action, string label)
        {
            var button = new Button
            {
                Name = GetActionNodeStem(action) + "TargetButton",
                CustomMinimumSize = new Vector2(TargetButtonSize, TargetButtonSize),
                Size = new Vector2(TargetButtonSize, TargetButtonSize),
                Icon = GiftAssets.GetIcon(action),
                ExpandIcon = true,
                TooltipText = label,
                FocusMode = Control.FocusModeEnum.None,
                MouseFilter = Control.MouseFilterEnum.Stop,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            button.Pressed += () => onPressed(action);
            row.AddChild(button);
        }
    }

    private static void PlaceBesideControl(Control parent, Control row, Control anchor, bool verticalCenter)
    {
        var rect = anchor.GetGlobalRect();
        var transform = parent.GetGlobalTransformWithCanvas().AffineInverse();
        var topLeft = transform * rect.Position;
        var bottomRight = transform * rect.End;
        var right = bottomRight.X + 4f;
        var left = topLeft.X - row.Size.X - 4f;
        var rightFits = right + row.Size.X <= parent.Size.X;
        var leftFits = left >= 0f;
        var horizontalPosition = !rightFits && leftFits ? left : right;
        row.Position = new Vector2(
            horizontalPosition,
            verticalCenter ? topLeft.Y + (bottomRight.Y - topLeft.Y - TargetButtonSize) * 0.5f : topLeft.Y);
    }

    private sealed class TargetButtonGroup(
        Node target,
        HBoxContainer buttonRow,
        Func<bool> isAvailable,
        Action? cleanup)
    {
        internal Node Target { get; } = target;
        internal HBoxContainer ButtonRow { get; } = buttonRow;
        internal Button[] Buttons { get; } = buttonRow.GetChildren().OfType<Button>().ToArray();
        internal Func<bool> IsAvailable { get; } = isAvailable;
        internal Action? Cleanup { get; } = cleanup;
    }
}

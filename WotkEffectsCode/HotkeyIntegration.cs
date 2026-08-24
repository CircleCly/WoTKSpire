using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.Core.Saves;

namespace WotkEffects.WotkEffectsCode;

internal static class HotkeyIntegration
{
    internal static readonly StringName FlowerAction = new("wotk_send_flower");
    internal static readonly StringName EggAction = new("wotk_throw_egg");
    internal static readonly StringName WineAction = new("wotk_send_wine");
    internal static readonly StringName ShoeAction = new("wotk_throw_shoe");

    private static readonly FieldInfo? MouseKeyboardMapField =
        AccessTools.Field(typeof(NInputManager), "_mKbInputMap");

    private static readonly FieldInfo? KeyboardOnlyMapField =
        AccessTools.Field(typeof(NInputManager), "_fKbInputMap");

    private static bool _staticRegistrationComplete;

    internal static void RegisterStaticInputs()
    {
        if (_staticRegistrationComplete)
        {
            return;
        }

        if (NInputManager.remappableMKbInputs is not IList<StringName> mouseKeyboardInputs ||
            NInputManager.remappableKbOnlyInputs is not IList<StringName> keyboardOnlyInputs)
        {
            throw new InvalidOperationException("The game's remappable keyboard input collections are no longer mutable.");
        }

        AddOnce(mouseKeyboardInputs, FlowerAction);
        AddOnce(mouseKeyboardInputs, EggAction);
        AddOnce(mouseKeyboardInputs, WineAction);
        AddOnce(mouseKeyboardInputs, ShoeAction);
        AddOnce(keyboardOnlyInputs, FlowerAction);
        AddOnce(keyboardOnlyInputs, EggAction);
        AddOnce(keyboardOnlyInputs, WineAction);
        AddOnce(keyboardOnlyInputs, ShoeAction);

        var labels = NInputSettingsEntry.commandToLocTitle;

        // The postfix replaces these with Chinese mod labels. A valid built-in key keeps the
        // original _Ready implementation from failing before the replacement is applied.
        labels[FlowerAction] = "peek";
        labels[EggAction] = "peek";
        labels[WineAction] = "peek";
        labels[ShoeAction] = "peek";
        _staticRegistrationComplete = true;
    }

    internal static bool EnsureRuntimeMappings(NInputManager inputManager)
    {
        if (MouseKeyboardMapField?.GetValue(inputManager) is not Dictionary<StringName, Key> mouseKeyboardMap ||
            KeyboardOnlyMapField?.GetValue(inputManager) is not Dictionary<StringName, Key> keyboardOnlyMap ||
            mouseKeyboardMap.Count == 0 || keyboardOnlyMap.Count == 0)
        {
            return false;
        }

        var changed = false;
        changed |= AddRuntimeMapping(mouseKeyboardMap, SaveManager.Instance.SettingsSave.KeyboardMapping,
            FlowerAction, Key.F);
        changed |= AddRuntimeMapping(mouseKeyboardMap, SaveManager.Instance.SettingsSave.KeyboardMapping,
            EggAction, Key.G);
        changed |= AddRuntimeMapping(mouseKeyboardMap, SaveManager.Instance.SettingsSave.KeyboardMapping,
            WineAction, Key.H);
        changed |= AddRuntimeMapping(mouseKeyboardMap, SaveManager.Instance.SettingsSave.KeyboardMapping,
            ShoeAction, Key.J);
        changed |= AddRuntimeMapping(keyboardOnlyMap, SaveManager.Instance.SettingsSave.KbOnlyMapping,
            FlowerAction, Key.F);
        changed |= AddRuntimeMapping(keyboardOnlyMap, SaveManager.Instance.SettingsSave.KbOnlyMapping,
            EggAction, Key.G);
        changed |= AddRuntimeMapping(keyboardOnlyMap, SaveManager.Instance.SettingsSave.KbOnlyMapping,
            WineAction, Key.H);
        changed |= AddRuntimeMapping(keyboardOnlyMap, SaveManager.Instance.SettingsSave.KbOnlyMapping,
            ShoeAction, Key.J);
        if (changed)
        {
            SaveCurrentMappings(mouseKeyboardMap, keyboardOnlyMap);
        }

        return true;
    }

    internal static void RestoreCustomDefaults(NInputManager inputManager)
    {
        if (MouseKeyboardMapField?.GetValue(inputManager) is not Dictionary<StringName, Key> mouseKeyboardMap ||
            KeyboardOnlyMapField?.GetValue(inputManager) is not Dictionary<StringName, Key> keyboardOnlyMap)
        {
            return;
        }

        mouseKeyboardMap[FlowerAction] = Key.F;
        mouseKeyboardMap[EggAction] = Key.G;
        mouseKeyboardMap[WineAction] = Key.H;
        mouseKeyboardMap[ShoeAction] = Key.J;
        keyboardOnlyMap[FlowerAction] = Key.F;
        keyboardOnlyMap[EggAction] = Key.G;
        keyboardOnlyMap[WineAction] = Key.H;
        keyboardOnlyMap[ShoeAction] = Key.J;
        SaveCurrentMappings(mouseKeyboardMap, keyboardOnlyMap);
        inputManager.EmitSignal(NInputManager.SignalName.InputRebound);
    }

    internal static void ApplyEntryLabel(NInputSettingsEntry entry)
    {
        string? text = null;
        if (entry.InputName == FlowerAction)
        {
            text = "送花";
        }
        else if (entry.InputName == EggAction)
        {
            text = "砸蛋";
        }
        else if (entry.InputName == WineAction)
        {
            text = "送酒杯";
        }
        else if (entry.InputName == ShoeAction)
        {
            text = "砸拖鞋";
        }

        if (text is not null)
        {
            entry.GetNode<Control>("%InputLabel").Set("text", text);
        }
    }

    internal static Key GetDefaultKey(GiftAction action) => action switch
    {
        GiftAction.Flower => Key.F,
        GiftAction.Egg => Key.G,
        GiftAction.Wine => Key.H,
        GiftAction.Shoe => Key.J,
        _ => Key.None
    };

    private static bool AddRuntimeMapping(
        Dictionary<StringName, Key> keyboardMap,
        Dictionary<string, string> savedMappings,
        StringName action,
        Key defaultKey)
    {
        if (keyboardMap.ContainsKey(action))
        {
            return false;
        }

        if (savedMappings.TryGetValue(action.ToString(), out var savedKey) &&
            Enum.TryParse<Key>(savedKey, out var parsedKey))
        {
            keyboardMap[action] = parsedKey;
        }
        else
        {
            keyboardMap[action] = defaultKey;
        }

        return true;
    }

    private static void SaveCurrentMappings(
        Dictionary<StringName, Key> mouseKeyboardMap,
        Dictionary<StringName, Key> keyboardOnlyMap)
    {
        var mouseKeyboardMappings = SaveManager.Instance.SettingsSave.KeyboardMapping;
        mouseKeyboardMappings[FlowerAction.ToString()] = mouseKeyboardMap[FlowerAction].ToString();
        mouseKeyboardMappings[EggAction.ToString()] = mouseKeyboardMap[EggAction].ToString();
        mouseKeyboardMappings[WineAction.ToString()] = mouseKeyboardMap[WineAction].ToString();
        mouseKeyboardMappings[ShoeAction.ToString()] = mouseKeyboardMap[ShoeAction].ToString();

        var keyboardOnlyMappings = SaveManager.Instance.SettingsSave.KbOnlyMapping;
        keyboardOnlyMappings[FlowerAction.ToString()] = keyboardOnlyMap[FlowerAction].ToString();
        keyboardOnlyMappings[EggAction.ToString()] = keyboardOnlyMap[EggAction].ToString();
        keyboardOnlyMappings[WineAction.ToString()] = keyboardOnlyMap[WineAction].ToString();
        keyboardOnlyMappings[ShoeAction.ToString()] = keyboardOnlyMap[ShoeAction].ToString();
        SaveManager.Instance.SaveSettings();
    }

    private static void AddOnce(IList<StringName> inputs, StringName action)
    {
        if (!inputs.Contains(action))
        {
            inputs.Add(action);
        }
    }
}

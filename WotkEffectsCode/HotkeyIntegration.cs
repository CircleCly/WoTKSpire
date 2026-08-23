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

    private static readonly FieldInfo? KeyboardMapField =
        AccessTools.Field(typeof(NInputManager), "_keyboardInputMap");

    private static bool _staticRegistrationComplete;

    internal static void RegisterStaticInputs()
    {
        if (_staticRegistrationComplete)
        {
            return;
        }

        if (NInputManager.remappableKeyboardInputs is not IList<StringName> inputs)
        {
            throw new InvalidOperationException("The game's remappable keyboard input collection is no longer mutable.");
        }

        AddOnce(inputs, FlowerAction);
        AddOnce(inputs, EggAction);

        var labelField = AccessTools.Field(typeof(NInputSettingsEntry), "_commandToLocTitle");
        var labels = labelField?.GetValue(null) as IDictionary<StringName, string>
            ?? throw new MissingFieldException(typeof(NInputSettingsEntry).FullName, "_commandToLocTitle");

        // The postfix replaces these with Chinese mod labels. A valid built-in key keeps the
        // original _Ready implementation from failing before the replacement is applied.
        labels[FlowerAction] = "peek";
        labels[EggAction] = "peek";
        _staticRegistrationComplete = true;
    }

    internal static bool EnsureRuntimeMappings(NInputManager inputManager)
    {
        if (KeyboardMapField?.GetValue(inputManager) is not Dictionary<StringName, Key> keyboardMap ||
            !keyboardMap.ContainsKey(MegaInput.accept))
        {
            return false;
        }

        var changed = false;
        changed |= AddRuntimeMapping(keyboardMap, FlowerAction, Key.F);
        changed |= AddRuntimeMapping(keyboardMap, EggAction, Key.G);
        if (changed)
        {
            SaveCurrentMappings(keyboardMap);
        }

        return true;
    }

    internal static void RestoreCustomDefaults(NInputManager inputManager)
    {
        if (KeyboardMapField?.GetValue(inputManager) is not Dictionary<StringName, Key> keyboardMap)
        {
            return;
        }

        keyboardMap[FlowerAction] = Key.F;
        keyboardMap[EggAction] = Key.G;
        SaveCurrentMappings(keyboardMap);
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

        if (text is not null)
        {
            entry.GetNode<Control>("%InputLabel").Set("text", text);
        }
    }

    private static bool AddRuntimeMapping(Dictionary<StringName, Key> keyboardMap, StringName action, Key defaultKey)
    {
        if (keyboardMap.ContainsKey(action))
        {
            return false;
        }

        var savedMappings = SaveManager.Instance.SettingsSave.KeyboardMapping;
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

    private static void SaveCurrentMappings(Dictionary<StringName, Key> keyboardMap)
    {
        var savedMappings = SaveManager.Instance.SettingsSave.KeyboardMapping;
        savedMappings[FlowerAction.ToString()] = keyboardMap[FlowerAction].ToString();
        savedMappings[EggAction.ToString()] = keyboardMap[EggAction].ToString();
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

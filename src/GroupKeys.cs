using System.Diagnostics;
using HarmonyLib;
using Meitou.Game;
using Meitou.Game.Host.Input;
using Meitou.Simulation;

namespace ControlGroups;

/// <summary>
/// The keys: Ctrl + 0-9 saves the selection as a group, 0-9 selects it (twice: the camera goes to it; held: the game's own squad member), Alt + 0-9
/// deletes it. Ctrl + Shift + any key, Shift + that key and Alt + Shift + that key do the same for the extended groups. A key with no group is left
/// to the game. Taken before the interface and the game see them, but never from a text box, a dialogue, a modal window or the build mode.
/// </summary>
static class GroupKeys
{
    const double HoldSeconds = 0.5, DoubleTapSeconds = 0.5;
    const string Extended = "Shift+";

    /// <summary>The number key down on its group since when, until released, held long enough or another key pressed.</summary>
    static (PlayerInterface Player, Key Key, long Since)? s_held;
    static (string Group, long At) s_last;

    public static void Patch(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(PlayerInterface), nameof(PlayerInterface.UiKey), [typeof(Key), typeof(bool), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(GroupKeys), nameof(KeyDown)));

    /// <summary>False with <paramref name="__result"/> true: the key was the mod's.</summary>
    static bool KeyDown(PlayerInterface __instance, Key key, ref bool __result)
    {
        try
        {
            if (!Listens(__instance) || IsModifier(key) || key == Key.Escape) return true;

            s_held = null;
            if (!Press(__instance, key, __instance.HeldModifiers)) return true;

            __result = true;
            return false;
        }
        catch (Exception e)
        {
            Log.Error("KEY_FAIL", e.ToString());
            return true;
        }
    }

    static bool Listens(PlayerInterface player) =>
        player.UiVisible && !player.UiEditing && !player.TitleOpen && !player.ModalOpen && !player.Build.Active
        && !player.CharacterEditor.EditorOpen && !player.DialogueWindow.ConversationShown;

    static bool Press(PlayerInterface player, Key key, KeyModifiers held)
    {
        int digit = key is >= Key.D0 and <= Key.D9 ? key - Key.D0 : -1;
        switch (held)
        {
            case KeyModifiers.Ctrl when digit >= 0:
                Save(player, digit.ToString());
                return true;
            case KeyModifiers.None when digit >= 0:
                if (!Recall(player, digit.ToString())) return false;

                // As the game does for a key it takes: it is known as down until the release, which the hold is measured by.
                player.Session.Input.SetKey(key, true);
                s_held = (player, key, Stopwatch.GetTimestamp());
                return true;
            case KeyModifiers.Alt when digit >= 0:
                return Delete(player, digit.ToString());
            case KeyModifiers.Ctrl | KeyModifiers.Shift:
                Save(player, Extended + key);
                return true;
            case KeyModifiers.Shift:
                return Recall(player, Extended + key);
            case KeyModifiers.Alt | KeyModifiers.Shift:
                return Delete(player, Extended + key);
            default:
                return false;
        }
    }

    static void Save(PlayerInterface player, string group)
    {
        var ids = player.Selected().Where(c => c.IsPlayer).Select(c => c.Id).ToArray();
        if (ids.Length == 0)
        {
            player.Notice(Texts.Nobody, error: true);
            Log.Info("SAVE_NOBODY", $"group={group}");
            return;
        }

        player.Session.Enqueue(new SetControlGroup(group, ids) { Tick = player.Session.CommandTick });
        player.Notice(Texts.Saved(Shown(group), ids.Length));
    }

    static bool Delete(PlayerInterface player, string group)
    {
        if (GroupSystem.Of(group).IsEmpty) return false;

        player.Session.Enqueue(new SetControlGroup(group, []) { Tick = player.Session.CommandTick });
        player.Notice(Texts.Deleted(Shown(group)));
        return true;
    }

    /// <summary>Selects the group's living members the player may select; false when there are none.</summary>
    static bool Recall(PlayerInterface player, string group)
    {
        var members = GroupSystem.Of(group);
        if (members.IsEmpty) return false;

        var ids = player.Session.CurrentSnapshot.Characters
            .Where(c => members.Contains(c.Id) && player.MaySelect(c) && c.Body is not { Dead: true }).Select(c => c.Id).ToArray();
        if (ids.Length == 0)
        {
            Log.Info("RECALL_EMPTY", $"group={group} members={members.Length}");
            return false;
        }

        long now = Stopwatch.GetTimestamp();
        bool twice = s_last.Group == group && Stopwatch.GetElapsedTime(s_last.At, now).TotalSeconds < DoubleTapSeconds;
        s_last = twice ? default : (group, now);
        player.Select(ids, additive: false);
        if (!twice) player.SkipFlight?.Invoke(ids[0]);
        else if (player.FlyTo?.Invoke(ids[0]) != true) player.CentreOn(ids[0]);
        Log.Info("RECALL", $"group={group} selected={ids.Length} of={members.Length} camera={twice}");
        return true;
    }

    /// <summary>Once a frame: the number key held for half a second selects the game's own squad member.</summary>
    public static void Frame()
    {
        if (s_held is not { } held) return;
        if (!held.Player.Session.Input.IsHeld(held.Key) || held.Player.HeldModifiers != KeyModifiers.None)
        {
            s_held = null;
            return;
        }
        if (Stopwatch.GetElapsedTime(held.Since).TotalSeconds < HoldSeconds) return;

        s_held = null;
        s_last = default;
        int digit = held.Key - Key.D0;
        held.Player.SelectMember(digit == 0 ? 9 : digit - 1, shift: false, doubleTap: false);
        Log.Info("HOLD", $"key={digit} the game's squad member");
    }

    static bool IsModifier(Key key) => key is Key.LeftControl or Key.RightControl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt;

    static string Shown(string group) =>
        group.StartsWith(Extended, StringComparison.Ordinal) && Enum.TryParse(group[Extended.Length..], out Key key) ? "Shift+" + Binding.Of(key).DisplayName() : group;
}

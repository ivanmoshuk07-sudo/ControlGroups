// Drives the mod with the game's own interface and world, without a window: see README "Tests".
using System.Numerics;
using ControlGroups;
using HarmonyLib;
using Meitou.Game;
using Meitou.Game.Host;
using Meitou.Game.Host.Input;
using Meitou.Data.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Player;
using Meitou.Simulation.Saving;

int failed = 0;
void Check(string what, bool ok) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}"); if (!ok) failed++; }

var system = new GroupSystem();
using var session = new WorldSession(Vector3.Zero, (-100, -100, 100, 100), (_, _) => 0, systems: [new PlayerSystem(), system]);
var world = session.World;
session.Simulation.Pause();
system.Ready(world, false);
var ui = new PlayerInterface(session, (_, _) => 0, c => c.Position) { Width = 1600, Height = 900 };
var files = Directory.GetFiles(args[0], "*", SearchOption.AllDirectories).GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
ui.LoadUi(UiMode.Faithful, name => files.GetValueOrDefault(Path.GetFileName(name)));
GroupKeys.Patch(new Harmony("test"));

var ids = Enumerable.Range(0, 5).Select(i => world.Characters.Spawn(new CharacterHot { Position = new(i * 10, 0, 0) }, new CharacterCold { Name = "C" + i, IsPlayer = true }, 0)).ToArray();
var stranger = world.Characters.Spawn(new CharacterHot(), new CharacterCold { Name = "npc" }, 0);
void Tick() { session.Step(1); session.Step(1); }
string Selected() => string.Join("", session.CurrentSnapshot.Characters.Where(c => c.Selected).Select(c => Array.IndexOf(ids, c.Id)).Order());
bool Press(Key key, KeyModifiers held = KeyModifiers.None)
{
    ui.HeldModifiers = held;
    bool taken = ui.UiKey(key, held.HasFlag(KeyModifiers.Ctrl), held.HasFlag(KeyModifiers.Shift));
    if (!taken) ui.GameHotkeys.Key(key, held.HasFlag(KeyModifiers.Shift));   // as the game's loop goes on
    Tick();
    return taken;
}
void Release(Key key) { session.Input.SetKey(key, false); ui.HeldModifiers = KeyModifiers.None; GroupKeys.Frame(); }
void Pick(params int[] who) { ui.Select([.. who.Select(i => ids[i])], false); Tick(); }
const KeyModifiers Ctrl = KeyModifiers.Ctrl, Shift = KeyModifiers.Shift, Alt = KeyModifiers.Alt;
Tick();

Check("a number without a group is the game's: member 2", !Press(Key.D2) && Selected() == "1");
Pick(0, 2, 4);
Check("Ctrl+1 saves", Press(Key.D1, Ctrl) && GroupSystem.Of("1").Length == 3);
Pick(1, 2);
Check("Ctrl+0 saves", Press(Key.D0, Ctrl) && GroupSystem.Of("0").Length == 2);
Pick(3);
Check("1 selects the group", Press(Key.D1) && Selected() == "024"); Release(Key.D1);
Check("0 selects the other", Press(Key.D0) && Selected() == "12"); Release(Key.D0);
Thread.Sleep(600);
ui.Follow = null;
Press(Key.D1); Release(Key.D1);
Check("one press leaves the camera", ui.Follow is null);
Press(Key.D1); Release(Key.D1);
Check("two presses move the camera and follow", ui.Follow == ids[0]);
Thread.Sleep(600);
Press(Key.D1); GroupKeys.Frame(); Thread.Sleep(550); GroupKeys.Frame(); Tick();
Check("held 0.5 s: the game's member 1", Selected() == "0"); Release(Key.D1);
Press(Key.D1); Release(Key.D1); Thread.Sleep(550); GroupKeys.Frame(); Tick();
Check("released early: the group stays", Selected() == "024");
Check("held 0 is member 10, which is not there", Press(Key.D0) && Selected() == "12"); Release(Key.D0);

Pick(3, 4);
Check("Ctrl+Shift+G saves an extended group", Press(Key.G, Ctrl | Shift) && GroupSystem.Of("Shift+G").Length == 2);
Pick(0);
Check("G alone is the game's", !Press(Key.G) && Selected() == "0");
Check("Shift+G selects it", Press(Key.G, Shift) && Selected() == "34");
Check("Shift+H without a group is the game's", !Press(Key.H, Shift));
Pick(0);
Check("Shift+2 without a group: the game adds member 2", !Press(Key.D2, Shift) && Selected() == "01");

Pick(1);
Press(Key.D1, Ctrl);
Check("Ctrl+1 again replaces the group", GroupSystem.Of("1").SequenceEqual([ids[1]]));
Check("a character is in several groups", world.SaveFields.String(ids[1], CharacterSaveRecord.Orders, "ControlGroups") == "0;1");
Check("who left it has no record", world.SaveFields.String(ids[0], CharacterSaveRecord.Orders, "ControlGroups") is null);

new GroupSystem().Ready(world, true);
Check("the groups come back from the save's records", GroupSystem.Of("1").Length == 1 && GroupSystem.Of("0").Length == 2 && GroupSystem.Of("Shift+G").Length == 2);

Check("Alt+1 deletes", Press(Key.D1, Alt) && GroupSystem.Of("1").IsEmpty);
Check("Alt+1 without a group is the game's", !Press(Key.D1, Alt));
Check("Alt+Shift+G deletes", Press(Key.G, Alt | Shift) && GroupSystem.Of("Shift+G").IsEmpty);

world.Commands.Enqueue(new SetControlGroup("5", [stranger, ids[2]]) { Tick = world.Tick });
world.ApplyPausedInterfaceCommands();
Check("while paused, and only the player's characters", GroupSystem.Of("5").SequenceEqual([ids[2]]));

session.ReplaceWorld([new PlayerSystem(), system]);
system.Ready(session.World, false);
Check("a new world starts without groups", GroupSystem.Of("5").IsEmpty && GroupSystem.Of("0").IsEmpty);
Console.WriteLine(failed == 0 ? "ALL OK" : $"{failed} FAILED");
return failed;

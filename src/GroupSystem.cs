using System.Collections.Immutable;
using Meitou.Simulation;
using Meitou.Simulation.Network;
using Meitou.Simulation.Saving;

namespace ControlGroups;

/// <summary>Makes a group of the characters, in place of who was in it; no characters delete it.</summary>
public sealed record SetControlGroup(string Group, IReadOnlyList<CharacterId> Characters) : SimCommand, IPausedCommand;

/// <summary>
/// Keeps the groups. A character's groups are written in its own <c>ai</c> record of the save (<see cref="CharacterSaveFields"/>), so they follow it
/// through saves and squads. Works only when a command comes (also while paused); nothing runs per tick.
/// </summary>
sealed class GroupSystem : IPausedCommandHandler, IWorldReady
{
    const string SaveKey = "ControlGroups";

    /// <summary>Group name: its characters. Replaced whole in the serial steps, read on the host's thread.</summary>
    static volatile ImmutableDictionary<string, ImmutableArray<CharacterId>> s_groups = ImmutableDictionary<string, ImmutableArray<CharacterId>>.Empty;

    public static ImmutableArray<CharacterId> Of(string group) => s_groups.GetValueOrDefault(group, []);

    public void Ready(World world, bool fromSave)
    {
        var loaded = new Dictionary<string, List<CharacterId>>(StringComparer.Ordinal);
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { IsPlayer: true }) continue;

            var id = table.IdOf(slot);
            if (world.SaveFields.String(id, CharacterSaveRecord.Orders, SaveKey) is not { Length: > 0 } text) continue;

            // Written again: what this world's next save holds.
            world.SaveFields.SetString(id, CharacterSaveRecord.Orders, SaveKey, text);
            foreach (string group in Split(text))
            {
                if (!loaded.TryGetValue(group, out var list)) loaded[group] = list = [];
                list.Add(id);
            }
        }

        s_groups = loaded.ToImmutableDictionary(g => g.Key, g => g.Value.ToImmutableArray(), StringComparer.Ordinal);
        Log.Info("WORLD_READY", $"from_save={fromSave} groups=[{string.Join(", ", s_groups.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}:{g.Value.Length}"))}]");
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        for (int k = 0; k < commands.Count; k++)
            if (commands[k] is SetControlGroup set && IsName(set.Group)) Set(world, set);
    }

    static void Set(World world, SetControlGroup set)
    {
        var members = set.Characters.Distinct().Where(id => IsPlayers(world, id)).ToImmutableArray();
        foreach (var id in Of(set.Group).Except(members)) Write(world, id, set.Group, member: false);
        foreach (var id in members) Write(world, id, set.Group, member: true);
        s_groups = members.Length > 0 ? s_groups.SetItem(set.Group, members) : s_groups.Remove(set.Group);
        Log.Info(members.Length > 0 ? "SET" : "DELETE", $"group={set.Group} chars=[{string.Join(", ", members)}] asked={set.Characters.Count}");
    }

    static bool IsPlayers(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { IsPlayer: true };

    static void Write(World world, CharacterId id, string group, bool member)
    {
        if (!world.Characters.TryResolveNext(id, out _)) return;

        var groups = Split(world.SaveFields.String(id, CharacterSaveRecord.Orders, SaveKey) ?? "").Where(g => g != group).ToList();
        if (member) groups.Add(group);
        if (groups.Count == 0) world.SaveFields.Remove(id, CharacterSaveRecord.Orders, SaveKey);
        else world.SaveFields.SetString(id, CharacterSaveRecord.Orders, SaveKey, string.Join(';', groups));
    }

    static string[] Split(string text) => text.Split(';', StringSplitOptions.RemoveEmptyEntries);

    static bool IsName(string group) => group.Length is > 0 and <= 32 && !group.Contains(';');
}

/// <summary>The command on the wire (a joined player's game).</summary>
sealed class SetControlGroupCodec : ICommandCodec<SetControlGroup>
{
    public void Write(BinaryWriter writer, SetControlGroup command)
    {
        writer.Write(command.Group);
        writer.Write(command.Characters.Count);
        foreach (var id in command.Characters)
        {
            writer.Write(id.Slot);
            writer.Write(id.Generation);
        }
    }

    public SetControlGroup Read(BinaryReader reader, long tick)
    {
        string group = reader.ReadString();
        var ids = new CharacterId[Math.Clamp(reader.ReadInt32(), 0, 4096)];
        for (int k = 0; k < ids.Length; k++) ids[k] = new CharacterId(reader.ReadInt32(), reader.ReadInt32());
        return new(group, ids) { Tick = tick };
    }
}

using System.Collections.Concurrent;
using System.Reflection;
using Meitou.Modding;
using Meitou.Simulation;

namespace ControlGroups;

/// <summary>Entry type (meitou.json "entry").</summary>
public sealed class ControlGroupsMod : IMod
{
    public static readonly string Version =
        typeof(ControlGroupsMod).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";

    public void Initialize(ModContext context)
    {
        Log.Bind(context);
        Texts.Use(context.Language);
        context.RegisterCommand("set", new SetControlGroupCodec());
        context.AddSystem("groups", _ => new GroupSystem(), SystemAnchor.End);
        GroupKeys.Patch(context.Harmony);
        context.AddFrame(_ => GroupKeys.Frame());
        Log.Info("LOADED", $"{Version} language={context.Language}");
    }
}

/// <summary>Log lines <c>CG_CODE detail</c>; an error of one code only its first three times.</summary>
static class Log
{
    static ModContext? s_context;
    static readonly ConcurrentDictionary<string, int> s_errors = new();

    public static void Bind(ModContext context) => s_context = context;

    public static void Info(string code, string detail) => s_context?.Log($"CG_{code} {detail}");

    public static void Error(string code, string detail)
    {
        if (s_errors.AddOrUpdate(code, 1, (_, n) => n + 1) <= 3) s_context?.LogError($"CG_{code} {detail}");
    }
}

/// <summary>The notices, in Russian, Ukrainian or English.</summary>
static class Texts
{
    static (string Saved, string Deleted, string Nobody) s_text = English;

    static (string, string, string) English => ("Group {0}: {1}", "Group {0} deleted", "Nobody is selected");

    public static void Use(string language) => s_text = language.Split('_', '-')[0].ToLowerInvariant() switch
    {
        "ru" => ("Группа {0}: {1}", "Группа {0} удалена", "Никто не выбран"),
        "uk" => ("Група {0}: {1}", "Групу {0} видалено", "Нікого не вибрано"),
        _ => English,
    };

    public static string Saved(string group, int count) => string.Format(s_text.Saved, group, count);

    public static string Deleted(string group) => string.Format(s_text.Deleted, group);

    public static string Nobody => s_text.Nobody;
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using Mono.Cecil;

namespace ModsMenu;

// One line of the menu: usually one plugin file, sometimes several that only work together.
internal sealed class Mod
{
    public string Key, Version;
    public (string uk, string en) Name, About;
    public readonly List<string> Files = new();          // without the ending that switches a file off
    public readonly HashSet<string> Ids = new(), Needs = new();
    public bool On, WasOn;                               // now, and when the game was started
    public bool Self => Ids.Contains(Plugin.Id);
    public bool Always => Self || Ids.Contains("DiceModders.ModCore"); // the others stand on it
}

// A mod is switched off by giving its file another ending: the loader only takes *.dll. Nothing is deleted, settings stay.
internal static class Mods
{
    public const string Off = ".off";
    public static readonly List<Mod> All = new();

    const string Ukrainian = "ukrainian";
    static readonly Dictionary<string, (string group, string uk, string en, string aboutUk, string aboutEn)> Known = new()
    {
        ["DiceModders.ModCore"] = (null, "ModCore", "ModCore", "Бібліотека для інших модів", "A library for other mods"),
        ["dicekingdoms.aviation"] = (null, "Дирижаблі", "Airships", "Причал і повітряний десант", "Airship mooring and landings by air"),
        ["dicekingdoms.trade"] = (null, "Торгівля", "Trade", "Гравці продають товари одне одному", "Players sell goods to each other"),
        ["dicekingdoms.weather"] = (null, "Погода", "Weather", "Туман, грози, смерчі, день і ніч", "Fog, storms, tornadoes, day and night"),
        ["org.dicemodders.dicekingdoms.civjapan"] = (null, "Японія", "Japan", "Ще одна цивілізація", "One more civilization"),
        ["io.github.mikhasan.dicekingdoms.allnations"] = (null, "Усі цивілізації", "All civilizations", "Відкриває всі цивілізації", "Opens all civilizations"),
        ["org.codex.dicekingdoms.ukrainiantranslationoverlay"] = (Ukrainian, "Українська мова", "Ukrainian language", "Переклад гри", "Translation of the game"),
        ["org.codex.dicekingdoms.ukrainianlocaleprobe"] = (Ukrainian, null, null, null, null),
        ["local.dicekingdoms.ukrainianreapply"] = (Ukrainian, null, null, null, null),
        [Plugin.Id] = (null, "Меню модифікацій", "Mods menu", "Це меню", "This menu"),
    };

    public static void Scan()
    {
        var before = All.ToDictionary(m => m.Key, m => m.WasOn);
        bool first = All.Count == 0;
        All.Clear();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.EnumerateFiles(Paths.PluginPath, "*", SearchOption.AllDirectories).OrderBy(p => p.Length))
        {
            bool off = path.EndsWith(".dll" + Off, StringComparison.OrdinalIgnoreCase);
            if (!off && !path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
            var file = off ? path[..^Off.Length] : path;
            if (off && File.Exists(file) || !seen.Add(file)) continue; // put back by hand: the working one counts
            try { Read(path, file, !off); } catch (Exception e) { Plugin.L.LogWarning($"{Path.GetFileName(path)} could not be read: {e.Message}"); }
        }
        foreach (var m in All) m.WasOn = first ? m.On : before.TryGetValue(m.Key, out bool was) && was;
        All.Sort((a, b) => a.Self != b.Self ? a.Self.CompareTo(b.Self) : string.Compare(a.Name.en, b.Name.en, StringComparison.OrdinalIgnoreCase));
    }

    static void Read(string path, string file, bool on)
    {
        using var places = new DefaultAssemblyResolver(); // the kind of a dependency is a number of a type in BepInEx.Core
        places.AddSearchDirectory(Path.GetDirectoryName(typeof(BepInPlugin).Assembly.Location));
        using var assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = places });
        foreach (var type in assembly.MainModule.GetTypes())
        {
            var about = type.CustomAttributes.FirstOrDefault(a => a.AttributeType.Name == nameof(BepInPlugin));
            if (about == null) continue;
            string id = (string)about.ConstructorArguments[0].Value, name = (string)about.ConstructorArguments[1].Value, version = (string)about.ConstructorArguments[2].Value;
            Known.TryGetValue(id, out var k);
            string key = k.group ?? id;
            var mod = All.Find(m => m.Key == key);
            if (mod == null) All.Add(mod = new Mod { Key = key, Version = version, Name = (name, name), On = on });
            if (k.uk != null) { mod.Name = (k.uk, k.en); mod.About = (k.aboutUk, k.aboutEn); mod.Version = version; }
            mod.On |= on;
            mod.Ids.Add(id);
            if (!mod.Files.Contains(file)) mod.Files.Add(file);
            foreach (var need in type.CustomAttributes.Where(a => a.AttributeType.Name == nameof(BepInDependency)))
            {
                var with = need.ConstructorArguments;
                bool soft = with.Count > 1 && with[1].Value is int flags && flags == (int)BepInDependency.DependencyFlags.SoftDependency;
                if (!soft && with.Count > 0 && with[0].Value is string other) mod.Needs.Add(other);
            }
        }
    }

    // Mods that are on and cannot work without this one.
    public static List<Mod> Users(Mod mod) => All.FindAll(m => m != mod && m.On && m.Needs.Overlaps(mod.Ids));

    public static bool Changed => All.Exists(m => m.On != m.WasOn);

    public static bool Switch(Mod mod, bool on)
    {
        if (mod.On == on || !on && (mod.Always || Users(mod).Count > 0)) return false;
        if (on) foreach (var other in All.Where(m => !m.On && mod.Needs.Overlaps(m.Ids)).ToList()) if (!Switch(other, true)) return false;
        var moved = new List<(string from, string to)>();
        try
        {
            foreach (var file in mod.Files)
            {
                string from = on ? file + Off : file, to = on ? file : file + Off;
                if (!File.Exists(from)) continue;
                File.Move(from, to, true);
                moved.Add((from, to));
            }
        }
        catch (Exception e)
        {
            foreach (var (from, to) in moved) try { File.Move(to, from, true); } catch (Exception) { /* reported below */ }
            Plugin.L.LogError($"{mod.Name.en} was not switched: {e.Message}");
            return false;
        }
        mod.On = on;
        Plugin.L.LogInfo($"{mod.Name.en} is {(on ? "on" : "off")} after the next start.");
        return true;
    }
}

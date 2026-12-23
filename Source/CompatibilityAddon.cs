using System.Reflection;
using HarmonyLib;
using Verse;
using UnityEngine;

namespace LifeLessonsHskAddon;

public sealed class CompatibilityAddon : Mod
{
    private readonly Harmony harmony = new("mmortall.lifelessons.hsk17");
    internal static readonly List<string> Failures = [];
    private readonly KnowledgeSettings settings;

    public override string SettingsCategory() => Content.Name;

    public override void DoSettingsWindowContents(Rect inRect) => settings.Draw(inRect);

    public CompatibilityAddon(ModContentPack content) : base(content)
    {
        settings = GetSettings<KnowledgeSettings>();
        KnowledgeCompatibility.Options = settings;
        var dependency = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "LifeLessons")
            ?? throw new InvalidOperationException("Separately installed Life Lessons assembly is required");
        var expectedHash = "9e6b650b47e040d3e8328b5612119b1114887776af2f697da19478558ac07b61";
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(dependency.Location))).ToLowerInvariant();
        if (hash != expectedHash) throw new InvalidOperationException("Unchanged Life Lessons 2.1.2.0 DLL required. Install the supported Workshop package in its own mod folder.");
        var mods = LoadedModManager.RunningModsListForReading.ToList();
        var originalContent = mods.Single(m => m.PackageIdPlayerFacing.Equals("ghostdata.lifelessons", StringComparison.OrdinalIgnoreCase));
        if (mods.IndexOf(content) >= mods.IndexOf(originalContent)) throw new InvalidOperationException("Place LL-HSK compatibility addon BEFORE Life Lessons, after Harmony and Core SK.");
        ApiBridges.Open(dependency);
        var reader = AccessTools.TypeByName("HarmonyLib.MethodBodyReader");
        harmony.Patch(AccessTools.Method(reader, "ReadOperand"), transpiler: new HarmonyMethod(typeof(ApiBridges), nameof(ApiBridges.ReaderTranspiler)));
        OriginalPatchRouting.Install(harmony, dependency);
        int patched = 0;
        Type[] types;
        try { types = dependency.GetTypes(); }
        catch (ReflectionTypeLoadException exception) { types = exception.Types.Where(t => t is not null).Cast<Type>().ToArray(); }
        foreach (var type in types)
        {
            if (type.FullName?.StartsWith("LifeLessons.Patches.PawnEditor+") == true || type.FullName?.Contains("DebugMenuTools") == true || type.FullName?.Contains("ResearchReinvented") == true || type.FullName?.Contains("Carryalls") == true) continue;
            IEnumerable<MethodBase> members = type.GetMethods(AccessTools.allDeclared).Cast<MethodBase>().Concat(type.GetConstructors(AccessTools.allDeclared));
            foreach (var method in members)
            {
                if (method.ContainsGenericParameters || method.IsAbstract) continue;
                try
                {
                    var before = ApiBridges.Count;
                    var instructions = PatchProcessor.GetOriginalInstructions(method);
                    if (ApiBridges.Count != before || instructions.Any(i => i.operand is MethodInfo info && ApiBridges.IsBridge(info)) || instructions.Any(FieldBridges.NeedsRewrite))
                    {
                        harmony.Patch(method, transpiler: new HarmonyMethod(typeof(ApiBridges), nameof(ApiBridges.DependencyTranspiler)));
                        patched++;
                    }
                }
                catch (Exception exception)
                {
                    var message = $"{type.FullName}.{method.Name}: {exception.GetBaseException().Message}";
                    Failures.Add(message);
                    Log.Warning("[LL-HSK] Unresolved compatibility: " + message);
                }
            }
        }
        DefinitionGuards.Install(harmony, originalContent.RootDir);
        StateGuards.Install(harmony);
        ResearchGuards.Install(harmony);
        UiGuards.Install(harmony);
        StudyGuards.Install(harmony);
        KnowledgeCompatibility.Install(harmony, dependency);
        ColonyKnowledge.Install(harmony, dependency);
        LockedKnowledge.Install(harmony, dependency);
        XpSources.Install(harmony, dependency);
        XpPopups.Install(harmony, dependency);
        KnowledgeTalks.Install(harmony);
        KitIds.Install(harmony);
        Log.Message($"[LL-HSK] Original DLL unchanged; runtime methods patched={patched}; bridges={ApiBridges.Count}; unresolved={Failures.Count}");
    }
}

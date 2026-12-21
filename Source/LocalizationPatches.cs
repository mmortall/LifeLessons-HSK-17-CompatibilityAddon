using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace LifeLessonsHskAddon;
internal static class LocalizationPatches
{
    private static readonly Dictionary<string,string> replacements = new(StringComparer.Ordinal)
    {
        ["New Plan"] = "LL17NewPlan",
        ["New Schedule"] = "LL17NewSchedule",
        ["Classroom effectiveness"] = "LL17Classroom",
        ["The learning effectiveness factor of this classroom."] = "LL17ClassroomDesc"
    };
    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(LoadedLanguage),"InjectIntoData_AfterImpliedDefs"),
            postfix:new HarmonyMethod(typeof(LocalizationPatches),nameof(LocalizeBooks)));
        foreach (var name in new[]{"LessonPlan", "ClassSchedule", "CompInspectStringTeacherDesk", "CompStatEntryClassEffectiveness", "LearningActivity", "JobDriver_Activity"})
        {
            var type = ApiBridges.Dependency.Assembly.GetType("LifeLessons." + name)!;
            var types = new[]{type}.Concat(type.GetNestedTypes(AccessTools.all));
            foreach(var owner in types)
            foreach(var method in owner.GetMethods(AccessTools.allDeclared).Cast<MethodBase>().Concat(owner.GetConstructors(AccessTools.allDeclared)))
                if (name is "LearningActivity" or "JobDriver_Activity" && method.Name is not ("ReportStringProcessed" or "get_Description")) continue;
                else if (!method.IsAbstract && !method.ContainsGenericParameters)
                    harmony.Patch(method, transpiler: new HarmonyMethod(typeof(LocalizationPatches), nameof(TranslateLiterals)));
        }
    }
    internal static IEnumerable<CodeInstruction> TranslateLiterals(IEnumerable<CodeInstruction> instructions)
    {
        foreach(var instruction in instructions)
        {
            if(instruction.opcode == OpCodes.Ldfld && instruction.operand is FieldInfo adjective && adjective.Name == "proficiencyAdjective" && adjective.DeclaringType?.FullName == "LifeLessons.ProficiencyDef")
            {
                instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(LocalizationPatches),nameof(Subject));
                yield return instruction;
            }
            else if(instruction.opcode == OpCodes.Ldfld && instruction.operand is FieldInfo field && field.DeclaringType?.Name is "CompProperties_InspectString" or "CompProperties_StatEntry" && field.Name is "inspectString" or "statLabel" or "reportText")
            {
                bool description = field.Name == "reportText";
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(LocalizationPatches), description ? nameof(Description) : nameof(Label));
                yield return instruction;
            }
            else if(instruction.opcode == OpCodes.Ldstr && instruction.operand is string text && replacements.TryGetValue(text,out var key))
            {
                instruction.operand = key;
                yield return instruction;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(LocalizationPatches), nameof(Text)));
            }
            else yield return instruction;
        }
    }
    private static bool Translated => LanguageDatabase.activeLanguage.LegacyFolderName is
        "Russian" or "Ukrainian" or "ChineseSimplified" or "Spanish" or "PortugueseBrazilian" or "Korean";

    private static IEnumerable<Def> Definitions(string name)
    {
        var type=ApiBridges.Dependency.Assembly.GetType("LifeLessons."+name)!;
        return ((System.Collections.IEnumerable)typeof(DefDatabase<>).MakeGenericType(type)
            .GetProperty("AllDefsListForReading")!.GetValue(null)!).Cast<Def>();
    }
    private static void LocalizeBooks()
    {
        if(!Translated || !Translator.CanTranslate("TextbookItemLabel")) return;
        var subjects=Definitions("ProficiencyDef").ToDictionary(d=>d.defName);
        foreach(var subject in subjects.Values.Concat(Definitions("ProficiencyCategoryDef")))
        {
            // Variant-only entries must never be injected into a Def absent from this tree.
            var key=DefinitionGuards.Expanded ? "LL17Tree_"+subject.defName+"_label" : "LL17Subject"+subject.defName;
            if(!Translator.CanTranslate(key)) continue;
            subject.label=Text(key);
            var description="LL17Tree_"+subject.defName+"_description";
            if(DefinitionGuards.Expanded && Translator.CanTranslate(description)) subject.description=Text(description);
            subject.ClearCachedData();
        }
        foreach(var book in DefDatabase<ThingDef>.AllDefs.Where(d=>d.thingClass?.FullName=="LifeLessons.Textbook" && d.defName.StartsWith("LLTextbook_")))
        {
            var id=book.defName.Substring("LLTextbook_".Length);
            var key="LL17Volume"+id;
            var title=Translator.CanTranslate(key) ? Text(key) : subjects.GetValueOrDefault(id)?.label;
            if(string.IsNullOrEmpty(title)) continue;
            book.label="TextbookItemLabel".Translate(title);
            book.description=Text("TextbookItemDescription");
            book.ClearCachedData();
        }
        // LL builds neurotrainers from the English subject labels before this runs: rename them with the translated ones.
        foreach(var trainer in DefDatabase<ThingDef>.AllDefs.Where(d=>d.defName.StartsWith("LLNeurotrainer_")))
        {
            var subject=subjects.GetValueOrDefault(trainer.defName.Substring("LLNeurotrainer_".Length));
            if(subject==null || !Translator.CanTranslate("ProficiencyNeurotrainerLabel")) continue;
            trainer.label="ProficiencyNeurotrainerLabel".Translate(subject.label);
            var usable=trainer.comps?.OfType<RimWorld.CompProperties_Usable>().FirstOrDefault();
            if(usable!=null && Translator.CanTranslate("ProficiencyNeurotrainerUseLabel")) usable.useLabel="ProficiencyNeurotrainerUseLabel".Translate(subject.label);
            trainer.ClearCachedData();
        }
    }
    private static string Subject(object proficiency) => Translated ? ((Def)proficiency).label : (string)StateGuards.Read(proficiency,"proficiencyAdjective")!;
    private static string Label(object properties) => "LL17Classroom".Translate().ToString();
    private static string Description(object properties) => "LL17ClassroomDesc".Translate().ToString();
    private static string Text(string key) => key.Translate().ToString();
}

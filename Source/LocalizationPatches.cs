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
    private static string Subject(object proficiency) => LanguageDatabase.activeLanguage.LegacyFolderName == "Russian" ? ((Def)proficiency).label : (string)StateGuards.Read(proficiency,"proficiencyAdjective")!;
    private static string Label(object properties) => "LL17Classroom".Translate().ToString();
    private static string Description(object properties) => "LL17ClassroomDesc".Translate().ToString();
    private static string Text(string key) => key.Translate().ToString();
}

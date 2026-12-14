using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace LifeLessonsHskAddon;
internal static class GameplayRouting
{
    private static MethodInfo Original(string type, string name) => AccessTools.Method(ApiBridges.Dependency.Assembly.GetType("LifeLessons.Patches." + type), name);
    internal static IEnumerable<CodeInstruction> Quality(IEnumerable<CodeInstruction> instructions)
    {
        int found = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.operand is MethodInfo method && method.DeclaringType == typeof(QualityUtility) && method.Name == "GenerateQualityCreatedByPawn" && method.ReturnType == typeof(QualityCategory))
            {
                found++;
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Call, Original("GenRecipe_PostProcessProduct_Patch", "CapQuality"));
            }
        }
        if (found != 1) throw new InvalidOperationException("Expected exactly one recipe quality generation site");
    }
    internal static IEnumerable<CodeInstruction> RecipeWork(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        // Scale the actual work subtraction using the dependency's existing qualification rule.
        var code = instructions.ToList();
        int found = 0;
        for (int i = 1; i < code.Count; i++)
        {
            if (!code[i].StoresField(AccessTools.Field(typeof(JobDriver_DoBill), "workLeft"))) continue;
            if (code[i-1].opcode != OpCodes.Sub) throw new InvalidOperationException("Recipe work subtraction has changed");
            var pawnLocal = __originalMethod.GetMethodBody()!.LocalVariables.Single(v => v.LocalType == typeof(Pawn));
            code.InsertRange(i-1, [CodeInstruction.LoadLocal(pawnLocal.LocalIndex), new CodeInstruction(OpCodes.Ldarg_1), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(GameplayRouting), nameof(AdjustWork)))]);
            found++; break;
        }
        if (found != 1) throw new InvalidOperationException("Recipe work site not found");
        return code;
    }
    [ThreadStatic] private static int recipeTicks;
    internal static void ScaleRecipeXp(ref float __0)
    {
        if (recipeTicks > 1) __0 *= recipeTicks;
    }
    private static float AdjustWork(float amount, Pawn pawn, int delta)
    {
        if (delta <= 0) return amount;
        int saved = recipeTicks;
        recipeTicks = delta;
        try
        {
            Original("ToilsRecipe_DoRecipeWork_Patch", "GainXp").Invoke(null, [pawn]);
            return (float)Original("ToilsRecipe_DoRecipeWork_Patch", "ModifyWorkSpeed").Invoke(null, [amount, pawn])!;
        }
        finally { recipeTicks = saved; }
    }
    internal static void FinishRecipe(Toil __result)
    {
        var before = __result.initAction;
        __result.initAction = () =>
        {
            Original("ToilsRecipe_FinishRecipeAndStartStoringProduct_Patch", "GainXp").Invoke(null, [__result.actor]);
            before?.Invoke();
        };
    }
    internal static void ResearchNode(object node, Rect rect, Rect visibleRect)
    {
        ResearchGuards.RefreshNode(node);
        FieldBridges.NodeRectangle = rect;
        Original("HardcoreSk+Node_Draw_Patch", "Postfix").Invoke(null, [node, visibleRect, false, false]);
    }
}

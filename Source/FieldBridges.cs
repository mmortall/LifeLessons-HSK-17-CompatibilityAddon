using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LifeLessonsHskAddon;
internal static class FieldBridges
{
    // These are operand markers only. Dependency data is read from current APIs.
    public static Rect NodeRectangle;
    internal static FieldInfo ResolveField(Module module, int token, Type[]? types, Type[]? methods)
    {
        try { return module.ResolveField(token, types, methods)!; }
        catch (Exception exception) when (module == ApiBridges.Dependency && exception is MissingFieldException or ArgumentException)
        {
            var reference = ApiBridges.Metadata.GetMemberReference((MemberReferenceHandle)MetadataTokens.EntityHandle(token));
            var owner = ApiBridges.ResolveType(module, MetadataTokens.GetToken(reference.Parent), types, methods);
            string name = ApiBridges.Metadata.GetString(reference.Name);
            if (owner.FullName == "ResearchTreeSK.Node" && name == "Rect") return AccessTools.Field(typeof(FieldBridges), nameof(NodeRectangle));
            var field = AccessTools.Field(owner, name);
            if (field is not null && ((owner == typeof(DefGenerator) && name == "StandardItemPathCost") || (owner == typeof(BackstoryDef) && name == "skillGains"))) return field;
            throw;
        }
    }
    internal static bool NeedsRewrite(CodeInstruction instruction) => instruction.operand is FieldInfo field &&
        ((field.DeclaringType == typeof(DefGenerator) && field.Name == "StandardItemPathCost") ||
         (field.DeclaringType == typeof(BackstoryDef) && field.Name == "skillGains") || (field.DeclaringType == typeof(ResearchManager) && field.Name == "currentProj") || field.DeclaringType == typeof(FieldBridges));
    internal static void Rewrite(CodeInstruction instruction)
    {
        if (instruction.operand is not FieldInfo field) return;
        if (field.DeclaringType == typeof(ResearchManager) && field.Name == "currentProj" && instruction.opcode == OpCodes.Ldfld)
        { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(FieldBridges), nameof(CurrentResearch)); }
        else if (field.DeclaringType == typeof(DefGenerator) && field.Name == "StandardItemPathCost" && field.IsLiteral)
        { instruction.opcode = OpCodes.Ldc_I4; instruction.operand = Convert.ToInt32(field.GetRawConstantValue()); }
        else if (field.DeclaringType == typeof(BackstoryDef) && field.Name == "skillGains" && instruction.opcode == OpCodes.Ldfld)
        { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(FieldBridges), nameof(SkillGains)); }
        else if (field.DeclaringType == typeof(FieldBridges))
        { var address = instruction.opcode == OpCodes.Ldflda; instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(FieldBridges), address ? nameof(RectangleReference) : nameof(Rectangle)); }
    }
    private static ResearchProjectDef CurrentResearch(ResearchManager manager) => manager.GetProject();
    private static Dictionary<SkillDef, int> SkillGains(BackstoryDef story) => (story.skillGains ?? []).GroupBy(g => g.skill).ToDictionary(g => g.Key, g => g.Sum(v => v.amount));
    private static ref Rect RectangleReference(object node) => ref NodeRectangle;
    private static Rect Rectangle(object node) => NodeRectangle;
}

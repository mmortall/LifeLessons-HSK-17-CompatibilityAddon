using System.Reflection;
using System.Xml;
using HarmonyLib;
using Verse;

namespace LifeLessonsHskAddon;
internal static class DefinitionGuards
{
    private static string originalRoot = "";
    private static readonly HashSet<string> skipped = [];
    internal static void Install(Harmony harmony, string root)
    {
        harmony.Patch(AccessTools.Method(typeof(LoadedModManager),"ApplyPatches"), prefix:new HarmonyMethod(typeof(DefinitionGuards),nameof(PrepareTree)));
        harmony.Patch(AccessTools.Method(ApiBridges.Dependency.Assembly.GetType("LifeLessons.TextbookGenerator"),"ImpliedThingDefs"), postfix:new HarmonyMethod(typeof(DefinitionGuards),nameof(UniqueBooks)));
        LocalizationPatches.Install(harmony);
        CacheScanGuards.Install(harmony);
        harmony.Patch(AccessTools.Method(typeof(RimWorld.CompUseEffect), nameof(RimWorld.CompUseEffect.CanBeUsedBy)), postfix: new HarmonyMethod(typeof(DefinitionGuards), nameof(UseQualification)));
        originalRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        harmony.Patch(AccessTools.Method(typeof(PatchOperation), nameof(PatchOperation.Apply)), prefix: new HarmonyMethod(typeof(DefinitionGuards), nameof(Apply)));
        harmony.Patch(AccessTools.Method(ApiBridges.Dependency.Assembly.GetType("LifeLessons.LifeLessons"), "Initialize"), prefix: new HarmonyMethod(typeof(DefinitionGuards), nameof(DetachComponents)));
        harmony.Patch(AccessTools.Method(ApiBridges.Dependency.Assembly.GetType("LifeLessons.Util"), "MechanicalLike", [typeof(ThingDef)]), prefix: new HarmonyMethod(typeof(DefinitionGuards), nameof(NonPawn)));
    }
    // Retain hand-authored books, including their prices, art and training modifiers.
    private static IEnumerable<ThingDef> UniqueBooks(IEnumerable<ThingDef> __result)
    {
        foreach(var book in __result)
            if(!Expanded || DefDatabase<ThingDef>.GetNamedSilentFail(book.defName)==null) yield return book;
    }
    internal static bool Expanded;
    private static void PrepareTree(XmlDocument __0)
    {
        bool Has(string id) => __0.SelectSingleNode($"Defs/LifeLessons.ProficiencyDef[defName='{id}']")!=null;
        Expanded = Has("AdvancedConstruction") && Has("Cultivation");
        Log.Message("[LL-HSK] Tree: "+(Expanded ? Has("WoodWorking") ? "Duncanois" : "TheLoneTec" : "Workshop"));
        if (!Expanded)
        {
            // Let the dependency generate its own book, modifier and study filter.
            var hydro=__0.SelectSingleNode("Defs/ThingDef[defName='LLTextbook_Hydrogeology']");
            if(Has("Hydrogeology") && hydro?.SelectSingleNode(".//proficiency[.='Hydrogeology']")==null &&
                hydro?.SelectSingleNode(".//modifiers/li/proficiency[.='Geophysics']") is {} wrong)
            {
                wrong.InnerText="Hydrogeology";
                if(hydro.SelectSingleNode("label[.='Textbook (geophysics)']") is {} title)
                    title.InnerText="Textbook (hydrogeology)";
            }
            EnableVolume(__0,"Psionics",2400,"LLTextbooksRare");
            return;
        }
        var shelf=__0.SelectSingleNode("Defs/ThingDef[@Name='LLBookcaseBase']");
        if(shelf==null || __0.SelectSingleNode("Defs/DesignationCategoryDef[defName='LWM_DS_Storage']")!=null) return;
        if(shelf.SelectSingleNode("designationCategory") is {} category) category.InnerText="Furniture";
        if(shelf.SelectSingleNode("building") is {} building && building.SelectSingleNode("maxItemsInCell")==null)
            building.AppendChild(__0.CreateElement("maxItemsInCell"))!.InnerText="10";
        foreach(XmlNode node in __0.SelectNodes("Defs/ThingDef[@Name='LLBookcaseBase']/inspectorTabs/li[.='LWM.DeepStorage.ITab_DeepStorage_Inventory'] | Defs/ThingDef[defName='LLBookCase']/comps/li[@Class='LWM.DeepStorage.Properties']")!)
            node.ParentNode!.RemoveChild(node);
    }
    private static void EnableVolume(XmlDocument xml,string id,int price,string tag)
    {
        if(xml.SelectSingleNode($"Defs/ThingDef[defName='LLTextbook_{id}' or .//proficiency='{id}']")!=null) return;
        var rules=xml.SelectSingleNode($"Defs/LifeLessons.ProficiencyDef[defName='{id}' and canBePioneered='true']/generationRules");
        if(rules==null || rules.SelectSingleNode("generateTextbook")!=null) return;
        void Add(XmlNode parent,string name,string text)
        {
            var node=xml.CreateElement(name);
            node.InnerText=text;
            parent.AppendChild(node);
        }
        Add(rules,"generateTextbook","true");
        if(rules.SelectSingleNode("textbookValue")==null) Add(rules,"textbookValue",price.ToString());
        if(rules.SelectSingleNode("bookTradeTags")!=null) return;
        var tags=xml.CreateElement("bookTradeTags");
        tags.SetAttribute("Inherit","False");
        Add(tags,"li",tag);
        rules.AppendChild(tags);
    }
    private static void InheritSource(PatchOperation operation,string source)
    {
        operation.sourceFile ??= source;
        if(operation is PatchOperationSequence && AccessTools.Field(operation.GetType(),"operations").GetValue(operation) is IEnumerable<PatchOperation> children)
            foreach(var child in children) InheritSource(child,source);
    }
    private static void UseQualification(RimWorld.CompUseEffect __instance, Pawn __0, ref AcceptanceReport __result)
    {
        if (!__result.Accepted || __instance.GetType().Assembly != ApiBridges.Dependency.Assembly) return;
        var legacy = AccessTools.Method(__instance.GetType(), "CanBeUsedBy", [typeof(Pawn), typeof(string).MakeByRefType()]);
        if (legacy is null) return;
        object?[] arguments = [__0, null];
        if (!(bool)legacy.Invoke(__instance, arguments)!) __result = new AcceptanceReport(arguments[1] as string ?? "MissingProficiency".Translate().ToString());
    }
    private static bool Apply(PatchOperation __instance, XmlDocument __0, ref bool __result)
    {
        if (string.IsNullOrEmpty(__instance.sourceFile)) return true;
        if (!Path.GetFullPath(__instance.sourceFile).StartsWith(originalRoot, StringComparison.OrdinalIgnoreCase)) return true;
        if(__instance is PatchOperationFindMod)
            foreach(var field in new[]{"match","nomatch"})
                if(AccessTools.Field(__instance.GetType(),field)?.GetValue(__instance) is PatchOperation nested)
                    InheritSource(nested,__instance.sourceFile);
        if(__instance is not PatchOperationAddModExtension) return true;
        string? xpath = AccessTools.Field(__instance.GetType(), "xpath")?.GetValue(__instance) as string;
        if (string.IsNullOrWhiteSpace(xpath) || __0.SelectSingleNode(xpath) is not null) return true;
        // Missing optional 1.4 targets are equivalent to an explicit XPath conditional.
        if (skipped.Add(xpath)) Log.Message("[LL-HSK] Optional upstream definition absent: " + xpath);
        AccessTools.Field(typeof(PatchOperation), "neverSucceeded").SetValue(__instance, false);
        __result = true;
        return false;
    }
    private static void DetachComponents()
    {
        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
            if (def.comps is not null) def.comps = new List<CompProperties>(def.comps);
    }
    private static bool NonPawn(ThingDef __0, ref bool __result)
    {
        if (__0.thingClass is null || typeof(Pawn).IsAssignableFrom(__0.thingClass)) return true;
        __result = true; return false;
    }
}

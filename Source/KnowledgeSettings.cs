using Verse;
using UnityEngine;

namespace LifeLessonsHskAddon;

internal enum KnowledgePreset { Original, Extended, Custom }
internal enum SkillPolicy { Missing, Add, Unlock, Replace }

public sealed class KnowledgeSettings : ModSettings
{
    internal KnowledgePreset Preset = KnowledgePreset.Custom;
    internal SkillPolicy Policy = SkillPolicy.Unlock;
    internal bool Original = true, Hsk = true, SkillBasedKnowledge = true;
    internal int[] Levels = [5,10,15,20];
    internal int Intellectual = 5, Passion = 6, Ordinary = 10, Age = 18;
    // Share of banked xp kept while a topic is still locked, at an empty bar; it falls to zero as the bar fills.
    internal float BankedXpRate = 0.3f;
    internal bool Specialties=true, ShareResearch, Starts=true, Talents=true, Beliefs=true;
    internal bool SharedBuildKnowledge=true, AutoSelfStudy=true, SelfStudyButton=true, BankLockedXp=true, XpSourcesPanel=true, ColonistTalks=true, XpPopups=true, TeachersTrade=true;
    internal bool Context => Preset==KnowledgePreset.Custom && !IgnoreStories;
    internal bool Skills => Preset == KnowledgePreset.Custom && SkillBasedKnowledge;
    internal bool IgnoreStories => Skills && Policy == SkillPolicy.Replace;
    internal bool Templates => !IgnoreStories && (Preset != KnowledgePreset.Custom || Original);
    internal bool Scenarios => !IgnoreStories && (Preset == KnowledgePreset.Extended || Preset == KnowledgePreset.Custom && Hsk);
    private Vector2 scroll;
    private float height = 1000;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref Preset,"preset",KnowledgePreset.Custom);
        Scribe_Values.Look(ref Policy,"skillPolicy",SkillPolicy.Unlock);
        Scribe_Values.Look(ref Original,"originalTemplates",true);
        Scribe_Values.Look(ref Hsk,"hskScenarios",true);
        Scribe_Values.Look(ref SkillBasedKnowledge,"skillBasedKnowledge",true);
        Scribe_Values.Look(ref Specialties,"raceSpecialties",true);
        Scribe_Values.Look(ref ShareResearch,"shareStartingResearch",false);
        Scribe_Values.Look(ref Starts,"scenarioFounders",true);
        Scribe_Values.Look(ref Talents,"learningAptitudes",true);
        Scribe_Values.Look(ref Beliefs,"learningMemes",true);
        Scribe_Values.Look(ref Intellectual,"intellectual",5);
        Scribe_Values.Look(ref Passion,"passion",6);
        Scribe_Values.Look(ref Ordinary,"ordinary",10);
        Scribe_Values.Look(ref Age,"age",18);
        Scribe_Values.Look(ref SharedBuildKnowledge,"sharedBuildKnowledge",true);
        Scribe_Values.Look(ref AutoSelfStudy,"autoSelfStudy",true);
        Scribe_Values.Look(ref SelfStudyButton,"selfStudyButton",true);
        Scribe_Values.Look(ref BankLockedXp,"bankLockedXp",true);
        Scribe_Values.Look(ref BankedXpRate,"bankedXpRate",0.3f);
        BankedXpRate=Mathf.Clamp01(BankedXpRate);
        Scribe_Values.Look(ref XpSourcesPanel,"xpSourcesPanel",true);
        Scribe_Values.Look(ref ColonistTalks,"colonistTalks",true);
        Scribe_Values.Look(ref XpPopups,"xpPopups",true);
        Scribe_Values.Look(ref TeachersTrade,"teachersTrade",true);
        for(int i=0;i<4;i++)
        {
            Scribe_Values.Look(ref Levels[i],"tier"+i,5*(i+1));
            Levels[i]=Math.Clamp(Levels[i],i==0?1:Levels[i-1]+1,17+i);
        }
    }

    internal void Draw(Rect rect)
    {
        var view = new Rect(0,0,rect.width-20,height);
        Widgets.BeginScrollView(rect,ref scroll,view);
        var list = new Listing_Standard();
        list.Begin(view);
        string T(string key) => ("LL17"+key).Translate();
        void Scale(string key,ref int value,int min=1,int max=20)
        {
            list.Label(T(key)+"  "+value);
            value = Mathf.RoundToInt(list.Slider(value,min,max));
        }
        foreach(var option in Enum.GetValues<KnowledgePreset>())
            if(list.RadioButton(T("Preset"+option),Preset==option)) Preset=option;
        list.Gap();
        if(Preset==KnowledgePreset.Custom)
        {
            list.CheckboxLabeled(T("Templates"),ref Original);
            list.CheckboxLabeled(T("Scenarios"),ref Hsk);
            list.CheckboxLabeled(T("SkillBasedKnowledge"),ref SkillBasedKnowledge);
            if(Context)
            {
                list.CheckboxLabeled(T("Founders"),ref Starts);
                list.CheckboxLabeled(T("ShareResearch"),ref ShareResearch);
                list.CheckboxLabeled(T("Specialties"),ref Specialties);
                list.CheckboxLabeled(T("Aptitudes"),ref Talents);
                list.CheckboxLabeled(T("Beliefs"),ref Beliefs);
            }
            if(Skills)
            {
                foreach(var option in Enum.GetValues<SkillPolicy>())
                    if(list.RadioButton(T("Policy"+option),Policy==option)) Policy=option;
                list.Gap();
                list.Label(T("SkillBasedKnowledgeDesc"));
                for(int i=0;i<4;i++)
                    Scale("Tier"+i,ref Levels[i],i==0?1:Levels[i-1]+1,i==3?20:Levels[i+1]-1);
                list.Label(T("Literacy"));
                Scale("Intellect",ref Intellectual);
                Scale("Passion",ref Passion);
                Scale("NoPassion",ref Ordinary);
                Scale("Age",ref Age,13,25);
            }
        }
        list.GapLine();
        list.CheckboxLabeled(T("SharedBuildKnowledge"),ref SharedBuildKnowledge,T("SharedBuildKnowledgeDesc"));
        list.CheckboxLabeled(T("AutoSelfStudy"),ref AutoSelfStudy,T("AutoSelfStudyDesc"));
        list.CheckboxLabeled(T("SelfStudyButton"),ref SelfStudyButton);
        list.CheckboxLabeled(T("BankLockedXp"),ref BankLockedXp,T("BankLockedXpDesc"));
        if(BankLockedXp)
        {
            list.Label(("LL17BankedXpRate").Translate(Mathf.RoundToInt(BankedXpRate*100)),tooltip:T("BankedXpRateDesc"));
            BankedXpRate=Mathf.Round(list.Slider(BankedXpRate,0f,1f)*20f)/20f;
        }
        list.CheckboxLabeled(T("XpSourcesPanel"),ref XpSourcesPanel,T("XpSourcesPanelDesc"));
        list.CheckboxLabeled(T("ColonistTalks"),ref ColonistTalks,T("ColonistTalksDesc"));
        list.CheckboxLabeled(T("XpPopups"),ref XpPopups,T("XpPopupsDesc"));
        list.CheckboxLabeled(T("TeachersTrade"),ref TeachersTrade,T("TeachersTradeDesc"));
        list.Gap();
        list.Label(T("Keep"));
        if(list.ButtonText(T("Reset")))
        {
            Preset=KnowledgePreset.Custom;
            Policy=SkillPolicy.Unlock;
            ShareResearch=false;
            Specialties=Original=Hsk=SkillBasedKnowledge=Starts=Talents=Beliefs=true;
            SharedBuildKnowledge=AutoSelfStudy=SelfStudyButton=BankLockedXp=XpSourcesPanel=ColonistTalks=XpPopups=TeachersTrade=true;
            BankedXpRate=0.3f;
            Levels=[5,10,15,20];
            Intellectual=5; Passion=6; Ordinary=10; Age=18;
        }
        height=list.CurHeight+12;
        list.End();
        Widgets.EndScrollView();
    }
}

using System;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

// G.9A: four independent parameters of a Pet: how far it has grown (Stage), what it became in its first cocoon
// (Specialization), how it was treated (AlignmentValue) and its present abilities (Statistics). The former single field
// Form stays as a derived name of the body for older code and older saves; it owns nothing.
public sealed partial class PetState
{
    public const string Egg="Egg",Child="Child",Adult="Adult",Chaos="Chaos";
    public static readonly string[] Stages={Egg,Child,Adult,Chaos};
    public const string Normal="Normal";
    public static readonly string[] Specializations={Normal,"Swim","Fly","Run","Power"};
    public static readonly string[] Alignments={"Light","Neutral","Dark"};

    // ---- Stage. ----
    private string grown=Child,specialization="";
    // A value of a damaged save: kept until Validate refuses the save (a property must not throw while a save is read).
    private string? foreignForm;
    private string? foreignStage;
    public string Stage
    {
        get=>IsEgg ? Egg : grown;
        set
        {
            foreignStage=Stages.Contains(value) ? null : value ?? "";if(foreignStage!=null)return;
            IsEgg=value==Egg;grown=IsEgg ? Child : value;
            if(grown==Child){specialization="";SpecializationByHand=false;}
        }
    }
    [JsonIgnore] public bool Grown=>!IsEgg && grown!=Child;
    [JsonIgnore] public bool InChaosForm=>!IsEgg && grown==Chaos;

    // ---- Specialization: "" until the first cocoon, then one of the five for good. ----
    // Only the first cocoon (Evolve), a save and the Tamagochi Editor write it; no training does.
    public string Specialization
    {
        get=>grown==Child ? "" : specialization.Length>0 ? specialization : Normal;
        set
        {
            specialization=value ?? "";
        }
    }
    // What one ability has been trained: whole levels and the bar, without the inborn grade (a gifted Pet that never
    // practised has no specialization).
    public int Development(string ability){var s=Stat(ability);return s.Level*100+s.Progress;}
    public const int SpecializationFloor=1000,SpecializationLead=60;
    public const float SpecializationShare=.2f;
    // The ability that clearly stands out: at least ten whole levels of practice, and ahead of the next one by 60 points
    // of practice and by a fifth of itself. Otherwise Normal. Stamina takes no part.
    [JsonIgnore] public string DominantAbility
    {
        get
        {
            var order=Specializations.Skip(1).Select(name=>(name,value:Development(name))).OrderByDescending(x=>x.value).ToArray();
            int lead=order[0].value-order[1].value;
            return order[0].value>=SpecializationFloor && lead>=SpecializationLead && lead>=order[0].value*SpecializationShare ? order[0].name : Normal;
        }
    }

    // What a child would become if its cocoon closed now; empty for an egg and for whoever has grown up already.
    [JsonIgnore] public string LeaningTo=>IsEgg || Grown ? "" : DominantAbility;

    // ---- The former field: a name of the body made of the stage and the specialization. ----
    public string Form
    {
        get=>foreignForm ?? (grown==Child ? "seed" : Specialization switch{"Swim"=>"tide","Fly"=>"comet","Run"=>"swift","Power"=>"stone",_=>"bloom"});
        set
        {
            foreignForm=null;
            if(value=="seed"){grown=Child;specialization="";return;}
            if(grown==Child)grown=Adult;
            specialization=value switch{"tide"=>"Swim","comet"=>"Fly","swift"=>"Run","stone"=>"Power",_=>Normal};
            if(value is not ("tide" or "comet" or "swift" or "stone" or "bloom"))foreignForm=value ?? "";
        }
    }

    // ---- Alignment: -100 (dark) … 100 (light), from the way the player treats the Pet. ----
    // The heroes themselves are neutral: being near them or in their hands changes nothing, only what is done.
    public float AlignmentValue { get; set; }
    public const float AlignmentThreshold=30;
    public const float GrownAlignmentPace=.5f;
    [JsonIgnore] public string Alignment=>AlignmentValue>=AlignmentThreshold ? "Light" : AlignmentValue<=-AlignmentThreshold ? "Dark" : "Neutral";
    // One finished kindness or unkindness of the player. Grown Pets change at half the pace; the Chaos form keeps its own.
    internal void ShiftAlignment(float amount)
    {
        if(!float.IsFinite(amount) || !CanAct || InChaosForm)return;
        AlignmentValue=Math.Clamp(AlignmentValue+amount*(Grown ? GrownAlignmentPace : 1),-100,100);
    }

    // What the Alignment was when the last cocoon opened: the look of a grown Pet follows this one and does not change
    // between two cocoons, however it is treated later. Empty for a child.
    private string formAlignment="";
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public string? LookAlignment
    {
        get=>grown==Child || formAlignment.Length==0 ? null : formAlignment;
        set=>formAlignment=value ?? "";
    }
    [JsonIgnore] public string FormAlignment=>grown==Child ? "Neutral" : formAlignment.Length==0 ? Alignment : formAlignment;
    // A cocoon has opened, or the Tamagochi Editor has set the Alignment by hand.
    internal void SettleLook()=>formAlignment=Grown ? Alignment : "";

    // ---- The Chaos form: a second cocoon of a grown Pet. ----
    // True only while that cocoon is closed (an ordinary cocoon belongs to a child).
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ChaosCocoon { get; set; }
    // The cocoon of a child, which decides its specialization when it opens.
    public bool BeginGrowingCocoon()
    {
        if(IsEgg || InCocoon || Grown)return false;
        ChildSeconds=FirstEvolutionSeconds;EvolutionFoodSeconds=0;CocoonSeconds=ChaosEvolution.CocoonSeconds;return true;
    }
    public bool BeginChaosCocoon(ChaosEvolutionSource source)
    {
        if(!ChaosEvolution.Check(this,source).Available)return false;
        ChaosCocoon=true;CocoonSeconds=ChaosEvolution.CocoonSeconds;CourtshipReadiness=0;CourtshipBlooming=false;return true;
    }
    private bool EmergeChaos(){ChaosCocoon=false;grown=Chaos;SettleLook();return true;}

    // 0…1 of the present stage: hatching, growing up, the cocoon, adult development (complete in the Chaos form).
    [JsonIgnore] public float EvolutionProgress=>IsEgg ? 1-Math.Clamp(EggSeconds/28,0,1) :
        InCocoon ? 1-Math.Clamp(CocoonSeconds/ChaosEvolution.CocoonSeconds,0,1) :
        grown==Child ? Math.Clamp((ChildSeconds+EvolutionFoodSeconds)/FirstEvolutionSeconds,0,1) :
        grown==Adult ? Math.Clamp(SecondEvolutionProgress,0,1) : 1;

    // The Tamagochi Editor moves a Pet to another stage: the timers of the new stage start from the beginning, so nothing
    // happens to it at once by itself.
    internal void MoveToStage(string stage)
    {
        if(!Stages.Contains(stage))throw new ArgumentException("Unknown stage of development: "+stage);
        if(stage==Stage)return;
        bool wasGrown=Grown;Stage=stage;CocoonSeconds=0;ChaosCocoon=false;EggSeconds=stage==Egg ? 28 : 0;
        if(stage is Egg or Child)ChildSeconds=AdultSeconds=EvolutionFoodSeconds=0;
        else if(!wasGrown){specialization=DominantAbility;AdultSeconds=EvolutionFoodSeconds=0;}
        if(!CanAct){CourtshipReadiness=0;CourtshipBlooming=false;}
        SettleLook();
    }
    // True when the Tamagochi Editor chose the type: then it stays whatever the abilities are.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool SpecializationByHand { get; set; }
    // A garden read from a file: types handed out before there was a rule (a "swift" body at the second level of Run) go
    // back to Normal. Practice never gets less, so whoever earned a type in its cocoon still has those ten levels.
    internal void CheckEarnedType()
    {
        if(Grown && !SpecializationByHand && Specialization!=Normal && Development(Specialization)<SpecializationFloor)specialization=Normal;
    }
    internal void ValidateEvolution()
    {
        if(foreignForm!=null || foreignStage!=null)throw new ArgumentException("Unsupported or corrupt save");
        if(specialization!="" && !Specializations.Contains(specialization))throw new ArgumentException("Unknown specialization: "+specialization);
        if(!float.IsFinite(AlignmentValue))throw new ArgumentException("Unsupported or corrupt alignment");
        AlignmentValue=Math.Clamp(AlignmentValue,-100,100);
        if(IsEgg || grown==Child)specialization="";
        else if(specialization.Length==0)specialization=DominantAbility;
        if(!InCocoon || grown!=Adult)ChaosCocoon=false;
        if(grown==Child)formAlignment="";
        else if(!Alignments.Contains(formAlignment))formAlignment=Alignment; // a save from before the looks
    }
}

// Where a wish for the Chaos form comes from. Natural is the garden itself.
public enum ChaosEvolutionSource { Natural, Editor, Test }
public readonly record struct ChaosAvailability(bool Available,string Reason);

// The conditions of the Chaos form, apart from the rest of the life cycle. The natural ones are not agreed yet, so the
// garden never starts it: set them in Natural() and nothing else has to change.
public static class ChaosEvolution
{
    public const float CocoonSeconds=9;
    public static bool NaturalAgreed=>false;
    public static ChaosAvailability Check(PetState pet,ChaosEvolutionSource source)
    {
        if(pet.InCocoon)return new(false,"Already in a cocoon.");
        if(pet.InChaosForm)return new(false,"Already in the Chaos form.");
        if(!pet.Grown)return new(false,"Only an adult can take the Chaos form.");
        return source==ChaosEvolutionSource.Natural ? Natural(pet) : new(true,"Available from the Tamagochi Editor and the checks.");
    }
    private static ChaosAvailability Natural(PetState pet)=>new(false,"The natural conditions are not agreed yet.");
}

using Godot;

namespace Mori;

internal sealed class TamagochiRising
{
    private Quaternion from;
    private Vector3 height;
    private float time;
    private bool fromCrawl;
    public bool Active { get; private set; }
    public void Begin(Node3D art) { if (Active) return; fromCrawl=ImportedTamagochi.IsCrawling(art); from=art.Quaternion; height=art.Position; time=0; Active=true; ImportedTamagochi.StandForAction(art); }
    public void Cancel() { Active=false; time=0; }
    public bool Step(Node3D art,float dt)
    {
        if (!Active) return false;
        time+=dt;
        using(var pose=ImportedTamagochi.Authorize(art,this,TamagochiPoseKind.Rise,()=>Active,"Getting up"))
            if(pose.Granted)ImportedTamagochi.StandUpPose(art,from,height,time/1.5f,fromCrawl);
        if (time<1.5f) return true;
        Active=false;
        ImportedTamagochi.FinishRise(art);
        ImportedTamagochi.PauseAfterAction(art);
        return true;
    }
}

internal sealed class TamagochiTouch
{
    private Node3D? currentArt;
    private float elapsed;
    private bool upset, celebrated, uneasy;
    public bool Active { get; private set; }
    public bool Held { get; set; }
    public void Begin(PetState pet,Node3D art,bool eating,string? character=null)
    {
        character??=GameContext.ActiveCharacter;
        uneasy=!eating && pet.WaryOf(character);
        elapsed=0; upset=eating; celebrated=false; Active=true;
        currentArt=art;
        ImportedTamagochi.ClearActionPause(art);
        if (eating)
        {
            pet.Upset(TamagochiUpset.MealInterrupted,character:character);
            art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetMealHappy(false);
            art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetHappy(false);
            art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.ReactUpset(8);
        }
        else if(uneasy)pet.Pet(character); // holds still, and that is all
        else { pet.Pet(character); art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.WaitForPetting(); }
    }
    public void Cancel()
    {
        Active=false; Held=false;
        if (GodotObject.IsInstanceValid(currentArt)) currentArt!.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetMealHappy(false);
        currentArt=null;
    }
    public bool Step(Node3D art,float dt)
    {
        if (!Active) return false;
        elapsed+=dt;
        if (!upset && !uneasy && elapsed>=2 && !celebrated)
        {
            celebrated=true;
            art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.Celebrate();
            art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetMealHappy(true);
        }
        if (elapsed>=5 || !Held && elapsed>=(upset ? .95f : uneasy ? 1.6f : 3.1f))
        {
            Active=false; Held=false;
            art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetMealHappy(false);
            ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
            ImportedTamagochi.PauseAfterAction(art);
            return true;
        }
        ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        if(uneasy){ImportedTamagochi.Express(art,this,TamagochiExpression.Annoyed,.3f,.4f);return true;}
        if(!upset && elapsed<2)ImportedTamagochi.Express(art,this,TamagochiExpression.Neutral);
        if (!upset && elapsed>=2) art.Rotation=new(0,0,Mathf.Sin(elapsed*8)*.035f);
        return true;
    }
}

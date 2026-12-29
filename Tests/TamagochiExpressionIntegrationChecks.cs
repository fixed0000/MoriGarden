using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class TamagochiExpressionIntegrationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var expected=new[]{TamagochiExpression.Neutral,TamagochiExpression.Happy,TamagochiExpression.Delighted,TamagochiExpression.Curious,TamagochiExpression.Sad,TamagochiExpression.Sad,TamagochiExpression.Annoyed,TamagochiExpression.Afraid,TamagochiExpression.Sleepy};
        foreach(var emotion in Enum.GetValues<TamagochiEmotion>())
            check(TamagochiExpressiveness.FromMood(new(0,.5f,emotion,.7f))==expected[(int)emotion],"Expression A: mood mapping "+emotion);
        TamagochiMoodSnapshot Mood(TamagochiEmotion e,float intensity=.7f)=>new(0,.5f,e,intensity);
        TamagochiExpressionDecision Eval(TamagochiPoseKind pose,TamagochiEmotion e,bool closed=false,bool squint=false,bool half=false,bool happy=false,
            TamagochiExpression? forced=null,TamagochiPoseKind owner=TamagochiPoseKind.Idle)=>TamagochiExpressionLayer.Evaluate(pose,closed,squint,half,happy,false,Mood(e),new(),forced,1,owner);
        check(Eval(TamagochiPoseKind.Idle,TamagochiEmotion.Happy).Expression==TamagochiExpression.Happy && Eval(TamagochiPoseKind.Idle,TamagochiEmotion.Happy).Source==TamagochiExpressionSource.Mood,"Expression B: Idle uses current mood");
        check(Eval(TamagochiPoseKind.Walk,TamagochiEmotion.Happy).Expression==TamagochiExpression.Happy,"Expression C: Walk uses same mood source");
        check(Eval(TamagochiPoseKind.Walk,TamagochiEmotion.Sad).Expression==TamagochiExpression.Sad,"Expression D: walking sadness survives movement");
        check(Eval(TamagochiPoseKind.Sleep,TamagochiEmotion.Happy,true,forced:TamagochiExpression.Delighted).Expression==TamagochiExpression.Sleepy,"Expression E: physical sleep closure wins over mood and forced joy");
        check(Eval(TamagochiPoseKind.Distress,TamagochiEmotion.Happy,squint:true).Expression==TamagochiExpression.Annoyed && Eval(TamagochiPoseKind.Water,TamagochiEmotion.Happy,squint:true).Expression==TamagochiExpression.Afraid,"Expression F: protective distress/water squint wins");
        check(Eval(TamagochiPoseKind.Walk,TamagochiEmotion.Sad,forced:TamagochiExpression.Happy).Source==TamagochiExpressionSource.Forced && Eval(TamagochiPoseKind.Walk,TamagochiEmotion.Sad).Expression==TamagochiExpression.Sad,"Expression G/L: free temporary request wins; after expiry uses current mood");
        check(Eval(TamagochiPoseKind.Thought,TamagochiEmotion.Happy,forced:TamagochiExpression.Delighted).Expression==TamagochiExpression.Focused &&
            Eval(TamagochiPoseKind.Grip,TamagochiEmotion.Sad,happy:true,forced:TamagochiExpression.Afraid).Expression==TamagochiExpression.Happy,"Expression: action pose and smile flag outrank unrelated free-pose lease");
        check(Eval(TamagochiPoseKind.Distress,TamagochiEmotion.Happy,forced:TamagochiExpression.Sad,owner:TamagochiPoseKind.Distress).Source==TamagochiExpressionSource.Action &&
            Eval(TamagochiPoseKind.Walk,TamagochiEmotion.Happy,forced:TamagochiExpression.Sad,owner:TamagochiPoseKind.Distress).Expression==TamagochiExpression.Happy,"Expression: action-owned face does not leak after pose ends");
        foreach(var pose in Enum.GetValues<TamagochiPoseKind>().Where(p=>!TamagochiExpressionLayer.IsFree(p) && p!=TamagochiPoseKind.Held))
            check(Eval(pose,TamagochiEmotion.Happy).ProtectedAnimation && Eval(pose,TamagochiEmotion.Happy).Source==TamagochiExpressionSource.Action,"Expression: protected "+pose+" suppresses automatic mood");
        foreach(var (expression,trait,strength) in new[]{(TamagochiExpression.Happy,"Energetic",.12f),(TamagochiExpression.Delighted,"Energetic",.12f),(TamagochiExpression.Curious,"Curious",.10f)})
        {
            var low=new TamagochiPersonality();var high=new TamagochiPersonality();typeof(TamagochiPersonality).GetProperty(trait)!.SetValue(low,-100);typeof(TamagochiPersonality).GetProperty(trait)!.SetValue(high,100);
            check(Math.Abs(TamagochiExpressiveness.PersonalityMultiplier(expression,low)-(1-strength))<.000001f && Math.Abs(TamagochiExpressiveness.PersonalityMultiplier(expression,high)-(1+strength))<.000001f &&
                TamagochiExpressiveness.VisualIntensity(.7f,expression,low)<TamagochiExpressiveness.VisualIntensity(.7f,expression,high),"Expression H/I: exact visual-only range "+expression);
        }
        check(new[]{.2f,.6f,1f}.Select(i=>TamagochiExpressiveness.VisualIntensity(i,TamagochiExpression.Happy,new())).SequenceEqual(new[]{.2f,.6f,1f}) && TamagochiExpressiveness.VisualIntensity(1,TamagochiExpression.Happy,new(){Energetic=100})==1,"Expression: real mood intensity is graded and clamped");
        var pet=new PetState{Personality=new(){Energetic=100,Curious=-100},PersonalitySchemaVersion=1};pet.EnsureStatistics();pet.Validate();
        var mood=pet.Mood.Snapshot;string original=JsonSerializer.Serialize(pet);
        for(int i=0;i<1000;i++)TamagochiExpressionLayer.Evaluate(TamagochiPoseKind.Walk,false,false,false,false,false,pet.Mood.Snapshot,pet.Personality);
        check(original==JsonSerializer.Serialize(pet) && mood==pet.Mood.Snapshot,"Expression J/K/P: 1000 reads preserve needs, all traits, exact mood and complete save data");
        var other=new TamagochiPersonality{Energetic=100,Curious=100};
        foreach(var property in typeof(TamagochiPersonality).GetProperties().Where(p=>p.Name is not ("Energetic" or "Curious")))property.SetValue(other,100);
        check(Enum.GetValues<TamagochiExpression>().All(e=>TamagochiExpressiveness.PersonalityMultiplier(e,other)==TamagochiExpressiveness.PersonalityMultiplier(e,new(){Energetic=100,Curious=100})),"Expression: other eleven traits add no visual effects");
        check(Enumerable.Range(0,100).All(_=>Eval(TamagochiPoseKind.Walk,TamagochiEmotion.Happy).Expression==TamagochiExpression.Happy),"Expression M: unchanged walking mood never alternates Happy/Neutral");
        check(Eval(TamagochiPoseKind.Held,TamagochiEmotion.Happy).Expression==TamagochiExpression.Happy && Eval(TamagochiPoseKind.Held,TamagochiEmotion.Happy).ProtectedAnimation,
            "Held: physical pose stays protected while current mood supplies the face");
        check(Eval(TamagochiPoseKind.Held,TamagochiEmotion.Neutral).Expression==TamagochiExpression.Neutral,"Held: no automatic Focused or annoyed face");
        check(Eval(TamagochiPoseKind.Held,TamagochiEmotion.Afraid).Expression==TamagochiExpression.Afraid && Eval(TamagochiPoseKind.Held,TamagochiEmotion.Frustrated).Expression==TamagochiExpression.Annoyed,
            "Held: accepted fright and discomfort still reach the expression layer");
        var comfort=TamagochiExpressionLayer.Evaluate(TamagochiPoseKind.Held,false,false,false,false,true,Mood(TamagochiEmotion.Neutral),new(),moodFromReaction:false,
            heldComfort:TamagochiExpression.Happy,heldComfortIntensity:.7f);
        check(comfort.Expression==TamagochiExpression.Happy && comfort.ProtectedAnimation,"Held: stable relationship comfort survives neutral background mood");
        check(TamagochiExpressionLayer.Evaluate(TamagochiPoseKind.Held,false,false,false,false,true,Mood(TamagochiEmotion.Sleepy),new(),moodFromReaction:false,
            heldComfort:TamagochiExpression.Happy,heldComfortIntensity:.7f).Expression==TamagochiExpression.Sleepy,"Held: current tiredness remains visible during a long hold");
        check(Eval(TamagochiPoseKind.Held,TamagochiEmotion.Happy,forced:TamagochiExpression.Annoyed,owner:TamagochiPoseKind.Interaction).Expression==TamagochiExpression.Happy,
            "Held: unrelated previous interaction face cannot leak into pickup");
        var calm=new PetState{Joy=50,Personality=new()};var friendly=new PetState{Joy=60,Bond=25,Personality=new()};friendly.CharacterRelationships[GameContext.ActiveCharacter]=70;
        var reluctant=new PetState{Joy=50,Personality=new(){Solitude=100,Kindness=-100,Charm=-100}};reluctant.CharacterRelationships[GameContext.ActiveCharacter]=-90;
        check(TamagochiExpressiveness.HeldReaction(calm).Face==TamagochiExpression.Neutral && TamagochiExpressiveness.HeldReaction(friendly).Face==TamagochiExpression.Happy &&
            TamagochiExpressiveness.HeldReaction(reluctant).Face==TamagochiExpression.Annoyed,"Held: calm, trusting and reluctant Tamagochi have different deterministic comfort");
        friendly.EnsureStatistics();friendly.Validate();string heldSave=JsonSerializer.Serialize(friendly);
        for(int i=0;i<1000;i++)TamagochiExpressiveness.HeldReaction(friendly);
        check(heldSave==JsonSerializer.Serialize(friendly),"Held: comfort reads do not change needs, traits, relationships or save data");
        Rules(check);
        // Blink clocks, exact rendered weights, real editor rebind and save/load are
        // additionally exercised on three actual ImportedTamagochi in the native check.
    }
    // G.5A: a displeased face needs a concrete reason; everything ordinary keeps the ordinary open eyes.
    private static void Rules(Action<bool,string> check)
    {
        TamagochiExpressionDecision Face(TamagochiPoseKind pose,PetState s,bool half=false,bool shown=true,bool held=false)=>TamagochiExpressionLayer.Evaluate(pose,false,false,half,false,held,
            s.Mood.Snapshot,s.Personality,moodFromReaction:s.Mood.DecidingReaction!=null,heldComfort:TamagochiExpressiveness.HeldReaction(s).Face,heldComfortIntensity:TamagochiExpressiveness.HeldReaction(s).Intensity,
            angry:s.Mood.Angry,backgroundShown:shown,reactionStrength:TamagochiExpressiveness.ReactionStrength(s.Mood.DecidingReaction,s.Mood.Now));
        static bool Cross(TamagochiExpression e)=>e is TamagochiExpression.Annoyed or TamagochiExpression.Angry;
        PetState Pet(TamagochiPersonality p)=>new(){Fullness=70,Energy=70,Fun=60,Joy=55,SocialNeed=40,PersonalitySchemaVersion=1,Personality=p};
        var characters=new TamagochiPersonality[]{new(),new(){Kindness=-100,Charm=-100,Carefree=-100,Solitude=100},new(){Energetic=100},new(){Curious=100},new(){Naive=100}};
        check(characters.All(p=>Enum.GetValues<TamagochiPoseKind>().All(pose=>!Cross(Face(pose,Pet(p),held:pose==TamagochiPoseKind.Held).Expression))),"Faces: a healthy Tamagochi of any character has no displeased face in any pose");
        check(new[]{TamagochiPoseKind.Idle,TamagochiPoseKind.Walk,TamagochiPoseKind.Crawl,TamagochiPoseKind.Rest,TamagochiPoseKind.Rise,TamagochiPoseKind.Interaction,TamagochiPoseKind.Grip,TamagochiPoseKind.Held}.All(pose=>
            Face(pose,Pet(new()),held:pose==TamagochiPoseKind.Held) is {Expression:TamagochiExpression.Neutral}),"Faces: idle, walking, waiting, doing something and being carried keep the ordinary face");
        check(Face(TamagochiPoseKind.Thought,Pet(new())).Expression==TamagochiExpression.Focused,"Faces: thinking is concentration");
        check(TamagochiExpressiveness.HeldReaction(Pet(characters[1])).Face==TamagochiExpression.Neutral,"Faces: an unfriendly character alone is no reason to frown in the arms");
        // Every slow meter: shown as an episode, then the ordinary face, again and again.
        foreach(var (name,spoil,face) in new (string,Action<PetState>,TamagochiExpression)[]{("low joy",s=>s.Joy=0,TamagochiExpression.Sad),("lonely",s=>s.SocialNeed=100,TamagochiExpression.Sad),("tired",s=>s.Energy=20,TamagochiExpression.Sleepy),("hungry",s=>s.Fullness=5,TamagochiExpression.Annoyed)})
        {
            var s=Pet(new());spoil(s);var rhythm=new TamagochiBackgroundMoodRhythm();int shown=0,first=-1;float longest=0,run=0;const int seconds=1200;
            for(int t=0;t<seconds*10;t++)
            {
                bool show=rhythm.Shown(TamagochiExpressiveness.FromMood(s.Mood.Snapshot),t*.1,s.Personality,s.Energy);
                var d=Face(TamagochiPoseKind.Walk,s,shown:show);
                if(d.Expression==face){shown++;if(first<0)first=t;run+=.1f;longest=Math.Max(longest,run);}else{run=0;if(d.Expression!=TamagochiExpression.Neutral)shown=int.MinValue/2;}
            }
            float share=shown/(seconds*10f);
            check(first==0 && share is >.05f and <.40f && longest<15,$"Faces: {name} is shown at once and in episodes only ({share:P0} of the time, up to {longest:0.0} s)");
        }
        var kindly=TamagochiBackgroundMoodRhythm.Timing(TamagochiExpression.Annoyed,new(){Kindness=100,Carefree=100},50);var irritable=TamagochiBackgroundMoodRhythm.Timing(TamagochiExpression.Annoyed,new(){Kindness=-100,Carefree=-100},50);
        check(irritable.Pause<kindly.Pause && irritable.Pause>irritable.Show*3,"Faces: an irritable Tamagochi shows a real discomfort more often, but still not most of the time");
        var flicker=new TamagochiBackgroundMoodRhythm();int starts=0;bool was=false;
        for(int t=0;t<600;t++){bool on=t%2==0 && flicker.Shown(TamagochiExpression.Sad,t*.1,null,50);if(on && !was && t>80)starts++;was=on || t%2==1 && was;}
        check(starts<=2,"Faces: a meter trembling at its threshold does not restart the episode");
        // A real offence: shown at once, fades with its own time and leaves nothing behind.
        var hurt=Pet(new());hurt.ObserveEvent(TamagochiStateEvent.UnpleasantContact,"test","1");
        check(Face(TamagochiPoseKind.Walk,hurt) is {Expression:TamagochiExpression.Annoyed,Source:TamagochiExpressionSource.Mood},"Faces: an unpleasant contact makes the Tamagochi frown");
        hurt.ObserveEvent(TamagochiStateEvent.WakeDisturbed,"test","2");
        check(Face(TamagochiPoseKind.Walk,hurt).Expression==TamagochiExpression.Angry && Face(TamagochiPoseKind.Held,hurt,held:true).Expression==TamagochiExpression.Angry,"Faces: two offences at once are anger, on the ground and in the arms");
        for(int i=0;i<100;i++)hurt.Mood.Advance(.1f,false);
        float strong=Face(TamagochiPoseKind.Walk,hurt).VisualIntensity;check(Face(TamagochiPoseKind.Walk,hurt).Expression==TamagochiExpression.Annoyed,"Faces: anger calms down to irritation when one offence is over");
        for(int i=0;i<450;i++)hurt.Mood.Advance(.1f,false);
        check(Face(TamagochiPoseKind.Walk,hurt).VisualIntensity is var weak && weak>0 && weak<strong*.6f,"Faces: a long upset fades instead of ending at full strength");
        for(int i=0;i<60;i++)hurt.Mood.Advance(.1f,false);
        check(Face(TamagochiPoseKind.Walk,hurt).Expression==TamagochiExpression.Neutral,"Faces: when the reaction is over the ordinary face returns");
        check(TamagochiExpressionLayer.Evaluate(TamagochiPoseKind.Distress,false,false,true,false,false,null,null,angry:true).Expression==TamagochiExpression.Angry &&
            TamagochiExpressionLayer.Evaluate(TamagochiPoseKind.Idle,false,false,true,false,false,null,null).Expression==TamagochiExpression.Annoyed,"Faces: scolding is anger, the upset orb is irritation");
        check(Enum.GetValues<SportFace>().All(f=>!Cross(TamagochiExpressionLayer.Sport(f).Expression)) && TamagochiExpressionLayer.Sport(SportFace.Focused).Expression==TamagochiExpression.Focused &&
            TamagochiExpressionLayer.Sport(SportFace.Neutral).Expression==TamagochiExpression.Neutral && Enum.GetValues<SportFace>().All(f=>TamagochiExpressionLayer.Sport(f).SuppressionReason.Length>0),"Faces: sport uses the same faces with a reason, none of them displeased");
    }
}

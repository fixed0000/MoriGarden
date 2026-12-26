using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class ChaoExpressionIntegrationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var expected=new[]{ChaoExpression.Neutral,ChaoExpression.Happy,ChaoExpression.Delighted,ChaoExpression.Curious,ChaoExpression.Sad,ChaoExpression.Sad,ChaoExpression.Annoyed,ChaoExpression.Afraid,ChaoExpression.Sleepy};
        foreach(var emotion in Enum.GetValues<ChaoEmotion>())
            check(ChaoExpressiveness.FromMood(new(0,.5f,emotion,.7f))==expected[(int)emotion],"Expression A: mood mapping "+emotion);
        ChaoMoodSnapshot Mood(ChaoEmotion e,float intensity=.7f)=>new(0,.5f,e,intensity);
        ChaoExpressionDecision Eval(ChaoPoseKind pose,ChaoEmotion e,bool closed=false,bool squint=false,bool half=false,bool happy=false,
            ChaoExpression? forced=null,ChaoPoseKind owner=ChaoPoseKind.Idle)=>ChaoExpressionLayer.Evaluate(pose,closed,squint,half,happy,false,Mood(e),new(),forced,1,owner);
        check(Eval(ChaoPoseKind.Idle,ChaoEmotion.Happy).Expression==ChaoExpression.Happy && Eval(ChaoPoseKind.Idle,ChaoEmotion.Happy).Source==ChaoExpressionSource.Mood,"Expression B: Idle uses current mood");
        check(Eval(ChaoPoseKind.Walk,ChaoEmotion.Happy).Expression==ChaoExpression.Happy,"Expression C: Walk uses same mood source");
        check(Eval(ChaoPoseKind.Walk,ChaoEmotion.Sad).Expression==ChaoExpression.Sad,"Expression D: walking sadness survives movement");
        check(Eval(ChaoPoseKind.Sleep,ChaoEmotion.Happy,true,forced:ChaoExpression.Delighted).Expression==ChaoExpression.Sleepy,"Expression E: physical sleep closure wins over mood and forced joy");
        check(Eval(ChaoPoseKind.Distress,ChaoEmotion.Happy,squint:true).Expression==ChaoExpression.Annoyed && Eval(ChaoPoseKind.Water,ChaoEmotion.Happy,squint:true).Expression==ChaoExpression.Afraid,"Expression F: protective distress/water squint wins");
        check(Eval(ChaoPoseKind.Walk,ChaoEmotion.Sad,forced:ChaoExpression.Happy).Source==ChaoExpressionSource.Forced && Eval(ChaoPoseKind.Walk,ChaoEmotion.Sad).Expression==ChaoExpression.Sad,"Expression G/L: free temporary request wins; after expiry uses current mood");
        check(Eval(ChaoPoseKind.Thought,ChaoEmotion.Happy,forced:ChaoExpression.Delighted).Expression==ChaoExpression.Focused &&
            Eval(ChaoPoseKind.Grip,ChaoEmotion.Sad,happy:true,forced:ChaoExpression.Afraid).Expression==ChaoExpression.Happy,"Expression: action pose and smile flag outrank unrelated free-pose lease");
        check(Eval(ChaoPoseKind.Distress,ChaoEmotion.Happy,forced:ChaoExpression.Sad,owner:ChaoPoseKind.Distress).Source==ChaoExpressionSource.Action &&
            Eval(ChaoPoseKind.Walk,ChaoEmotion.Happy,forced:ChaoExpression.Sad,owner:ChaoPoseKind.Distress).Expression==ChaoExpression.Happy,"Expression: action-owned face does not leak after pose ends");
        foreach(var pose in Enum.GetValues<ChaoPoseKind>().Where(p=>!ChaoExpressionLayer.IsFree(p) && p!=ChaoPoseKind.Held))
            check(Eval(pose,ChaoEmotion.Happy).ProtectedAnimation && Eval(pose,ChaoEmotion.Happy).Source==ChaoExpressionSource.Action,"Expression: protected "+pose+" suppresses automatic mood");
        foreach(var (expression,trait,strength) in new[]{(ChaoExpression.Happy,"Energetic",.12f),(ChaoExpression.Delighted,"Energetic",.12f),(ChaoExpression.Curious,"Curious",.10f)})
        {
            var low=new ChaoPersonality();var high=new ChaoPersonality();typeof(ChaoPersonality).GetProperty(trait)!.SetValue(low,-100);typeof(ChaoPersonality).GetProperty(trait)!.SetValue(high,100);
            check(Math.Abs(ChaoExpressiveness.PersonalityMultiplier(expression,low)-(1-strength))<.000001f && Math.Abs(ChaoExpressiveness.PersonalityMultiplier(expression,high)-(1+strength))<.000001f &&
                ChaoExpressiveness.VisualIntensity(.7f,expression,low)<ChaoExpressiveness.VisualIntensity(.7f,expression,high),"Expression H/I: exact visual-only range "+expression);
        }
        check(new[]{.2f,.6f,1f}.Select(i=>ChaoExpressiveness.VisualIntensity(i,ChaoExpression.Happy,new())).SequenceEqual(new[]{.2f,.6f,1f}) && ChaoExpressiveness.VisualIntensity(1,ChaoExpression.Happy,new(){Energetic=100})==1,"Expression: real mood intensity is graded and clamped");
        var pet=new PetState{Personality=new(){Energetic=100,Curious=-100},PersonalitySchemaVersion=1};pet.EnsureStatistics();pet.Validate();
        var mood=pet.Mood.Snapshot;string original=JsonSerializer.Serialize(pet);
        for(int i=0;i<1000;i++)ChaoExpressionLayer.Evaluate(ChaoPoseKind.Walk,false,false,false,false,false,pet.Mood.Snapshot,pet.Personality);
        check(original==JsonSerializer.Serialize(pet) && mood==pet.Mood.Snapshot,"Expression J/K/P: 1000 reads preserve needs, all traits, exact mood and complete save data");
        var other=new ChaoPersonality{Energetic=100,Curious=100};
        foreach(var property in typeof(ChaoPersonality).GetProperties().Where(p=>p.Name is not ("Energetic" or "Curious")))property.SetValue(other,100);
        check(Enum.GetValues<ChaoExpression>().All(e=>ChaoExpressiveness.PersonalityMultiplier(e,other)==ChaoExpressiveness.PersonalityMultiplier(e,new(){Energetic=100,Curious=100})),"Expression: other eleven traits add no visual effects");
        check(Enumerable.Range(0,100).All(_=>Eval(ChaoPoseKind.Walk,ChaoEmotion.Happy).Expression==ChaoExpression.Happy),"Expression M: unchanged walking mood never alternates Happy/Neutral");
        check(Eval(ChaoPoseKind.Held,ChaoEmotion.Happy).Expression==ChaoExpression.Happy && Eval(ChaoPoseKind.Held,ChaoEmotion.Happy).ProtectedAnimation,
            "Held: physical pose stays protected while current mood supplies the face");
        check(Eval(ChaoPoseKind.Held,ChaoEmotion.Neutral).Expression==ChaoExpression.Neutral,"Held: no automatic Focused or annoyed face");
        check(Eval(ChaoPoseKind.Held,ChaoEmotion.Afraid).Expression==ChaoExpression.Afraid && Eval(ChaoPoseKind.Held,ChaoEmotion.Frustrated).Expression==ChaoExpression.Annoyed,
            "Held: accepted fright and discomfort still reach the expression layer");
        var comfort=ChaoExpressionLayer.Evaluate(ChaoPoseKind.Held,false,false,false,false,true,Mood(ChaoEmotion.Neutral),new(),moodFromReaction:false,
            heldComfort:ChaoExpression.Happy,heldComfortIntensity:.7f);
        check(comfort.Expression==ChaoExpression.Happy && comfort.ProtectedAnimation,"Held: stable relationship comfort survives neutral background mood");
        check(ChaoExpressionLayer.Evaluate(ChaoPoseKind.Held,false,false,false,false,true,Mood(ChaoEmotion.Sleepy),new(),moodFromReaction:false,
            heldComfort:ChaoExpression.Happy,heldComfortIntensity:.7f).Expression==ChaoExpression.Sleepy,"Held: current tiredness remains visible during a long hold");
        check(Eval(ChaoPoseKind.Held,ChaoEmotion.Happy,forced:ChaoExpression.Annoyed,owner:ChaoPoseKind.Interaction).Expression==ChaoExpression.Happy,
            "Held: unrelated previous interaction face cannot leak into pickup");
        var calm=new PetState{Joy=50,Personality=new()};var friendly=new PetState{Joy=60,Bond=25,Personality=new()};friendly.CharacterRelationships[PetState.CurrentHero]=70;
        var reluctant=new PetState{Joy=50,Personality=new(){Solitude=100,Kindness=-100,Charm=-100}};reluctant.CharacterRelationships[PetState.CurrentHero]=-90;
        check(ChaoExpressiveness.HeldReaction(calm).Face==ChaoExpression.Neutral && ChaoExpressiveness.HeldReaction(friendly).Face==ChaoExpression.Happy &&
            ChaoExpressiveness.HeldReaction(reluctant).Face==ChaoExpression.Annoyed,"Held: calm, trusting and reluctant Chao have different deterministic comfort");
        friendly.EnsureStatistics();friendly.Validate();string heldSave=JsonSerializer.Serialize(friendly);
        for(int i=0;i<1000;i++)ChaoExpressiveness.HeldReaction(friendly);
        check(heldSave==JsonSerializer.Serialize(friendly),"Held: comfort reads do not change needs, traits, relationships or save data");
        Rules(check);
        // Blink clocks, exact rendered weights, real editor rebind and save/load are
        // additionally exercised on three actual ImportedChao in the native check.
    }
    // G.5A: a displeased face needs a concrete reason; everything ordinary keeps the ordinary open eyes.
    private static void Rules(Action<bool,string> check)
    {
        ChaoExpressionDecision Face(ChaoPoseKind pose,PetState s,bool half=false,bool shown=true,bool held=false)=>ChaoExpressionLayer.Evaluate(pose,false,false,half,false,held,
            s.Mood.Snapshot,s.Personality,moodFromReaction:s.Mood.DecidingReaction!=null,heldComfort:ChaoExpressiveness.HeldReaction(s).Face,heldComfortIntensity:ChaoExpressiveness.HeldReaction(s).Intensity,
            angry:s.Mood.Angry,backgroundShown:shown,reactionStrength:ChaoExpressiveness.ReactionStrength(s.Mood.DecidingReaction,s.Mood.Now));
        static bool Cross(ChaoExpression e)=>e is ChaoExpression.Annoyed or ChaoExpression.Angry;
        PetState Pet(ChaoPersonality p)=>new(){Fullness=70,Energy=70,Fun=60,Joy=55,SocialNeed=40,PersonalitySchemaVersion=1,Personality=p};
        var characters=new ChaoPersonality[]{new(),new(){Kindness=-100,Charm=-100,Carefree=-100,Solitude=100},new(){Energetic=100},new(){Curious=100},new(){Naive=100}};
        check(characters.All(p=>Enum.GetValues<ChaoPoseKind>().All(pose=>!Cross(Face(pose,Pet(p),held:pose==ChaoPoseKind.Held).Expression))),"Faces: a healthy Chao of any character has no displeased face in any pose");
        check(new[]{ChaoPoseKind.Idle,ChaoPoseKind.Walk,ChaoPoseKind.Crawl,ChaoPoseKind.Rest,ChaoPoseKind.Rise,ChaoPoseKind.Interaction,ChaoPoseKind.Grip,ChaoPoseKind.Held}.All(pose=>
            Face(pose,Pet(new()),held:pose==ChaoPoseKind.Held) is {Expression:ChaoExpression.Neutral}),"Faces: idle, walking, waiting, doing something and being carried keep the ordinary face");
        check(Face(ChaoPoseKind.Thought,Pet(new())).Expression==ChaoExpression.Focused,"Faces: thinking is concentration");
        check(ChaoExpressiveness.HeldReaction(Pet(characters[1])).Face==ChaoExpression.Neutral,"Faces: an unfriendly character alone is no reason to frown in the arms");
        // Every slow meter: shown as an episode, then the ordinary face, again and again.
        foreach(var (name,spoil,face) in new (string,Action<PetState>,ChaoExpression)[]{("low joy",s=>s.Joy=0,ChaoExpression.Sad),("lonely",s=>s.SocialNeed=100,ChaoExpression.Sad),("tired",s=>s.Energy=20,ChaoExpression.Sleepy),("hungry",s=>s.Fullness=5,ChaoExpression.Annoyed)})
        {
            var s=Pet(new());spoil(s);var rhythm=new ChaoBackgroundMoodRhythm();int shown=0,first=-1;float longest=0,run=0;const int seconds=1200;
            for(int t=0;t<seconds*10;t++)
            {
                bool show=rhythm.Shown(ChaoExpressiveness.FromMood(s.Mood.Snapshot),t*.1,s.Personality,s.Energy);
                var d=Face(ChaoPoseKind.Walk,s,shown:show);
                if(d.Expression==face){shown++;if(first<0)first=t;run+=.1f;longest=Math.Max(longest,run);}else{run=0;if(d.Expression!=ChaoExpression.Neutral)shown=int.MinValue/2;}
            }
            float share=shown/(seconds*10f);
            check(first==0 && share is >.05f and <.40f && longest<15,$"Faces: {name} is shown at once and in episodes only ({share:P0} of the time, up to {longest:0.0} s)");
        }
        var kindly=ChaoBackgroundMoodRhythm.Timing(ChaoExpression.Annoyed,new(){Kindness=100,Carefree=100},50);var irritable=ChaoBackgroundMoodRhythm.Timing(ChaoExpression.Annoyed,new(){Kindness=-100,Carefree=-100},50);
        check(irritable.Pause<kindly.Pause && irritable.Pause>irritable.Show*3,"Faces: an irritable Chao shows a real discomfort more often, but still not most of the time");
        var flicker=new ChaoBackgroundMoodRhythm();int starts=0;bool was=false;
        for(int t=0;t<600;t++){bool on=t%2==0 && flicker.Shown(ChaoExpression.Sad,t*.1,null,50);if(on && !was && t>80)starts++;was=on || t%2==1 && was;}
        check(starts<=2,"Faces: a meter trembling at its threshold does not restart the episode");
        // A real offence: shown at once, fades with its own time and leaves nothing behind.
        var hurt=Pet(new());hurt.ObserveEvent(ChaoStateEvent.UnpleasantContact,"test","1");
        check(Face(ChaoPoseKind.Walk,hurt) is {Expression:ChaoExpression.Annoyed,Source:ChaoExpressionSource.Mood},"Faces: an unpleasant contact makes the Chao frown");
        hurt.ObserveEvent(ChaoStateEvent.WakeDisturbed,"test","2");
        check(Face(ChaoPoseKind.Walk,hurt).Expression==ChaoExpression.Angry && Face(ChaoPoseKind.Held,hurt,held:true).Expression==ChaoExpression.Angry,"Faces: two offences at once are anger, on the ground and in the arms");
        for(int i=0;i<100;i++)hurt.Mood.Advance(.1f,false);
        float strong=Face(ChaoPoseKind.Walk,hurt).VisualIntensity;check(Face(ChaoPoseKind.Walk,hurt).Expression==ChaoExpression.Annoyed,"Faces: anger calms down to irritation when one offence is over");
        for(int i=0;i<450;i++)hurt.Mood.Advance(.1f,false);
        check(Face(ChaoPoseKind.Walk,hurt).VisualIntensity is var weak && weak>0 && weak<strong*.6f,"Faces: a long upset fades instead of ending at full strength");
        for(int i=0;i<60;i++)hurt.Mood.Advance(.1f,false);
        check(Face(ChaoPoseKind.Walk,hurt).Expression==ChaoExpression.Neutral,"Faces: when the reaction is over the ordinary face returns");
        check(ChaoExpressionLayer.Evaluate(ChaoPoseKind.Distress,false,false,true,false,false,null,null,angry:true).Expression==ChaoExpression.Angry &&
            ChaoExpressionLayer.Evaluate(ChaoPoseKind.Idle,false,false,true,false,false,null,null).Expression==ChaoExpression.Annoyed,"Faces: scolding is anger, the upset orb is irritation");
        check(Enum.GetValues<SportFace>().All(f=>!Cross(ChaoExpressionLayer.Sport(f).Expression)) && ChaoExpressionLayer.Sport(SportFace.Focused).Expression==ChaoExpression.Focused &&
            ChaoExpressionLayer.Sport(SportFace.Neutral).Expression==ChaoExpression.Neutral && Enum.GetValues<SportFace>().All(f=>ChaoExpressionLayer.Sport(f).SuppressionReason.Length>0),"Faces: sport uses the same faces with a reason, none of them displeased");
    }
}

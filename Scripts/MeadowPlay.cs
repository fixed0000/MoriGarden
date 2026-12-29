using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Something a Pet gives itself to for a while on a walk, outside the studies of finds: a chase, a dance in the rain,
// shelter under a tree. Each takes the ordinary action slot of the companion and gives way to everything important.
internal abstract class MeadowPlay
{
    internal enum Stage { Notice,Run,Leap,Hold,Miss,Watch, LookUp,Dance,Seek,Shelter,Dry,Rainbow,Fright, Hide,Hidden,PeekOut,Creep,Found,Proud,Tell, Ride,Smell,Brace, Search,Carry,Offer,Tease }
    internal sealed class Runner(ExpeditionCompanion pet)
    {
        internal ExpeditionCompanion Pet { get; }=pet;
        internal TamagochiAction? Action;
        internal Stage Stage;
        internal float Time,Look;
        internal bool Dropped,Lucky;
        internal Vector3 Spot;
        internal int Turn;
    }
    protected readonly Node3D world;
    protected readonly ExpeditionNavigation nav;
    protected readonly IReadOnlyList<ExpeditionCompanion> team;
    protected readonly DiscoverySystem finds;
    protected readonly List<Runner> runners=new();
    protected readonly Random random;
    protected Vector3 centre;
    protected float room=6.5f;
    internal bool Enabled { get; set; }=true;
    internal IReadOnlyList<Runner> Runners=>runners;
    protected MeadowPlay(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed)
    { this.world=world;this.nav=nav;this.team=team;this.finds=finds;random=new(seed); }

    protected bool Free(ExpeditionCompanion pet,float energy=32)=>!pet.Busy && !pet.FollowingOrder && pet.ReadyForDiscovery && pet.Pet.State.CanAct && pet.Pet.State.Energy>energy && !finds.HasSession(pet) &&
        pet.Partner==null && !TamagochiDecisionEngine.CriticalNeed(pet.Pet.State) && ExpeditionCompanion.Flat(pet.Body.Position,centre)<room+2;
    protected Runner Begin(ExpeditionCompanion pet,string doing,string action,string target,string available,string why)
    {
        var runner=new Runner(pet);pet.Partner=null;pet.Play=doing;
        pet.Pet.State.ExpeditionDecision=new("Expedition / Play",new(new(action,target,TamagochiFeasibility.Routine,available,24),why),Array.Empty<TamagochiOptionScore>());
        pet.SetIntent(ExpeditionIntent.Explore,pet.Body.Position,40,owner:GetType().Name,cancel:(outcome,reason)=>{Drop(runner);pet.EndAction(runner.Action,outcome,reason);});
        runner.Action=pet.Action;runners.Add(runner);return runner;
    }
    protected virtual void Dropped(Runner runner){}
    protected void Drop(Runner runner)
    {
        if(runner.Dropped)return;runner.Dropped=true;runner.Pet.Play=null;
        ImportedTamagochi.EndFindPose(runner.Pet.Art,runner);ImportedTamagochi.ReleaseAttention(runner.Pet.Art,Owner(runner));Idea(runner,null);
        Dropped(runner);
    }
    protected void Finish(Runner runner,string result,float pause=2)
    {
        var pet=runner.Pet;Drop(runner);pet.EndAction(runner.Action,TamagochiActionOutcome.Success,result);
        pet.SetIntent(ExpeditionIntent.Observe,pet.Body.Position,pause);
    }
    // Something else owns the Pet now, it is tired, or the player has gone on.
    protected bool Broken(Runner runner,float reach,string why)
    {
        var pet=runner.Pet;var state=pet.Pet.State;
        if(pet.Lifecycle.Owns(runner.Action) && !pet.Held && !pet.InFlight && !pet.Crossing && state.CanAct && state.Energy>=15 && ExpeditionCompanion.Flat(pet.Body.Position,centre)<=reach)return false;
        Abandon(runner,why);return true;
    }
    protected void Abandon(Runner runner,string why)
    {
        var pet=runner.Pet;bool own=pet.Lifecycle.Owns(runner.Action);Drop(runner);
        if(!own)return;
        pet.EndAction(runner.Action,TamagochiActionOutcome.Cancelled,why);if(!pet.Held && !pet.InFlight)pet.SetIntent(ExpeditionIntent.Observe,pet.Body.Position,1);
    }
    internal virtual void End()
    {
        foreach(var runner in runners.ToArray())Drop(runner);
        runners.Clear();
    }
    protected TamagochiAttentionOwner Owner(Runner runner)=>runner.Action is {} action ? new(GetType().Name,action.Id) : TamagochiAttentionOwner.Runtime(GetType().Name);
    protected void Idea(Runner runner,string? sign,bool happy=false)=>runner.Pet.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(Owner(runner),sign,happy,sign==null ? null : runner.Action);
    protected static void Enter(Runner runner,Stage stage,bool stays=true)
    { runner.Stage=stage;runner.Time=0;ImportedTamagochi.EndFindPose(runner.Pet.Art,runner);if(stays)runner.Pet.UpdateGoal(runner.Pet.Body.Position); }
    protected void Show(Runner runner,TamagochiFindGesture gesture,float time,float seconds,float dt)
    {
        ImportedTamagochi.ReleaseAttention(runner.Pet.Art,Owner(runner));ImportedTamagochi.FindPose(runner.Pet.Art,runner,gesture,time,seconds,runner.Action);
        if(ImportedTamagochi.FindSound(gesture,time-dt,time) is {} cue)TamagochiSounds.Play(runner.Pet.Art,cue);
    }
    protected string EventId(string what,ExpeditionCompanion pet)=>what+"-"+pet.Pet.Id+"-"+finds.Now.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
}

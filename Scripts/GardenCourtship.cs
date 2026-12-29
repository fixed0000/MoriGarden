using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// G.2A: what the courtship executor did with a Tamagochi this frame.
internal enum CourtshipStep { Inactive, Waiting, Courting, Ended }

// The courtship lifecycle (G.2A). One scale, PetState.CourtshipReadiness: it accumulates (TamagochiPhysiology)
// until 100; when the Tamagochi is free it sits down and the flowers appear (PetState.CourtshipBlooming);
// from then on the same scale decays to 0 over TamagochiPhysiology.BloomSeconds of game time, alone, held
// or elsewhere. Waiting among the flowers is the partner search: the player sets a second blooming
// Tamagochi down next to it and the pair courts. The pickup suspends the flowers and the pair (each keeps
// its remainder); the set-down resumes them from the remainder. At 0 the period ends without an egg.
internal sealed class GardenCourtship
{
    private sealed class Bloom(CharacterBody3D actor,Node3D art,PetState pet,string color,Node3D flowers)
    {
        public readonly CharacterBody3D Actor=actor;
        public readonly Node3D Art=art;
        // The editor or a model refresh may replace the Tamagochi's PetState: Step rebinds it every frame.
        public PetState Pet=pet;
        public readonly string Color=color;
        public readonly Node3D Flowers=flowers;
        public float Age;
    }
    private sealed record Pair(Bloom First,Bloom Second,Vector3 Origin,Vector3 Axis,Vector3 SecondStart)
    {
        public float Time;
        public bool Laid;
    }

    // The owner's current PetState of a body (the editor or a model refresh may replace it).
    internal Func<CharacterBody3D,PetState?>? States { get; set; }
    private readonly Dictionary<CharacterBody3D,Bloom> blooms=new();
    private readonly Dictionary<CharacterBody3D,float> placed=new();
    private Pair? pair;

    // Diagnostics (Tamagochi Editor, checks).
    internal int BloomsStarted { get; private set; }
    internal int BloomsResumed { get; private set; }
    internal int BloomsExpired { get; private set; }
    internal int Suspensions { get; private set; }
    internal int PairsStarted { get; private set; }
    internal int PairsCancelled { get; private set; }
    internal int EggsLaid { get; private set; }
    internal int Yields { get; private set; }
    internal string LastEvent { get; private set; }="";

    public bool IsPaired(CharacterBody3D actor) => pair!=null && (pair.First.Actor==actor || pair.Second.Actor==actor);
    public bool IsBlooming(CharacterBody3D actor) => blooms.ContainsKey(actor);
    public int ActiveBlooms=>blooms.Count;
    public bool HasPair=>pair!=null;
    public void PutDown(CharacterBody3D actor) => placed[actor]=1.5f;
    // The lifecycle phase of one Tamagochi (the pet's own phase when the garden does not show its flowers).
    public string Phase(CharacterBody3D actor,PetState pet)=>
        IsPaired(actor) ? "Courting" : IsBlooming(actor) ? "Waiting for partner" :
        pet.CourtshipBlooming ? "Suspended" : pet.CourtshipPhase;

    // The flowers and the pair of this Tamagochi end now (pickup, cocoon, a frame that cannot keep it
    // sitting). The readiness is not touched: a blooming Tamagochi keeps its remainder and its countdown.
    public void Suspend(CharacterBody3D actor)
    {
        if (pair!=null && (pair.First.Actor==actor || pair.Second.Actor==actor)) EndPair(pair.Laid ? "pair finished" : "pair interrupted");
        if (blooms.Remove(actor,out var bloom))
        {
            if (GodotObject.IsInstanceValid(bloom.Art)) ImportedTamagochi.SetHappy(bloom.Art,false);
            if (GodotObject.IsInstanceValid(bloom.Flowers)) bloom.Flowers.QueueFree();
            Suspensions++;
        }
        placed.Remove(actor);
    }

    public void Clear()
    {
        foreach (var bloom in blooms.Values)
        {
            if (GodotObject.IsInstanceValid(bloom.Art)) ImportedTamagochi.SetHappy(bloom.Art,false);
            if (GodotObject.IsInstanceValid(bloom.Flowers)) bloom.Flowers.QueueFree();
        }
        blooms.Clear();
        placed.Clear();
        pair=null;
    }

    // Compatibility for checks: sit without a body check or yield (true: the Tamagochi sits this frame).
    public bool Sit(CharacterBody3D actor,Node3D art,PetState pet,string color,Node3D world,float dt)=>
        Step(actor,art,pet,color,world,dt) is CourtshipStep.Waiting or CourtshipStep.Courting;

    // mayBegin: the body is free (nothing the player, a shared session or sleep owns); yieldBody: the
    // shared cancel of the Tamagochi's own actions; yielded: nothing still holds its paws or its action.
    public CourtshipStep Step(CharacterBody3D actor,Node3D art,PetState pet,string color,Node3D world,float dt,
        Func<bool>? mayBegin=null,Action? yieldBody=null,Func<bool>? yielded=null)
    {
        if (IsPaired(actor)) return CourtshipStep.Courting;
        bool ready=pet.CanAct && (pet.CourtshipBlooming ? pet.CourtshipReadiness>0 : pet.CourtshipReadiness>=100);
        if (!ready || GardenArt.IsPondWater(actor.Position))
        {
            if (!blooms.ContainsKey(actor)) return CourtshipStep.Inactive;
            Suspend(actor);
            if (pet.CourtshipBlooming || pet.CourtshipReadiness>0) return CourtshipStep.Inactive;
            BloomsExpired++;LastEvent=$"{pet.Name}: readiness period ended";
            return CourtshipStep.Ended;
        }
        if (!blooms.TryGetValue(actor,out var bloom))
        {
            var support=actor.MoveAndCollide(Vector3.Down*.10f,testOnly:true);
            if (support==null || support.GetNormal().Y<.65f) return CourtshipStep.Inactive;
            if (mayBegin?.Invoke()==false) return CourtshipStep.Inactive;
            if (yieldBody!=null) { yieldBody(); Yields++; }
            if (yielded?.Invoke()==false) return CourtshipStep.Inactive;
            bool resumed=pet.CourtshipBlooming;
            if (!resumed && !pet.BeginCourtshipBloom()) return CourtshipStep.Inactive;
            if (resumed) BloomsResumed++; else BloomsStarted++;
            LastEvent=$"{pet.Name}: {(resumed ? "bloom resumed" : "bloom began")} at {pet.CourtshipReadiness:0.0}";
            bloom=new(actor,art,pet,color,MakeFlowers(world,actor.Position));
            blooms.Add(actor,bloom);
        }
        bloom.Pet=pet;
        // An edit (Tamagochi Editor) may set the readiness back to 100 on a sitting Tamagochi: it is blooming.
        if (!pet.CourtshipBlooming) pet.BeginCourtshipBloom();
        bloom.Age+=dt;
        // The flowers grow in 3 s and wither over the last 1 % of the period (3 s of game time).
        float grow=Mathf.Clamp(bloom.Age/3,0,1),wither=Mathf.Clamp(pet.CourtshipReadiness,0,1);
        bloom.Flowers.Scale=Vector3.One*Mathf.Lerp(.02f,1,Mathf.Min(grow,wither));
        ImportedTamagochi.CourtshipPose(art,0,0);
        return CourtshipStep.Waiting;
    }

    private void EndPair(string reason)
    {
        if (pair is not { } meeting) return;
        foreach (var b in new[]{meeting.First,meeting.Second})
            if (GodotObject.IsInstanceValid(b.Art)) ImportedTamagochi.SetHappy(b.Art,false);
        if (!meeting.Laid) { PairsCancelled++; LastEvent=$"Courtship cancelled: {reason}"; }
        pair=null;
    }

    public void Advance(float dt,bool roomForEgg,Action<Vector3,string> layEgg,Action<CharacterBody3D,CharacterBody3D>? pairBond=null,Action<Vector3,CharacterBody3D,CharacterBody3D,string,string>? inheritedEgg=null)
    {
        if (pair==null && roomForEgg)
        {
            foreach (var actor in placed.Keys)
            {
                if (!blooms.TryGetValue(actor,out var second) || !second.Pet.CourtshipBlooming) continue;
                var first=blooms.Values.Where(b=>b.Actor!=actor && b.Age>.2f && b.Pet.CourtshipBlooming)
                    .OrderBy(b=>b.Actor.Position.DistanceSquaredTo(actor.Position))
                    .FirstOrDefault(b=>CanMeet(b.Actor,actor));
                if (first==null) continue;
                var axis=actor.Position-first.Actor.Position;
                axis.Y=0;
                axis=axis.LengthSquared()>.0025f ? axis.Normalized() : Vector3.Back;
                pair=new(first,second,first.Actor.Position,axis,actor.Position);
                PairsStarted++;LastEvent=$"Courtship: {first.Pet.Name} and {second.Pet.Name}";
                break;
            }
        }
        foreach (var actor in placed.Keys.ToArray())
        {
            placed[actor]-=dt;
            if (placed[actor]<=0) placed.Remove(actor);
        }
        if (pair is not { } meeting) return;
        foreach (var b in new[]{meeting.First,meeting.Second})
            if (GodotObject.IsInstanceValid(b.Actor) && States?.Invoke(b.Actor) is {} current) b.Pet=current;
        // Before the egg each participant's own period still runs: the end of either cancels the
        // session for both (each keeps its own remainder).
        if (!meeting.Laid && (!GodotObject.IsInstanceValid(meeting.First.Actor) || !GodotObject.IsInstanceValid(meeting.Second.Actor) ||
            !meeting.First.Pet.CourtshipBlooming || !meeting.Second.Pet.CourtshipBlooming))
        {
            EndPair("a participant's readiness period ended");
            return;
        }
        meeting.Time+=dt;
        var firstActor=meeting.First.Actor;
        var secondActor=meeting.Second.Actor;
        float yaw=Mathf.Atan2(meeting.Axis.X,meeting.Axis.Z);
        firstActor.Rotation=new(0,yaw,0);
        secondActor.Rotation=new(0,yaw+Mathf.Pi,0);
        float time=meeting.Time;
        if (time<2.2f)
        {
            float approach=Mathf.SmoothStep(0,1,Mathf.Clamp(time/.85f,0,1));
            firstActor.Position=meeting.Origin-meeting.Axis*(.18f*approach);
            secondActor.Position=meeting.SecondStart.Lerp(meeting.Origin+meeting.Axis*.18f,approach);
            float rub=time>.85f ? Mathf.Sin((time-.85f)*15)*.24f : 0;
            ImportedTamagochi.CourtshipPose(meeting.First.Art,rub,0);
            ImportedTamagochi.CourtshipPose(meeting.Second.Art,-rub,0);
            return;
        }
        float recoil=Mathf.SmoothStep(0,1,Mathf.Clamp((time-2.2f)/.48f,0,1));
        firstActor.Position=meeting.Origin-meeting.Axis*Mathf.Lerp(.18f,.70f,recoil);
        secondActor.Position=meeting.Origin+meeting.Axis*Mathf.Lerp(.18f,.70f,recoil);
        if (!meeting.Laid && time>=2.68f)
        {
            meeting.Laid=true;
            EggsLaid++;LastEvent=$"Egg laid by {meeting.First.Pet.Name} and {meeting.Second.Pet.Name}";
            meeting.First.Pet.ResetCourtshipReadiness("egg laid");meeting.Second.Pet.ResetCourtshipReadiness("egg laid");
            pairBond?.Invoke(firstActor,secondActor);
            if(inheritedEgg!=null)inheritedEgg(meeting.Origin,firstActor,secondActor,meeting.First.Color,meeting.Second.Color);
            else layEgg(meeting.Origin,GD.Randf()<.5f ? meeting.First.Color : meeting.Second.Color);
        }
        float jump=meeting.Laid ? Mathf.Abs(Mathf.Sin((time-2.68f)*8)) : Mathf.Sin(recoil*Mathf.Pi)*.85f;
        ImportedTamagochi.CourtshipPose(meeting.First.Art,0,jump);
        ImportedTamagochi.CourtshipPose(meeting.Second.Art,0,jump);
        if (meeting.Laid)
        {
            ImportedTamagochi.SetHappy(meeting.First.Art,true);
            ImportedTamagochi.SetHappy(meeting.Second.Art,true);
        }
        if (time<7.68f) return;
        ImportedTamagochi.PauseAfterAction(meeting.First.Art);
        ImportedTamagochi.PauseAfterAction(meeting.Second.Art);
        Suspend(firstActor);
        Suspend(secondActor);
    }

    private static bool CanMeet(CharacterBody3D first,CharacterBody3D second)
    {
        if (first.Position.DistanceTo(second.Position)>1.55f || Mathf.Abs(first.Position.Y-second.Position.Y)>.13f) return false;
        return TamagochiPerception.SeesPeer(first,second);
    }

    private static Node3D MakeFlowers(Node3D world,Vector3 at)
    {
        var flowers=new Node3D { Position=at };
        world.AddChild(flowers);
        Color[] colors={new("e98ca2"),new("f5d86c"),new("d4b2ec"),new("eae9d1"),new("ef8c61")};
        for (int i=0;i<14;i++)
        {
            float angle=i*2.40f;
            float radius=.38f+i*.040f;
            var pos=new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
            float height=.07f+(i%4)*.023f;
            GardenArt.Cylinder(flowers,pos+Vector3.Up*(height*.5f),.007f,height,new("558045"));
            var top=pos+Vector3.Up*height;
            int petals=3+i%4;
            for (int j=0;j<petals;j++)
            {
                var around=Vector3.Back.Rotated(Vector3.Up,j*Mathf.Tau/petals);
                GardenArt.Ball(flowers,top+around*.026f,new(.038f,.016f+(i%3)*.011f,.038f),colors[i%colors.Length]);
            }
            GardenArt.Ball(flowers,top+Vector3.Up*.008f,new(.027f,.021f,.027f),new("edb746"));
        }
        return flowers;
    }
}

using System;
using Godot;

namespace Mori;

// The player goes into the garden pond. A called Pet comes to the bank nearest to them, waves and waits there until they
// come out (one that can swim goes in after them); the others look over, and who likes them comes to the bank for a while.
internal sealed class TamagochiShoreCompany
{
    internal const float Sight=11,HoldLongest=45,PlaceGap=.62f,BankGap=.55f;
    private enum Part { None,Coming,Waiting,Entering }
    private Part part;private bool called,answered;private Vector3 place;
    private float left,time,gait,walked,seen,glance;private double decidedAt=-99;
    private float stalled;private int tries;private Vector3 progress;
    private readonly TamagochiWander route=new();
    private static readonly TamagochiFindGesture[] Greeting={ TamagochiFindGesture.Wave,TamagochiFindGesture.Watch,TamagochiFindGesture.Smile,TamagochiFindGesture.Watch };
    internal bool Active=>part!=Part.None;
    internal bool Waiting=>part==Part.Waiting;
    internal bool ForCall=>Active && called;
    internal Vector3? Place=>Active ? place : null;
    internal int Came { get; private set; }
    internal string LastSeen { get; private set; }="";
    internal int Glances { get; private set; }
    internal string State=>$"{part} {time:0.0} s, route {route.LastFailure}";

    // How gladly it comes to the bank without being called: fondness and company, less for loners and the tired.
    internal static float Interest(PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.22f+.45f*Math.Clamp(pet.Bond/100f,0,1)+.14f*t.Curious+.10f*t.Chatty-.18f*t.Solitude-(pet.Energy<25 ? .3f : 0)-(pet.WaryOf() ? .5f : 0),.03f,.9f);
    }
    // True: this frame belongs to the bank.
    internal bool Step(in TamagochiAutonomyContext c,TamagochiAutonomyExecutor executor,Vector3 person,float dt,bool isCalled,bool inWater,bool free)
    {
        if(!c.Place.HomeGarden || c.Location==null)return false;
        var self=c.Owner;bool bathing=GardenArt.IsPondWater(person);
        if(!bathing)
        {
            seen=0;
            if(Active){bool wasCalled=called;Stop(c);if(wasCalled && isCalled)executor.KeepCall(ExpeditionFollowing.CallSeconds(c.State,Flat(self.Position,person)));} // out of the water: now it runs up to them
            return false;
        }
        seen+=dt;
        if(Active && (inWater || c.Motion.Airborne || c.State.Carry.Recovering || (called ? !isCalled : !free))){Stop(c);if(!isCalled)return false;}
        if(!Active)
        {
            if(inWater || c.Motion.Airborne || c.Motion.WallClimbing || c.State.Carry.Recovering)return false;
            if(isCalled){if(!Choose(self,person))return false;Begin(c,true);}
            else
            {
                if(glance>0)
                {
                    glance-=dt;ImportedTamagochi.Attend(c.Visual,this,person+Vector3.Up*.8f,30,.3f);
                    if(glance<=0)ImportedTamagochi.ReleaseAttention(c.Visual,this);
                }
                double now=c.Location.ActivitySeconds;LastSeen=$"free {free}, seen {seen:0.0}, {Flat(self.Position,person):0.0} m, decided {decidedAt:0} now {now:0}";
                if(!free || seen<1.5f || now-decidedAt<70 && now>=decidedAt || Flat(self.Position,person)>Sight)return false;
                decidedAt=now;
                bool wants=c.Random()<=Interest(c.State);
                if(!wants || !Choose(self,person)){LastSeen=wants ? "wants to, but finds no place on the bank" : "only looks over";glance=2.4f;Glances++;return false;}
                Begin(c,false);
            }
        }
        time+=dt;
        if(called){if(answered || time>HoldLongest){Stop(c);return false;}executor.KeepCall(1);}
        if(part==Part.Coming)
        {
            var toward=place-self.Position;toward.Y=0;walked+=dt;
            if(toward.Length()<.2f){part=Part.Waiting;time=0;route.ClearRoute("on the bank");}
            else
            {
                var steer=Way(self.Position)-self.Position;steer.Y=0;
                bool moved=c.Motion.Step(self,TamagochiMotion.AvoidNeighbors(self,route.Steer(self,steer,dt)),c.State,false,false,dt,true,out _);
                gait+=dt*Mathf.Clamp(c.Motion.GroundSpeed*9,4,19);ImportedTamagochi.MovePose(c.Visual,gait,moved,false,false,false,c.Motion.Airborne,false);
                // Something in the way: another place on the bank; no way at all: it waits where it has come to.
                if(Flat(self.Position,progress)>.25f){progress=self.Position;stalled=0;}else stalled+=dt;
                if(stalled>1.6f || walked>50)
                {
                    stalled=0;tries++;route.ClearRoute("another place");
                    if(tries>4 || walked>50 || !Choose(self,person,tries))
                    {if(!called){Stop(c);return false;}part=Part.Waiting;time=0;place=self.Position;}
                }
                return true;
            }
        }
        var look=person-self.Position;look.Y=0;
        if(part==Part.Entering)
        {
            bool moved=c.Motion.Step(self,look,c.State,false,false,dt,true,out _);
            gait+=dt*Mathf.Clamp(c.Motion.GroundSpeed*9,4,19);ImportedTamagochi.MovePose(c.Visual,gait,moved,false,false,false,c.Motion.Airborne,false);
            if(time>6){part=Part.Waiting;time=0;answered=false;}
            return true;
        }
        left-=dt;c.Motion.Step(self,Vector3.Zero,c.State,false,false,dt,true,out _);
        if(look.LengthSquared()>.01f)self.Rotation=new(0,Mathf.LerpAngle(self.Rotation.Y,Mathf.Atan2(look.X,look.Z),1-Mathf.Exp(-5*dt)),0);
        const float beat=2.6f;int step=(int)(time/beat)%Greeting.Length;
        ImportedTamagochi.FindHeight(c.Visual,.35f);ImportedTamagochi.FindPose(c.Visual,this,Greeting[step],time%beat,beat);
        // It can swim and has been called: after the first wave it goes in.
        if(called && time>beat && time-dt<=beat && TamagochiTraversalProfile.CanSwim(c.State) && c.State.Energy>=20){ImportedTamagochi.EndFindPose(c.Visual,this);part=Part.Entering;time=0;return true;}
        if(!called && left<=0){Stop(c);return false;}
        // The player has swum on along the bank: it goes there too.
        if(time>beat && Bank(person).DistanceTo(place)>3.4f && Choose(self,person)){ImportedTamagochi.EndFindPose(c.Visual,this);part=Part.Coming;walked=0;time=0;route.ClearRoute("along the bank");}
        return true;
    }
    private void Begin(in TamagochiAutonomyContext c,bool isCalled)
    {
        called=isCalled;answered=false;part=Part.Coming;time=walked=stalled=0;tries=0;progress=c.Owner.Position;glance=0;Came++;
        left=9+9*Interest(c.State);route.GardenLandmarks=true;route.ContextOverride=NavigationContext.Garden;route.ClearRoute("to the bank");
        ImportedTamagochi.ReleaseAttention(c.Visual,this);
        c.State.Mood.React(TamagochiEmotion.Curious,.06f,5,"player-in-the-pond",30);
    }
    internal void Stop(in TamagochiAutonomyContext c){Cancel(c.Visual);}
    internal void Cancel(Node3D? art)
    {
        if(art!=null){if(ImportedTamagochi.ShowsFind(art,this))ImportedTamagochi.EndFindPose(art,this);ImportedTamagochi.ReleaseAttention(art,this);}
        part=Part.None;called=false;
    }
    private static Vector3 Bank(Vector3 person)
    {
        var out_=person-GardenArt.Pond;out_.Y=0;out_=out_.LengthSquared()<.04f ? Vector3.Back : out_.Normalized();
        return GardenArt.Pond+out_*(GardenArt.PondRadius+BankGap);
    }
    // Straight there, or round the pond along its bank, whichever side is shorter.
    private Vector3 Way(Vector3 at)
    {
        Vector2 a=new(at.X-GardenArt.Pond.X,at.Z-GardenArt.Pond.Z),b=new(place.X-GardenArt.Pond.X,place.Z-GardenArt.Pond.Z),d=b-a;
        float t=Mathf.Clamp(-a.Dot(d)/Mathf.Max(.01f,d.LengthSquared()),0,1);
        if((a+d*t).Length()>=GardenArt.PondRadius+BankGap-.12f)return place;
        float turn=a.AngleTo(b),keep=GardenArt.PondRadius+1.2f;var next=a.Rotated(Mathf.Clamp(turn,-.22f,.22f)).Normalized()*Mathf.Max(keep,Mathf.Min(a.Length(),keep+.8f));
        return new(GardenArt.Pond.X+next.X,at.Y,GardenArt.Pond.Z+next.Y);
    }
    // Dry, level ground on the bank near the player; from the middle of the pond the Pet's own side is as good as any.
    private bool Choose(CharacterBody3D self,Vector3 person,int skip=0)
    {
        var to=person-GardenArt.Pond;to.Y=0;var own=self.Position-GardenArt.Pond;own.Y=0;
        var mid=to.Length()>GardenArt.PondRadius*.35f ? to : own;float a0=Mathf.Atan2(mid.X,mid.Z);
        foreach(float turn in new[]{0,.09f,-.09f,.18f,-.18f,.3f,-.3f,.45f,-.45f,.65f,-.65f,.9f,-.9f})
        {
            var at=GardenArt.Pond+new Vector3(Mathf.Sin(a0+turn),0,Mathf.Cos(a0+turn))*(GardenArt.PondRadius+BankGap);
            var probe=TamagochiGroundNavigation.CheckPoint(self,at,NavigationContext.Garden,self.Position.Y,.35f);
            if(!probe.Ok || probe.Floor.Y>.15f || GardenArt.IsPondWater(probe.Floor) || !TamagochiGroundDrawings.Free(self.GetWorld3D(),probe.Floor))continue;
            bool taken=false;
            foreach(var node in self.GetTree().GetNodesInGroup("GardenTamagochi"))
                if(node is CharacterBody3D other && other!=self && other.Visible && other.GetWorld3D()==self.GetWorld3D() && Flat(other.Position,at)<PlaceGap)taken=true;
            if(taken)continue;
            if(skip-->0)continue;
            place=probe.Floor;return true;
        }
        return false;
    }
    private static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.X-b.X,a.Z-b.Z).Length();
}

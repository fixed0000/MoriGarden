using System;
using System.Linq;
using Godot;

namespace Mori;

// How the small animals of the garden live: each one goes its own ways round the place where it was put, at the pace
// of its kind, on the ground that is really there: over a ramp, along a ledge, round a tree. Nothing is walked through
// and nobody steps over an edge.
public partial class TrainingAnimal
{
    private enum Gait { Waddle,Hop,Flutter,Trot,Knuckle }
    private readonly record struct Habit(Gait Gait,float Reach,float Pace,float Shortest,float Longest,float Rest);
    private Habit Ways=>IsGorilla ? new(Gait.Knuckle,3.6f,.62f,1.0f,3.0f,6.0f) : IsParrot ? new(Gait.Flutter,4.6f,.42f,.4f,1.2f,3.2f) : Skill switch
    {
        AnimalSkill.Swim=>new(Gait.Waddle,4.2f,.46f,.8f,2.8f,2.6f),
        AnimalSkill.Fly=>new(Gait.Flutter,5.0f,.50f,.3f,.9f,1.9f),
        AnimalSkill.Run=>new(Gait.Hop,5.4f,1.45f,1.2f,3.4f,4.4f),
        _=>new(Gait.Trot,3.4f,.55f,.9f,2.4f,5.2f)
    };
    private Random? luck;
    private Vector3 goal;
    private float idle,moving,facing,strideAge,flown,flight,shoved,lift,look;
    private Vector3 wingFrom;
    private static readonly SphereShape3D roomy=new(){Radius=.12f};
    internal bool Flying=>flight>0;
    internal bool Roams=>!inFlight && releaseTime>=DropDuration;

    private void BeginRoaming()
    {
        luck??=new Random(HashCode.Combine(SpeciesId.Aggregate(17,(h,c)=>h*31+c),Mathf.RoundToInt(Home.X*10),Mathf.RoundToInt(Home.Z*10)));
        flight=0;idle=.5f+1.5f*luck.NextSingle();moving=0;goal=habitat;facing=Rotation.Y;
    }

    private bool Water(Vector3 at)=>GardenArt.IsPondWater(at with{Y=0}) && at.Y<.11f;
    // The ground under a point, no higher and no lower than an animal can step; the pond's surface counts for swimmers.
    private Vector3? Footing(Vector3 at,float step)
    {
        if(GetWorld3D()?.DirectSpaceState is not {} space)return null;
        var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*(step+.05f),at+Vector3.Down*(step+.45f),1));
        bool wet=GardenArt.IsPondWater(at with{Y=0});
        float y=hit.Count>0 ? ((Vector3)hit["position"]).Y : float.MinValue;
        if(wet && y<-.04f && at.Y<step+.1f)return new(at.X,-.04f,at.Z);
        if(hit.Count==0 || ((Vector3)hit["normal"]).Y<.72f || Mathf.Abs(y-at.Y)>step)return null;
        return new(at.X,y,at.Z);
    }
    private bool Room(Vector3 at)
    {
        if(GetWorld3D()?.DirectSpaceState is not {} space)return false;
        using var query=new PhysicsShapeQueryParameters3D{Shape=roomy,CollisionMask=Barrier.Walkers,Transform=new(Basis.Identity,at+Vector3.Up*.24f)};
        return space.IntersectShape(query,1).Count==0;
    }
    // Only the penguin goes into the water of its own will.
    private bool Welcome(Vector3 at,bool wet)=>wet || Skill==AnimalSkill.Swim || !Water(at);
    private bool OpenWay(Vector3 from,Vector3 to)
    {
        bool wet=Water(from);var at=from;float far=Flat(to-from).Length();int parts=Mathf.Max(1,Mathf.CeilToInt(far/.22f));
        for(int i=1;i<=parts;i++)
        {
            var next=from.Lerp(to,(float)i/parts) with{Y=at.Y};
            if(Footing(next,.2f) is not {} ground || !Room(ground) || !Welcome(ground,wet))return false;
            at=ground;
        }
        return true;
    }
    private static Vector3 Flat(Vector3 v)=>v with{Y=0};

    private void ChooseWay()
    {
        var ways=Ways;
        for(int i=0;i<7;i++)
        {
            float home=Flat(habitat-Position).Length()/ways.Reach,turn=facing+(luck!.NextSingle()-.5f)*(1.6f+i*.75f);
            if(home>.75f)turn=Mathf.LerpAngle(turn,Mathf.Atan2(habitat.X-Position.X,habitat.Z-Position.Z),.8f);
            float far=Mathf.Lerp(ways.Shortest,ways.Longest,luck.NextSingle())*(i>3 ? .45f : 1);
            // A bird now and then takes to its wings and comes down further off.
            bool wings=ways.Gait==Gait.Flutter && i<3 && luck.NextSingle()<.4f;
            if(wings)far=1.8f+2.4f*luck.NextSingle();
            var to=Position+new Vector3(Mathf.Sin(turn),0,Mathf.Cos(turn))*far;
            if(Flat(to-habitat).Length()>ways.Reach)continue;
            if(wings)
            {
                if(Footing(to,.9f) is not {} perch || Water(perch) || !Room(perch) || !FreeAir(Position,perch))continue;
                goal=perch;wingFrom=Position;flown=0;flight=Mathf.Max(.7f,Flat(perch-Position).Length()/2.1f);facing=turn;return;
            }
            if(!OpenWay(Position,to))continue;
            goal=to;moving=0;return;
        }
        idle=.8f+luck!.NextSingle();
    }
    private bool FreeAir(Vector3 from,Vector3 to)
    {
        var space=GetWorld3D().DirectSpaceState;var top=((from+to)*.5f) with{Y=Mathf.Max(from.Y,to.Y)+.75f};
        foreach(var (a,b) in new[]{(from+Vector3.Up*.25f,top),(top,to+Vector3.Up*.25f)})
            if(space.IntersectRay(PhysicsRayQueryParameters3D.Create(a,b,Barrier.Walkers)).Count>0)return false;
        return true;
    }

    private void Roam(float dt)
    {
        if(luck==null)BeginRoaming();
        roamAge+=dt;shoved=Mathf.Max(0,shoved-dt);var ways=Ways;var before=Position;
        if(flight>0)
        {
            flown+=dt;float k=Mathf.Clamp(flown/flight,0,1);
            var at=wingFrom.Lerp(goal,Mathf.SmoothStep(0,1,k));lift=Mathf.Sin(k*Mathf.Pi)*(.45f+.12f*flight);Position=at;
            if(k>=1){flight=0;lift=0;idle=.5f+ways.Rest*luck!.NextSingle();}
        }
        else if(idle>0)
        {
            idle-=dt;
            if(Footing(Position,.3f) is {} here)Position=Position.MoveToward(here,dt*1.2f);
            if(idle<=0)ChooseWay();
        }
        else
        {
            var way=Flat(goal-Position);moving+=dt;
            if(way.Length()<.06f || moving>9){idle=ways.Rest*(.35f+.9f*luck!.NextSingle());}
            else
            {
                facing=Mathf.RotateToward(facing,Mathf.Atan2(way.X,way.Z),dt*(ways.Gait==Gait.Hop ? 7 : 3.4f));
                bool wet=Water(Position);float along=new Vector3(Mathf.Sin(facing),0,Mathf.Cos(facing)).Dot(way.Normalized());
                float pace=ways.Pace*(wet ? Skill==AnimalSkill.Swim ? 2.1f : .8f : 1)*Mathf.Max(0,along);
                // A rabbit moves in leaps and stands between them.
                if(ways.Gait==Gait.Hop && !wet)pace*=Hop(strideAge)>.02f ? 1.5f : .12f;
                else if(ways.Gait==Gait.Flutter && !wet)pace*=Hop(strideAge*1.35f)>.02f ? 1.6f : .1f;
                var next=Position+way.Normalized()*Mathf.Min(way.Length(),pace*dt);
                if(Footing(next,.2f) is {} ground && Room(ground) && Welcome(ground,wet))Position=new(ground.X,Mathf.MoveToward(Position.Y,ground.Y,dt*1.6f),ground.Z);
                else idle=.4f+luck!.NextSingle();
            }
        }
        if(shoved>0 && idle<=0 && flight<=0)goal=Position;
        Rotation=new(0,facing,0);
        Pose(dt,Flat(Position-before).Length()/Mathf.Max(dt,.0001f),ways);
    }
    // One leap of a hopping animal: 0 on the ground, up to 1 in the air.
    private static float Hop(float age){float k=Mathf.PosMod(age*2.3f,1);return k<.62f ? Mathf.Sin(k/.62f*Mathf.Pi) : 0;}

    private float walkBlend;
    private void Pose(float dt,float pace,Habit ways)
    {
        bool swimming=Water(Position),walks=idle<=0 && flight<=0;if(walks || swimming)strideAge+=dt;
        walkBlend=Mathf.MoveToward(walkBlend,walks ? 1 : 0,dt*5);
        if(swimming)
        {
            float stroke=Mathf.Sin(strideAge*(walks ? 12 : 5))*(walks ? 1 : .45f);
            art.Position=new(0,Mathf.Sin(roamAge*5)*.017f,0);art.Rotation=new(.33f*walkBlend,0,stroke*.09f);
            feet[0].Rotation=new(stroke*.93f,0,0);feet[1].Rotation=new(-stroke*.93f,0,0);
            if(IsGorilla)for(int i=0;i<2;i++)arms[i].Rotation=new((i==0 ? stroke : -stroke)*.7f,0,0);
            if(wings[0]!=null)for(int side=0;side<2;side++)wings[side].Rotation=new(stroke*.55f,0,(side==0 ? -1 : 1)*.42f);
            return;
        }
        // At rest: a look about, a nod to the ground, a breath.
        float glance=Mathf.Sin(roamAge*.7f+(int)Skill*2)+.6f*Mathf.Sin(roamAge*1.7f);look=Mathf.Lerp(look,walks ? 0 : Mathf.Clamp(glance,-1,1)*.35f,1-Mathf.Exp(-5*dt));
        float nod=walks || flight>0 ? 0 : Mathf.Max(0,Mathf.Sin(roamAge*(ways.Gait==Gait.Flutter ? 1.9f : .8f))-.72f)*(ways.Gait==Gait.Flutter ? 1.6f : .7f);
        float beat=ways.Gait switch{Gait.Waddle=>8,Gait.Knuckle=>6.5f,_=>9.5f},wave=Mathf.Sin(strideAge*beat)*walkBlend;
        float hop=ways.Gait==Gait.Hop ? Hop(strideAge) : ways.Gait==Gait.Flutter ? Hop(strideAge*1.35f)*.55f : 0;hop*=walkBlend;
        art.Position=new(0,lift+(hop>0 ? hop*.10f : Mathf.Abs(wave)*.018f),0);
        art.Rotation=new(nod+(hop>0 ? -.12f*hop : 0),look,ways.Gait==Gait.Waddle ? wave*.14f : wave*.035f);
        bool pair=ways.Gait is Gait.Hop or Gait.Flutter;
        feet[0].Rotation=new(pair ? hop*.7f : wave*.6f,0,0);feet[1].Rotation=new(pair ? hop*.7f : -wave*.6f,0,0);
        if(IsGorilla)for(int i=0;i<2;i++)arms[i].Rotation=new((i==0 ? wave : -wave)*.34f,0,0);
        if(wings[0]!=null)
            for(int side=0;side<2;side++)
                wings[side].Rotation=flight>0 ? new(0,0,(side==0 ? -1 : 1)*(.75f+.6f*Mathf.Sin(roamAge*32))) : new(.05f*Mathf.Sin(roamAge*3),0,(side==0 ? -1 : 1)*.08f);
    }
}

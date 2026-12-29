using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Ambient fauna of the Mori Garden pond: a few small fish schools and dragonflies. Part of the
// scenery only (not WildlifeWorld animals: nothing to befriend, carry or train). Runtime state,
// rebuilt reproducibly with the garden scene and freed with it; nothing is saved.
// Movement is plain math against the known pond geometry: no colliders, no per-frame physics.
internal sealed partial class GardenPondLife : Node3D
{
    internal const int SchoolCount=3, FishPerSchool=4, DragonflyCount=3;
    internal const float FishY=-.055f;
    private static readonly Vector3 Island=new(-13.2f,0,-10.8f);
    private readonly List<FishSchool> schools=new();
    private readonly List<Dragonfly> flies=new();
    private readonly List<Vector3> perches=new();
    private readonly Random random;
    private float disturbanceClock;
    private Vector3[] disturbances=Array.Empty<Vector3>();
    internal IReadOnlyList<FishSchool> Schools=>schools;
    internal IReadOnlyList<Dragonfly> Dragonflies=>flies;
    internal IReadOnlyList<Vector3> Perches=>perches;
    // Checks drive Advance themselves; in play the node advances in _Process.
    internal bool ManualClock { get; set; }
    // Positions of Tamagochi currently in the pond: fish shy away from them.
    internal Func<IEnumerable<Vector3>>? Swimmers { get; set; }

    internal GardenPondLife(int seed=3517)
    {
        Name="GardenPondLife";random=new Random(seed);
        foreach(var tip in GardenArt.ReedTips)if(FlyableSpot(tip))perches.Add(tip+Vector3.Up*.02f);
        var colors=new[]{new[]{"e8823a","f2efe4","e8823a","d9b04a"},new[]{"f2efe4","d65b3c","f2efe4","f2efe4"},new[]{"d9b04a","e8823a","4f5d6a","d9b04a"}};
        for(int s=0;s<SchoolCount;s++)
        {
            Vector3 start=default;
            for(int tries=0;tries<200;tries++)
            {
                start=RandomWater(1.2f);
                if(schools.All(o=>Flat(o.Leader,start)>4.5f))break;
            }
            var school=new FishSchool(this,s,start,colors[s%colors.Length],random);AddChild(school);schools.Add(school);
        }
        for(int i=0;i<DragonflyCount;i++)
        {
            var at=perches.Count>0 ? perches[(i*7+3)%perches.Count] : GardenArt.Pond+new Vector3(0,.8f,GardenArt.PondRadius+1);
            var fly=new Dragonfly(this,i,at,random);AddChild(fly);flies.Add(fly);
        }
    }

    public override void _Process(double delta){if(!ManualClock)Advance((float)Math.Min(delta,.1));}
    internal void Advance(float dt)
    {
        disturbanceClock-=dt;
        if(disturbanceClock<=0){disturbanceClock=.25f;disturbances=Swimmers?.Invoke().ToArray() ?? Array.Empty<Vector3>();}
        foreach(var school in schools)school.Advance(dt,disturbances);
        foreach(var fly in flies)fly.Advance(dt);
    }

    internal static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.X-b.X,a.Z-b.Z).Length();
    private static float Radial(Vector3 p)=>new Vector2(p.X-GardenArt.Pond.X,p.Z-GardenArt.Pond.Z).Length();

    // Open pond water for fish: away from the bank, the island, the stepping stones and the
    // mountain rocks that stand in the pond.
    internal static bool FishWater(Vector3 p,float margin=0)
    {
        if(Radial(p)>GardenArt.PondRadius-1.5f-margin || Flat(p,Island)<3.4f+margin)return false;
        foreach(var step in GardenLandscape.IslandSteps)if(Flat(p,step)<1.05f+margin)return false;
        foreach(var (c,size) in GardenArt.Ledges)
            if(Mathf.Abs(p.X-c.X)<size.X*.5f+.6f+margin && Mathf.Abs(p.Z-c.Z)<size.Z*.5f+.6f+margin)return false;
        return !MountainInterior.Contains(new(p.X,FishY,p.Z));
    }
    internal Vector3 RandomWater(float margin,Vector3? near=null,float within=0)
    {
        for(int i=0;i<60;i++)
        {
            float angle=(float)random.NextDouble()*Mathf.Tau;
            var p=near is Vector3 n
                ? n+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(float)(.8+random.NextDouble()*(within-.8))
                : GardenArt.Pond+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(float)Math.Sqrt(random.NextDouble())*(GardenArt.PondRadius-1.5f);
            p.Y=FishY;
            if(FishWater(p,margin))return p;
        }
        return near ?? GardenArt.Pond+new Vector3(-4,FishY,5);
    }

    // Dragonfly airspace: a band around the pond bank, clear of trees, rocks, the gate and the mountain.
    internal static bool FlyableSpot(Vector3 p)
    {
        float r=Radial(p);
        if(r<GardenArt.PondRadius-2.6f || r>GardenArt.PondRadius+3.4f || p.Y<.12f || p.Y>1.6f)return false;
        foreach(var tree in GardenArt.TreePositions)if(Flat(p,tree)<1.9f)return false;
        foreach(var (c,size) in GardenArt.Ledges)
            if(Mathf.Abs(p.X-c.X)<size.X*.5f+.7f && Mathf.Abs(p.Z-c.Z)<size.Z*.5f+.7f)return false;
        if(Flat(p,ZoneArt.GardenLobbyGate)<3.2f || p.Z<-17.5f || MountainInterior.Contains(p))return false;
        return true;
    }
    // One ray per decision (not per frame): the straight flight to a new point must be clear.
    internal bool ClearFlight(Vector3 from,Vector3 to)
    {
        if(!IsInsideTree())return true;
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from,to,1));
        return hit.Count==0;
    }
    internal Vector3 FlightPoint()
    {
        for(int i=0;i<30;i++)
        {
            float angle=(float)random.NextDouble()*Mathf.Tau;
            float r=GardenArt.PondRadius+(float)(random.NextDouble()*5.2-2.2);
            var p=GardenArt.Pond+new Vector3(Mathf.Cos(angle)*r,(float)(.45+random.NextDouble()*.8),Mathf.Sin(angle)*r);
            if(FlyableSpot(p))return p;
        }
        return GardenArt.Pond+new Vector3(0,.8f,GardenArt.PondRadius+1);
    }
    internal Random Random=>random;

    // Bright, slightly self-lit colours so the small animals read through the water and at dusk.
    internal static StandardMaterial3D Glow(string hex,float glow=.28f)
    {var c=new Color(hex);return new StandardMaterial3D{AlbedoColor=c,Roughness=.55f,EmissionEnabled=true,Emission=c,EmissionEnergyMultiplier=glow};}
    internal static MeshInstance3D Part(Node3D parent,Mesh mesh,Vector3 position,Vector3 scale,Material material)
    {var m=new MeshInstance3D{Mesh=mesh,Position=position,Scale=scale,MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};parent.AddChild(m);return m;}
}

// One small school: a leader wanders the open water; the others keep loose places around it,
// and now and then one swims off on its own for a few seconds before rejoining.
internal sealed partial class FishSchool : Node3D
{
    private readonly GardenPondLife pond;
    private readonly Random random;
    private readonly Node3D[] fish;
    private readonly Node3D[] tails;
    private readonly Vector3[] positions, velocities, slots;
    private readonly float[] phase;
    private Vector3 leader, target;
    private float heading, speed, cruise, retarget, dart, strayClock;
    private int stray=-1;
    private float strayTime;
    private Vector3 strayTarget;
    internal Vector3 Leader=>leader;
    internal Vector3 Center { get; private set; }
    internal int StrayIndex=>stray;
    internal float Speed=>speed;
    internal IReadOnlyList<Vector3> Fish=>positions;
    internal FishSchool(GardenPondLife pond,int index,Vector3 start,string[] colors,Random random)
    {
        this.pond=pond;this.random=random;Name="FishSchool"+index;
        int n=GardenPondLife.FishPerSchool;fish=new Node3D[n];tails=new Node3D[n];positions=new Vector3[n];velocities=new Vector3[n];slots=new Vector3[n];phase=new float[n];
        leader=start;target=pond.RandomWater(.8f);heading=(float)(random.NextDouble()*Mathf.Tau);cruise=speed=.45f;retarget=3;strayClock=8+(float)random.NextDouble()*10;
        var body=new SphereMesh{RadialSegments=10,Rings=5};var fin=new PrismMesh();
        for(int i=0;i<n;i++)
        {
            var mat=GardenPondLife.Glow(colors[i%colors.Length]);
            var f=new Node3D{Name="Fish"+i};AddChild(f);fish[i]=f;
            GardenPondLife.Part(f,body,Vector3.Zero,new(.15f,.09f,.38f),mat);
            GardenPondLife.Part(f,fin,new(0,.05f,.02f),new(.012f,.07f,.12f),mat);
            var tail=new Node3D{Position=new(0,0,-.18f)};f.AddChild(tail);tails[i]=tail;
            GardenPondLife.Part(tail,fin,new(0,0,-.07f),new(.17f,.015f,.15f),mat).RotationDegrees=new(90,0,0);
            slots[i]=i==0 ? Vector3.Zero : new Vector3(((i%2)*2-1)*(.45f+.12f*i),0,-.45f*i);
            positions[i]=GardenPondLife.FishWater(leader+slots[i]) ? leader+slots[i] : leader;phase[i]=(float)random.NextDouble()*Mathf.Tau;
        }
        UpdateNodes();
    }
    private Vector3 Slot(int i)=>leader+slots[i].Rotated(Vector3.Up,heading);
    internal void Advance(float dt,Vector3[] swimmers)
    {
        // Leader: occasional changes of aim and pace, a short dart now and then, shy of swimming Tamagochi.
        retarget-=dt;dart=Math.Max(0,dart-dt);
        foreach(var s in swimmers)
            if(GardenPondLife.Flat(s,leader)<1.8f && dart<=0)
            {var away=leader-s;away.Y=0;target=pond.RandomWater(.8f,leader+away.Normalized()*3,3);dart=1.2f;retarget=4;}
        if(retarget<=0 || GardenPondLife.Flat(leader,target)<.9f)
        {
            target=pond.RandomWater(.8f);retarget=4+(float)random.NextDouble()*6;
            cruise=.28f+(float)random.NextDouble()*.5f;
            if(random.NextDouble()<.2)dart=.9f;
        }
        float wantSpeed=dart>0 ? 1.15f : cruise;
        speed=Mathf.Lerp(speed,wantSpeed,1-Mathf.Exp(-2.2f*dt));
        var toward=target-leader;toward.Y=0;
        float want=Mathf.Atan2(toward.X,toward.Z);
        // Look ahead: turn away from the bank, the island and the rocks before reaching them.
        var ahead=leader+new Vector3(Mathf.Sin(heading),0,Mathf.Cos(heading))*1.3f;
        float turnRate=GardenPondLife.FishWater(ahead,.2f) ? 1.4f : 3.2f;
        if(!GardenPondLife.FishWater(ahead,.2f) && GardenPondLife.Flat(leader,target)>2)target=pond.RandomWater(1f);
        heading=Mathf.RotateToward(heading,want,turnRate*dt);
        var next=leader+new Vector3(Mathf.Sin(heading),0,Mathf.Cos(heading))*speed*dt;
        if(GardenPondLife.FishWater(next))leader=next;else{target=pond.RandomWater(1f);heading=Mathf.RotateToward(heading,Mathf.Atan2(GardenArt.Pond.X-leader.X,GardenArt.Pond.Z-leader.Z),3.2f*dt);}

        // Followers: loose places around the leader; one may stray off for a little while.
        strayClock-=dt;
        if(stray<0 && strayClock<=0)
        {stray=1+random.Next(positions.Length-1);strayTime=4+(float)random.NextDouble()*3;strayTarget=pond.RandomWater(.6f,positions[stray],3.2f);}
        if(stray>=0 && (strayTime-=dt)<=0){stray=-1;strayClock=10+(float)random.NextDouble()*14;}
        var sum=Vector3.Zero;
        for(int i=0;i<positions.Length;i++)
        {
            var goal=i==0 ? leader : i==stray ? strayTarget : Slot(i);
            var d=goal-positions[i];d.Y=0;
            float max=i==0 ? speed+.3f : Math.Max(.35f,speed*1.5f);
            var wantV=d.Length()<.02f ? Vector3.Zero : d.Normalized()*Mathf.Min(max,d.Length()*1.6f);
            // A little life: a slow side-to-side weave.
            phase[i]+=dt*(2.2f+speed*3);
            velocities[i]=velocities[i].Lerp(wantV,1-Mathf.Exp(-3*dt));
            var p=positions[i]+velocities[i]*dt;
            // Never into the bank or rocks; a fish that ended up outside may only swim back in toward its goal.
            if(GardenPondLife.FishWater(p) || !GardenPondLife.FishWater(positions[i]) && (goal-p).LengthSquared()<(goal-positions[i]).LengthSquared())positions[i]=p;else velocities[i]*=.3f;
            if(i==stray && GardenPondLife.Flat(positions[i],strayTarget)<.4f)strayTarget=pond.RandomWater(.6f,positions[i],3);
            sum+=positions[i];
        }
        Center=sum/positions.Length;
        UpdateNodes();
    }
    private void UpdateNodes()
    {
        if(positions.Length==0)return;
        Center=positions.Aggregate(Vector3.Zero,(a,b)=>a+b)/positions.Length;
        Position=Center;
        for(int i=0;i<fish.Length;i++)
        {
            var v=i==0 ? new Vector3(Mathf.Sin(heading),0,Mathf.Cos(heading)) : velocities[i];
            fish[i].Position=positions[i]-Center+Vector3.Up*(Mathf.Sin(phase[i]*.5f)*.012f);
            if(v.LengthSquared()>.0004f)fish[i].Rotation=new(0,Mathf.Atan2(v.X,v.Z),0);
            tails[i].Rotation=new(0,Mathf.Sin(phase[i])*.45f,0);
        }
    }
}

// A dragonfly darting around the bank: flies, hovers, perches on a reed tip, and takes off again.
internal sealed partial class Dragonfly : Node3D
{
    private readonly GardenPondLife pond;
    private readonly Random random;
    private readonly Node3D[] wings=new Node3D[4];
    private Vector3 velocity, target;
    private float timer, hover, wingPhase, zig;
    private bool perchTarget;
    internal bool Perched { get; private set; }
    internal int Landings { get; private set; }
    internal Dragonfly(GardenPondLife pond,int index,Vector3 at,Random random)
    {
        this.pond=pond;this.random=random;Name="Dragonfly"+index;Position=at;Perched=true;timer=1.5f+index*1.7f;
        var body=GardenPondLife.Glow(index%2==0 ? "22c7d9" : "4f8ff0",.45f);
        var wing=new StandardMaterial3D{AlbedoColor=new(.88f,.97f,1f,.62f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,CullMode=BaseMaterial3D.CullModeEnum.Disabled,Roughness=.3f,
            EmissionEnabled=true,Emission=new(.7f,.9f,1f),EmissionEnergyMultiplier=.25f};
        Scale=Vector3.One*1.6f;
        GardenPondLife.Part(this,new CapsuleMesh{Radius=.5f,Height=2,RadialSegments=6,Rings=2},new(0,0,-.03f),new(.024f,.024f,.11f),body).RotationDegrees=new(90,0,0);
        GardenPondLife.Part(this,new SphereMesh{RadialSegments=6,Rings=3},new(0,.004f,.085f),Vector3.One*.04f,body);
        for(int i=0;i<4;i++)
        {
            var pivot=new Node3D{Position=new(0,.012f,i<2 ? .03f : -.01f)};AddChild(pivot);wings[i]=pivot;
            int side=i%2==0 ? 1 : -1;
            GardenPondLife.Part(pivot,new BoxMesh(),new(side*.075f,0,0),new(.14f,.003f,.035f),wing);
        }
    }
    internal void Advance(float dt)
    {
        if(Perched)
        {
            timer-=dt;
            foreach(var (w,i) in wings.Select((w,i)=>(w,i)))w.Rotation=new(0,0,(i%2==0 ? 1 : -1)*-.25f);
            if(timer<=0){Perched=false;velocity=Vector3.Up*.9f;Choose();}
            return;
        }
        timer-=dt;hover=Math.Max(0,hover-dt);
        if(timer<=0 && !perchTarget)Choose();
        var to=target-Position;float distance=to.Length();
        if(perchTarget && distance<.06f){Position=target;velocity=Vector3.Zero;Perched=true;Landings++;timer=3+(float)random.NextDouble()*5;return;}
        // Fly: a smooth chase of the aim with a darting zigzag, short hovers, slowing to land.
        zig+=dt*(5+(float)random.NextDouble());
        var side=new Vector3(-to.Z,0,to.X).Normalized();
        float cruise=hover>0 ? .05f : perchTarget ? Mathf.Clamp(distance*1.8f,.15f,1.9f) : 1.9f;
        var want=distance<.001f ? Vector3.Zero : to/distance*cruise+(distance>.5f ? side*Mathf.Sin(zig)*.35f : Vector3.Zero);
        velocity=velocity.Lerp(want,1-Mathf.Exp(-4.5f*dt));
        var next=Position+velocity*dt;
        if(next.Y<.12f){next.Y=.12f;velocity.Y=Math.Max(0,velocity.Y);}
        Position=next;
        if(new Vector2(velocity.X,velocity.Z).LengthSquared()>.01f)Rotation=new(0,Mathf.LerpAngle(Rotation.Y,Mathf.Atan2(velocity.X,velocity.Z),1-Mathf.Exp(-8*dt)),0);
        wingPhase+=dt*55;
        for(int i=0;i<4;i++)wings[i].Rotation=new(0,0,(i%2==0 ? 1 : -1)*Mathf.Sin(wingPhase+(i<2 ? 0 : 1.4f))*.6f);
        if(!perchTarget && distance<.3f)Choose();
        if(!perchTarget && random.NextDouble()<dt*.25)hover=.4f+(float)random.NextDouble()*.7f;
    }
    // Next aim: a reed tip to land on, or a point in the air above the bank; the straight way must be clear.
    private void Choose()
    {
        for(int i=0;i<8;i++)
        {
            bool perch=pond.Perches.Count>0 && random.NextDouble()<.4;
            var p=perch ? pond.Perches[random.Next(pond.Perches.Count)] : pond.FlightPoint();
            if(GardenPondLife.Flat(p,Position)<.6f || GardenPondLife.Flat(p,Position)>7)continue;
            if(!pond.ClearFlight(Position,p))continue;
            target=p;perchTarget=perch;timer=perch ? 20 : 2.5f+(float)random.NextDouble()*2.5f;return;
        }
        target=Position+Vector3.Up*.05f;perchTarget=false;timer=.6f;hover=.6f;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// A set of six building blocks in Mori Garden: an ordinary Play toy (TamagochiInterests picks it,
// GardenActivityClaims reserves it). The Tamagochi picks the blocks up one at a time with its hands
// and really stacks them; the tower can wobble over. Block positions are runtime only: on a new
// visit the set is laid out again.
public partial class BuildingBlocks : ToyCar
{
    internal const string Id="building-blocks";
    internal const int Count=6;
    internal const float Size=.075f;
    internal static readonly Vector3 KitHome=new(13.5f,0,6.8f);
    // Where this set is laid out.
    internal Vector3 Site { get; init; }=KitHome;
    private static readonly string[] Colors={"e0483e","f2c23a","3f86d9","4fae5a","f08a2c","f3efe2"};
    private readonly Node3D[] blocks=new Node3D[Count];
    private readonly Vector3[] velocity=new Vector3[Count];
    private readonly Vector3[] spin=new Vector3[Count];
    private readonly bool[] falling=new bool[Count];
    private bool settle=true;
    private Random random=new(4127);
    private int plays;

    // Session (runtime only).
    private enum Step { Reach, Lift, Carry, Place, Admire, Tumble, Done }
    private Step step;
    private float stepTime, stepLength, tempo=1, lean;
    private readonly List<int> tower=new();
    private Vector3 towerBase;
    private int carried=-1, target, builds, successes, falls, maxBuilds;
    private Vector3 carryFrom, placeAt, placeError;
    private bool fumble;
    internal int Successes=>successes;
    internal int Falls=>falls;
    internal int TowerHeight=>tower.Count;
    internal int TargetHeight=>target;
    internal bool Building=>player!=null;
    internal string LastOutcome { get; private set; }="";
    internal IReadOnlyList<Vector3> BlockPositions=>blocks.Select(b=>b.GlobalPosition).ToArray();

    public override string PreferenceId=>Id;
    public override string ItemName=>"building blocks";
    // The set stays where it is: the hero does not carry it off and nobody pushes it around.
    public override bool CanPickUp=>false;
    internal override float ApproachReach=>.30f;
    internal override bool IsFavorite(PetState tamagochi)=>tamagochi.PreferredToy=="Building Blocks";

    public override void _Ready()
    {
        Name="BuildingBlocks";Position=Site;CollisionLayer=0;
        AddChild(new CollisionShape3D{Position=Vector3.Up*.04f,Shape=new BoxShape3D{Size=new(.2f,.08f,.2f)}});
        for(int i=0;i<Count;i++)
        {
            var b=new Node3D{Name="Block"+i,TopLevel=true};AddChild(b);blocks[i]=b;
            GardenArt.Shape(b,new BoxMesh(),Vector3.Zero,Vector3.One*Size,new(Colors[i]));
            // A small raised stud on top, like toy bricks.
            GardenArt.Shape(b,new CylinderMesh{TopRadius=.016f,BottomRadius=.016f,Height=.012f,RadialSegments=10},Vector3.Up*(Size*.5f+.006f),Vector3.One,new Color(Colors[i]).Lightened(.12f));
        }
        LayOut();
    }
    // The resting set: two neat rows on the grass.
    private void LayOut()
    {
        for(int i=0;i<Count;i++)
        {
            var at=Site+new Vector3((i%3-1)*.11f,Size*.5f,(i/3-.5f)*.11f);
            blocks[i].GlobalPosition=at;blocks[i].Rotation=new(0,(i*37%20-10)*.02f,0);velocity[i]=spin[i]=Vector3.Zero;falling[i]=false;
        }
        settle=true;Position=Site;
    }

    public override bool Available(CharacterBody3D actor,PetState tamagochi)=>
        !GardenArt.IsPondWater(actor.Position) && tamagochi.CanAct && tamagochi.Fun<(IsFavorite(tamagochi) ? 92 : 72) && cooldown<=0 && player==null &&
        !falling.Any(f=>f) && actor.Position.DistanceTo(Position)<(IsFavorite(tamagochi) ? 12 : 8);

    public override bool BeginPlay(CharacterBody3D actor,PetState tamagochi)
    {
        if(GardenArt.IsPondWater(actor.Position) || tamagochi.Fun>=100 || player!=null || !IsInsideTree())return false;
        if(!ReservePlayback(actor))return false;
        player=actor;playTamagochi=tamagochi;playing=0;
        preferenceSession=Guid.NewGuid().ToString("N");habitSession=preferenceSession;
        playForward=Vector3.Back.Rotated(Vector3.Up,actor.Rotation.Y);playOrigin=actor.Position;
        // U.9.2: the building draws come from the play itself (these blocks, the play count and the
        // Tamagochi's simulated time), not from the session's Guid: the same garden and seed build the
        // same tower (the Guid made seed-31 garden traces differ between identical runs).
        plays++;
        int seed=17;foreach(char c in Id)seed=unchecked(seed*31+c);
        seed=unchecked(seed*31+plays);seed=unchecked(seed*31+(int)Math.Round(tamagochi.History.Seconds*1000%int.MaxValue));random=new Random(seed);
        // Character: energetic Tamagochi work faster and stop sooner; curious ones try again more often.
        var p=TamagochiPersonalityActivityWeights.Normalize(tamagochi.Personality);float energetic=p.Energetic,curious=p.Curious;
        tempo=Mathf.Clamp(1-.28f*energetic,.7f,1.3f);
        maxBuilds=1+(TamagochiDecisionEngine.PassesProbability(random.NextDouble(),.30+.35*curious-.15*energetic) ? 1 : 0);
        builds=successes=falls=0;LastOutcome="";
        tamagochi.EnjoyPlay(.5f,ItemName);tamagochi.ObserveEvent(TamagochiStateEvent.PlayStarted,ItemName);
        StartBuild(actor);
        return true;
    }
    private void StartBuild(CharacterBody3D actor)
    {
        builds++;tower.Clear();
        // How tall this time: a little random for everyone, a bit taller for skilful hands.
        float skill=(playTamagochi!.Personality?.Skillful ?? 0)/100f;
        target=Math.Clamp(3+random.Next(0,3)+(skill>.35f ? 1 : 0)+(playTamagochi.Dexterous ? 1 : 0),3,Count);
        // The tower stands just in front of the Tamagochi on real, block-free ground.
        towerBase=actor.Position+playForward*.24f;
        foreach(float angle in new[]{0f,.55f,-.55f,1.1f,-1.1f})
        {
            var spot=actor.Position+playForward.Rotated(Vector3.Up,angle)*.24f;
            if(blocks.All(b=>Flat(b.GlobalPosition,spot)>.1f)){towerBase=spot;break;}
        }
        towerBase.Y=Floor(towerBase,actor.Position.Y);
        NextBlock();
    }
    private void NextBlock()
    {
        // The nearest free block: anything not already part of the new tower; a block on top of
        // an old pile is taken first (top-down).
        var free=Enumerable.Range(0,Count).Where(i=>!tower.Contains(i)).OrderByDescending(i=>blocks[i].GlobalPosition.Y>Floor(blocks[i].GlobalPosition,towerBase.Y)+Size*.8f ? blocks[i].GlobalPosition.Y : -1)
            .ThenBy(i=>Flat(blocks[i].GlobalPosition,player!.Position)).ToList();
        if(free.Count==0 || tower.Count>=target){Begin(Step.Admire,1.6f);return;}
        carried=free[0];carryFrom=blocks[carried].GlobalPosition;Begin(Step.Reach,.55f);
    }
    private void Begin(Step next,float seconds){step=next;stepTime=0;stepLength=seconds*tempo;}

    public override void Advance(float dt)
    {
        cooldown=Mathf.Max(0,cooldown-dt);
        Settle(dt);
        if(player==null)return;
        if(!IsInstanceValid(player) || !player.IsInsideTree() || player.Position.DistanceTo(playOrigin)>1){CancelSession();return;}
        playing+=dt;
        playTamagochi?.EnjoyPlay(1.4f*dt,ItemName);
        stepTime+=dt;float t=Mathf.Clamp(stepTime/Mathf.Max(.01f,stepLength),0,1);
        var top=towerBase+Vector3.Up*(Size*(tower.Count+.5f));
        switch(step)
        {
            case Step.Reach:
                if(t>=1)Begin(Step.Lift,.4f);
                break;
            case Step.Lift:
                blocks[carried].GlobalPosition=carryFrom+Vector3.Up*(.13f*Mathf.SmoothStep(0,1,t));
                if(t>=1){carryFrom=blocks[carried].GlobalPosition;PlanPlacement(top);Begin(Step.Carry,.55f);}
                break;
            case Step.Carry:
            {
                var above=placeAt+Vector3.Up*.07f;
                var at=carryFrom.Lerp(above,Mathf.SmoothStep(0,1,t))+Vector3.Up*(.05f*Mathf.Sin(t*Mathf.Pi));
                blocks[carried].GlobalPosition=at;blocks[carried].Rotation=new(0,Mathf.LerpAngle(blocks[carried].Rotation.Y,player.Rotation.Y+placeError.Y,t),0);
                if(fumble && t>.6f){Drop(carried,"fumble");break;}
                if(t>=1)Begin(Step.Place,.4f);
                break;
            }
            case Step.Place:
                blocks[carried].GlobalPosition=(placeAt+Vector3.Up*.07f).Lerp(placeAt,Mathf.SmoothStep(0,1,t));
                if(t>=1)
                {
                    blocks[carried].GlobalPosition=placeAt;tower.Add(carried);carried=-1;
                    if(!Stable()){Topple("wobbled over");break;}
                    NextBlock();
                }
                break;
            case Step.Admire:
                if(stepTime<.05f)Reaction(true);
                if(t>=1)FinishBuild(true);
                break;
            case Step.Tumble:
                if(t>=1)FinishBuild(false);
                break;
        }
    }
    // Where this block lands: accuracy from Skillful/Dexterous, Clumsy adds error and the odd fumble.
    private void PlanPlacement(Vector3 top)
    {
        var tamagochi=playTamagochi!;float skill=(tamagochi.Personality?.Skillful ?? 0)/100f;
        float sigma=.010f*(1-.35f*skill)*(tamagochi.Dexterous ? .55f : 1)*(tamagochi.Clumsy ? 1.5f : 1);
        float ex=Gauss()*sigma,ez=Gauss()*sigma;
        placeError=new(ex,Gauss()*sigma*6,ez);
        var below=tower.Count>0 ? blocks[tower[^1]].GlobalPosition : towerBase+Vector3.Up*(Size*.5f);
        placeAt=new Vector3(below.X+ex,top.Y,below.Z+ez);
        if(tower.Count==0)placeAt=new Vector3(towerBase.X+ex,towerBase.Y+Size*.5f,towerBase.Z+ez);
        float fumbleChance=(tamagochi.Clumsy ? .10f : .03f)*(tamagochi.Dexterous ? .4f : 1)*(1-.3f*Mathf.Max(0,skill));
        fumble=random.NextDouble()<fumbleChance;
    }
    // A pile holds while each block sits mostly on the one below and the whole stack is not leaning too far.
    private bool Stable()
    {
        for(int i=1;i<tower.Count;i++)if(Flat(blocks[tower[i]].GlobalPosition,blocks[tower[i-1]].GlobalPosition)>Size*.42f)return false;
        if(tower.Count<2)return true;
        var mass=tower.Skip(1).Aggregate(Vector3.Zero,(a,i)=>a+blocks[i].GlobalPosition)/(tower.Count-1);
        return Flat(mass,blocks[tower[0]].GlobalPosition)<Size*.36f;
    }
    // The carried block slips out of the paws; it knocks the tower over if it lands on it.
    private void Drop(int index,string why)
    {
        Fall(index,new Vector3(Gauss()*.25f,.3f,Gauss()*.25f));carried=-1;
        if(tower.Count>=2 && random.NextDouble()<.6)Topple(why);else NextBlock();
    }
    private void Topple(string why)
    {
        falls++;LastOutcome="tower fell ("+why+")";
        for(int k=0;k<tower.Count;k++)
        {
            int i=tower[k];float a=(float)(random.NextDouble()*Mathf.Tau);
            Fall(i,new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(.25f+.12f*k+(float)random.NextDouble()*.2f)+Vector3.Up*(.2f+.1f*k));
        }
        tower.Clear();Reaction(false);Begin(Step.Tumble,1.8f);
    }
    private void Fall(int i,Vector3 v){falling[i]=true;velocity[i]=v;spin[i]=new(Gauss()*6,Gauss()*4,Gauss()*6);}
    // How the Tamagochi takes it: mood and character colour the reaction; nothing is learned from a fall.
    private void Reaction(bool success)
    {
        if(playTamagochi==null)return;
        var art=playArt;float carefree=(playTamagochi.Personality?.Carefree ?? 0)/100f;float valence=playTamagochi.Mood.Snapshot.Valence;
        if(success)
        {
            playTamagochi.Mood.React(TamagochiEmotion.Happy,.35f+.15f*Math.Max(0,valence),6,"building-blocks",22);
            if(art!=null)ImportedTamagochi.Express(art,this,valence>.2f ? TamagochiExpression.Delighted : TamagochiExpression.Happy,1.4f);
            LastOutcome="tower of "+tower.Count;
        }
        else
        {
            bool shrug=carefree>.25f || valence>.45f && random.NextDouble()<.5;
            playTamagochi.Mood.React(shrug ? TamagochiEmotion.Excited : TamagochiEmotion.Frustrated,shrug ? .2f : .18f+.1f*Math.Max(0,-valence),4,"building-blocks",18);
            if(art!=null)ImportedTamagochi.Express(art,this,TamagochiExpression.Surprised,.8f);
        }
    }
    private void FinishBuild(bool success)
    {
        if(success)successes++;
        // Try again? Curious Tamagochi more often, energetic ones lose interest sooner (maxBuilds), and a
        // fall makes most Tamagochi want one more go once.
        bool again=builds<maxBuilds || !success && builds<maxBuilds+1 && random.NextDouble()<.5;
        if(again && player!=null){StartBuild(player);return;}
        Complete();
    }
    private void Complete()
    {
        playTamagochi?.ObserveEvent(TamagochiStateEvent.PlayFinished,ItemName);
        // Only a standing tower counts as an enjoyable success; a fall is never a negative credit.
        if(successes>0)CompleteLearnedPlay();
        CompleteSoloHabit();
        SetPlayResult(successes>0 ? TamagochiActionOutcome.Success : TamagochiActionOutcome.PeriodElapsed,
            successes>0 ? "Finished a standing tower" : "Finished playing without a standing tower");
        step=Step.Done;EndPlay();
    }
    private void CancelSession()
    {
        if(carried>=0){Fall(carried,Vector3.Zero);carried=-1;}
        LastOutcome="cancelled";EndPlay();
    }
    internal override void CancelPlay(CharacterBody3D actor)
    {
        if(!PlayedBy(actor))return;
        if(IsInstanceValid(playArt)){ImportedTamagochi.MovePose(playArt!,0,false,false,false,false,false,false);playArt!.Rotation=Vector3.Zero;}
        CancelSession();
    }
    private protected override void EndPlay()
    {
        if(IsInstanceValid(playArt))playArt!.Rotation=Vector3.Zero;
        base.EndPlay();
        cooldown=8;tower.Clear();carried=-1;step=Step.Done;
        // The set is left where it lies; its centre is where the next Tamagochi heads for. Blocks that
        // flew too far are put back beside it so the set stays usable.
        var center=blocks.Aggregate(Vector3.Zero,(a,b)=>a+b.GlobalPosition)/Count;center.Y=Floor(center,center.Y+.3f);
        for(int i=0;i<Count;i++)
            if(Flat(blocks[i].GlobalPosition,center)>.7f || Flat(blocks[i].GlobalPosition,Site)>3)
            {var home=Site+new Vector3((i%3-1)*.11f,Size*.5f,(i/3-.5f)*.11f);blocks[i].GlobalPosition=home;falling[i]=false;}
        center=blocks.Aggregate(Vector3.Zero,(a,b)=>a+b.GlobalPosition)/Count;center.Y=Floor(center,center.Y+.3f);
        Position=center;settle=true;
    }

    public override bool PlayPose(CharacterBody3D actor,Node3D art)
    {
        if(player!=actor)return false;
        bool contact=carried>=0 && step is Step.Reach or Step.Lift or Step.Carry or Step.Place;
        // Admiring the tower claps the paws together: the same play grip covers it.
        bool paws=contact || step==Step.Admire;
        if(!paws)ReleasePlayGrip();
        if(!ImportedTamagochi.CanResetGripPose(art) || paws && !EnsurePlayGrip(art))return false;
        ImportedTamagochi.StandForAction(art);playArt=art;
        ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        // Look at the block in hand (or the one to pick), turn the body a little toward it, and lean down for low blocks.
        Vector3 focus=carried>=0 ? blocks[carried].GlobalPosition : tower.Count>0 ? blocks[tower[^1]].GlobalPosition : towerBase;
        var toward=focus-actor.Position;toward.Y=0;
        if(toward.LengthSquared()>.002f)actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,Mathf.Atan2(toward.X,toward.Z),.08f),0);
        float wantLean=Mathf.Clamp((.22f-(focus.Y-actor.Position.Y))*1.6f,0,.5f)*(step is Step.Admire or Step.Tumble ? .2f : 1);
        lean=Mathf.Lerp(lean,wantLean,.15f);art.Rotation=new(lean,0,0);
        if(contact)
        {
            var b=blocks[carried].GlobalPosition;var side=actor.GlobalBasis.X*(Size*.5f+.012f);
            float reach=step==Step.Reach ? Mathf.SmoothStep(0,1,Mathf.Clamp(stepTime/Math.Max(.01f,stepLength),0,1)) : 1;
            var rest=actor.Position+actor.GlobalBasis.Z*.12f+Vector3.Up*.16f;
            PlayHands(art,rest.Lerp(b-side,reach),rest.Lerp(b+side,reach));
        }
        else if(step==Step.Admire)
        {
            float clap=Mathf.Abs(Mathf.Sin(stepTime*9))*.035f;var c=actor.Position+actor.GlobalBasis.Z*.14f+Vector3.Up*.22f;
            PlayHands(art,c-actor.GlobalBasis.X*(.02f+clap),c+actor.GlobalBasis.X*(.02f+clap));
        }
        ImportedTamagochi.Attend(art,this,focus,60);
        return true;
    }

    // Simple fall physics for loose blocks: gravity, a short ray to the real floor, a little bounce and spin.
    private void Settle(float dt)
    {
        if(!IsInsideTree())return;
        for(int i=0;i<Count;i++)
        {
            var b=blocks[i];
            // Resting blocks (not the tower being built, not the one in hand) drop when their support is gone.
            if((settle || player!=null) && !falling[i] && i!=carried && !tower.Contains(i))
            {
                float floor=Floor(b.GlobalPosition,b.GlobalPosition.Y+.2f);
                // A block resting on another one keeps its place; one floating above nothing drops.
                if(b.GlobalPosition.Y-Size*.5f>floor+.01f && !blocks.Any(o=>o!=b && Flat(o.GlobalPosition,b.GlobalPosition)<Size*.6f && o.GlobalPosition.Y<b.GlobalPosition.Y-.01f))falling[i]=true;
                else if(b.GlobalPosition.Y-Size*.5f<floor)b.GlobalPosition=b.GlobalPosition with {Y=floor+Size*.5f};
            }
            if(!falling[i])continue;
            velocity[i]+=Vector3.Down*9.8f*dt;
            var next=b.GlobalPosition+velocity[i]*dt;
            var space=GetWorld3D().DirectSpaceState;
            var flat=new Vector3(next.X,b.GlobalPosition.Y,next.Z);
            if(space.IntersectRay(PhysicsRayQueryParameters3D.Create(b.GlobalPosition,flat,1)).Count>0){next.X=b.GlobalPosition.X;next.Z=b.GlobalPosition.Z;velocity[i].X=velocity[i].Z=0;}
            float ground=Floor(next,b.GlobalPosition.Y+.1f);
            // Land on the floor or on another resting block.
            foreach(var o in blocks)if(o!=b && Flat(o.GlobalPosition,next)<Size*.55f && o.GlobalPosition.Y<b.GlobalPosition.Y && Array.IndexOf(blocks,o) is var k && !falling[k] && k!=carried)ground=Math.Max(ground,o.GlobalPosition.Y+Size*.5f);
            if(next.Y-Size*.5f<=ground)
            {
                next.Y=ground+Size*.5f;
                if(velocity[i].Y<-1.2f){velocity[i].Y*=-.25f;velocity[i].X*=.5f;velocity[i].Z*=.5f;spin[i]*=.5f;}
                else{velocity[i]=Vector3.Zero;falling[i]=false;var r=b.Rotation;b.Rotation=new(0,r.Y,0);spin[i]=Vector3.Zero;}
            }
            b.GlobalPosition=next;b.Rotation+=spin[i]*dt;
        }
        if(player==null && !falling.Any(f=>f))settle=false;
    }
    private float Floor(Vector3 at,float from)
    {
        if(!IsInsideTree())return at.Y;
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(new Vector3(at.X,from+.3f,at.Z),new Vector3(at.X,from-2,at.Z),1,new Godot.Collections.Array<Rid>{GetRid()}));
        return hit.Count>0 ? ((Vector3)hit["position"]).Y : at.Y;
    }
    private float Gauss()
    {double u=1-random.NextDouble(),v=random.NextDouble();return (float)(Math.Sqrt(-2*Math.Log(u))*Math.Cos(Math.Tau*v));}
    private static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.X-b.X,a.Z-b.Z).Length();
}

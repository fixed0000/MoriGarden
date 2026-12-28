using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// A butterfly by day, a big firefly by night. It flutters by, somebody runs after it, a friend joins in, and in the end
// one of them jumps for it: now and then it sits down on the head of the Pet for a while. Pure play: nothing is caught.
internal sealed class MeadowChase
{
    internal enum Stage { Notice,Run,Leap,Hold,Miss,Watch }
    internal sealed class Runner(ExpeditionCompanion pet)
    {
        internal ExpeditionCompanion Pet { get; }=pet;
        internal ChaoAction? Action;
        internal Stage Stage;
        internal float Time,Look;
        internal bool Dropped,Lucky;
    }
    private const float Room=6.5f,WaitRoom=4,Shy=1.15f,HoldSeconds=5.2f,LeapSeconds=1.15f;
    private readonly Node3D world;
    private readonly ExpeditionNavigation nav;
    private readonly IReadOnlyList<ExpeditionCompanion> team;
    private readonly DiscoverySystem finds;
    private readonly List<Runner> runners=new();
    private readonly Random random;
    private MeadowFlyer? flyer;
    private Vector3 aim,centre,last;
    private float wait,age,tires,goalIn,aimIn,room;
    private bool leaving;
    internal bool Enabled { get; set; }=true;
    internal IReadOnlyList<Runner> Runners=>runners;
    internal MeadowFlyer? Flyer=>flyer;
    internal int Caught { get; private set; }
    internal int Missed { get; private set; }
    internal int Chases { get; private set; }
    internal MeadowChase(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed)
    { this.world=world;this.nav=nav;this.team=team;this.finds=finds;random=new(seed);wait=20+22*(float)random.NextDouble(); }

    // How gladly this Pet runs after something small and quick.
    internal static float Playful(PetState pet)
    {
        var t=ChaoPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.34f+.24f*t.Energetic+.16f*t.Curious+.12f*t.Carefree-.14f*ChaoFindReactions.Temper(pet).Timid+(60-pet.Fun)*.003f,.06f,.92f);
    }
    internal static float Luck(PetState pet)=>Math.Clamp(.34f+.30f*pet.RunAbility/990f+.12f*ChaoPersonalityActivityWeights.Normalize(pet.Personality).Energetic,.2f,.8f);
    private bool Free(ExpeditionCompanion pet)=>!pet.Busy && !pet.FollowingOrder && pet.ReadyForDiscovery && pet.Pet.State.CanAct && pet.Pet.State.Energy>32 && !finds.HasSession(pet) &&
        pet.Partner==null && !ChaoDecisionEngine.CriticalNeed(pet.Pet.State) && ExpeditionCompanion.Flat(pet.Body.Position,centre)<room+2;

    internal void Step(float dt,Vector3 middle,bool waiting,bool calm)
    {
        centre=middle;room=waiting ? WaitRoom : Room;
        if(flyer==null && runners.Count==0)
        {
            // It comes only to a team that takes its time, by day or in the dark, not at dusk.
            if(!Enabled || nav.Area!=WorldCatalog.Meadow || !calm || MeadowNight.Dark is >.3f and <.6f)return;
            if((wait-=dt)>0)return;
            if(!Appear()){wait=6;return;}
        }
        if(flyer!=null)Fly(dt);
        if(flyer!=null && !leaving && runners.Count==0 && age is >1.2f and <9 && (goalIn-=dt)<=0)
        {
            goalIn=.9f;
            foreach(var pet in team.OrderBy(p=>ExpeditionCompanion.Flat(p.Body.Position,flyer.Position)))
                if(ExpeditionCompanion.Flat(pet.Body.Position,flyer.Position)<5 && Free(pet) && random.NextDouble()<Playful(pet.Pet.State)*.6f){Join(pet);break;}
        }
        else if(flyer!=null && !leaving && runners.Count is >0 and <3 && runners[0].Stage==Stage.Run && (aimIn-=dt)<=0)
        {
            aimIn=1.6f;
            foreach(var pet in team)
                if(runners.All(r=>r.Pet!=pet) && ExpeditionCompanion.Flat(pet.Body.Position,runners[0].Pet.Body.Position)<6 && Free(pet) && random.NextDouble()<Playful(pet.Pet.State)*.5f){Join(pet);break;}
        }
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
        if(flyer!=null && !leaving && (runners.Count==0 && (age>10 || Chases>0 && tires<=0)))Leave();
    }
    private bool Appear()
    {
        var near=team.Where(p=>!p.Held && ExpeditionCompanion.Flat(p.Body.Position,centre)<room).ToArray();if(near.Length==0)return false;
        var by=near[random.Next(near.Length)].Body.Position;
        if(Spot(by,2.4f,4,null) is not {} spot)return false;
        flyer=new(MeadowNight.Dark>.5f,random.Next(MeadowFlyer.Paints.Length)){Position=spot+Vector3.Up*2.2f};world.AddChild(flyer);
        aim=spot;age=0;leaving=false;goalIn=0;aimIn=0;tires=6+6*(float)random.NextDouble();return true;
    }
    internal void AppearForCheck(Vector3 middle){centre=middle;room=Room;flyer?.QueueFree();flyer=null;Appear();}
    internal void Join(ExpeditionCompanion pet)
    {
        var runner=new Runner(pet);string what=flyer!.Glows ? "firefly" : "butterfly";
        pet.Partner=null;pet.Chasing=true;
        pet.Pet.State.ExpeditionDecision=new("Expedition / Play",new(new("Chase",what,ChaoFeasibility.Routine,"A "+what+" flies by",24),"Wants to run after it"),Array.Empty<ChaoOptionScore>());
        pet.SetIntent(ExpeditionIntent.Explore,pet.Body.Position,40,owner:nameof(MeadowChase),cancel:(outcome,why)=>{Drop(runner);pet.EndAction(runner.Action,outcome,why);});
        runner.Action=pet.Action;runners.Add(runner);
        if(runners.Count==1)Chases++;
        ChaoSounds.Play(pet.Art,"voice");
    }
    private void Drop(Runner runner)
    {
        if(runner.Dropped)return;runner.Dropped=true;runner.Pet.Chasing=false;
        ImportedChao.EndFindPose(runner.Pet.Art,runner);ImportedChao.ReleaseAttention(runner.Pet.Art,Owner(runner));Orb(runner)?.SetIdea(Owner(runner),null,false);
        if(flyer!=null && flyer.Seat==runner.Pet.Art){flyer.Seat=null;Leave();}
    }
    private void Finish(Runner runner,string result)
    {
        var pet=runner.Pet;Drop(runner);pet.EndAction(runner.Action,ChaoActionOutcome.Success,result);
        pet.SetIntent(ExpeditionIntent.Observe,pet.Body.Position,2);
    }
    internal void End()
    {
        foreach(var runner in runners.ToArray())Drop(runner);
        runners.Clear();if(flyer!=null && GodotObject.IsInstanceValid(flyer))flyer.QueueFree();flyer=null;wait=40;
    }
    private static ChaoAttentionOwner Owner(Runner runner)=>runner.Action is {} action ? new(nameof(MeadowChase),action.Id) : ChaoAttentionOwner.Runtime(nameof(MeadowChase));
    private static EmotionOrb? Orb(Runner runner)=>runner.Pet.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb);
    private void Leave(){if(leaving)return;leaving=true;if(flyer!=null){flyer.Seat=null;age=0;}}

    // Open dry ground that can be walked to in a straight line.
    private Vector3? Spot(Vector3 from,float least,float most,Vector3? away)
    {
        Vector3? best=null;float worth=float.NegativeInfinity;
        for(int i=0;i<14;i++)
        {
            float angle=(float)random.NextDouble()*Mathf.Tau,far=Mathf.Lerp(least,most,(float)random.NextDouble());
            var p=from+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*far;p.Y=nav.Height(p.X,p.Z);
            if(ExpeditionCompanion.Flat(p,centre)>room)continue;
            bool open=true;for(int k=1;k<=4 && open;k++){var q=from.Lerp(p,k/4f);q.Y=nav.Height(q.X,q.Z);open=nav.Safe(q);}
            if(!open)continue;
            float score=(float)random.NextDouble()*1.2f+(away is {} a ? ExpeditionCompanion.Flat(p,a) : 0);
            if(score>worth){worth=score;best=p;}
        }
        return best;
    }
    private void Fly(float dt)
    {
        if(!GodotObject.IsInstanceValid(flyer)){End();return;}
        var f=flyer!;age+=dt;
        if(leaving)
        {
            f.Position+=new Vector3(Mathf.Sin(age*3)*.5f,1.1f+age*.5f,Mathf.Cos(age*2.3f)*.5f)*dt;f.Shown=1-Mathf.SmoothStep(1.4f,2.6f,age);
            if(age>2.6f){f.QueueFree();flyer=null;wait=50+60*(float)random.NextDouble();tires=0;}
            return;
        }
        f.Shown=Mathf.SmoothStep(0,.8f,age);
        if(f.Seat!=null)return;
        var running=runners.Where(r=>r.Stage==Stage.Run).ToArray();
        if(running.Length>0)tires-=dt;
        var nearest=running.OrderBy(r=>ExpeditionCompanion.Flat(r.Pet.Body.Position,f.Position)).FirstOrDefault();
        float gap=nearest==null ? 9 : ExpeditionCompanion.Flat(nearest.Pet.Body.Position,f.Position);
        bool tired=tires<=0 && Chases>0,leapt=runners.Any(r=>r.Stage==Stage.Leap);
        // It keeps just out of reach, waits teasingly, and at last grows careless.
        if(!tired && !leapt && (gap<Shy && ExpeditionCompanion.Flat(aim,f.Position)<.8f || nearest==null && ExpeditionCompanion.Flat(aim,f.Position)<.25f))
            aim=Spot(f.Position with{Y=nav.Height(f.Position.X,f.Position.Z)},1.5f,3.4f,nearest?.Pet.Body.Position) ?? aim;
        float height=tired || leapt ? .46f : .62f+.14f*Mathf.Sin(age*1.7f);
        var goal=aim+new Vector3(.22f*Mathf.Sin(age*2.1f),height+.05f*Mathf.Sin(age*7),.22f*Mathf.Cos(age*1.6f));
        var step=goal-f.Position;float speed=nearest==null ? .75f : tired ? .45f : Mathf.Lerp(1.9f,.8f,Mathf.Clamp((gap-Shy)/1.5f,0,1));
        f.Fly(step.LimitLength(speed)*Mathf.Min(1,dt*2.4f),dt);
    }
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;var state=pet.Pet.State;
        if(runner.Dropped)return;
        if(!pet.Lifecycle.Owns(runner.Action) || pet.Held || pet.InFlight || pet.Crossing || !state.CanAct || state.Energy<18 || ExpeditionCompanion.Flat(pet.Body.Position,centre)>room+4.5f || flyer==null && runner.Stage is not (Stage.Miss or Stage.Watch))
        {
            bool own=pet.Lifecycle.Owns(runner.Action);Drop(runner);
            if(own){pet.EndAction(runner.Action,ChaoActionOutcome.Cancelled,"The chase is over");if(!pet.Held && !pet.InFlight)pet.SetIntent(ExpeditionIntent.Observe,pet.Body.Position,1);}
            return;
        }
        runner.Time+=dt;pet.HoldSocial(6);if(flyer!=null)last=flyer.GlobalPosition;var at=last;
        void Enter(Stage stage){runner.Stage=stage;runner.Time=0;ImportedChao.EndFindPose(pet.Art,runner);if(stage!=Stage.Run)pet.UpdateGoal(pet.Body.Position);}
        void Show(ChaoFindGesture gesture,float seconds)
        {
            ImportedChao.ReleaseAttention(pet.Art,Owner(runner));ImportedChao.FindPose(pet.Art,runner,gesture,runner.Time,seconds,runner.Action);
            if(ImportedChao.FindSound(gesture,runner.Time-dt,runner.Time) is {} cue)ChaoSounds.Play(pet.Art,cue);
        }
        switch(runner.Stage)
        {
            case Stage.Notice:
                pet.Face(at,dt*2);Orb(runner)?.SetIdea(Owner(runner),"!",false,runner.Action);Show(ChaoFindGesture.Spot,1);
                if(runner.Time>=1){Orb(runner)?.SetIdea(Owner(runner),null,false);Enter(Stage.Run);}
                break;
            case Stage.Run:
                ImportedChao.Express(pet.Art,runner,ChaoExpression.Delighted,.3f,action:runner.Action);ImportedChao.Attend(pet.Art,Owner(runner),at,80,action:runner.Action);
                if((runner.Look-=dt)<=0)
                {
                    runner.Look=.18f;var ground=at with{Y=nav.Height(at.X,at.Z)};
                    // Two runners come from different sides.
                    int turn=runners.IndexOf(runner);if(turn>0){var side=(ground-pet.Body.Position).Normalized().Cross(Vector3.Up)*(turn==1 ? .5f : -.5f);if(nav.Safe(ground+side))ground+=side;}
                    if(nav.Safe(ground))pet.UpdateGoal(ground);
                }
                if(runners.Any(r=>r!=runner && r.Stage==Stage.Hold)){Enter(Stage.Watch);break;}
                if(tires<=0 && ExpeditionCompanion.Flat(pet.Body.Position,at)<.46f && runners.All(r=>r.Stage!=Stage.Leap)){runner.Lucky=random.NextDouble()<Luck(state);Enter(Stage.Leap);break;}
                if(runner.Time>26)Finish(runner,"Lost sight of it");
                break;
            case Stage.Leap:
                pet.Face(at,dt*3);Show(ChaoFindGesture.Leap,LeapSeconds);
                if(runner.Time<LeapSeconds*.62f)break;
                if(runner.Lucky)
                {
                    if(runner.Time<LeapSeconds)break; // it settles once the Pet stands again
                    Caught++;flyer!.Seat=pet.Art;Enter(Stage.Hold);Reward(pet,true);
                }
                else {Missed++;Enter(Stage.Miss);Reward(pet,false);Leave();}
                break;
            case Stage.Hold:
                Orb(runner)?.SetIdea(Owner(runner),"♥",true,runner.Action);Show(runner.Time<2.6f ? ChaoFindGesture.Gaze : ChaoFindGesture.Smile,runner.Time<2.6f ? 2.6f : HoldSeconds);
                if(runner.Time>=HoldSeconds){Orb(runner)?.SetIdea(Owner(runner),null,false);flyer!.Seat=null;Leave();Finish(runner,"It sat on its head");}
                break;
            case Stage.Miss:
                Show(runner.Time<1.3f ? ChaoFindGesture.Spot : ChaoFindGesture.Wave,runner.Time<1.3f ? 1.3f : 3);if(runner.Time>=3)Finish(runner,"It flew away");break;
            case Stage.Watch:
                pet.Face(at,dt*2);Show(ChaoFindGesture.Wonder,3.4f);if(runner.Time>=3.4f)Finish(runner,"Watched a friend");break;
        }
        if(leaving && runner.Stage==Stage.Run && !runner.Dropped)Enter(Stage.Miss);
    }
    private void Reward(ExpeditionCompanion pet,bool sat)
    {
        string what=flyer!.Glows ? "firefly" : "butterfly",id="chase-"+Chases+"-"+pet.Pet.Id+"-"+finds.Now.ToString("R",System.Globalization.CultureInfo.InvariantCulture);var state=pet.Pet.State;
        state.EnjoyPlay(sat ? 12 : 7,"chase",id);if(sat)state.Delight(2,"chase",id);
        state.History.Record(ChaoMemoryKind.Pleasant,"chase-"+what,nav.Area,sat ? $"A {what} sat down on its head after a long chase." : $"Ran after a {what} until it flew away.",sat ? .75f : .4f,sat ? .6f : .35f);
        finds.Tell(state.Name+(sat ? $" · A {what} sat down on its head!" : $" · Ran after a {what}"),sat ? ChaoFindFeeling.Loves : ChaoFindFeeling.Likes);
    }
}
// The small creature itself.
internal partial class MeadowFlyer : Node3D
{
    internal static readonly Color[] Paints={new("f59a3c"),new("6fb6ee"),new("f2d24a"),new("e88fb4")};
    internal bool Glows { get; }
    internal float Shown { set { shown=value; } }
    private Node3D? seat;
    internal Node3D? Seat { get=>seat; set { seat=value;landing=0; } }
    private readonly Node3D body=new();
    private readonly Node3D[] wings=new Node3D[2];
    private MeshInstance3D? glow;
    private OmniLight3D? light;
    private float time,shown,landing;
    internal MeadowFlyer(){}
    internal MeadowFlyer(bool glows,int colour)
    {
        Glows=glows;Name="MeadowFlyer";AddChild(body);Scale=Vector3.One*.01f;
        if(glows)
        {
            glow=new(){Mesh=new QuadMesh{Size=Vector2.One*.15f},CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,
                BillboardMode=BaseMaterial3D.BillboardModeEnum.Enabled,BillboardKeepScale=true,AlbedoTexture=FindLife.Dot(),AlbedoColor=new("f4ff9a") }};body.AddChild(glow);
            light=new(){LightColor=new("e8ff8c"),LightEnergy=.7f,OmniRange=1.7f,ShadowEnabled=false};body.AddChild(light);return;
        }
        var paint=new StandardMaterial3D { AlbedoColor=Paints[colour%Paints.Length],CullMode=BaseMaterial3D.CullModeEnum.Disabled,Roughness=.8f,VertexColorUseAsAlbedo=true };
        for(int i=0;i<2;i++){wings[i]=new MeshInstance3D { Mesh=Wing(i==0 ? 1 : -1),MaterialOverride=paint,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Scale=Vector3.One*2.1f };body.AddChild(wings[i]);}
        body.AddChild(new MeshInstance3D { Mesh=new CapsuleMesh{Radius=.007f,Height=.075f,RadialSegments=8,Rings=3},RotationDegrees=new(90,0,0),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=new StandardMaterial3D { AlbedoColor=new("4b3a30"),Roughness=.9f } });
    }
    // A round fore wing and hind wing with a dark rim and a pale spot, hinged at the body.
    private static Mesh Wing(float side)
    {
        var mesh=new SurfaceTool();mesh.Begin(Mesh.PrimitiveType.Triangles);
        void Petal(Vector2 centre,Vector2 size,float turn,float lift)
        {
            const int steps=18;Vector3 At(int i,float k){float a=Mathf.Tau*i/steps;var p=centre+new Vector2(Mathf.Cos(a)*size.X*(1+.12f*Mathf.Cos(a)),Mathf.Sin(a)*size.Y).Rotated(turn)*k;return new(p.X*side,lift,p.Y);}
            void Tri(Color c,params Vector3[] points){foreach(var p in points){mesh.SetColor(c);mesh.SetNormal(Vector3.Up);mesh.AddVertex(p);}}
            Color rim=new(.20f,.15f,.15f),pale=new(1,1,1);
            for(int i=0;i<steps;i++)
            {
                Tri(pale,At(0,0),At(i,.80f),At(i+1,.80f));Tri(rim,At(i,.80f),At(i,1),At(i+1,1));Tri(rim,At(i,.80f),At(i+1,1),At(i+1,.80f));
            }
        }
        Petal(new(.028f,-.020f),new(.031f,.019f),-.62f,.0008f);Petal(new(.021f,.018f),new(.021f,.016f),.55f,0);return mesh.Commit();
    }
    internal void Fly(Vector3 step,float dt)
    {
        Position+=step;
        if(new Vector2(step.X,step.Z).Length()>.0008f)Rotation=new(0,Mathf.LerpAngle(Rotation.Y,Mathf.Atan2(-step.X,-step.Z),1-Mathf.Exp(-6*dt)),0);
    }
    public override void _Process(double delta)
    {
        time+=(float)delta;bool sits=seat!=null && IsInstanceValid(seat);
        if(sits && seat!.FindChild("HeadPivot",true,false) is Node3D head)
        {
            landing=Mathf.Min(1,landing+(float)delta*2.2f);
            var place=head.ToGlobal(new(0,Perch.Y,Perch.Z));GlobalPosition=GlobalPosition.Lerp(place,landing<1 ? 1-Mathf.Exp(-7*(float)delta) : 1);
            Rotation=new(0,Mathf.LerpAngle(Rotation.Y,head.GlobalRotation.Y+Mathf.Pi,1-Mathf.Exp(-5*(float)delta)),0);
        }
        Scale=Vector3.One*Mathf.Max(.01f,shown);
        float beat=sits && landing>=1 ? .75f+.45f*Mathf.Sin(time*2.6f) : .35f+.95f*Mathf.Sin(time*19);
        if(wings[0]!=null){wings[0].Rotation=new(0,0,beat);wings[1].Rotation=new(0,0,-beat);}
        if(glow!=null){float pulse=.72f+.28f*Mathf.Sin(time*3.1f);glow.Scale=Vector3.One*pulse;light!.LightEnergy=.75f*pulse*shown;}
    }
    internal static readonly Vector3 Perch=new(0,.172f,.045f);
}

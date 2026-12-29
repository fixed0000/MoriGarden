using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// Standalone Tamagochi arm, body and prop check (res://TamagochiArmReview.tscn, user argument --arm-check).
// Never instantiates GardenGame, a save store or the editor bridge: every Tamagochi is built from a
// fresh test PetState (Mori-like and residents of each form). It drives the real instrument,
// toy, social, climbing, karate, getting-up and everyday poses, measures every frame —
// limb joints against the body, attachment points against the real body surfaces, props
// against the real body/head/feet surfaces, floor contact, scale, finite values — and captures
// front/side/back pictures and frame sequences into artifacts/arm-check/.
public partial class TamagochiArmReview : Node3D
{
    private CharacterBody3D actor=null!,partner=null!;
    private ImportedTamagochi art=null!,partnerArt=null!;
    private PetState pet=null!,partnerPet=null!;
    private Camera3D camera=null!;
    private Label caption=null!;
    private string directory="";
    private readonly StringBuilder report=new();
    private int failures;
    private const float Dt=1f/60;
    private static readonly string[] Paws={"PaddleL","PaddleR"},Feet={"FootL","FootR"};

    private sealed record Form(string Name,string Color,Func<PetState> State);
    private static readonly Form[] Forms=
    {
        new("Mori (main Tamagochi, child)","Default",()=>new PetState{Name="Mori",Run=600,Energy=100,Fun=0}),
        new("Blue resident (child)","Blue",()=>new PetState{Name="Blue",Run=600,Energy=100,Fun=0,GardenSeconds=4000}),
        new("Green resident (adult)","Green",()=>new PetState{Name="Green",Run=600,Energy=100,Fun=0,GardenSeconds=20000,Form="sprout"}),
        new("Black resident (power)","Black",()=>new PetState{Name="Black",Run=600,Energy=100,Fun=0,GardenSeconds=20000,Form="stone"}),
        new("Yellow resident (fly)","Yellow",()=>new PetState{Name="Yellow",Run=600,Energy=100,Fun=0,GardenSeconds=20000,Form="comet"}),
    };

    private sealed class Run
    {
        public Action<int> Step=_=>{};public Action End=()=>{};public bool Pair;
        public Node3D? Prop;        // the item in the paws, tested against the body surfaces
        public bool PropEnds;       // the item is put down by the game itself before the end
        public bool Floor;          // ground contact is checked (getting up, lying)
        public bool Sport;          // karate sport clips (their own rig)
    }
    private sealed record Act(string Name,int Frames,int ShotFrame,Func<TamagochiArmReview,Run> Begin,int Sequence=0);
    private static readonly Act[] Acts=
    {
        new("electric guitar",150,70,r=>r.Toy(new ToyCar{IsElectricGuitar=true}),10),
        new("electric guitar to the end",130,20,r=>r.Toy(new ToyCar{IsElectricGuitar=true},finishAt:40),6),
        new("flute",150,70,r=>r.Toy(new ToyCar{IsFlute=true})),
        new("synthesizer",150,70,r=>r.Toy(new ToyCar{IsSynthesizer=true})),
        new("drums",150,70,r=>r.Toy(new ToyCar{IsDrums=true})),
        new("rattle (full shake, put down)",290,50,r=>r.Toy(new ToyCar{IsRattle=true},natural:true),6),
        new("rattle interrupted",90,40,r=>r.Toy(new ToyCar{IsRattle=true})),
        new("building blocks",260,120,r=>r.Toy(new BuildingBlocks())),
        new("carrying drums",90,45,r=>r.Carry(new ToyCar{IsDrums=true})),
        new("carrying synthesizer",90,45,r=>r.Carry(new ToyCar{IsSynthesizer=true})),
        new("carrying flute",90,45,r=>r.Carry(new ToyCar{IsFlute=true})),
        new("carrying rattle",90,45,r=>r.Carry(new ToyCar{IsRattle=true})),
        new("handshake",216,100,r=>r.Handshake()),
        new("race climb",150,60,r=>r.Climb()),
        new("garden climb and pull-up",150,60,r=>r.WallClimb()),
        new("karate meditation",120,60,r=>r.Plain((a,f)=>ImportedTamagochi.MeditationPose(a,f*Dt,false))),
        new("ball hit",90,9,r=>r.BallHit()),
        new("ball held, raised for a toss and lowered",150,60,r=>r.BallHold()),
        new("eating",90,30,r=>r.Plain((a,f)=>ImportedTamagochi.EatPose(a,f*Dt))),
        new("receiving an item",60,30,r=>r.Plain((a,f)=>ImportedTamagochi.ReceivePose(a,.85f))),
        new("held by the player",90,45,r=>r.Plain((a,f)=>ImportedTamagochi.HeldPose(a,f*Dt))),
        new("lying back (clouds)",90,60,r=>r.Plain((a,f)=>ImportedTamagochi.CloudPose(a,f*Dt,Mathf.Clamp(f/40f,0,1)),floor:true)),
        new("getting up after sleep",190,100,r=>r.RiseAfterSleep(),8),
        new("getting up from a crawl",170,75,r=>r.RiseFromCrawl(),8),
        new("getting up after a fall",160,140,r=>r.RiseAfterFall(),8),
        new("race trip and getting up",120,90,r=>r.RaceTrip(),8),
        new("karate knockdown and getting up",0,0,r=>r.KarateDown(),8),
    };

    public override void _Ready()
    {
        PhysicsInterpolationMode=PhysicsInterpolationModeEnum.Off;
        GetWindow().Title="Tamagochi Arm & Body Review — MoriGarden (test Tamagochi only, no saves)";
        AddChild(new WorldEnvironment{Environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("33494a"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,AmbientLightEnergy=.75f}});
        AddChild(new DirectionalLight3D{RotationDegrees=new(-40,-35,0),LightEnergy=.8f,ShadowEnabled=true});
        GardenArt.Shape(this,new PlaneMesh{Size=new(40,40)},new(0,-.003f,0),Vector3.One,new("a1a79a"));
        ZoneArt.Solid(this,new(0,-.10f,0),new(40,.2f,40));
        // Climbing wall, away from the other actions.
        ZoneArt.Solid(this,new(4,.6f,.27f),new(1.2f,1.2f,.1f));
        GardenArt.Shape(this,new BoxMesh{Size=new(1.2f,1.2f,.1f)},new(4,.6f,.27f),Vector3.One,new("8d7a5f"));
        actor=new CharacterBody3D{Name="ArmTestTamagochi"};AddChild(actor);
        partner=new CharacterBody3D{Name="ArmTestPartner"};AddChild(partner);
        camera=new Camera3D{Current=true,Fov=40};AddChild(camera);
        var layer=new CanvasLayer();AddChild(layer);
        caption=new Label{Position=new(20,14),Size=new(1200,60)};caption.AddThemeFontSizeOverride("font_size",22);layer.AddChild(caption);
        if(OS.GetCmdlineUserArgs().Contains("--arm-probe")){CallDeferred(nameof(Probe));return;}
        if(OS.GetCmdlineUserArgs().Contains("--prop-search")){CallDeferred(nameof(PropSearch));return;}
        if(OS.GetCmdlineUserArgs().Contains("--arm-check"))CallDeferred(nameof(StartCheck));else CallDeferred(nameof(StartShowcase));
    }

    // Prints the model hierarchy and limb mesh extents (art space) for analysis.
    private void Probe()
    {
        Build(Forms[0]);Idle(5);
        void Walk(Node node,int depth)
        {
            if(node is Node3D n)
            {
                string extra="";
                if(n is MeshInstance3D m && m.Mesh!=null)
                {
                    var v=new List<Vector3>();for(int s=0;s<m.Mesh.GetSurfaceCount();s++)v.AddRange(m.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array());
                    var a=v.Select(p=>art.ToLocal(m.ToGlobal(p))).ToArray();
                    extra=$" verts {v.Count} art-min {new Vector3(a.Min(p=>p.X),a.Min(p=>p.Y),a.Min(p=>p.Z))} art-max {new Vector3(a.Max(p=>p.X),a.Max(p=>p.Y),a.Max(p=>p.Z))}";
                }
                GD.Print($"PROBE {new string(' ',depth*2)}{n.Name} [{n.GetClass()}] pos {n.Position} rot {n.Rotation} scale {n.Scale}{extra}");
            }
            foreach(var c in node.GetChildren())if(depth<3)Walk(c,depth+1);
        }
        Walk(art,0);GetTree().Quit();
    }
    private void StartCheck()=>_=RunCheck();
    private void StartShowcase()=>_=Showcase();

    // ---------- Building the test Tamagochi ----------
    private void Build(Form form)
    {
        foreach(var body in new[]{actor,partner})foreach(var child in body.GetChildren())if(child is ImportedTamagochi old){body.RemoveChild(old);old.Free();}
        foreach(var child in GetChildren().OfType<ToyCar>().ToArray()){RemoveChild(child);child.Free();}
        pet=form.State();partnerPet=Forms[1].State();
        art=Model(actor,pet,form.Color,"arm-test");partnerArt=Model(partner,partnerPet,"Blue","arm-partner");
        Place(actor,Vector3.Zero,0);Place(partner,new(0,0,-30),0);partnerArt.Visible=false;
    }
    private static ImportedTamagochi Model(CharacterBody3D body,PetState state,string color,string id)
    {
        var model=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(body,state,color);
        model.SetPhysicsProcess(false);ImportedTamagochi.ApplyDevelopment(model,state);ImportedTamagochi.BindPresentation(model,state,false,id);
        return model;
    }
    private static void Place(Node3D body,Vector3 at,float yaw){body.Position=at;body.Rotation=new(0,yaw,0);}
    private void Frame(ImportedTamagochi model){model._PhysicsProcess(Dt);}
    private void Idle(int frames,bool walk=false)
    {
        for(int f=0;f<frames;f++)
        {
            if(walk)actor.Position+=actor.GlobalBasis.Z*.6f*Dt;
            ImportedTamagochi.MovePose(art,0,walk,false,false,false,false,false);Frame(art);
            if(partnerArt.Visible){ImportedTamagochi.MovePose(partnerArt,0,false,false,false,false,false,false);Frame(partnerArt);}
        }
    }

    // ---------- The real actions ----------
    private Run Toy(ToyCar toy,bool natural=false,int finishAt=-1)
    {
        if(toy is BuildingBlocks)Place(actor,BuildingBlocks.KitHome+new Vector3(0,0,-.30f),0);
        AddChild(toy);if(toy is not BuildingBlocks)toy.Position=actor.Position+actor.GlobalBasis.Z*.25f;pet.Fun=0;
        if(!toy.BeginPlay(actor,pet))throw new Exception("The "+toy.ItemName+" did not start");
        return new Run{Prop=toy is BuildingBlocks ? null : toy,PropEnds=natural || finishAt>=0,
            Step=f=>{if(f==finishAt)toy.FastForward(.3f);toy.Advance(Dt);if(toy.PlayedBy(actor))toy.PlayPose(actor,art);else ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);},
            End=()=>{toy.CancelPlay(actor);RemoveChild(toy);toy.QueueFree();}};
    }
    private Run Carry(ToyCar toy)
    {
        AddChild(toy);
        return new Run{Prop=toy,Step=_=>{actor.Position+=actor.GlobalBasis.Z*.5f*Dt;ImportedTamagochi.MovePose(art,0,true,false,false,false,false,false);toy.HoldByTamagochi(actor,art);},End=()=>{RemoveChild(toy);toy.QueueFree();}};
    }
    private Run Plain(Action<ImportedTamagochi,int> pose,bool floor=false)=>new(){Floor=floor,Step=f=>pose(art,f),End=()=>ImportedTamagochi.StandForAction(art)};
    private Run BallHit()
    {
        var ball=actor.Position+actor.GlobalBasis.Z*.26f+Vector3.Up*.17f;
        return new Run{Step=f=>ImportedTamagochi.BallHitPose(art,ball+Vector3.Up*.02f*Mathf.Sin(f*.2f),(f%40)/30f),End=()=>ImportedTamagochi.StandForAction(art)};
    }
    // The vertical-ball hold with the game's own geometry: both paws on the ball, swung between
    // the carry and the raised (toss/catch) points; the ball is tested against the body surfaces.
    private Run BallHold()
    {
        var ball=new ToyCar{IsBeachBall=true};AddChild(ball);
        // As in the game, the eyes are already on the ball (TamagochiGrip.Look during the pickup)
        // before it is held: the head settles on the clamped gaze first.
        for(int f=0;f<20;f++){ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);TamagochiGrip.Look(art,this,ToyCar.HoldCentre(actor,art,false),70);Frame(art);}
        return new Run{Prop=ball,Step=f=>
        {
            ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
            float k=.5f-.5f*Mathf.Cos(f*.07f);
            var centre=ToyCar.HoldCentre(actor,art,false).Lerp(ToyCar.HoldCentre(actor,art,true),k);
            ball.Position=centre-Vector3.Up*ToyCar.BallRadius;
            var (l,r)=ToyCar.HoldContacts(actor,art,centre);ImportedTamagochi.InstrumentHands(art,l,r);TamagochiGrip.Look(art,this,centre,70);
        },End=()=>{RemoveChild(ball);ball.QueueFree();ImportedTamagochi.StandForAction(art);}};
    }
    // Pillar/rock climbing in the garden: up the face, then the pull-up over the edge.
    private Run WallClimb()
    {
        Place(actor,new(4,0,0),0);
        float climbed=0;
        return new Run{Step=f=>{climbed+=.3f*Dt;ImportedTamagochi.WallClimbPose(art,climbed*14,f<100 ? -1 : (f-100)/50f,false);},End=()=>{ImportedTamagochi.StandForAction(art);}};
    }
    private Run Climb()
    {
        Place(actor,new(4,0,0),0);
        float travelled=0;
        return new Run{Step=f=>{travelled+=.45f*Dt;ImportedTamagochi.RaceClimb(art,travelled*14);},End=()=>{ImportedTamagochi.StandForAction(art);}};
    }
    // Mirrors TamagochiIntroductions: raise .5 s, shake 2 s (then interrupted), lower .5 s.
    private Run Handshake()
    {
        const float distance=TamagochiIntroductions.ShakeDistance;
        static Vector3 Hand(Vector3 a,Vector3 b,float t=float.NaN)=>TamagochiIntroductions.HandPoint(a,b,t);
        Place(actor,new(-distance/2,0,0),Mathf.Pi/2);Place(partner,new(distance/2,0,0),-Mathf.Pi/2);partnerArt.Visible=true;
        return new Run{Pair=true,Step=f=>
        {
            float t=f*Dt;var a=actor.GlobalPosition;var b=partner.GlobalPosition;
            if(t<.5f){float w=Mathf.SmoothStep(0,1,t/.5f);foreach(var m in new[]{art,partnerArt})ImportedTamagochi.HandshakePose(m,Hand(a,b),w);}
            else if(t<2.5f){foreach(var m in new[]{art,partnerArt})ImportedTamagochi.HandshakePose(m,Hand(a,b,t-.5f));}
            else{float w=1-Mathf.SmoothStep(0,1,Mathf.Clamp((t-2.5f)/.5f,0,1));foreach(var m in new[]{art,partnerArt})ImportedTamagochi.HandshakePose(m,Hand(a,b),w);}
            Frame(partnerArt);
        },End=()=>{}};
    }
    // Lies down and sleeps, then the garden's TamagochiRising gets it up.
    private Run RiseAfterSleep()
    {
        var rising=new TamagochiRising();
        return new Run{Floor=true,Step=f=>
        {
            if(f<40)ImportedTamagochi.LieDown(art,f/40f);
            else if(f<90)ImportedTamagochi.SleepPose(art,f*Dt,50);
            else{if(f==90)rising.Begin(art);if(!rising.Step(art,Dt))ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);}
        },End=()=>rising.Cancel()};
    }
    // Crawls (a Tamagochi that cannot walk yet), then TamagochiRising gets it up from all fours.
    private Run RiseFromCrawl()
    {
        var rising=new TamagochiRising();var crawler=new PetState{Run=0,GardenSeconds=pet.GardenSeconds,Form=pet.Form};
        ImportedTamagochi.ApplyDevelopment(art,crawler);
        return new Run{Floor=true,Step=f=>
        {
            if(f<60){actor.Position+=actor.GlobalBasis.Z*.35f*Dt;ImportedTamagochi.MovePose(art,0,true,false,false,false,false,false);}
            else{if(f==60){ImportedTamagochi.ApplyDevelopment(art,pet);rising.Begin(art);}if(!rising.Step(art,Dt))ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);}
            // The garden check (LandscapeChecks): 0.05 s into getting up, the paws are off the ground.
            if(f==63)crawlPawLift=Paws.Min(n=>PawBottom(art,n))-FloorUnder(actor);
        },End=()=>{rising.Cancel();ImportedTamagochi.ApplyDevelopment(art,pet);}};
    }
    private float crawlPawLift=float.NaN;
    private static float PawBottom(ImportedTamagochi model,string name)
    {
        var mesh=ImportedTamagochi.LimbMesh(Limb(model,name))!;var box=mesh.GetAabb();float bottom=float.MaxValue;
        for(int i=0;i<8;i++)bottom=Mathf.Min(bottom,(mesh.GlobalTransform*box.GetEndpoint(i)).Y);
        return bottom;
    }
    // A hard landing in the garden: TamagochiMotion.Recover's exact sequence (2.4 s face down, then up).
    private Run RiseAfterFall()
    {
        float recovery=2.4f;
        return new Run{Floor=true,Step=f=>
        {
            if(recovery<=0){ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);return;}
            float flat=Mathf.SmoothStep(0,1,Mathf.Clamp((recovery-2)/.40f,0,1));recovery=Mathf.Max(0,recovery-Dt);
            ImportedTamagochi.StandUpPose(art,Quaternion.FromEuler(new(Mathf.Pi/2,0,0)),Vector3.Up*.16f,1-flat);
        }};
    }
    // A tripped racer: the race's own TripPose (fall 1.2 s, rise .6 s), then the run pose.
    private Run RaceTrip()=>new(){Floor=true,Step=f=>
    {
        float age=f*Dt;
        if(age<1.8f){ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);ImportedTamagochi.TripPose(art,age<1.2f ? RaceAction.Fall : RaceAction.Rise,age);}
        else ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
    }};
    // Karate: knocked down, then the authored getting-up clip (sport rig).
    private Run KarateDown()
    {
        var down=SportMotions.Find("karate_knockdown")!;var up=SportMotions.Find("karate_rise")!;
        return new Run{Sport=true,Floor=true,Step=f=>
        {
            float t=f*Dt;
            if(t<down.Seconds)ImportedTamagochi.ApplySportMotion(art,down,t);
            else if(t<down.Seconds+up.Seconds)ImportedTamagochi.ApplySportMotion(art,up,t-down.Seconds);
            else{ImportedTamagochi.EndSportMotion(art);ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);}
        },End=()=>ImportedTamagochi.EndSportMotion(art)};
    }
    private static int Frames(Act act)=>act.Frames>0 ? act.Frames : (int)((SportMotions.Find("karate_knockdown")!.Seconds+SportMotions.Find("karate_rise")!.Seconds)*60)+20;

    // ---------- Measurements ----------
    private sealed class Stats
    {
        public float MaxScaleError,MaxGapRatio,MaxShoulderShift,MaxExitStep,MaxActionStep,RepeatError,RestError;
        public float MaxJointShift,MaxFootShift,MaxAttachGrowth,MaxPropTurn,MaxPropStep,MinLowest=float.MaxValue,MaxLowest=float.MinValue,PropUpright=1;
        public int Connectors,AddedMeshes,NonFinite,ReachFrames,PropInside,PropFrames;
        public string Worst="",AttachWorst="",InsideWorst="";
    }
    private sealed class Rest
    {
        public (Vector3 Position,Vector3 Scale,Transform3D Idle)[] Paws=null!;
        public Vector3[] Feet=null!;
        public float[] Attach=null!;
        public int Meshes;
    }
    private static Node3D Limb(ImportedTamagochi model,string name)=>(Node3D)model.FindChild(name,true,false);
    // Where a limb meets the body: its joint node (shoulder of a paddle, top of a foot).
    private static Vector3 AttachPoint(ImportedTamagochi model,string name)=>Limb(model,name).GlobalPosition;
    private static readonly string[] Limbs={"PaddleL","PaddleR","FootL","FootR"};
    private static float[] AttachDistances(ImportedTamagochi model)
    {
        var solid=TamagochiBodyGeometry.Capture(model);
        return Limbs.Select(n=>solid.TorsoDistance(AttachPoint(model,n))).ToArray();
    }
    private Rest Baseline(ImportedTamagochi model)=>new()
    {
        Paws=Paws.Select(n=>{var p=Limb(model,n);return (p.Position,p.Scale,p.Transform);}).ToArray(),
        Feet=Feet.Select(n=>Limb(model,n).Position).ToArray(),
        Attach=AttachDistances(model),
        Meshes=model.FindChildren("*","MeshInstance3D",true,false).Count,
    };
    private static Vector3 Tip(Node3D paw)=>paw.ToGlobal(ImportedTamagochi.PaddleTipLocal(paw));
    private static int ConnectorCount(Node model)=>model.FindChildren("*","MeshInstance3D",true,false).Count(n=>n.Name.ToString().StartsWith("InstrumentArm") ||
        n is MeshInstance3D m && m.Mesh is CylinderMesh && m.GetParent()?.FindChild("PaddleL",false,false)!=null);
    private static float FloorUnder(Node3D body)
    {
        var hit=body.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(body.GlobalPosition+Vector3.Up*.3f,body.GlobalPosition-Vector3.Up*.6f,1));
        return hit.Count>0 ? ((Vector3)hit["position"]).Y : 0;
    }

    private void MeasureFrame(ImportedTamagochi model,Rest rest,Stats s,Run run,int frame,Vector3[]? previous,out Vector3[] tips,bool exiting,ref Transform3D? propBefore)
    {
        tips=new Vector3[2];
        for(int i=0;i<2;i++)
        {
            var paw=Limb(model,Paws[i]);
            for(int k=0;k<3;k++)s.MaxScaleError=Mathf.Max(s.MaxScaleError,Mathf.Abs(paw.Scale[k]/rest.Paws[i].Scale[k]-1));
            if(!paw.Transform.IsFinite())s.NonFinite++;
            tips[i]=model.ToLocal(Tip(paw)); // relative to the body: body lean and travel are not arm motion
            if(previous!=null){float step=tips[i].DistanceTo(previous[i]);if(exiting)s.MaxExitStep=Mathf.Max(s.MaxExitStep,step);else s.MaxActionStep=Mathf.Max(s.MaxActionStep,step);}
            var (pivot,_,length)=ImportedTamagochi.ArmAtRest(model,paw);
            s.MaxJointShift=Mathf.Max(s.MaxJointShift,paw.Position.DistanceTo(pivot)/length);
            // Grip contact is judged once the item is in the paws (not while it is lifted off the ground).
            if(!exiting && (run.Prop==null || frame>=25) && model.LastReach.TryGetValue(Paws[i],out var reach) && reach.Weight>=.999f)
            {
                s.ReachFrames++;
                if(reach.Gap/reach.Length>s.MaxGapRatio)
                {
                    s.MaxGapRatio=reach.Gap/reach.Length;var body=model.GetParentNode3D();
                    s.Worst=$"{Paws[i]} target {body.ToLocal(reach.Target)} shoulder {body.ToLocal(paw.GetParentNode3D().ToGlobal(pivot))} arm {reach.Length:0.000}";
                }
                s.MaxShoulderShift=Mathf.Max(s.MaxShoulderShift,paw.Position.DistanceTo(pivot)/length);
            }
        }
        for(int i=0;i<2;i++)s.MaxFootShift=Mathf.Max(s.MaxFootShift,Limb(model,Feet[i]).Position.DistanceTo(rest.Feet[i]));
        // Attachment points against the real body surface, and props against the solid body.
        if(frame%2==0)
        {
            var solid=TamagochiBodyGeometry.Capture(model);
            for(int i=0;i<Limbs.Length;i++)
            {
                float growth=solid.TorsoDistance(AttachPoint(model,Limbs[i]))-rest.Attach[i];
                if(growth>s.MaxAttachGrowth){s.MaxAttachGrowth=growth;s.AttachWorst=$"{Limbs[i]} frame {frame}{(exiting ? " (after)" : "")}";}
            }
            if(run.Prop!=null && IsInstanceValid(run.Prop) && run.Prop.IsInsideTree() && (!exiting || run.PropEnds))
            {
                var points=TamagochiBodyGeometry.SurfacePoints(run.Prop,m=>m.GetParent()?.Name!="ShoulderStrap" || m.IsVisibleInTree());
                int inside=points.Count(solid.Inside);s.PropFrames++;
                if(OS.GetEnvironment("MORI_ARM_TRACE")=="1" && inside>0)GD.Print($"TRACE frame {frame} inside {inside} first {points.First(solid.Inside)} part {solid.Describe(points.First(solid.Inside))} head {Limb(model,"HeadPivot").Rotation} soft {model.GetChild<Node3D>(0).Rotation} art {model.Rotation}");
                if(inside>s.PropInside){s.PropInside=inside;s.InsideWorst=$"frame {frame}";}
            }
        }
        if(run.Prop!=null && IsInstanceValid(run.Prop) && run.Prop.IsInsideTree() && !exiting)
        {
            var now=run.Prop.GlobalTransform;
            if(propBefore is {} before)
            {
                s.MaxPropTurn=Mathf.Max(s.MaxPropTurn,Mathf.RadToDeg(before.Basis.GetRotationQuaternion().AngleTo(now.Basis.GetRotationQuaternion())));
                s.MaxPropStep=Mathf.Max(s.MaxPropStep,before.Origin.DistanceTo(now.Origin));
            }
            propBefore=now;
        }
        if(run.Floor && !exiting){float low=model.LowestPoint()-FloorUnder(model.GetParentNode3D());if(OS.GetEnvironment("MORI_ARM_TRACE")=="1" && low<-.004f)GD.Print($"TRACE frame {frame} lowest {low} art {model.Position} pose {model.PoseKind}");s.MinLowest=Mathf.Min(s.MinLowest,low);s.MaxLowest=Mathf.Max(s.MaxLowest,low);}
        s.Connectors=Math.Max(s.Connectors,ConnectorCount(model));
        s.AddedMeshes=Math.Max(s.AddedMeshes,model.FindChildren("*","MeshInstance3D",true,false).Count-rest.Meshes);
        if(model.FindChildren("*","Node3D",true,false).OfType<Node3D>().Any(n=>!n.Transform.IsFinite()))s.NonFinite++;
    }

    private async Task<Stats> Perform(Form form,Act act,bool pictures,bool sequence)
    {
        // The authored rest pose is compared right after MovePose writes it, before the expression
        // layer adds its mood-dependent paw lift. Decorative idle gestures are switched off for
        // these two comparisons only, so they are not mistaken for a pose left over from the action.
        Build(form);Idle(40);art.IdleGestureWeight=0;ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        var rest=Baseline(art);art.IdleGestureWeight=1;Frame(art);
        var stats=new Stats();var recorded=new List<Transform3D[]>();int frames=Frames(act);
        for(int pass=0;pass<2;pass++)
        {
            Place(actor,Vector3.Zero,0);Idle(20);
            var run=act.Begin(this);Vector3[]? tips=null;var transforms=new List<Transform3D[]>();Transform3D? propBefore=null;
            for(int f=0;f<frames;f++)
            {
                art.LastReach.Clear();
                run.Step(f);Frame(art);
                MeasureFrame(art,rest,stats,run,f,tips,out tips,false,ref propBefore);
                transforms.Add(Paws.Select(n=>Limb(art,n).Transform).ToArray());
                if(pictures && pass==0 && f==act.ShotFrame)await Shots(form,act,run.Pair);
                if(sequence && pass==0 && act.Sequence>0 && f%act.Sequence==0 && f<=act.Sequence*23)await Shot(form,act,$"seq-{f:000}",new(1.10f,.32f,.35f),false);
            }
            if(run.PropEnds && run.Prop is ToyCar ended && IsInstanceValid(ended))
            {
                stats.PropUpright=Mathf.Min(stats.PropUpright,ended.GlobalBasis.Y.Normalized().Dot(Vector3.Up));
                if(ended.PlayedBy(actor)){Line($"  note: {act.Name} still playing at the end of the run");failures++;}
            }
            run.End();
            if(run.Sport)ImportedTamagochi.EndSportMotion(art);
            // Back to ordinary life: stand (and, on the second pass, walk away).
            for(int f=0;f<30;f++)
            {
                if(pass==1)actor.Position+=actor.GlobalBasis.Z*.6f*Dt;
                ImportedTamagochi.MovePose(art,0,pass==1,false,false,false,false,false);Frame(art);
                if(run.Pair){ImportedTamagochi.MovePose(partnerArt,0,false,false,false,false,false,false);Frame(partnerArt);}
                MeasureFrame(art,rest,stats,run,f,tips,out tips,true,ref propBefore);
                if(pictures && pass==0 && f==2)await Shot(form,act,"after-stop-front",new(0,.30f,1.15f),false);
            }
            // (Blocks turn the Tamagochi toward the tower; setting it back would count as a turning step.)
            Place(actor,Vector3.Zero,0);Idle(30);art.IdleGestureWeight=0;ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);art.IdleGestureWeight=1;
            for(int i=0;i<2;i++)
            {
                var paw=Limb(art,Paws[i]);
                stats.RestError=Mathf.Max(stats.RestError,Mathf.Max(paw.Position.DistanceTo(rest.Paws[i].Position),paw.Scale.DistanceTo(rest.Paws[i].Scale)));
                var b=paw.Transform.Basis;var r=rest.Paws[i].Idle.Basis;
                stats.RestError=Mathf.Max(stats.RestError,(b.X-r.X).Length()+(b.Y-r.Y).Length()+(b.Z-r.Z).Length());
                stats.RestError=Mathf.Max(stats.RestError,Limb(art,Feet[i]).Position.DistanceTo(rest.Feet[i]));
            }
            Frame(art);
            if(pass==0)recorded=transforms;
            else for(int f=0;f<transforms.Count;f++)for(int i=0;i<2;i++)
                stats.RepeatError=Mathf.Max(stats.RepeatError,transforms[f][i].Origin.DistanceTo(recorded[f][i].Origin)+
                    (transforms[f][i].Basis.X-recorded[f][i].Basis.X).Length()+(transforms[f][i].Basis.Y-recorded[f][i].Basis.Y).Length());
        }
        return stats;
    }

    // ---------- Pictures ----------
    private async Task Shots(Form form,Act act,bool pair)
    {
        if(pair){await Shot(form,act,"side",new(0,.32f,1.25f),true);await Shot(form,act,"front",new(.95f,.34f,.85f),true);await Shot(form,act,"back",new(-.95f,.34f,-.85f),true);return;}
        await Shot(form,act,"front",new(0,.30f,1.15f),false);
        await Shot(form,act,"side",new(1.15f,.30f,0),false);
        await Shot(form,act,"back",new(0,.30f,-1.15f),false);
    }
    private async Task Shot(Form form,Act act,string view,Vector3 offset,bool world)
    {
        var centre=world ? (actor.GlobalPosition+partner.GlobalPosition)*.5f : actor.GlobalPosition;
        camera.Position=centre+(world ? offset : actor.GlobalBasis*offset);camera.LookAt(centre+Vector3.Up*.18f);
        caption.Text=$"{form.Name} · {act.Name} · {view}";
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        string name=$"{form.Color.ToLowerInvariant()}-{Slug(act.Name)}-{view}.png";
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name));
    }
    private static string Slug(string name)=>new string(name.Where(c=>char.IsLetterOrDigit(c) || c==' ').ToArray()).Trim().Replace(' ','-');

    private void Line(string text){report.AppendLine(text);GD.Print(text);}
    private void Expect(bool ok,string what){if(!ok){failures++;Line("  FAIL: "+what);}}

    private async Task RunCheck()
    {
        try
        {
            directory=ProjectSettings.GlobalizePath("res://artifacts/arm-check/after");
            Directory.CreateDirectory(directory);
            Line("Tamagochi arm, body and prop check · test PetState only, no save opened");
            Line($"Limits: shoulder joint within {ImportedTamagochi.ArmGive:P0} of the arm; feet within ±{ImportedTamagochi.FootSide*100:0} cm sideways, ±{ImportedTamagochi.FootReach*100:0} cm along, -{ImportedTamagochi.FootDrop*100:0.0}/+{ImportedTamagochi.FootLift*100:0.0} cm up; scale fixed.");
            if(!ImportedTamagochi.FirstModel)
            {
                Build(Forms[3]);Idle(10);var solid=TamagochiBodyGeometry.Capture(art);var random=new Random(5);
                int differ=solid.Disagreements(Enumerable.Range(0,4000).Select(_=>new Vector3((float)random.NextDouble()*.44f-.22f,(float)random.NextDouble()*.5f,(float)random.NextDouble()*.4f-.2f)));
                Line($"The quick inside test and the solid angles differ at {differ} of 4000 points");Expect(differ<=2,"the quick inside test is wrong");
            }
            string[] Filter(string name)=>(OS.GetEnvironment(name) ?? "").Split(',',StringSplitOptions.RemoveEmptyEntries);
            var formFilter=Filter("MORI_ARM_FORMS");var actFilter=Filter("MORI_ARM_ACTS");
            var pictured=new[]{"Default","Black","Yellow"};
            string[] keyActs={"electric guitar","rattle (full shake, put down)","getting up after sleep","getting up from a crawl","getting up after a fall","race trip and getting up","karate knockdown and getting up"};
            foreach(var form in Forms.Where(f=>formFilter.Length==0 || formFilter.Contains(f.Color)))
            {
                Build(form);Idle(10);
                foreach(string n in Paws){var paw=Limb(art,n);var (_,_,length)=ImportedTamagochi.ArmAtRest(art,paw);
                    Line($"{form.Name}: {n} natural arm length {length*paw.GetParentNode3D().GlobalBasis.Scale.Y*100:0.0} cm (mesh-measured)");}
                foreach(var act in Acts.Where(a=>actFilter.Length==0 || actFilter.Any(a.Name.Contains)))
                {
                    bool pictures=pictured.Contains(form.Color) && (form.Color=="Default" || keyActs.Contains(act.Name));
                    var s=await Perform(form,act,pictures,form.Color=="Default");
                    bool prop=Acts.Any(a=>a==act) && act.Name is not ("building blocks" or "handshake");
                    Line($"{form.Name} · {act.Name}: connectors {s.Connectors}, added meshes {s.AddedMeshes}, scale error {s.MaxScaleError:0.0000}, "+
                        $"shoulder joint shift {s.MaxJointShift:0.00} arm, feet shift {s.MaxFootShift*100:0.0} cm, attachment drift from body surface {s.MaxAttachGrowth*100:0.0} cm{(s.AttachWorst.Length>0 ? $" ({s.AttachWorst})" : "")}, "+
                        $"reach frames {s.ReachFrames}, max gap {s.MaxGapRatio:0.00} arm, "+
                        (s.PropFrames>0 ? $"prop points inside the Tamagochi {s.PropInside} in {s.PropFrames} tested frames{(s.InsideWorst.Length>0 ? $" ({s.InsideWorst})" : "")}, prop turn ≤ {s.MaxPropTurn:0.0}°/frame, step ≤ {s.MaxPropStep*100:0.0} cm/frame, " : "")+
                        (s.PropUpright<1 ? $"put down upright {s.PropUpright:0.000}, " : "")+
                        (s.MinLowest<float.MaxValue ? $"lowest point above floor {s.MinLowest*100:0.0}…{s.MaxLowest*100:0.0} cm, " : "")+
                        $"arm step during {s.MaxActionStep*100:0.0} cm, after stop {s.MaxExitStep*100:0.0} cm, repeat drift {s.RepeatError:0.00000}, rest error {s.RestError:0.0000}, non-finite {s.NonFinite}"+
                        (s.Worst.Length>0 && s.MaxGapRatio>.3f ? $"\n    widest reach: {s.Worst}" : ""));
                    bool sport=act.Name.StartsWith("karate knockdown");
                    if(act.Name.StartsWith("getting up from a crawl")){Line($"    paws 0.05 s into getting up: {crawlPawLift*100:0.0} cm above the ground");Expect(crawlPawLift>=.012f,"paws drag when getting up from a crawl");}
                    Expect(s.Connectors==0,"connector geometry present");
                    Expect(s.AddedMeshes<=0,"an action added meshes to the Tamagochi");
                    Expect(s.MaxScaleError<1e-4f,"paddle scale changed");
                    Expect(s.NonFinite==0,"non-finite transform");
                    Expect(sport || s.MaxJointShift<=ImportedTamagochi.ArmGive+.01f,"a shoulder joint left its place on the body");
                    Expect(s.MaxAttachGrowth<.012f,"a limb's attachment point moved away from the body surface");
                    Expect(s.PropInside==0,"a held item passes through the Tamagochi's body, head or feet");
                    Expect(s.MaxPropTurn<15,"a held item turns abruptly (flip)");
                    Expect(s.PropUpright>.98f,"an item was not put down upright");
                    Expect(s.MinLowest==float.MaxValue || s.MinLowest>-.008f,"the Tamagochi sinks into the floor");
                    // Blocks: random tower; handshake blends from the live idle pose; carrying and getting up continue the walk cycle / soft body.
                    // Items put down at the end pass through the presentation blend; carrying the rattle swings the free arm with the walk.
                    float repeat=act.Name=="handshake" ? 3e-3f : act.Name.StartsWith("carrying") ? 1.5e-2f : act.Name.Contains("to the end") ? 1e-3f : 1e-4f;
                    Expect(act.Name is "building blocks" or "carrying rattle" || act.Name.StartsWith("getting up from a crawl") || s.RepeatError<repeat,"repeating the action does not give the same arms");
                    Expect(s.RestError<1e-3f,"limbs did not return to the normal pose");
                    // The arms ease back over about 0.2 s (26% of the way per frame at 60 fps): the first frame of a
                    // 25 cm swing back moves the tip about 6.5 cm. A snap would move it the whole way at once.
                    Expect(s.MaxExitStep<.075f,"arm jumps when the action stops");
                }
            }
            // Edge cases: invalid and unreachable targets, and many repeated calls.
            Build(Forms[0]);Idle(10);var restPose=Baseline(art);
            ImportedTamagochi.InstrumentHands(art,new Vector3(float.NaN,0,0),Vector3.Inf);ImportedTamagochi.HandshakePose(art,new Vector3(float.NaN,1,1));
            Expect(Paws.All(n=>Limb(art,n).Transform.IsFinite()),"invalid target produced a non-finite paw");
            var far=actor.GlobalPosition+new Vector3(0,3,10);float worstScale=0,worstGive=0;
            for(int i=0;i<1000;i++)
            {
                ImportedTamagochi.InstrumentHands(art,far,far);if(i%3==0)ImportedTamagochi.HandshakePose(art,far,i%2);
                foreach(var n in Paws)
                {
                    var paw=Limb(art,n);var (pivot,_,length)=ImportedTamagochi.ArmAtRest(art,paw);
                    worstScale=Mathf.Max(worstScale,paw.Scale.DistanceTo(restPose.Paws[Array.IndexOf(Paws,n)].Scale));
                    worstGive=Mathf.Max(worstGive,paw.Position.DistanceTo(pivot)/length);
                }
            }
            Line($"Edge cases: NaN/infinite targets kept finite paws; 1000 calls toward a target 10 m away: scale change {worstScale:0.000000}, joint give {worstGive:0.00} arm, connectors {ConnectorCount(art)}");
            Expect(worstScale<1e-5f && worstGive<=ImportedTamagochi.ArmGive+.01f && ConnectorCount(art)==0,"unreachable target stretched or detached the arm");
            // Hierarchy: each paddle is a joint node with the mesh under it, drawn where the model has it.
            var joint=Limb(art,"PaddleL");var mesh=ImportedTamagochi.LimbMesh(joint);
            Line($"Hierarchy: PaddleL is a {joint.GetClass()} joint, mesh '{mesh?.Name}' offset {mesh?.Position}");
            Expect(joint is not MeshInstance3D && mesh!=null && mesh.Position.IsEqualApprox(Vector3.Down*ImportedTamagochi.ShoulderJoint),"paddle joint hierarchy missing");
            File.WriteAllText(Path.Combine(directory,"arm-check.txt"),report.ToString());
            GD.Print(failures==0 ? "ARM_CHECK_OK: no saves opened" : $"ARM_CHECK_FAILED: {failures}");
            GetTree().Quit(failures==0 ? 0 : 1);
        }
        catch(Exception error){GD.PushError("ARM_CHECK_FAILED: "+error);File.WriteAllText(Path.Combine(directory,"arm-check.txt"),report+"\n"+error);GetTree().Quit(1);}
    }

    // Without --arm-check: loops the actions on Mori for watching (1–3 change the view, Esc quits).
    private int view;
    private async Task Showcase()
    {
        while(IsInsideTree())
            foreach(var act in Acts)
            {
                Build(Forms[0]);Idle(20);var run=act.Begin(this);
                for(int f=0;f<Frames(act);f++)
                {
                    run.Step(f);Frame(art);
                    var centre=run.Pair ? (actor.GlobalPosition+partner.GlobalPosition)*.5f : actor.GlobalPosition;
                    var offset=view switch{1=>new Vector3(1.15f,.30f,0),2=>new Vector3(0,.30f,-1.15f),_=>new Vector3(0,.30f,1.15f)};
                    camera.Position=centre+(run.Pair ? new Basis(Vector3.Up,Mathf.Pi/2)*offset : actor.GlobalBasis*offset);camera.LookAt(centre+Vector3.Up*.18f);
                    caption.Text=$"{act.Name} · {(view==1 ? "side" : view==2 ? "back" : "front")} · 1–3 camera · Esc quit";
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                }
                run.End();if(run.Sport)ImportedTamagochi.EndSportMotion(art);Idle(30);
            }
    }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if(e is not InputEventKey key || !key.Pressed || key.Echo)return;
        if(key.Keycode==Key.Escape)GetTree().Quit();
        else if(key.Keycode>=Key.Key1 && key.Keycode<=Key.Key3)view=(int)(key.Keycode-Key.Key1);
    }
}

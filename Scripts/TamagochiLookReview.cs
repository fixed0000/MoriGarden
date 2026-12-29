using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// Standalone pictures of the Tamagochi model (no game, no save): the default Tamagochi from all sides, the egg colours, faces and
// a few poses. godot --path . res://TamagochiLookReview.tscn -- <folder for the pictures>
public partial class TamagochiLookReview : Node3D
{
    private readonly Camera3D camera=new(){Current=true,Fov=24};
    private Node3D stage=null!;
    private static PetState State(string form="seed")=>new(){Run=600,Energy=100,Form=form,GardenSeconds=form=="seed" ? 0 : 20000};
    private ImportedTamagochi Put(string color,float x,float turn,string form="seed",TamagochiMouth mouth=TamagochiMouth.Down,float z=0,string? stageOfLife=null,float grown=0)
    {
        var actor=new Node3D{Position=new(x,0,z),RotationDegrees=new(0,turn,0)};stage.AddChild(actor);
        var state=State(form);if(stageOfLife!=null)state.Stage=stageOfLife;state.AdultSeconds=grown*PetState.SecondEvolutionSeconds;var art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(actor,state,color);ImportedTamagochi.ApplyDevelopment(art,state);
        ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);ImportedTamagochi.SetBornMouth(art,mouth);art.HoldBlink();return art;
    }
    public override async void _Ready()
    {
        string folder=OS.GetCmdlineUserArgs().LastOrDefault() ?? "";
        try
        {
            GetWindow().Size=new(1500,760);PhysicsInterpolationMode=PhysicsInterpolationModeEnum.Off;
            AddChild(new WorldEnvironment{Environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("8fb7b0"),
                AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new("eaf3ff"),AmbientLightEnergy=.43f}});
            AddChild(new DirectionalLight3D{RotationDegrees=new(-42,28,0),LightEnergy=.46f,LightSpecular=.18f,LightColor=new("fff3dd"),ShadowEnabled=true});
            ZoneArt.Solid(this,new(0,-.10f,0),new(12,.2f,12));GardenArt.Shape(this,new PlaneMesh{Size=new(12,12)},new(0,.001f,0),Vector3.One,new("a9b98d"));
            AddChild(camera);
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 at,float fov,Action build)
            {
                stage?.QueueFree();stage=new Node3D();AddChild(stage);build();
                camera.Position=from;camera.Fov=fov;camera.LookAt(at);
                for(int i=0;i<4;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder,name+".png"));
            }
            await Shot("sides",new(0,.5f,4.0f),new(0,.26f,0),24,()=>{foreach(var (x,a) in new[]{(-1.05f,0f),(-.35f,38f),(.35f,90f),(1.05f,180f)})Put("Default",x,a);});
            await Shot("face",new(.18f,.42f,1.5f),new(0,.27f,0),24,()=>Put("Default",0,0));
            await Shot("colours",new(0,1.7f,4.4f),new(0,.22f,-.2f),24,()=>{for(int i=0;i<GardenEgg.Colors.Length;i++)Put(GardenEgg.Colors[i],(i%6-2.5f)*.52f,-6*(i%6-2.5f),mouth:(TamagochiMouth)(i%3),z:i<6 ? -.75f : .35f);});
            // G.9A: child, new adult, fully developed adults (Normal, Power, Fly) and the Chaos form: from the front, the side and behind.
            foreach(var (name,turn) in new[]{("stages",0f),("stages-turned",35f),("stages-side",90f)})await Shot(name,new(0,.5f,4.6f),new(0,.27f,0),22,()=>
            {
                foreach(var (i,form,at,grown,color) in new[]{(0,"seed","Child",0f,"Default"),(1,"bloom","Adult",0f,"Default"),(2,"bloom","Adult",1f,"Default"),(3,"stone","Adult",1f,"Orange"),(4,"comet","Adult",1f,"Cyan"),(5,"bloom","Chaos",0f,"Default")})
                    Put(color,(i-2.5f)*.46f,turn,form,stageOfLife:at,grown:grown);
            });
            await Shot("stage-poses",new(0,.8f,5.6f),new(0,.27f,0),24,()=>
            {
                int i=0;foreach(string at in new[]{"Adult","Chaos"})
                {
                    ImportedTamagochi At()=>Put("Default",(i++-2.5f)*.56f,25,"bloom",stageOfLife:at);
                    ImportedTamagochi.EatPose(At(),1);ImportedTamagochi.SleepPose(At(),0);ImportedTamagochi.SitStill(At(),0);
                }
            });
            await Shot("faces",new(0,.5f,4.6f),new(0,.27f,0),22,()=>
            {
                for(int i=0;i<6;i++)
                {
                    var art=Put(i%2==0 ? "Default" : "Orange",(i-2.5f)*.46f,0);
                    if(i==0)ImportedTamagochi.CloseEyes(art,true);else if(i==1)ImportedTamagochi.SmileEyes(art,true);
                    else if(i==2)ImportedTamagochi.SquintEyes(art);
                    else ImportedTamagochi.HalfEyes(art,true,"Review",i==4);
                }
            });
            await Shot("poses",new(0,.8f,5.6f),new(0,.27f,0),24,()=>
            {
                ImportedTamagochi At(int i,float turn=25,string color="Default")=>Put(color,(i-2.5f)*.56f,turn);
                ImportedTamagochi.MovePose(At(0),.6f,true,false,false,false,false,false);ImportedTamagochi.MovePose(At(1,60),.9f,true,false,false,true,false,false);
                ImportedTamagochi.EatPose(At(2),1);ImportedTamagochi.ThinkPose(At(3),1);ImportedTamagochi.SleepPose(At(4,90),0);ImportedTamagochi.SitStill(At(5),0);
            });
            // Two Tamagochi shake paws exactly as in an introduction (a big and a small one; from the side and from above).
            foreach(var (name,from) in new[]{("handshake",new Vector3(0,.45f,1.9f)),("handshake-top",new Vector3(0,1.7f,.7f))})await Shot(name,from,new(0,.2f,0),24,()=>
            {
                var a=Put("Default",-TamagochiIntroductions.ShakeDistance*.5f,90);var b=Put("Blue",TamagochiIntroductions.ShakeDistance*.5f,-90);
                var point=TamagochiIntroductions.HandPoint(((Node3D)a.GetParent()).GlobalPosition,((Node3D)b.GetParent()).GlobalPosition,0);
                ImportedTamagochi.HandshakePose(a,point);ImportedTamagochi.HandshakePose(b,point);
                var (pa,pb)=(ImportedTamagochi.PawTip(a)!.Value,ImportedTamagochi.PawTip(b)!.Value);GD.Print($"TAMAGOCHI_LOOK handshake paws {pa.DistanceTo(pb):0.000} apart");
            });
            GD.Print("TAMAGOCHI_LOOK_OK: "+folder);GetTree().Quit();
        }
        catch(Exception e){GD.PushError("TAMAGOCHI_LOOK_FAILED: "+e);GetTree().Quit(1);}
    }
}

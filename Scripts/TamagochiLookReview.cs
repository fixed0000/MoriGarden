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
    private ImportedTamagochi Put(string color,float x,float turn,string form="seed",TamagochiMouth mouth=TamagochiMouth.Down,float z=0,string? stageOfLife=null,float alignment=0,bool? twoTone=null,bool shiny=false)
    {
        var actor=new Node3D{Position=new(x,0,z),RotationDegrees=new(0,turn,0)};stage.AddChild(actor);
        var state=State(form);if(stageOfLife!=null)state.Stage=stageOfLife;state.AlignmentValue=alignment;
        if(twoTone is bool two)
        {
            var genes=TamagochiGenome.Founder(state,color);string tone=two ? TamagochiGenome.Two : TamagochiGenome.Mono;
            genes.Tone=new(tone,tone,tone);genes.Shiny=new(shiny,shiny,shiny);state.Genome=genes;
        }
        var art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(actor,state,color);ImportedTamagochi.ApplyDevelopment(art,state);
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
            // The coats: every colour (from left to right), Mono-tone, Two-tone, shiny Mono-tone and shiny Two-tone (from the back row).
            foreach(var (name,form,life,mood) in new[]{("child","seed","Child",0f),("adult","comet","Adult",0f),("chaos","comet","Chaos",80f)})for(int half=0;half<2;half++)
                await Shot($"coats-{name}-{half+1}",new(0,2.5f,5.6f),new(0,.18f,.05f),26,()=>
                {
                    for(int row=0;row<4;row++)for(int i=0;i<7;i++)
                        Put(TamagochiGenome.Colours[half*7+i],(i-3)*(life=="Child" ? .56f : .66f),12,form,z:(row-1.5f)*.78f,stageOfLife:life,alignment:mood,twoTone:row%2==1,shiny:row>=2);
                });
            // Shiny in every specialization and all three moods; the shells of the shop.
            await Shot("coats-types",new(0,1.7f,5.4f),new(0,.22f,0),25,()=>
            {
                var types=new[]{"bloom","tide","comet","swift","stone"};string[] colours={"Red","Cyan","Lime Green","Purple","Orange"};
                for(int row=0;row<2;row++)for(int i=0;i<5;i++)Put(colours[i],(i-2)*.80f,20,types[i],z:row==0 ? -.75f : .35f,stageOfLife:"Adult",alignment:new[]{0f,80f,-80f}[i%3],twoTone:true,shiny:row==1);
            });
            await Shot("shells",new(0,1.5f,4.6f),new(0,.2f,0),24,()=>
            {
                for(int row=0;row<4;row++)for(int i=0;i<7;i++){var holder=new Node3D{Position=new((i-3)*.42f,0,(row-1.5f)*.46f)};stage.AddChild(holder);GardenEgg.DrawShell(holder,GardenEgg.Pigment(TamagochiGenome.Colours[(row%2)*7+i]),new(.31f,.43f,.31f),.215f,row>=2);}
            });
            if(OS.GetEnvironment("MORI_LOOK")=="coats"){GD.Print("TAMAGOCHI_LOOK_OK: "+folder);GetTree().Quit();return;}
            await Shot("sides",new(0,.5f,4.0f),new(0,.26f,0),24,()=>{foreach(var (x,a) in new[]{(-1.05f,0f),(-.35f,38f),(.35f,90f),(1.05f,180f)})Put("Default",x,a);});
            await Shot("face",new(.18f,.42f,1.5f),new(0,.27f,0),24,()=>Put("Default",0,0));
            await Shot("colours",new(0,1.7f,4.4f),new(0,.22f,-.2f),24,()=>{for(int i=0;i<GardenEgg.Colors.Length;i++)Put(GardenEgg.Colors[i],(i%7-3)*.48f,-6*(i%7-3),mouth:(TamagochiMouth)(i%3),z:i<7 ? -.75f : .35f);});
            // Growing up: a child, the five adults it can become, the Chaos form.
            var forms=new[]{("bloom","Normal"),("tide","Swim"),("comet","Fly"),("swift","Run"),("stone","Power")};
            foreach(var (name,turn) in new[]{("growth",20f),("growth-side",90f)})await Shot(name,new(0,.62f,4.4f),new(0,.30f,0),24,()=>
            {
                Put("Default",-1.05f,turn);Put("Default",0,turn,"comet",stageOfLife:"Adult");Put("Default",1.05f,turn,"comet",stageOfLife:"Chaos");
            });
            foreach(var (mood,value) in new[]{("neutral",0f),("light",80f),("dark",-80f)})foreach(var (view,turn) in new[]{("",20f),("-front",0f),("-back",145f)})
                await Shot("adults-"+mood+view,new(0,.72f,5.2f),new(0,.29f,0),25,()=>{for(int i=0;i<5;i++)Put("Default",(i-2)*.80f,turn,forms[i].Item1,stageOfLife:"Adult",alignment:value);});
            foreach(var (view,turn) in new[]{("",0f),("-turned",40f),("-back",145f)})
                await Shot("chaos"+view,new(0,.72f,3.9f),new(0,.36f,0),25,()=>{int i=0;foreach(float value in new[]{80f,0f,-80f})Put("Default",(i++-1)*.95f,turn,"comet",stageOfLife:"Chaos",alignment:value);});
            await Shot("adult-colours",new(0,.72f,5.2f),new(0,.29f,0),25,()=>{int i=0;foreach(string color in new[]{"Red","Yellow","Black","White","Cyan"}){Put(color,(i-2)*.80f,20,forms[i].Item1,stageOfLife:"Adult",alignment:new[]{0f,80f,-80f,80f,-80f}[i]);i++;}});
            foreach(var (i,(form,type)) in System.Linq.Enumerable.Select(forms,(f,i)=>(i,f)))await Shot("poses-"+type.ToLower(),new(0,.9f,5.6f),new(0,.27f,0),25,()=>
            {
                int n=0;ImportedTamagochi At(string color="Default",float turn=25)=>Put(color,(n++-2)*.80f,turn,form,stageOfLife:"Adult");
                ImportedTamagochi.MovePose(At(),.6f,true,false,false,false,false,false);ImportedTamagochi.MovePose(At(turn:60),.9f,true,false,false,true,false,false);
                ImportedTamagochi.EatPose(At(),1);ImportedTamagochi.SleepPose(At(turn:90),0);ImportedTamagochi.SitStill(At(),0);
            });
            // Hats of the shop on every crest.
            var hats=TamagochiWear.All.Where(w=>w.Hat).ToArray();
            for(int row=0;row<2;row++)await Shot("hats-"+row,new(0,.72f,5.2f),new(0,.29f,0),25,()=>
            {
                for(int i=0;i<6;i++)
                {
                    var (form,type)=i<5 ? forms[i] : ("bloom","Chaos");var art=Put("Default",(i-2.5f)*.70f,20,form,stageOfLife:i<5 ? "Adult" : "Chaos",alignment:row==0 ? 0 : 80);
                    var worn=State(form);worn.Hat=hats[(i+row*3)%hats.Length].Id;TamagochiWear.Sync(art,worn);
                }
            });
            // The same designs as the Pets draw one another: every level of the hand sees them.
            var looks=forms.Select(f=>(f.Item1,"Adult")).Append(("comet","Chaos")).SelectMany(f=>new[]{0f,80f,-80f}.Select(v=>(f.Item1,f.Item2,v))).ToArray();
            const int cell=300;var sheet=Image.CreateEmpty(cell*6,cell*3,false,Image.Format.Rgba8);
            for(int i=0;i<looks.Length;i++)
            {
                stage?.QueueFree();stage=new Node3D();AddChild(stage);var art=Put("Default",0,0,looks[i].Item1,stageOfLife:looks[i].Item2,alignment:looks[i].v);
                var look=new PetLook{Mouth=1};ImportedTamagochi.ReadLook(art,look);
                var record=new TamagochiDrawingRecord{Id="look-"+i,Theme=TamagochiDrawingThemes.Friends,Subject="x",SubjectName="Friend",Level=3+i%3,Seed=90+i*7,Version=TamagochiDrawingComposer.Version,SubjectLook=look,AuthorLook=look};
                var page=DrawingCanvas.Render(TamagochiDrawingComposer.Compose(record),cell-10,(cell-10)*3/4);
                var picture=Image.CreateFromData(cell-10,(cell-10)*3/4,false,Image.Format.Rgba8,page.Pixels);sheet.BlitRect(picture,new(0,0,picture.GetWidth(),picture.GetHeight()),new(i/3*cell+5,i%3*cell+5));
            }
            sheet.SavePng(Path.Combine(folder,"drawn.png"));
            // The portrait page of the journal, with its own window and camera, for every design.
            {
                var album=Image.CreateEmpty(376*7,464*3,false,Image.Format.Rgba8);album.Fill(new("f4ead0"));
                var pages=new[]{("seed","Child",0f),("seed","Child",80f),("seed","Child",-80f)}.Concat(looks).ToArray();
                for(int i=0;i<pages.Length;i++)
                {
                    var port=new SubViewport{Size=new(376,464),OwnWorld3D=true,TransparentBg=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};AddChild(port);
                    port.AddChild(new WorldEnvironment{Environment=new(){BackgroundMode=Godot.Environment.BGMode.ClearColor,AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new("e6ecf2"),AmbientLightEnergy=.6f}});
                    port.AddChild(new DirectionalLight3D{RotationDegrees=new(-46,-34,0),LightEnergy=1.05f});var eye=new Camera3D{Fov=26,Current=true};port.AddChild(eye);
                    var state=State(pages[i].Item1);state.Stage=pages[i].Item2;state.AlignmentValue=pages[i].Item3;var holder=new Node3D();port.AddChild(holder);var sitter=GardenEgg.BuildTamagochiArt(holder,state,"Default");ImportedTamagochi.BindPresentation(sitter,state,false,"review-"+i);
                    TamagochiFigure.Portrait(eye,new(.54f,.44f,1.26f),new(0,.232f,0),state);
                    for(int wait=0;wait<24;wait++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    var shot=port.GetTexture().GetImage();shot.Convert(Image.Format.Rgba8);album.BlendRect(shot,new(0,0,376,464),new(i/3*376,i%3*464));port.QueueFree();
                }
                album.SavePng(Path.Combine(folder,"portraits.png"));
            }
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

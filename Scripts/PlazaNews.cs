using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The big screen in the plaza: weather news without a sound. A Pet in a suit sits at the desk, beside it stands what WeatherPlan
// has written down for every place, today and tomorrow. Nothing here is guessed: the sky will follow the same plan.
internal sealed partial class PlazaNews : Node3D
{
    internal static readonly string[] Places={ "garden",WorldCatalog.Cove,WorldCatalog.Isle,WorldCatalog.Meadow };
    internal static readonly Vector3 Wall=new(6,3.06f,11.60f);
    private static readonly Vector2I Size=new(1024,576);
    private SubViewport? port;private Board? board;private Node3D? art;private float time,frame;private Func<double> clock=()=>0;private int seed;
    internal string Spoken=>board?.Line ?? "";

    internal static PlazaNews Build(Node3D root,int seed,Func<double> clock)
    {
        var news=new PlazaNews { Name="PlazaNews",seed=seed,clock=clock,Position=Wall,Rotation=new(0,Mathf.Pi,0) };root.AddChild(news);news.Hang();return news;
    }
    private void Hang()
    {
        var oak=new Color("4d3a2c");const float wide=4.62f,high=2.60f;
        GardenArt.Shape(this,new BoxMesh(),new(0,0,-.04f),new(wide+.22f,high+.22f,.12f),oak);GardenArt.Shape(this,new BoxMesh(),new(0,0,.012f),new(wide+.08f,high+.08f,.05f),new("cfa04c"));
        var screen=new MeshInstance3D { Name="Screen",Mesh=new QuadMesh { Size=new(wide,high) },Position=new(0,0,.045f),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };AddChild(screen);
        if(DisplayServer.GetName()=="headless")return;
        port=new SubViewport { Size=Size,OwnWorld3D=true,Msaa3D=Viewport.Msaa.Msaa4X,RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled };AddChild(port);Studio(port);
        port.AddChild(board=new Board { Size=Size,Seed=seed,Clock=clock,MouseFilter=Control.MouseFilterEnum.Ignore });
        screen.MaterialOverride=new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,AlbedoTexture=port.GetTexture(),AlbedoColor=new(.94f,.94f,.94f) };
    }
    private void Studio(SubViewport port)
    {
        port.AddChild(new WorldEnvironment { Environment=new() { BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("1f4450"),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new("e6ecf2"),AmbientLightEnergy=.55f } });
        port.AddChild(new DirectionalLight3D { RotationDegrees=new(-38,-28,0),LightEnergy=1.0f,LightColor=new("fff2dc") });
        var eye=new Camera3D { Fov=25,Position=new(.62f,.40f,2.05f) };port.AddChild(eye);eye.LookAt(new(.425f,.262f,0));eye.Current=true;
        // A wall with a round window in it, and the desk.
        void Put(Mesh mesh,Vector3 at,Vector3 size,Color color,Vector3? turn=null){var n=GardenArt.Shape(port.GetNode<Node3D>("Set"),mesh,at,size,color);if(turn is {} t)n.Rotation=t;}
        port.AddChild(new Node3D { Name="Set" });
        Put(new BoxMesh(),new(.4f,.4f,-.62f),new(4,2.4f,.04f),new("2b6470"));Put(new CylinderMesh { TopRadius=.36f,BottomRadius=.36f,Height=.03f,RadialSegments=48 },new(-.10f,.40f,-.58f),Vector3.One,new("cfe6dc"),new(Mathf.Pi/2,0,0));
        Put(new CylinderMesh { TopRadius=.31f,BottomRadius=.31f,Height=.03f,RadialSegments=48 },new(-.10f,.40f,-.565f),Vector3.One,new("7cc0d8"),new(Mathf.Pi/2,0,0));
        foreach(var (x,y,s) in new[]{(-.26f,.45f,.07f),(-.19f,.48f,.09f),(-.12f,.45f,.07f)})Put(new SphereMesh(),new(x,y,-.55f),new(s*1.6f,s*1.1f,.03f),new("f7f7f0"));
        Put(new BoxMesh(),new(-.02f,.055f,.27f),new(.84f,.14f,.20f),new("8a5f40"));Put(new BoxMesh(),new(-.02f,.133f,.27f),new(.90f,.02f,.25f),new("d8b27c"));Put(new BoxMesh(),new(-.02f,.06f,.374f),new(.60f,.05f,.008f),new("cfa04c"));
        foreach(var (x,turn) in new[]{(.20f,.2f),(.23f,-.1f)})Put(new BoxMesh(),new(x,.147f,.27f),new(.11f,.004f,.14f),new("f6f1e2"),new(0,turn,0));
        var stand=new Node3D { Position=new(-.02f,.02f,.02f) };port.AddChild(stand);
        art=GardenEgg.BuildTamagochiArt(stand,new PetState { Stage="Adult",Name="Skye" },"Yellow");Suit(art);
    }

    // The suit is painted on a skin a hair wider than the body: jacket, white shirt, lapels, a tie and three buttons.
    private static void Suit(Node3D art)
    {
        if(art.FindChild("Body_1",true,false) is not MeshInstance3D torso || torso.Mesh==null)return;
        var box=torso.Mesh.GetAabb();var cloth=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            render_mode cull_back;
            uniform vec3 low; uniform vec3 wide; uniform float grow=.0032;
            varying vec3 at;
            void vertex(){ at=(VERTEX-low)/wide; VERTEX+=NORMAL*grow; }
            float inside(float d){ float a=fwidth(d)+.0005; return 1.0-smoothstep(-a,a,d); }
            void fragment(){
                float x=(at.x-.5)*2.0,y=at.y; if(y<.10)discard;
                vec3 c=vec3(.16,.21,.34); c*=.95+.05*step(.5,fract(x*9.0));
                if(at.z>.5){
                    float open=clamp((y-.42)/.50,0.0,1.0)*.46;            // the V of the jacket
                    c=mix(c,vec3(.10,.13,.23),inside(abs(x)-open-.13)*step(.42,y));
                    c=mix(c,vec3(.95,.95,.92),inside(abs(x)-open)*step(.42,y));
                    float tie=mix(.055,.115,clamp((.86-y)/.36,0.0,1.0)); if(y<.50)tie=max(0.0,(y-.42)/.08)*.115;
                    c=mix(c,vec3(.80,.30,.22),inside(abs(x)-tie)*step(.42,y)*step(y,.86));
                    c=mix(c,vec3(.62,.20,.16),inside(length(vec2(x/.085,(y-.88)/.045))-1.0));
                    c=mix(c,vec3(.07,.09,.16),inside(abs(x)-.012)*step(y,.42));
                    for(int i=0;i<2;i++)c=mix(c,vec3(.86,.69,.36),inside(length(vec2(x*.9,y-.34+float(i)*.13))-.030));
                }
                ALBEDO=pow(c,vec3(1.25)); ROUGHNESS=.85; SPECULAR=.15;
            }
            """ } };
        cloth.SetShaderParameter("low",box.Position);cloth.SetShaderParameter("wide",box.Size);
        torso.AddChild(new MeshInstance3D { Name="Suit",Mesh=torso.Mesh,MaterialOverride=cloth });
        foreach(string side in new[]{"PaddleLMesh","PaddleRMesh"})
            if(art.FindChild(side,true,false) is MeshInstance3D arm && arm.Mesh!=null)
            {
                var b=arm.Mesh.GetAabb();var sleeve=new ShaderMaterial { Shader=new Shader { Code="""
                    shader_type spatial;
                    uniform vec3 low; uniform vec3 wide; varying vec3 at;
                    void vertex(){ at=(VERTEX-low)/wide; VERTEX+=NORMAL*.0028; }
                    void fragment(){ if(at.y<.42)discard; ALBEDO=at.y<.50 ? vec3(.88,.88,.84) : vec3(.10,.14,.26); ROUGHNESS=.85; SPECULAR=.15; }
                    """ } };
                sleeve.SetShaderParameter("low",b.Position);sleeve.SetShaderParameter("wide",b.Size);arm.AddChild(new MeshInstance3D { Name="Sleeve",Mesh=arm.Mesh,MaterialOverride=sleeve });
            }
    }

    public override void _Process(double delta)
    {
        if(port==null || art==null)return;
        float dt=(float)delta;time+=dt;var eye=GetViewport().GetCamera3D();
        // Only while somebody can see it, and thirty times a second.
        bool seen=eye!=null && (eye.GlobalPosition-GlobalPosition).Dot(GlobalBasis.Z)>0 && eye.IsPositionInFrustum(GlobalPosition) || eye!=null && eye.GlobalPosition.DistanceTo(GlobalPosition)<6;
        if(!seen || (frame+=dt)<1f/31)return;
        float step=Mathf.Min(frame,.1f);frame=0;board!.Advance(step);
        // It speaks in short runs of syllables, looks into the camera and now and then at its sheets.
        float word=time*1.7f%4.6f;bool talks=word<3.5f && board.Speaking;
        ImportedTamagochi.SetMouth(art,this,talks ? .16f+.50f*Mathf.Abs(Mathf.Sin(time*8.3f)*Mathf.Sin(time*3.1f+.6f)) : 0);
        if(art.GetParent() is Node3D stand)stand.Rotation=new(.02f*Mathf.Sin(time*2.1f),.20f+.07f*Mathf.Sin(time*.53f),.025f*Mathf.Sin(time*1.3f));
        port.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
    }

    // What the news say: only sentences that the plan bears out.
    internal static List<string> Lines(int seed,double now)
    {
        var lines=new List<string>();long today=WeatherPlan.DayOf(now);int part=(int)WeatherPlan.PartOf(now);string[] when={ "this morning","this afternoon","this evening","tonight" };
        for(int ahead=0;ahead<2;ahead++)
            foreach(string place in Places)
            {
                var plan=WeatherPlan.Of(seed,place,today+ahead);string name=GardenGame.PlaceName(place);
                var coming=Enumerable.Range(0,WeatherPlan.Parts).Where(p=>plan[p].Kind!=WeatherSpell.Clear && (ahead>0 || p>part || p==part && WeatherPlan.Since(now)<plan[p].Until)).ToArray();
                if(coming.Length==0){lines.Add(ahead==0 ? $"{name}: a clear sky for the rest of the day." : $"{name}: a clear sky all day tomorrow.");continue;}
                var words=coming.Select(p=>$"{WeatherPlan.Name(plan[p].Kind)} {(ahead==0 ? when[p] : "in the "+((DayPart)p).ToString().ToLowerInvariant()).Replace("in the night","at night")}").ToArray();
                lines.Add($"{name}{(ahead==0 ? "" : " tomorrow")}: {string.Join(", ",words)}.");
            }
        return lines;
    }

    // The drawn half of the picture.
    internal sealed partial class Board : Control
    {
        internal int Seed;internal Func<double> Clock=()=>0;internal string Line="";internal bool Speaking=>said<Line.Length;
        private List<string> lines=new();private int at=-1;private float said,wait;
        private static readonly Color Paper=new("f4efdf"),Ink=new("26414a"),Faint=new("6b7f80"),Gold=new("e2ab4d"),Coral=new("d5654f");
        internal void Advance(float dt)
        {
            if(said<Line.Length)said=Mathf.Min(Line.Length,said+dt*21);else if((wait-=dt)<=0){at++;if(at>=lines.Count){lines=Lines(Seed,Clock());at=0;}Line=Words.In(lines[at]);said=0;wait=2.6f;}
            QueueRedraw();
        }
        public override void _Draw()
        {
            var font=ThemeDB.FallbackFont;double now=Clock();long day=WeatherPlan.DayOf(now);int part=(int)WeatherPlan.PartOf(now);
            void Say(string text,Vector2 p,int size,Color color,float wide=-1,HorizontalAlignment align=HorizontalAlignment.Left)=>DrawString(font,p,Words.In(text),align,wide,size,color);
            DrawRect(new(20,18,330,44),Coral);Say("MORI NEWS  ·  Weather",new(36,49),25,Colors.White);
            var box=new StyleBoxFlat { BgColor=Paper,CornerRadiusTopLeft=16,CornerRadiusTopRight=16,CornerRadiusBottomLeft=16,CornerRadiusBottomRight=16 };DrawStyleBox(box,new(384,18,622,452));
            const float left=558,cell=52,gap=16;string[] letters={ "Mor","Aft","Eve","Ngt" };
            for(int d=0;d<2;d++)
            {
                float x=left+d*(cell*4+gap);Say(d==0 ? "TODAY" : "TOMORROW",new(x,54),23,Ink,cell*4,HorizontalAlignment.Center);
                for(int p=0;p<4;p++)Say(letters[p],new(x+p*cell,80),16,d==0 && p==part ? Coral : Faint,cell,HorizontalAlignment.Center);
            }
            var here=new StyleBoxFlat { BgColor=new(Gold,.26f),CornerRadiusTopLeft=10,CornerRadiusTopRight=10,CornerRadiusBottomLeft=10,CornerRadiusBottomRight=10 };DrawStyleBox(here,new(left+part*cell+2,88,cell-4,330));
            for(int i=0;i<Places.Length;i++)
            {
                float y=92+i*82;if(i>0)DrawLine(new(400,y-2),new(990,y-2),new(Faint,.35f),1.5f);
                string place=GardenGame.PlaceName(Places[i]),other=Words.In(place);string[] name=other!=place ? new[]{other} : place.Split(' ');Say(name[0],new(404,y+34),22,Ink);if(name.Length>1)Say(string.Join(' ',name[1..]),new(404,y+59),22,Ink);
                for(int d=0;d<2;d++){var plan=WeatherPlan.Of(Seed,Places[i],day+d);for(int p=0;p<4;p++)Icon(new(left+d*(cell*4+gap)+(p+.5f)*cell,y+40),plan[p].Kind,p==3,d==0 && p<part ? .32f : 1);}
            }
            Say("Birches, Snow Pass and Greenhouse: always a clear sky",new(384,449),17,Faint,622,HorizontalAlignment.Center);
            DrawRect(new(0,492,1024,84),new("16323b"));DrawRect(new(0,488,1024,5),Gold);Say("Skye",new(30,543),26,Gold);Say(Line[..(int)said],new(112,543),26,Colors.White,890);
        }
        private void Icon(Vector2 c,WeatherSpell kind,bool night,float a)
        {
            Color Tone(string c)=>Paper.Lerp(new(c),a);Color sun=Tone("f0ab35"),grey=Tone("93a7ad"),dark=Tone("6f8590"),water=Tone("4a93c4");
            void Cloud(Vector2 p,float s,Color color){DrawCircle(p+new Vector2(-9,3)*s,8*s,color,true,-1,true);DrawCircle(p+new Vector2(1,-3)*s,11*s,color,true,-1,true);DrawCircle(p+new Vector2(11,3)*s,8*s,color,true,-1,true);DrawRect(new(p+new Vector2(-9,2)*s,new Vector2(20,9)*s),color);}
            void Star(Vector2 p,float s)
            {
                if(night){var arc=new List<Vector2>();for(int i=0;i<=16;i++)arc.Add(p+Vector2.FromAngle(Mathf.Lerp(-1.9f,1.9f,i/16f)+Mathf.Pi*.85f)*s*1.15f);for(int i=0;i<=16;i++)arc.Add(p+new Vector2(-.55f,.30f)*-s*.75f+Vector2.FromAngle(Mathf.Lerp(1.62f,-1.62f,i/16f)+Mathf.Pi*.85f)*s*.86f);DrawColoredPolygon(arc.ToArray(),Tone("7c86b8"));}
                else{DrawCircle(p,s,sun,true,-1,true);for(int i=0;i<8;i++){var way=Vector2.FromAngle(i*Mathf.Pi/4);DrawLine(p+way*s*1.32f,p+way*s*1.75f,sun,2.6f,true);}}
            }
            switch(kind)
            {
                case WeatherSpell.Clear:Star(c,night ? 11 : 9.5f);break;
                case WeatherSpell.Overcast:Cloud(c+new Vector2(4,-5),.80f,Tone("b9c6c8"));Cloud(c+new Vector2(-2,4),1,grey);break;
                case WeatherSpell.Fog:for(int i=0;i<4;i++){float y=c.Y-12+i*8,shift=i%2*5;DrawLine(new(c.X-17+shift,y),new(c.X+12+shift,y),grey,4,true);}break;
                case WeatherSpell.Wind:for(int i=0;i<3;i++){float y=c.Y-9+i*9;var p=new[]{new Vector2(c.X-18+i*4,y),new(c.X+4+i*3,y),new(c.X+12+i*2,y-2),new(c.X+13+i*2,y-7),new(c.X+8+i*2,y-8)};DrawPolyline(p,dark,3,true);}break;
                default:
                    Cloud(c+new Vector2(0,-6),1,kind==WeatherSpell.Storm ? dark : grey);
                    foreach(float x in kind==WeatherSpell.Storm ? new[]{-10f,12f} : new[]{-10f,0f,10f})DrawLine(c+new Vector2(x+2,9),c+new Vector2(x-2,18),water,3,true);
                    if(kind==WeatherSpell.Storm)DrawColoredPolygon(new[]{c+new Vector2(3,2),c+new Vector2(-5,13),c+new Vector2(0,13),c+new Vector2(-3,23),c+new Vector2(8,10),c+new Vector2(3,10)},sun);
                    break;
            }
        }
    }
}

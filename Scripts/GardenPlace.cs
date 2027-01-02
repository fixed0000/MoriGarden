using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// What Mori Garden is drawn with: the rock, ruins and distant land of Tools/garden_place.py, the ground with its worn
// ways, and everything that grows on it. Ways, water, ledges and solid things keep the places they always had.
internal static class GardenPlace
{
    private const string File="res://Assets/Garden/mori-garden.bin.gz",Shade="res://Assets/Garden/mori-garden-shade.bin";
    internal static readonly Vector2 MapFrom=new(-56,-34.5f),MapSize=new(134,82.5f);
    private const int Wide=536,High=330;
    private static ArrivalPlace? place;private static byte[]? shade;
    internal static ArrivalPlace Place=>place??=new(File){Living=true};
    // R a worn way, G sand, B how high the grass stands (of half a metre), A how much sky is seen from there.
    private static Image map=null!;
    internal static ImageTexture Map { get; private set; }=null!;

    internal static ShaderMaterial Masonry=>ArrivalShaders.Masonry(Place);
    private static byte[] Bytes(string path){string file=ProjectSettings.GlobalizePath(path);return System.IO.File.Exists(file) ? System.IO.File.ReadAllBytes(file) : Godot.FileAccess.GetFileAsBytes(path);}
    private static float Smooth(float a,float b,float x)=>Mathf.SmoothStep(0f,1f,Mathf.Clamp((x-a)/(b-a),0,1));
    private static readonly FastNoiseLite soft=new(){Seed=911,NoiseType=FastNoiseLite.NoiseTypeEnum.SimplexSmooth,Frequency=.045f,FractalOctaves=3},fine=new(){Seed=37,NoiseType=FastNoiseLite.NoiseTypeEnum.SimplexSmooth,Frequency=.33f,FractalOctaves=2};

    internal static float Trail(float x,float z)=>GardenWays.At(x,z);
    private static float Pond(float x,float z)=>new Vector2(x-GardenArt.Pond.X,z-GardenArt.Pond.Z).Length()-GardenArt.PondRadius;
    private static float Floor(float x,float z)=>Mathf.Max(Mathf.Abs(x-37)-14,Mathf.Abs(z+1)-10.5f);
    // Bare places: what stands there, and how far round it nothing grows.
    private static readonly (Vector2 At,float Radius)[] bare={(new(-5,4),1.2f),(new(5,4),1.7f),(new(-23.25f,-16),1.35f),(new(-23.25f,-14.58f),1.0f),(new(-18.45f,-15.6f),1.9f),(new(2,-5.15f),.35f),(new(-20.6f,-14.3f),1.6f),(new(-20.6f,-13.2f),1.2f)};
    private static float ShadeAt(float x,float z)
    {
        shade??=Bytes(Shade);const int w=261,h=149;float u=Mathf.Clamp((x+54)/.5f,0,w-1.001f),v=Mathf.Clamp((z+28)/.5f,0,h-1.001f);int i=(int)u,j=(int)v;float a=u-i,b=v-j;
        float S(int p,int q)=>shade[q*w+p]/200f;return Mathf.Lerp(Mathf.Lerp(S(i,j),S(i+1,j),a),Mathf.Lerp(S(i,j+1),S(i+1,j+1),a),b);
    }
    private static void Draw(IReadOnlyList<Vector2> trees)
    {
        var data=new byte[Wide*High*4];
        System.Threading.Tasks.Parallel.For(0,High,j=>
        {
            for(int i=0;i<Wide;i++)
            {
                float x=MapFrom.X+(i+.5f)*MapSize.X/Wide,z=MapFrom.Y+(j+.5f)*MapSize.Y/High;
                float n=Noise(x*.33f,z*.33f),m=Noise(x*.045f+9,z*.045f),pond=Pond(x,z),floor=Floor(x,z);
                float way=Trail(x+n*.35f,z+n*.35f);
                foreach(var (at,radius) in bare)way=Mathf.Max(way,.8f*(1-Smooth(radius-.1f,radius+.75f+n*.35f,new Vector2(x-at.X,z-at.Y).Length())));
                foreach(var tree in trees)way=Mathf.Max(way,.62f*(1-Smooth(.5f,1.25f+n*.3f,new Vector2(x-tree.X,z-tree.Y).Length())));
                float sand=1-Smooth(.55f,1.55f,pond+n*.45f);if(z<-17.2f)sand*=1-Smooth(-17.2f,-18.4f,z);
                float edge=Mathf.Min(Mathf.Min(x+52,74-x),Mathf.Min(z+25.5f,42-z));
                float tall=.16f+.10f*Smooth(-.1f,.5f,m)+.55f*Smooth(7,.5f,edge)+.62f*Smooth(.02f,.50f,m)*Smooth(12,26,new Vector2(x-1,z).Length());
                tall*=1-Smooth(.16f,.5f,way);tall*=1-Smooth(.1f,.55f,sand);tall*=pond<0 ? 0 : 1;if(floor<.1f)tall*=.10f+.9f*Smooth(-.9f,.1f,floor);
                if(MathF.Abs(x-5.5f)<6 && MathF.Abs(z-21.5f)<5 && Terrace(x,z))tall=0;
                if(x>-15.5f && x<-8 && z<-15)tall=0;
                float light=ShadeAt(x,z);foreach(var tree in trees){float d=new Vector2(x-tree.X,z-tree.Y).Length();light*=1-.42f*(1-Smooth(.6f,4.6f,d));}
                int k=(j*Wide+i)*4;data[k]=(byte)(Mathf.Clamp(way,0,1)*255);data[k+1]=(byte)(Mathf.Clamp(sand,0,1)*255);data[k+2]=(byte)(Mathf.Clamp(tall,0,1)*255);data[k+3]=(byte)(Mathf.Clamp(light/1.1f,.05f,1)*255);
            }
        });
        map=Image.CreateFromData(Wide,High,false,Image.Format.Rgba8,data);Map=ImageTexture.CreateFromImage(map);
    }
    private static bool Terrace(float x,float z)
    {
        for(int i=0;i<9;i++){var p=new Vector3(x-1-i*1.1f,0,z-18-i*.82f).Rotated(Vector3.Up,-Mathf.DegToRad(i*9));if(Mathf.Abs(p.X)<1.3f && Mathf.Abs(p.Z)<1)return true;}return false;
    }
    // A small smooth noise that several threads may ask at once, about -1..1.
    private static float Noise(float x,float y)
    {
        static float H(int a,int b){uint h=(uint)(a*374761393+b*668265263);h=(h^(h>>13))*1274126177;return (h^(h>>16))%65536/32768f-1;}
        float R(float u,float v){int i=Mathf.FloorToInt(u),j=Mathf.FloorToInt(v);float a=u-i,b=v-j;a*=a*(3-2*a);b*=b*(3-2*b);return Mathf.Lerp(Mathf.Lerp(H(i,j),H(i+1,j),a),Mathf.Lerp(H(i,j+1),H(i+1,j+1),a),b);}
        return R(x,y)*.62f+R(x*2.1f+7,y*2.1f)*.28f+R(x*4.3f,y*4.3f+3)*.14f;
    }
    internal static Color At(float x,float z)=>map.GetPixel(Mathf.Clamp((int)((x-MapFrom.X)/MapSize.X*Wide),0,Wide-1),Mathf.Clamp((int)((z-MapFrom.Y)/MapSize.Y*High),0,High-1));

    internal static void Build(Node3D root,IReadOnlyList<Vector2> trees)
    {
        Draw(trees);var made=Place.Build(root);made.Name="MoriGardenStone";
        // The distant land hides in the haze where the eye's reach ends; GardenHorizon tells it how far that is.
        var horizon=new Node3D{Name="GardenHorizon"};root.AddChild(horizon);
        foreach(var far in made.GetChildren().OfType<MeshInstance3D>().Where(m=>m.Name.ToString().StartsWith("far")).ToArray())
        {
            made.RemoveChild(far);horizon.AddChild(far);var skin=new ShaderMaterial{Shader=ArrivalShaders.LiveShade("distance",GardenShaders.Distance)};
            skin.SetShaderParameter("tex",ArrivalShaders.Picture("cliff"));skin.SetShaderParameter("macro",GardenTextureLibrary.Get("macro_noise"));far.MaterialOverride=skin;far.Layers=2;
        }
        GardenHorizon.Clouds(horizon);
        if(root.FindChild("PondWater",true,false) is MeshInstance3D pond){var water=GardenShaders.Pond();pond.MaterialOverride=water;root.AddChild(new ArrivalMirror{Name="PondMirror",Share=.4f,Level=.004f,Water=water,Near=p=>new Vector2(p.X+10,p.Z+10).Length()<34 && PondSeen(root)});}
        foreach(string name in new[]{"GardenLawn","PondFloor"})
            if(root.GetNodeOrNull<MeshInstance3D>(name) is {} lawn)lawn.MaterialOverride=name=="GardenLawn" ? GardenShaders.Ground() : GardenShaders.PondBed();
        if(root.FindChild("CourtyardWater",true,false) is MeshInstance3D basin)basin.MaterialOverride=GardenShaders.Basin();
        int grown=root.GetChildCount();Scatter(root,trees);
        // Small plants are left out of the picture on the water.
        foreach(var small in root.GetChildren().Skip(grown).OfType<GeometryInstance3D>())small.Layers=2;
        root.AddChild(new GardenGrass{Name="GrassBlades"});
    }

    private static bool PondSeen(Node3D root)
    {
        if(root.GetViewport()?.GetCamera3D() is not {} eye)return false;if(new Vector2(eye.GlobalPosition.X+10,eye.GlobalPosition.Z+10).Length()<14)return true;
        for(int ring=0;ring<2;ring++)for(int i=0;i<12;i++){float a=i*Mathf.Tau/12,q=ring==0 ? 11.5f : 5;if(eye.IsPositionInFrustum(new(-10+Mathf.Cos(a)*q,0,-10+Mathf.Sin(a)*q)))return true;}return false;
    }
    // Everything that grows wild, always in the same places, clear of ways, water, trees and things.
    private static void Scatter(Node3D root,IReadOnlyList<Vector2> trees)
    {
        var random=new RandomNumberGenerator{Seed=4242};var sets=new Dictionary<string,List<(Transform3D,Color)>>();
        bool Free(float x,float z,float reach)
        {
            if(x<-51.2f || x>73.2f || z<-24.6f || z>42)return false;if(x>-27.5f && x<2.2f && z<-17.5f)return false;
            if(Pond(x,z)<1.0f || Floor(x,z)<reach || GardenFern.Kept(new(x,z),reach))return false;if(Trail(x,z)>.12f || Trail(x+reach,z)>.3f || Trail(x-reach,z)>.3f || Trail(x,z+reach)>.3f || Trail(x,z-reach)>.3f)return false;
            if(new Vector2(x-6,(z-27)*1.4f).Length()<11.5f || new Vector2(x-5.5f,z-21.5f).Length()<6.2f)return false;return trees.All(t=>t.DistanceTo(new(x,z))>1.1f+reach);
        }
        void Put(string kind,float x,float z,float size,float tint,float y=0)
        {
            if(!sets.TryGetValue(kind,out var list))sets[kind]=list=new();float light=At(x,z).A*1.1f;
            list.Add((new(new Basis(Vector3.Up,random.Randf()*Mathf.Tau).Scaled(Vector3.One*size),new(x,y,z)),new(light,light,light,tint)));
        }
        void Cloud(string kind,Vector2 at,float spread,int count,float low,float high,float reach=.1f)
        {for(int i=0;i<count;i++){float a=random.Randf()*Mathf.Tau,q=Mathf.Sqrt(random.Randf())*spread;float x=at.X+Mathf.Cos(a)*q,z=at.Y+Mathf.Sin(a)*q;if(Free(x,z,reach))Put(kind,x,z,random.RandfRange(low,high),random.Randf());}}
        Vector2 Any()=>new(random.RandfRange(-51,73),random.RandfRange(-24,42));
        // Flowers come in drifts of one kind, denser where the grass is high.
        for(int i=0;i<230;i++){var at=Any();float wild=At(at.X,at.Y).B;if(random.Randf()>.45f+wild*1.6f)continue;Cloud("flower"+random.RandiRange(0,3),at,random.RandfRange(.8f,2.6f),random.RandiRange(6,22),.55f,.95f);}
        for(int i=0;i<900;i++){var at=Any();if(random.Randf()<At(at.X,at.Y).B*2.2f-.35f)Cloud("meadow",at,1.1f,random.RandiRange(2,6),.45f,.85f);}
        // Flowers and high grass keep company with the ways, now on one side, now on the other.
        foreach(var (line,half) in GardenWays.Lines)for(int i=2;i+2<line.Length;i+=2)
        {
            var step=(line[i+1]-line[i]).Normalized();var aside=new Vector2(-step.Y,step.X)*(random.Randf()<.5f ? 1 : -1)*(half+random.RandfRange(.9f,1.7f));if(random.Randf()<.30f)continue;
            if(random.Randf()<.55f)Cloud("flower"+random.RandiRange(0,3),line[i]+aside,.9f,random.RandiRange(5,13),.55f,.95f);else Cloud("meadow",line[i]+aside,.7f,random.RandiRange(2,5),.40f,.72f);
        }
        // The foot of the cliffs, the fences and the shade of trees: ferns and bushes.
        for(int i=0;i<620;i++)
        {
            var at=Any();float edge=Mathf.Min(Mathf.Min(at.X+52,74-at.X),Mathf.Min(at.Y+25,42-at.Y));if(random.Randf()>Smooth(6,.5f,edge))continue;
            if(random.Randf()<.55f)Cloud("fern",at,1.3f,random.RandiRange(1,4),.7f,1.35f,.5f);else if(edge<4 && Free(at.X,at.Y,.8f) && !(Mathf.Min(at.X+52,74-at.X)<4 && Mathf.Abs(at.Y-8)<2.6f)){float size=random.RandfRange(.8f,1.7f);Put("shrub",at.X,at.Y,size,random.Randf());Barrier.Round(root,new(at.X,0,at.Y),.85f*size,1.7f);}
        }
        foreach(var tree in trees)for(int i=0;i<4;i++){float a=random.Randf()*Mathf.Tau;Cloud("fern",tree+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*2.3f,.6f,2,.5f,.85f,.3f);}
        for(int i=0;i<46;i++){float a=random.Randf()*Mathf.Tau;if(Mathf.Sin(a)<-.55f || Mathf.Cos(a)>.62f)continue;float q=GardenArt.PondRadius+random.RandfRange(-.55f,.35f);for(int k=0;k<4;k++)Put("reed",GardenArt.Pond.X+Mathf.Cos(a)*q+random.RandfRange(-.4f,.4f),GardenArt.Pond.Z+Mathf.Sin(a)*q+random.RandfRange(-.4f,.4f),random.RandfRange(.45f,.85f),random.Randf(),-.12f);}
        // The dragonflies' perches are the tips of the reeds.
        foreach(var tip in GardenArt.ReedTips)Put("reed",tip.X,tip.Z,Mathf.Max(.45f,tip.Y/1.15f),.5f);
        // Lilies lie on still water, away from the fall, the stones and the swimmers' way out.
        for(int i=0;i<26;i++){float a=random.RandfRange(1.9f,3.9f),q=random.RandfRange(5.5f,10.2f);var at=new Vector2(GardenArt.Pond.X+Mathf.Cos(a)*q,GardenArt.Pond.Z+Mathf.Sin(a)*q);if(Mathf.Abs(at.Y+9.8f)<1.3f && at.X<-14)continue;if(at.DistanceTo(new(-13.2f,-10.8f))<3.1f)continue;Put("lily",at.X,at.Y,random.RandfRange(.8f,1.35f),random.Randf(),.014f);}
        foreach(var (kind,list) in sets)
        {
            int from=root.GetChildCount(),n=0;Place.Sow(root,kind,list);
            string name=kind.StartsWith("flower") ? "WildFlowers" : kind switch{"fern"=>"WildFern","reed"=>"PondRushes","lily"=>"PondLeaves","shrub"=>"WildShrub",_=>"DetailGrass"};
            foreach(var grown in root.GetChildren().Skip(from))grown.Name=$"{name}{kind[^1]}{n++}";
        }
    }
}

// The lawn near the eye: blades that stand where the map lets them, bend in the wind and give way to feet.
internal partial class GardenGrass : Node3D
{
    private ShaderMaterial near=null!,far=null!;private MultiMeshInstance3D close=null!,wide=null!;private readonly Vector4[] feet=new Vector4[12];
    public override void _Ready()
    {
        ProcessPriority=60;near=GardenShaders.Grass(1,14,0);far=GardenShaders.Grass(2,44,11);
        close=Field("Near",1,14,GardenShaders.Turf(324,1,.0068f,true,3),near);wide=Field("Far",2,44,GardenShaders.Turf(361,2,.016f,false,5),far);Follow();
    }
    private MultiMeshInstance3D Field(string name,float cell,float reach,Mesh mesh,Material skin)
    {
        var at=new List<Vector3>();int n=Mathf.CeilToInt(reach/cell);for(int i=-n;i<=n;i++)for(int j=-n;j<=n;j++)if(new Vector2(i,j).Length()*cell<reach+cell)at.Add(new(i*cell,0,j*cell));
        var multi=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=mesh,InstanceCount=at.Count};for(int i=0;i<at.Count;i++)multi.SetInstanceTransform(i,new(Basis.Identity,at[i]));
        var shown=new MultiMeshInstance3D{Name=name,Multimesh=multi,MaterialOverride=skin,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Layers=2,ExtraCullMargin=2,PhysicsInterpolationMode=PhysicsInterpolationModeEnum.Off};AddChild(shown);return shown;
    }
    public override void _Process(double delta)=>Follow();
    private void Follow()
    {
        if(GetViewport()?.GetCamera3D() is not {} eye)return;var at=eye.GlobalPosition;bool seen=at.Y<60;Visible=seen;if(!seen)return;
        close.GlobalPosition=new(Mathf.Round(at.X),0,Mathf.Round(at.Z));wide.GlobalPosition=new(Mathf.Round(at.X/2)*2,0,Mathf.Round(at.Z/2)*2);close.Visible=at.Y<15;
        int i=0;if(GetTree().CurrentScene is GardenGame game)foreach(var step in game.GardenFeet(at,feet.Length))feet[i++]=step;for(;i<feet.Length;i++)feet[i]=new(0,-100,0,.1f);
        near.SetShaderParameter("feet",feet);
    }
}

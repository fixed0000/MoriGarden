using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What grows and stands beside the Jewel courses.
internal sealed partial class JewelArt
{
    private NatureModels batch=null!;
    private bool Over(float x,float z,float clear)
    {
        // Nothing may stand on the way, under a flight line or on a built road.
        foreach(var s in ways)if((s.X-x)*(s.X-x)+(s.Y-z)*(s.Y-z)<clear*clear)return true;return false;
    }
    private Vector2[] ways=null!;
    private Transform3D Pose(float x,float z,float size,float sink=.05f)=>new(Basis.FromEuler(new(0,R(0,Mathf.Tau),0)).Scaled(Vector3.One*size),new(x,Height(x,z)-sink,z));
    private float Slope(float x,float z)=>Mathf.Max(Mathf.Abs(Height(x+.8f,z)-Height(x-.8f,z)),Mathf.Abs(Height(x,z+.8f)-Height(x,z-.8f)))/1.6f;
    private void Scatter(int count,float clear,float reach,float slope,float low,float highest,Action<float,float,int> plant,Func<float,float,bool>? where=null)
    {
        float x0=land.Min(p=>p.X)-reach,x1=land.Max(p=>p.X)+reach,z0=land.Min(p=>p.Z)-Mathf.Min(reach,24),z1=land.Max(p=>p.Z)+Mathf.Min(reach,30);int placed=0;
        for(int i=0;i<count*9 && placed<count;i++)
        {
            float x=R(x0,x1),z=R(z0,z1);float y=Height(x,z);if(y<low || y>highest || Slope(x,z)>slope || Over(x,z,clear) || where!=null && !where(x,z))continue;plant(x,z,placed++);
        }
    }
    private void Dress()
    {
        ways=course.Samples.Where((_,i)=>i%6==0).Select(s=>new Vector2(s.Point.Position.X,s.Point.Position.Z)).Concat(shape.Lower.Values.SelectMany(r=>r.Where((_,i)=>i%2==0).Select(p=>new Vector2(p.X,p.Z))))
            // Room for the eye beside a flight, and an open place round the podium.
            .Concat(course.Samples.Where((s,i)=>i%6==0 && s.Point.Surface==RaceSurface.Fly).SelectMany(s=>new[]{-3f,3f}.Select(x=>new Vector2(s.Point.Position.X+x,s.Point.Position.Z))))
            .Concat(from x in Enumerable.Range(-2,5) from z in Enumerable.Range(0,5) select new Vector2(course.Anchors[^1].X+x*1.5f,course.Anchors[^1].Z+z*2)).ToArray();
        batch=new(root,24);var look=Style;var leaves=NatureModels.Foliage(new(look.Leaves));var tuft=NatureModels.Foliage(new(look.Tuft));var rock=NatureModels.StoneMaterial().WithTint(look.Rock);
        var trees=new[]{NatureModels.Tree(0,154),NatureModels.Tree(2,211),NatureModels.Tree(1,377)};var palm=NatureModels.Palm(23);var bark=GardenSurfaceMaterials.Bark;
        void Tree(float x,float z,float size,int kind){var t=trees[kind%3];var pose=Pose(x,z,size);batch.Instance("JewelTrunk"+kind%3,t.Trunk,bark,pose);batch.Instance("JewelCrown"+kind%3,t.Crown,leaves,pose);}
        void Palm(float x,float z,float size){var pose=Pose(x,z,size);batch.Instance("JewelPalm",palm.Trunk,GardenSurfaceMaterials.PalmBark,pose);batch.Instance("JewelPalmCrown",palm.Crown,leaves,pose);}
        void Stones(int count,float clear,float from,float to)=>Scatter(count,clear,30,2,-9,99,(x,z,i)=>{float s=R(from,to);batch.Instance("JewelRock"+i%4,NatureModels.Rock(i%4+20),rock,new(Basis.FromEuler(new(0,R(0,6),0)).Scaled(new(s*1.25f,s*.8f,s)),new(x,Height(x,z)+s*.12f,z)));});
        void Green(int count,float low=.15f)=>Scatter(count,3.3f,13,1.1f,low,99,(x,z,i)=>{int kind=i%9;float s=R(.8f,1.6f);if(kind<6)batch.Instance("JewelGrass",NatureModels.Understory(0),tuft,Pose(x,z,s));else if(kind<8)batch.Instance("JewelShrub",NatureModels.Understory(2),leaves,Pose(x,z,s));else batch.Instance("JewelFlower",NatureModels.Understory(3),NatureModels.Foliage(new(course.Key=="topaz" ? "f0b34a" : "eac3dc")),Pose(x,z,s));});
        switch(course.Key)
        {
            case "aquamarine":
                Scatter(46,5.2f,34,.9f,.05f,99,(x,z,i)=>Palm(x,z,R(.7f,1.15f)));Stones(60,5.4f,.5f,1.7f);Green(420,.12f);Ruins(26,StadiumRaceArt.PoolLevel);Watchers();break;
            case "topaz":
                Scatter(150,5.5f,46,.9f,.2f,99,(x,z,i)=>Tree(x,z,R(.7f,1.25f),i));Stones(70,4.6f,.5f,2.2f);Green(900,.2f);Bridges();Banners();break;
            case "peridot":
                Scatter(300,4.4f,44,.9f,-9,99,(x,z,i)=>Tree(x,z,R(.75f,1.5f),i));Stones(80,3.9f,.35f,1.5f);Green(1500,-9);Milestones();break;
            case "garnet":
                Scatter(60,6,40,.8f,-9,99,(x,z,i)=>{if(i%3==0)Tree(x,z,R(.5f,.8f),i);else batch.Instance("JewelShrub",NatureModels.Understory(2),leaves,Pose(x,z,R(1.2f,2.2f)));});Stones(110,3.7f,.35f,1.9f);Scatter(420,3.2f,12,1.2f,-9,99,(x,z,i)=>batch.Instance("JewelGrass",NatureModels.Understory(0),tuft,Pose(x,z,R(.7f,1.3f))));Crystals(34,"b3202f","ff5a55");break;
            case "onyx":
                Halls("temple");Scatter(130,6.6f,44,.9f,-9,99,(x,z,i)=>{if(i%3==0)Palm(x,z,R(.8f,1.3f));else Tree(x,z,R(.7f,1.3f),i);});Stones(60,6.4f,.5f,1.8f);Scatter(700,5.4f,16,1.1f,-9,99,(x,z,i)=>batch.Instance(i%5==0 ? "JewelShrub" : "JewelGrass",NatureModels.Understory(i%5==0 ? 2 : 0),i%5==0 ? leaves : tuft,Pose(x,z,R(.8f,1.6f))));break;
            default:
                Scatter(190,5.0f,44,.9f,.25f,99,(x,z,i)=>Tree(x,z,R(.7f,1.3f),i));Stones(90,4.4f,.4f,1.9f);Green(900,.25f);Ruins(9,StadiumRaceArt.PoolLevel);Halls("temple");Bridges();Banners();Crystals(30,"bfe6ff","eafaff");break;
        }
        batch.Flush();
    }
    // Points beside the way: distance, side, how far out.
    private IEnumerable<(float D,int Side,Vector3 At,float Yaw)> Beside(string place,float every,float from,float to,Func<int,bool>? section=null)
    {
        float start=0;
        for(int i=0;i<course.Surfaces.Length;i++)
        {
            float end=start+course.Lengths[i];
            if(PlaceOf(i)==place && course.Surfaces[i]!=RaceSurface.Power && (section==null || section(i)))
                for(float d=start+every*.4f;d<end;d+=every)foreach(int side in new[]{-1,1}){var at=Edge(d,side*R(from,to));yield return(d,side,at,Yaw(course.Tangent(d)));}
            start=end;
        }
    }
    // Columns of a drowned town: some whole, some broken off, some lying; arches between a few of them.
    private void Ruins(int most,float level)
    {
        int made=0;var stone=MarbleIsle.Marble("e6eee9",.36f,.5f);
        foreach(var (d,side,at,yaw) in Beside("lagoon",7.4f,4.0f,6.8f,i=>course.Surfaces[i]==RaceSurface.Swim))
        {
            if(made++>=most || Over(at.X,at.Z,3.5f))continue;float ground=Mathf.Min(Height(at.X,at.Z),level-.2f)-.2f;int kind=made%5;float size=R(.85f,1.05f);
            if(kind is 0 or 3)Piece(MarbleIsle.ColumnMesh,new(at.X,ground,at.Z),stone,new(R(-.05f,.05f),R(0,6),R(-.05f,.05f)),size,true);
            else if(kind==1)Piece(MarbleIsle.Lathe(new[]{(0f,0f),(.44f,0),(.44f,.14f),(.38f,.16f),(.33f,.30f),(.285f,.36f),(.28f,1.1f+R(0,.9f)),(.12f,1.25f+R(0,1)),(0,1.2f)},40,18,.075f,5,6),new(at.X,ground,at.Z),stone,new(R(-.09f,.09f),0,R(-.09f,.09f)),size,true);
            else if(kind==2)Piece(MarbleIsle.ColumnMesh,new(at.X,level-.12f,at.Z),stone,new(Mathf.Pi/2-.06f,R(0,6),0),.8f,true);
            else
            {
                // A gateway half under water, its two feet on the bed.
                var gate=new Node3D{Position=new(at.X,ground,at.Z),Rotation=new(0,yaw+R(-.4f,.4f),0)};still.AddChild(gate);foreach(int s in new[]{-1,1})Part(gate,MarbleIsle.ColumnMesh,new(s*1.15f,0,0),stone,default,Vector3.One*.72f);
                for(int k=0;k<9;k++){float a=Mathf.Pi*(k+.5f)/9;if(k is 6 && made%2==0)break;Part(gate,new BoxMesh{Size=new(.46f,.36f,.42f)},new(-Mathf.Cos(a)*1.15f,2.48f+Mathf.Sin(a)*1.0f,0),stone,new(0,0,Mathf.Pi/2-a));}
            }
        }
        // Slabs of a sunken road shimmer under the swimmers.
        foreach(var s in course.Samples.Where((s,i)=>s.Point.Surface==RaceSurface.Swim && i%9==0)){var p=s.Point.Position;if(random.NextDouble()<.3)continue;Piece(new BoxMesh{Size=new(R(.8f,1.5f),.16f,R(.7f,1.2f))},new(p.X+R(-2.2f,2.2f),-1.02f+R(-.08f,.05f),p.Z),stone,new(R(-.06f,.06f),R(0,3),R(-.06f,.06f)));}
    }
    // Marble Pets on the platforms, looking over the water.
    private void Watchers()
    {
        var stone=MarbleIsle.Marble("eef3ef",.26f,.36f);
        foreach(int section in shape.Built.Skip(1)){float d=course.Lengths.Take(section).Sum()+course.Lengths[section]*.35f;foreach(int side in new[]{-1,1}){var at=Edge(d,side*2.55f);Piece(new BoxMesh{Size=new(.62f,.34f,.62f)},at+Vector3.Up*.17f,stone);MarbleIsle.PetFigure(stone,still,at+Vector3.Up*.34f,Yaw(course.Tangent(d))-side*Mathf.Pi/2,1.5f,side>0 ? 1.9f : .3f,side>0 ? .3f : 1.9f,-.1f);}}
    }
    // What is left of the bridges: a few ribs of an arch on either side of every gap.
    private void Bridges()
    {
        foreach(int section in shape.Lower.Keys)
        {
            var a=V(course.Anchors[section]);var b=V(course.Anchors[section+1]);var flat=new Vector3(b.X-a.X,0,b.Z-a.Z).Normalized();float yaw=Mathf.Atan2(flat.X,flat.Z);
            foreach(var (edge,way) in new[]{(a,1),(b,-1)})foreach(int side in new[]{-1,1})
            {
                int ribs=way>0 ? 6 : 5;var foot=edge+new Vector3(flat.Z,0,-flat.X)*side*2.35f+Vector3.Down*.55f;
                for(int k=0;k<ribs;k++){float t=k/9f;var at=foot+flat*way*(k*.52f+.1f)+Vector3.Up*(-2.1f*(1-Mathf.Sin(Mathf.Min(1,t*1.5f)*Mathf.Pi/2)));Piece(new BoxMesh{Size=new(.62f,.52f,.56f)},at,Trim,new(way*(.75f-.75f*Mathf.Min(1,t*1.5f)),yaw,0));}
            }
            // One lonely pier stands in the middle of the valley.
            var mid=a.Lerp(b,.52f);float ground=Height(mid.X,mid.Z);float tall=Mathf.Min(a.Y,b.Y)-ground-2.0f;if(tall>1.2f && !shape.Lower[section].Any(p=>new Vector2(p.X-mid.X,p.Z-mid.Z).Length()<3.2f))
            {Piece(new CylinderMesh{TopRadius=.7f,BottomRadius=.95f,Height=tall,RadialSegments=18},new(mid.X,ground+tall*.5f,mid.Z),Trim,default,1,true);Piece(NatureModels.Rock(61),new(mid.X,ground+tall,mid.Z),Trim,default,.85f);}
        }
    }
    // Long cloths at the edges of the terraces show which way the valley wind blows.
    private void Banners()
    {
        int n=0;string[] colors=course.Key=="topaz" ? new[]{"e8963a","f2c65a","c8563a"} : new[]{"7fb9e8","e9f3ff","b9a3e6"};
        foreach(int section in shape.Lower.Keys)foreach(var anchor in new[]{section,section+1})foreach(int side in new[]{-1,1})
        {
            var a=V(course.Anchors[anchor]);var t=course.Anchors[section+1]-course.Anchors[section];float yaw=Mathf.Atan2(t.X,t.Z);var right=new Vector3(Mathf.Cos(yaw),0,-Mathf.Sin(yaw));var foot=a+right*side*2.7f-new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw))*(anchor==section ? .5f : -.5f);
            Piece(new CylinderMesh{TopRadius=.03f,BottomRadius=.045f,Height=2.5f},foot+Vector3.Up*1.25f,Gold);
            var cloth=new MeshInstance3D{Mesh=new PlaneMesh{Size=new(1.5f,.46f),SubdivideWidth=18,Orientation=PlaneMesh.OrientationEnum.Z},Position=foot+Vector3.Up*2.2f,Rotation=new(0,yaw-Mathf.Pi/2,0),MaterialOverride=new ShaderMaterial{Shader=Cloth}};
            ((ShaderMaterial)cloth.MaterialOverride).SetShaderParameter("tint",new Color(colors[n++%3]));root.AddChild(cloth);
        }
    }
    private static Shader? cloth;
    private static Shader Cloth=>cloth ??= new(){Code="shader_type spatial;render_mode cull_disabled;uniform vec4 tint:source_color;varying float k;void vertex(){VERTEX.x+=.75;k=VERTEX.x/1.5;VERTEX.z+=sin(k*7.0-TIME*6.5)*.13*k;VERTEX.y-=k*k*.10;NORMAL=normalize(vec3(-cos(k*7.0-TIME*6.5)*.55*k,0.0,1.0));}void fragment(){float edge=step(.86,abs(UV.y-.5)*2.0);ALBEDO=mix(tint.rgb,vec3(1.0,.96,.84),edge*.8);ROUGHNESS=.9;}"};
    // Old stones with a number of paws on them, and mushrooms at the bends.
    private void Milestones()
    {
        var stone=BambooShrine.Stone();int n=0;
        foreach(var (d,side,at,yaw) in Beside("forest",11.5f,3.0f,3.5f))
        {
            n++;if(n%2==0)continue;float y=Height(at.X,at.Z);var post=new Node3D{Position=new(at.X,y-.06f,at.Z),Rotation=new(0,yaw,R(-.07f,.07f))};still.AddChild(post);
            if(n%4==1)BambooShrine.StoneLantern(still,new(at.X,y-.04f,at.Z),.62f,stone,false);
            else{Part(post,new CapsuleMesh{Radius=.22f,Height=1.0f,RadialSegments=14,Rings=6},Vector3.Up*.38f,stone,default,new(1,1,.55f));for(int k=0;k<4;k++)Part(post,new SphereMesh{Radius=.5f,Height=1},new((k-1.5f)*.075f,.66f+(k is 1 or 2 ? .05f : 0),-.115f),GardenArt.Material(new("d8d3bd")),default,new(.05f,.06f,.03f));Part(post,new SphereMesh{Radius=.5f,Height=1},new(0,.56f,-.12f),GardenArt.Material(new("d8d3bd")),default,new(.14f,.10f,.03f));}
        }
    }
    // Crystals growing out of the rock in bunches.
    private void Crystals(int count,string deep,string bright)
    {
        var skin=new StandardMaterial3D{AlbedoColor=new(deep),Metallic=.25f,Roughness=.08f,EmissionEnabled=true,Emission=new(deep),EmissionEnergyMultiplier=.35f,RimEnabled=true,Rim=.8f,RimTint=.2f};var light=new StandardMaterial3D{AlbedoColor=new(bright),Metallic=.2f,Roughness=.06f,EmissionEnabled=true,Emission=new(bright),EmissionEnergyMultiplier=.22f,RimEnabled=true,Rim=.8f};
        var gem=Crystal();string place=course.Key=="garnet" ? "canyon" : "sky";int made=0;
        void Bunch(Vector3 at,float size){int n=random.Next(3,7);for(int k=0;k<n;k++){float a=k*Mathf.Tau/n+R(-.3f,.3f),lean=k==0 ? 0 : R(.25f,.65f);Piece(gem,at+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(k==0 ? 0 : .14f*size),k%3==1 ? light : skin,new(lean*Mathf.Cos(a),0,-lean*Mathf.Sin(a)),size*(k==0 ? 1 : R(.45f,.8f)));}}
        foreach(var (_,side,at,_) in Beside(place,3.4f,3.1f,4.6f,i=>course.Surfaces[i]==RaceSurface.Run && !shape.Built.Contains(i))){if(made++>=count)return;Bunch(new(at.X,Height(at.X,at.Z)-.08f,at.Z),R(.45f,1.1f));}
        if(place=="sky")foreach(int section in shape.Built.Where(i=>PlaceOf(i)=="sky")){float d=course.Lengths.Take(section).Sum()+course.Lengths[section]*.5f;foreach(int side in new[]{-1,1})Bunch(Edge(d,side*2.75f,-.04f),R(.5f,.8f));}
        if(course.Key=="diamond")foreach(int side in new[]{-1,1})Bunch(V(course.Anchors[^1])+new Vector3(side*3.3f,-.04f,6.6f),1.9f);
    }
    private static Mesh Crystal()
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);const int n=6;Vector3 P(int k,float r,float y){float a=k*Mathf.Tau/n;return new(Mathf.Sin(a)*r,y,Mathf.Cos(a)*r);}
        for(int k=0;k<n;k++){foreach(var p in new[]{P(k,.09f,0),P(k,.13f,.62f),P(k+1,.09f,0),P(k+1,.09f,0),P(k,.13f,.62f),P(k+1,.13f,.62f),P(k,.13f,.62f),new Vector3(0,.95f,0),P(k+1,.13f,.62f)})s.AddVertex(p);}
        s.GenerateNormals();return s.Commit();
    }
    // Halls: walls with niches, columns, broken beams and bowls of fire; open to the sky, so that nobody watches in the dark.
    private void Halls(string place)
    {
        float start=0;var fire=Glow(course.Key=="onyx" ? "ffb347" : "9fd4ff",1.6f);lamps.Add(fire);int n=0;
        for(int i=0;i<course.Surfaces.Length;i++)
        {
            float end=start+course.Lengths[i];
            if(PlaceOf(i)==place && shape.Built.Contains(i))
            {
                for(float d=start+.6f;d<end-.5f;d+=1.0f)foreach(int side in new[]{-1,1})
                {
                    // The wall is lower where time has been at it.
                    float worn=relief.GetNoise2D(d*5,side*40),tall=Mathf.Clamp(1.5f+worn*2.4f,.45f,2.3f),yaw=Yaw(course.Tangent(d));var at=Edge(d,side*4.28f);
                    Piece(new BoxMesh{Size=new(.36f,tall,1.06f)},at+Vector3.Up*tall*.5f,Trim,new(0,yaw,0));Piece(new BoxMesh{Size=new(.46f,.10f,1.06f)},at+Vector3.Up*(tall+.03f),Trim,new(0,yaw,0));
                }
                for(float d=start+1.8f;d<end-1;d+=4.6f,n++)
                {
                    float yaw=Yaw(course.Tangent(d));
                    foreach(int side in new[]{-1,1}){Piece(MarbleIsle.ColumnMesh,Edge(d,side*3.75f),Trim,new(0,yaw,0),.86f);if(n%2==0)Bowl(Edge(d+2.1f,side*3.6f),fire);}
                    if(n%3!=2){var at=Edge(d,0,3.14f);Piece(new BoxMesh{Size=new(8.5f,.34f,.52f)},at,Trim,new(0,yaw,0));Piece(new BoxMesh{Size=new(8.8f,.12f,.64f)},at+Vector3.Up*.23f,Trim,new(0,yaw,0));}
                }
            }
            start=end;
        }
    }
    private void Bowl(Vector3 at,StandardMaterial3D fire)
    {
        Piece(MarbleIsle.Lathe(new[]{(0f,0f),(.20f,0),(.20f,.05f),(.07f,.10f),(.06f,.55f),(.10f,.60f),(.26f,.72f),(.28f,.80f),(.24f,.80f),(0,.72f)},22),at,Gold);
        for(int k=0;k<4;k++)root.AddChild(new MeshInstance3D{Mesh=new SphereMesh{Radius=.5f,Height=1,RadialSegments=10,Rings=6},Position=at+new Vector3(R(-.09f,.09f),.86f+k*.05f,R(-.09f,.09f)),Scale=new(.17f-.03f*k,.26f-.02f*k,.17f-.03f*k),MaterialOverride=fire,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What the camp has got by work: the heaps of the store, the places where things are found, and everything that was
// built. Half-built things stand there half-built; what is only looked at in the plan is shown as a pale picture.
internal sealed partial class CampStage
{
    private readonly Dictionary<string,Node3D> sources=new(StringComparer.Ordinal);
    private readonly Dictionary<string,int> sourceLeft=new(StringComparer.Ordinal);
    private Node3D? works,heaps;
    private string worksShown="",heapsShown="";
    internal int WorksShown { get; private set; }
    internal int SourcePieces=>sourceLeft.Values.Sum();
    internal static Vector2 PlaceOf(CampUpgrade u)=>u.Branch switch { CampBranch.Comfort=>u.Level==3 ? new(0,-2.45f) : new(1.9f,-.05f),CampBranch.Cooking=>u.Level==1 ? new(.15f,-.05f) : u.Level==2 ? new(-.72f,-.78f) : new(-1.75f,-.95f),_=>u.Level==1 ? new(2.25f,-.95f) : u.Level==2 ? new(2.72f,-.80f) : new(1.55f,-1.45f) };
    internal static string LoadName(ResourceKind kind,int count)=>kind switch { ResourceKind.Brushwood=>"wood",ResourceKind.Water=>"water",ResourceKind.Fruit=>count>1 ? "fruits" : "fruit",_=>kind.ToString().ToLowerInvariant() };

    private static MeshInstance3D Put(Node3D to,Mesh mesh,Material skin,float x,float y,float z,Basis? turn=null){var item=new MeshInstance3D { Mesh=mesh,MaterialOverride=skin,Transform=new(turn ?? Basis.Identity,new(x,y,z)) };to.AddChild(item);return item;}
    private static Mesh Pole(float length,float thick,int sides=10)=>new CylinderMesh { TopRadius=thick*.92f,BottomRadius=thick,Height=length,RadialSegments=sides };
    private static Mesh Block(float x,float y,float z)=>new BoxMesh { Size=new(x,y,z) };
    private static Mesh Ball(float r,float flat=1)=>new SphereMesh { Radius=r,Height=2*r*flat,RadialSegments=14,Rings=7 };
    private static readonly Basis Lying=new(Vector3.Back,Mathf.Pi/2),Along=new(Vector3.Right,Mathf.Pi/2);
    // One piece of each thing, as it lies on a heap, in a Pet's arms or where it grows.
    private static void One(Node3D to,ResourceKind kind,int i,float x,float y,float z)
    {
        float r=i*2.399f;
        switch(kind)
        {
            case ResourceKind.Timber:Put(to,Pole(.62f,.052f),Skin(i%2==0 ? "8a6743" : "7b5a3a"),x,y+.05f,z,Lying);foreach(float s in new[]{-1f,1f})Put(to,Pole(.012f,.045f),Skin("d9b886"),x+s*.308f,y+.05f,z,Lying);break;
            case ResourceKind.Stone:Put(to,Ball(.095f,.78f),Skin(i%2==0 ? "8b8f90" : "a09c92"),x,y+.06f,z,new Basis(Vector3.Up,r).Scaled(new(1.15f,1,.92f)));break;
            case ResourceKind.Fibre:for(int k=0;k<6;k++)Put(to,Pole(.34f,.008f,5),Skin(k%2==0 ? "a9b06a" : "c3b877"),x+.012f*(k-2.5f),y+.03f+.008f*(k%3),z,new Basis(Vector3.Up,.05f*(k-3))*Lying);Put(to,Pole(.02f,.036f),Skin("8c6b45"),x,y+.035f,z,Lying);break;
            case ResourceKind.Berries:for(int k=0;k<5;k++)Put(to,Ball(.026f),Skin(k%2==0 ? "b2394a" : "8e2c52",.45f),x+.035f*Mathf.Cos(k*1.26f),y+.03f+(k==4 ? .035f : 0),z+.035f*Mathf.Sin(k*1.26f));break;
            case ResourceKind.Herbs:for(int k=0;k<5;k++)Put(to,Ball(.045f,.35f),Skin(k%2==0 ? "6f9a58" : "8bb06b"),x+.03f*(k-2),y+.05f+.02f*(k%2),z,new Basis(Vector3.Back,.5f*(k-2)));break;
            case ResourceKind.Seeds:Put(to,Ball(.065f,1.1f),Skin("c2a574"),x,y+.06f,z);Put(to,Pole(.025f,.03f),Skin("7c5c3a"),x,y+.125f,z);break;
            case ResourceKind.Fruit:Put(to,Ball(.07f),Skin(FruitTree.FruitColor(FruitKinds.Garden).ToHtml(false),.5f),x,y+.065f,z);break;
            case ResourceKind.Brushwood:Put(to,Pole(.42f,.024f,7),Skin(i%2==0 ? "6b4f35" : "7c5f41"),x,y+.025f,z,new Basis(Vector3.Up,.25f*Mathf.Sin(r))*Lying);break;
        }
    }
    private static Node3D? Armful(string what)
    {
        if(!Enum.TryParse<ResourceKind>(what,true,out var kind) || kind==ResourceKind.Water)return null;
        var load=new Node3D { Name="CampLoad" };int n=kind is ResourceKind.Timber or ResourceKind.Stone ? 2 : 3;
        for(int i=0;i<n;i++)One(load,kind,i,kind==ResourceKind.Timber || kind==ResourceKind.Fibre ? 0 : (i-(n-1)/2f)*.11f,(kind is ResourceKind.Timber or ResourceKind.Fibre ? i*.06f : 0)-.04f,0);return load;
    }

    // ---- Where things are found ----
    internal void Source(ResourceSource s,int left)
    {
        if(sourceLeft.TryGetValue(s.Id,out int was) && was==left)return;
        sourceLeft[s.Id]=left;if(sources.TryGetValue(s.Id,out var old))old.QueueFree();
        var node=SourceArt(s,left);node.Position=new(s.X,0,s.Z);AddChild(node);sources[s.Id]=node;
    }
    // The same things lie everywhere: round a camp, by the way, in the village.
    internal static Node3D SourceArt(ResourceSource s,int left)
    {
        var node=new Node3D { Name="Source_"+s.Kind };int n=Math.Min(6,(left+1)/2);
        switch(s.Kind)
        {
            case ResourceKind.Water:
                Put(node,Pole(.03f,.36f,24),Skin("5d4f3c"),0,.006f,0);Put(node,Pole(.01f,.32f,24),new StandardMaterial3D { AlbedoColor=new("5f9fb8"),Roughness=.08f,MetallicSpecular=.7f },0,.02f,0);
                for(int i=0;i<9;i++){float a=i*Mathf.Tau/9;Put(node,Ball(.07f,.7f),Skin(i%2==0 ? "8b8f90" : "9d9a8f"),.37f*Mathf.Cos(a),.02f,.33f*Mathf.Sin(a));}break;
            case ResourceKind.Fruit when s.High:
                Put(node,Pole(1.05f,.06f),Skin("6f5238"),0,.52f,0);for(int i=0;i<5;i++)Put(node,Ball(.28f,.8f),Skin(i%2==0 ? "6d9355" : "7fa463"),.24f*Mathf.Cos(i*1.26f),1.12f+.10f*(i%2),.18f*Mathf.Sin(i*1.26f));
                for(int i=0;i<n;i++)One(node,ResourceKind.Fruit,i,.30f*Mathf.Cos(i*1.05f),.82f+.05f*(i%2),.16f+.08f*Mathf.Sin(i*1.05f));break;
            case ResourceKind.Berries:
                for(int i=0;i<5;i++)Put(node,Ball(.17f,.85f),Skin(i%2==0 ? "567d4b" : "658c55"),.17f*Mathf.Cos(i*1.26f),.13f+.06f*(i%2),.12f*Mathf.Sin(i*1.26f));for(int i=0;i<n;i++)One(node,s.Kind,i,.22f*Mathf.Cos(i*1.05f),.13f+.07f*(i%2),.17f+.05f*Mathf.Sin(i*1.9f));break;
            case ResourceKind.Fibre:
                for(int i=0;i<5+2*left;i++){float a=i*2.399f,r=.05f*Mathf.Sqrt(i);float h=.34f+.05f*(i%4);Put(node,Pole(h,.009f,5),Skin(i%3==0 ? "c3b877" : "93a35c"),r*Mathf.Cos(a),h/2,r*Mathf.Sin(a),new Basis(new Vector3(Mathf.Sin(a),0,-Mathf.Cos(a)).Normalized(),-.16f-.03f*(i%3)));}break;
            case ResourceKind.Herbs:
                for(int i=0;i<3+n;i++)One(node,s.Kind,i,.16f*Mathf.Cos(i*2.4f),0,.13f*Mathf.Sin(i*2.4f));break;
            default:
                for(int i=0;i<n;i++){int row=i<3 ? 0 : i<5 ? 1 : 2;float at=i<3 ? i-1 : i<5 ? i-3.5f : 0;if(s.Kind is ResourceKind.Timber or ResourceKind.Brushwood)One(node,s.Kind,i,0,row*.09f,at*.115f);else One(node,s.Kind,i,at*.19f,row*.12f,.05f*(i%2));}break;
        }
        return node;
    }

    // ---- The store ----
    internal void Show(CampRecord record)
    {
        Show(new CampStock(record.Store.Count(ResourceKind.Brushwood),record.Store.Count(ResourceKind.Water)));
        string key=string.Join(",",record.Store.Items.OrderBy(p=>p.Key).Select(p=>p.Key+p.Value));if(key==heapsShown)return;
        heapsShown=key;heaps?.QueueFree();heaps=new Node3D { Name="Store" };AddChild(heaps);int place=0;
        foreach(var kind in new[]{ResourceKind.Timber,ResourceKind.Stone,ResourceKind.Fibre,ResourceKind.Fruit,ResourceKind.Berries,ResourceKind.Herbs,ResourceKind.Seeds})
        {
            int n=Math.Min(6,(record.Store.Count(kind)+1)/2);bool basket=kind is not (ResourceKind.Timber or ResourceKind.Stone or ResourceKind.Fibre);float x=.62f+(kind==ResourceKind.Timber ? 0 : .12f)+.33f*place++,z=basket ? -1.20f : -1.28f;if(n==0)continue;
            if(basket){Put(heaps,new CylinderMesh { TopRadius=.13f,BottomRadius=.10f,Height=.12f,RadialSegments=18 },Skin("a98352"),x,.06f,z);Put(heaps,new TorusMesh { InnerRadius=.118f,OuterRadius=.142f,Rings=22,RingSegments=8 },Skin("8e6b41"),x,.12f,z);}
            for(int i=0;i<n;i++){int row=i<3 ? 0 : i<5 ? 1 : 2;float at=i<3 ? i-1 : i<5 ? i-3.5f : 0;if(basket)One(heaps,kind,i,x+.055f*Mathf.Cos(i*2.4f),.10f+.02f*(i/3),z+.05f*Mathf.Sin(i*2.4f));else if(kind==ResourceKind.Stone)One(heaps,kind,i,x+at*.15f,row*.11f,z);else One(heaps,kind,i,x,row*.09f,z+at*.11f);}
        }
    }

    // ---- What was built ----
    internal void Improve(CampRecord record,CampUpgrade? plan=null)
    {
        int part=record.Under==null ? 0 : (int)(6*record.Progress/record.Needed);string key=string.Join(",",record.Levels.OrderBy(p=>p.Key).Select(p=>p.Key+p.Value))+"/"+record.Building+part+"/"+plan?.Title;if(key==worksShown)return;
        worksShown=key;works?.QueueFree();works=new Node3D { Name="Works" };AddChild(works);WorksShown=0;
        foreach(var u in CampTree.All)
        {
            bool there=record.Level(u.Branch)>=u.Level,building=record.Under==u;if(!there && !building && plan!=u)continue;
            var node=new Node3D { Name=$"{u.Branch}{u.Level}" };works.AddChild(node);Made(node,u);if(there){WorksShown++;continue;}
            var pieces=Meshes(node).ToList();
            if(building)
            {
                // Piece after piece; round it two trestles and the boards that wait.
                int done=(int)Mathf.Round(pieces.Count*record.Progress/record.Needed);for(int i=done;i<pieces.Count;i++)pieces[i].Visible=false;
                var at=PlaceOf(u);foreach(float s in new[]{-1f,1f}){Put(node,Pole(.5f,.02f,6),Skin("b08d5c"),at.X+s*.42f,.24f,at.Y+.05f,new Basis(Vector3.Back,s*.28f));Put(node,Pole(.5f,.02f,6),Skin("b08d5c"),at.X+s*.30f,.24f,at.Y+.05f,new Basis(Vector3.Back,-s*.28f));}
                for(int i=0;i<3;i++)Put(node,Block(.9f,.025f,.09f),Skin(i%2==0 ? "c9a873" : "b99660"),at.X,.45f+.028f*i,at.Y+.05f+.02f*i);
            }
            else foreach(var p in pieces)p.Transparency=.55f;
        }
    }
    private static IEnumerable<MeshInstance3D> Meshes(Node node){foreach(var child in node.GetChildren()){if(child is MeshInstance3D m)yield return m;foreach(var deep in Meshes(child))yield return deep;}}
    private (string Cloth,string Edge,string Inside) cloths=("7b8058","636846","3f422f");
    private void Made(Node3D to,CampUpgrade u)
    {
        var wood=Skin("8a6743");var light=Skin("c9a873");var dark=Skin("5d4630");var iron=Skin("3d4143",.55f);var stone=Skin("8f9191");var pale=Skin("a7a196");
        switch(u.Branch,u.Level)
        {
            case (CampBranch.Comfort,1):
                for(int i=0;i<CampScript.Mats.Length;i++)
                {
                    var p=CampScript.Mats[i];var wool=Skin(new[]{"c98f76","8fa9ad","d0b670"}[i]);Put(to,Pole(.05f,.30f,28),wool,p.X,.045f,p.Z);Put(to,new TorusMesh { InnerRadius=.24f,OuterRadius=.315f,Rings=28,RingSegments=10 },Skin("efe3c8"),p.X,.055f,p.Z);
                    Put(to,Ball(.13f,.45f),Skin("f3ead6"),p.X+.02f,.09f,p.Z-.20f,Basis.Identity.Scaled(new(1.35f,1,.8f)));
                }
                break;
            case (CampBranch.Comfort,2):
                // Stronger posts with braces, a wall of cloth against the wind, and a string of little flags.
                foreach(var (x,z,h) in new[]{(-2.15f,-1.46f,1.66f),(2.40f,-1.46f,1.58f)}){Put(to,Pole(h,.045f),wood,x,h/2,z);Put(to,Pole(.62f,.022f),wood,x-.2f*Mathf.Sign(x),h-.25f,z,new Basis(Vector3.Back,-.75f*Mathf.Sign(x)));}
                Put(to,Pole(4.55f,.03f),wood,.12f,1.60f,-1.46f,Lying);
                for(int i=0;i<12;i++){float x=-1.98f+.365f*i;Put(to,Block(.37f,.62f,.018f),Skin(i%2==0 ? cloths.Cloth : cloths.Edge),x+.09f,1.27f,-1.48f+.02f*(i%2));}
                for(int i=0;i<11;i++)Put(to,new PrismMesh { Size=new(.13f,.15f,.01f) },Skin(new[]{"d98f6a","e2c36f","7ea3a8","a8b878"}[i%4]),-1.95f+.42f*i,1.72f-.10f*Mathf.Sin(i*Mathf.Pi/10)+.12f,.50f,new Basis(Vector3.Right,Mathf.Pi));
                break;
            case (CampBranch.Comfort,3):
                to.AddChild(Tent(Pose(-.10f,-3.35f),2.5f,2.05f,2.2f,new(cloths.Cloth),new("c9a46a"),new(cloths.Inside),Kind));
                Put(to,Block(.9f,.02f,.5f),Skin("b5765c"),-.10f,.02f,-2.02f);for(int i=0;i<3;i++)Put(to,Block(.9f,.022f,.05f),Skin("e5d3a4"),-.10f,.021f,-2.18f+.16f*i);
                foreach(float s in new[]{-1f,1f}){Put(to,Pole(.55f,.016f),dark,-.10f+s*.72f,.27f,-2.05f);Put(to,Ball(.075f,1.2f),new StandardMaterial3D { AlbedoColor=new("ffd98e"),EmissionEnabled=true,Emission=new("ffb765"),EmissionEnergyMultiplier=1.1f },-.10f+s*.72f,.60f,-2.05f);}
                break;
            case (CampBranch.Cooking,1):
                for(int row=0;row<2;row++)for(int i=0;i<13;i++){float a=(i+.5f*row)*Mathf.Tau/13;if(row==1 && Mathf.Sin(a)>.35f)continue;Put(to,Ball(.095f,.72f),i%2==0 ? stone : pale,.43f*Mathf.Cos(a),.05f+.105f*row,.43f*Mathf.Sin(a),new Basis(Vector3.Up,-a).Scaled(new(.85f,1,1.1f)));}
                break;
            case (CampBranch.Cooking,2):
                foreach(float s in new[]{-1f,1f}){Put(to,Pole(.95f,.02f),wood,-.72f+s*.34f,.47f,-.95f);}Put(to,Pole(.80f,.016f),wood,-.72f,.92f,-.95f,Lying);
                for(int i=0;i<3;i++){float x=-.94f+.22f*i;Put(to,Pole(.16f,.006f,5),iron,x,.84f,-.95f);Put(to,Pole(.03f,.085f-.012f*i,20),i==1 ? Skin("a8633f",.4f) : iron,x,.70f,-.94f,Along);}
                for(int i=0;i<8;i++)Put(to,Pole(.56f,.007f,5),iron,-.25f+.07f*i,.34f,.02f,Along);foreach(float s in new[]{-1f,1f})Put(to,Pole(.56f,.011f,6),iron,0,.34f,.02f+s*.28f,Lying);
                for(int i=0;i<4;i++)Put(to,Pole(.34f,.012f,6),iron,i%2==0 ? -.26f : .26f,.17f,i<2 ? -.24f : .28f);
                break;
            case (CampBranch.Cooking,3):
                // A table with a board and bowls, a little stove of clay and a shelf for jars.
                Put(to,Block(.95f,.05f,.42f),light,-1.72f,.52f,-1.12f);foreach(var (x,z) in new[]{(-2.12f,-1.28f),(-1.32f,-1.28f),(-2.12f,-.96f),(-1.32f,-.96f)})Put(to,Pole(.50f,.025f),wood,x,.25f,z);
                Put(to,Block(.28f,.02f,.18f),wood,-1.95f,.555f,-1.05f);for(int i=0;i<3;i++)Put(to,new CylinderMesh { TopRadius=.075f,BottomRadius=.045f,Height=.055f,RadialSegments=18 },Skin(new[]{"d9cdb2","8fa9ad","c98f76"}[i]),-1.68f+.13f*i,.575f,-1.05f);
                Put(to,Block(.90f,.03f,.15f),wood,-1.72f,1.02f,-1.30f);foreach(float s in new[]{-1f,1f})Put(to,Pole(.52f,.016f),wood,-1.72f+s*.42f,.78f,-1.30f);
                for(int i=0;i<5;i++){Put(to,Pole(.12f,.045f,16),Skin(new[]{"b2394a","c9a24f","6f9a58","8e5a7a","c98f76"}[i],.3f),-2.06f+.17f*i,1.10f,-1.30f);Put(to,Pole(.02f,.047f,16),light,-2.06f+.17f*i,1.17f,-1.30f);}
                Put(to,Ball(.26f,.95f),Skin("b9795a"),-1.02f,.22f,-1.14f);Put(to,Pole(.05f,.11f,20),Skin("2c2320"),-1.02f,.17f,-.89f,Along);Put(to,Pole(.34f,.05f),Skin("a86c50"),-1.02f,.56f,-1.20f);
                break;
            case (CampBranch.Supplies,1):
                foreach(float s in new[]{-1f,1f})foreach(float d in new[]{-.11f,.11f})Put(to,Pole(.86f,.018f),wood,2.25f+s*.33f,.43f,-1.22f+d);for(int i=0;i<3;i++)Put(to,Block(.72f,.03f,.28f),light,2.25f,.16f+.30f*i,-1.22f);
                for(int i=0;i<4;i++)Put(to,Block(.13f,.12f,.16f),Skin(i%2==0 ? "b08250" : "9c6f42"),2.01f+.16f*i,.24f+(i%2)*.30f,-1.20f);Put(to,Ball(.07f,1.2f),Skin("c2a574"),2.10f,.85f,-1.20f);Put(to,Ball(.06f,1.2f),Skin("a9876b"),2.28f,.84f,-1.20f);
                break;
            case (CampBranch.Supplies,2):
                Put(to,Pole(.52f,.20f,22),wood,2.85f,.28f,-.82f);Put(to,Pole(.50f,.215f,22),Skin("7b5a3a"),2.85f,.28f,-.82f);foreach(float y in new[]{.12f,.28f,.44f})Put(to,new TorusMesh { InnerRadius=.205f,OuterRadius=.235f,Rings=26,RingSegments=8 },iron,2.85f,y,-.82f);
                Put(to,Pole(.01f,.19f,22),new StandardMaterial3D { AlbedoColor=new("5f9fb8"),Roughness=.1f },2.85f,.55f,-.82f);Put(to,Pole(.08f,.014f),iron,2.85f,.16f,-.58f,Along);
                // A little roof over the store.
                foreach(var (x,z,h) in new[]{(1.78f,-1.42f,1.10f),(2.72f,-1.42f,1.10f),(1.78f,-.98f,1.28f),(2.72f,-.98f,1.28f)})Put(to,Pole(h,.022f),wood,x,h/2,z);for(int i=0;i<7;i++)Put(to,Block(.16f,.03f,.68f),Skin(i%2==0 ? "9c6f42" : "8a6039"),1.77f+.16f*i,1.22f,-1.20f,new Basis(Vector3.Right,.38f));
                break;
            default:
                // A bench for mending, its tools on a board, and a sign.
                Put(to,Block(.72f,.06f,.32f),light,1.35f,.44f,-1.62f);foreach(float s in new[]{-1f,1f})Put(to,Block(.06f,.42f,.28f),wood,1.35f+s*.28f,.21f,-1.62f);Put(to,Block(.72f,.42f,.03f),wood,1.35f,.78f,-1.78f);
                for(int i=0;i<4;i++){Put(to,Pole(.24f,.014f),light,1.10f+.16f*i,.76f,-1.75f);Put(to,Block(.09f,.05f,.04f),iron,1.10f+.16f*i,.88f,-1.75f);}Put(to,Block(.12f,.10f,.12f),iron,1.56f,.52f,-1.58f);
                Put(to,Pole(.9f,.025f),wood,.88f,.45f,-1.55f);Put(to,Block(.34f,.20f,.03f),light,.88f,.86f,-1.52f);Put(to,Block(.16f,.04f,.01f),dark,.88f,.86f,-1.50f,new Basis(Vector3.Back,.78f));Put(to,Block(.16f,.04f,.01f),dark,.88f,.86f,-1.50f,new Basis(Vector3.Back,-.78f));
                break;
        }
    }
}

using System;
using System.Linq;
using Godot;
using static Mori.VillageBuilder;

namespace Mori;

// Every project in four steps, in the stone, wood and straw of the village.
internal sealed partial class VillageWorks
{
    // The yard beside an unfinished thing: what was brought lies there, two trestles, a rope round it.
    private static void Yard(Node3D site,VillageProject p,ProjectRecord record)
    {
        var at=At(p);var b=new VillageBuilder(site,"Yard",Transform3D.Identity.Translated(at+new Vector3(.9f,0,.9f)),p.Id.Length*31);
        foreach(float s in new[]{-.45f,.45f}){b.Wood.Stick(new(s-.16f,0,0),new(s,.55f,.02f),.03f,.03f,b.NewWood());b.Wood.Stick(new(s+.16f,0,0),new(s,.55f,-.02f),.03f,.03f,b.NewWood());}
        b.Wood.Beam(new(-.75f,.57f,0),new(.75f,.57f,0),.16f,.05f,b.NewWood());int k=0;
        int wood=Math.Min(7,record.Delivered.Count(ResourceKind.Timber)),stone=Math.Min(8,record.Delivered.Count(ResourceKind.Stone)),straw=Math.Min(4,(record.Delivered.Count(ResourceKind.Fibre)+1)/2);
        for(int i=0;i<wood;i++){int row=i/3;b.Wood.Stick(new(-.6f,.07f+.12f*row,.55f+.15f*(i%3)),new(.6f,.07f+.12f*row,.55f+.15f*(i%3)),.065f,.06f,b.Shade("8a6b48"),9);}
        for(int i=0;i<stone;i++)b.Stone.Block(T(1.05f+.30f*(i%2),.11f+.21f*(i/4),-.1f+.28f*(i/2%2),b.R(-.1f,.1f)),new(.27f,.20f,.24f),b.StoneShade(),.03f);
        for(int i=0;i<straw;i++)b.Straw.Lump(T(-1.05f,.10f+.14f*(i/2),.1f+.3f*(i%2)),new(.22f,.09f,.13f),b.Shade("c9b069"),12,5);
        foreach(var (kind,_) in p.Cost.Parts().Where(c=>c.Kind is ResourceKind.Seeds or ResourceKind.Herbs or ResourceKind.Water))if(record.Delivered.Count(kind)>0)b.Basket(new(-1.0f+.42f*k++,0,-.45f),.16f,.17f);
        b.Finish();
    }
    private static Vector2[] Stepping=>new Vector2[]{new(8.6f,1.2f),new(9.5f,1.5f),new(10.4f,1.7f),new(11.3f,1.9f),new(12.2f,2.2f),new(13.1f,2.5f),new(14.0f,2.8f),new(14.9f,3.0f),new(15.8f,3.2f),new(16.5f,12.9f),new(16.4f,13.7f),new(16.3f,14.5f),new(20.2f,12.0f),new(19.4f,12.5f),new(18.6f,12.9f),new(17.6f,13.2f)};
    private static void Raise(Node3D site,VillageProject p,int stage)
    {
        var frame=p.Id is "paths" or "bridge" or "green" ? Transform3D.Identity : new Transform3D(new Basis(Vector3.Up,p.Yaw),new(p.X,0,p.Z));
        var b=new VillageBuilder(site,"Stage"+stage,frame,p.Id.Length*100+stage);
        switch(p.Id)
        {
            case "awning":
            {
                // Posts, beams, a cloth with a mended corner, a soft place and a lamp.
                (float X,float Z,float H)[] posts={(-2.1f,-1.5f,2.15f),(2.3f,-1.5f,2.05f),(2.3f,1.6f,1.62f),(-2.1f,1.6f,1.70f)};
                if(stage==1)foreach(var (x,z,h) in posts){b.Wood.Stick(new(x,0,z),new(x,h,z),.07f,.055f,b.NewWood(),9);b.SolidBox(new(x,h/2,z),new(.14f,h,.14f));b.Stone.Lump(T(x,.04f,z),new(.17f,.10f,.17f),b.StoneShade(),10,5);}
                else if(stage==2)for(int i=0;i<4;i++){var (x,z,h)=posts[i];var (u,v,g)=posts[(i+1)%4];b.Wood.Stick(new(x,h-.05f,z),new(u,g-.05f,v),.04f,.036f,b.NewWood());}
                else if(stage==3)b.Cloth.Sheet((u,v)=>{var a=new Vector3(-2.3f,2.17f,-1.7f).Lerp(new(2.5f,2.07f,-1.7f),u);var c=new Vector3(-2.3f,1.68f,1.8f).Lerp(new(2.5f,1.60f,1.8f),u);return a.Lerp(c,v)+Vector3.Down*.16f*MathF.Sin(u*MathF.PI)*MathF.Sin(v*MathF.PI);},18,14,(u,v)=>u>.7f && v>.62f ? new Color("b9795a") : (int)(u*9)%2==0 ? new Color("d8c79c") : new Color("a9b48c"));
                else {b.Nest(new(-2.5f,0,.2f),.42f);b.Lamp(new(2.1f,1.55f,1.45f),.2f,4);b.Basket(new(2.0f,0,-1.1f),.2f,.22f);for(int i=0;i<4;i++)b.Fruit(new(1.95f+.08f*(i%2),.14f,-1.14f+.09f*(i/2)),.05f,"d98f4a");}
                break;
            }
            case "paths":
            {
                var all=Stepping;for(int i=(stage-1)*all.Length/4;i<stage*all.Length/4;i++){var q=all[i];float yaw=b.R(-.6f,.6f);b.Floor.Block(T(q.X,-.055f+VillagePlan.Water.Bed(q.X,q.Y),q.Y,yaw),new(b.R(.62f,.78f),.15f,b.R(.52f,.64f)),b.StoneShade(),.05f);
                    for(int k=0;k<3;k++)b.Pebble(new(q.X+b.R(-.6f,.6f),VillagePlan.Water.Bed(q.X,q.Y),q.Y+b.R(.35f,.6f)*(k%2==0 ? 1 : -1)),b.R(.03f,.06f),"a8a08c");}
                break;
            }
            case "bridge":
            {
                // From bank to bank over the spring: supports, two long beams, the planks, a rail of rope on one side.
                static float Deck(float z){float k=Mathf.Clamp((z-3.3f)/9.4f,0,1);return .06f+.34f*MathF.Sin(k*MathF.PI);}
                if(stage==1)foreach(float z in new[]{4.0f,6.4f,9.6f,12.0f})foreach(float x in new[]{15.95f,17.05f}){float bed=VillagePlan.Water.Bed(x,z);b.Dark.Lump(T(x,bed+.06f,z),new(.24f,.16f,.24f),b.StoneShade(),11,5);b.Wood.Stick(new(x,bed,z),new(x,Deck(z)-.05f,z),.085f,.075f,b.OldWood(),9);}
                else if(stage==2)foreach(float x in new[]{15.95f,17.05f})for(int i=0;i<8;i++){float a=3.3f+9.4f*i/8,c=3.3f+9.4f*(i+1)/8;b.Wood.Beam(new(x,Deck(a)-.09f,a),new(x,Deck(c)-.09f,c),.11f,.13f,b.NewWood());}
                else if(stage==3)
                {
                    for(float z=3.35f;z<12.7f;z+=.235f){float slope=(Deck(z+.1f)-Deck(z-.1f))/.2f;b.Wood.Block(T(16.5f+b.R(-.03f,.03f),Deck(z)-.02f,z,b.R(-.015f,.015f),-MathF.Atan(slope)),new(1.42f,.05f,.215f),b.NewWood(),.01f);}
                    for(int i=0;i<12;i++){float a=3.15f+9.7f*i/12,c=3.15f+9.7f*(i+1)/12;float ya=i==0 ? -.03f : Deck(a),yc=i==11 ? -.03f : Deck(c);b.Solid(new BoxShape3D{Size=new(1.42f,.10f,(c-a)*1.06f)},T(16.5f,(ya+yc)/2-.045f,(a+c)/2,0,-MathF.Atan((yc-ya)/(c-a))));}
                }
                else
                {
                    foreach(float x in new[]{15.84f,17.16f}){var posts=new[]{3.6f,5.9f,8.0f,10.1f,12.4f};for(int i=0;i<posts.Length;i++){float z=posts[i];b.Wood.Stick(new(x,Deck(z)-.08f,z),new(x,Deck(z)+.72f,z),.05f,.042f,b.NewWood(),9);if(i==0)continue;for(int k=0;k<6;k++){float a=Mathf.Lerp(posts[i-1],z,k/6f),c=Mathf.Lerp(posts[i-1],z,(k+1)/6f);float S(float u)=>.64f-.14f*MathF.Sin(u*MathF.PI);b.Straw.Stick(new(x,Deck(a)+S(k/6f),a),new(x,Deck(c)+S((k+1)/6f),c),.02f,.02f,b.Shade("c0a878"));}}
                        b.SolidBox(new(x,.55f,8),new(.08f,1.0f,8.9f));}
                    b.Lamp(new(17.16f,1.0f,3.6f),.15f,4);
                }
                break;
            }
            case "fountain":
            {
                if(stage==1){b.Dark.Turned(T(0,-.05f,0),new[]{(0f,.14f),(1.05f,.14f),(1.12f,.10f),(1.12f,0f)},b.StoneShade(),22);}
                else if(stage==2){for(int i=0;i<14;i++){float a=i*MathF.Tau/14;b.Stone.Block(T(MathF.Sin(a)*.84f,.24f,MathF.Cos(a)*.84f,a),new(.385f,.32f,.20f),b.StoneShade(),.035f);}b.Solid(new CylinderShape3D{Radius=.96f,Height=.5f},T(0,.25f,0));}
                else if(stage==3){b.Stone.Turned(T(0,.05f,0),new[]{(.20f,0f),(.16f,.12f),(.11f,.5f),(.13f,.66f),(.40f,.74f),(.44f,.82f),(.36f,.80f),(0f,.77f)},b.StoneShade(),20);b.Stone.Turned(T(0,.80f,0),new[]{(.07f,0f),(.05f,.16f),(.09f,.22f),(0f,.30f)},b.StoneShade(),14);}
                else
                {
                    var water=new StandardMaterial3D{AlbedoColor=new(.42f,.68f,.74f,.82f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=.06f,MetallicSpecular=.7f};
                    foreach(var (r,y) in new[]{(.74f,.30f),(.37f,.855f)})b.Root.AddChild(new MeshInstance3D{Mesh=new CylinderMesh{TopRadius=r,BottomRadius=r,Height=.01f,RadialSegments=28},MaterialOverride=water,Position=new(0,y,0),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
                    b.Root.AddChild(new CpuParticles3D{Amount=70,Lifetime=.75f,Position=new(0,1.10f,0),Direction=Vector3.Up,Spread=24,InitialVelocityMin=1.1f,InitialVelocityMax=1.6f,Gravity=new(0,-6.5f,0),Mesh=new SphereMesh{Radius=.014f,Height=.034f,RadialSegments=6,Rings=3,Material=water}});
                    for(int i=0;i<5;i++)b.Leaf(new(.9f*MathF.Sin(i*1.3f),.42f,.9f*MathF.Cos(i*1.3f)),.07f,"7f9a55");
                }
                break;
            }
            case "green":
            {
                // Two beds on each side, one after another; the last step brings the young trees.
                if(stage<4)foreach(float side in new[]{-1f,1f})
                {
                    float x=side*3.5f,z=22.6f+(stage-1)*2.5f,y=VillagePlan.Relief(x,z);b.Clay.Lump(T(x,y+.01f,z),new(.62f,.10f,.95f),b.Shade("6d5238"),18,5);
                    for(int i=0;i<12;i++){float a=i*MathF.Tau/12;b.Stone.Lump(T(x+.66f*MathF.Cos(a),y+.04f,z+1.0f*MathF.Sin(a)),new(.13f,.09f,.12f),b.StoneShade(),9,4);}
                    string[] petals={"e8a0b4","f0d27a","b7a5dd","f3ece0","e79a6d"};
                    for(int i=0;i<15;i++){float a=i*2.4f,r=.14f*MathF.Sqrt(i);var foot=new Vector3(x+r*.95f*MathF.Cos(a),y+.07f,z+r*1.5f*MathF.Sin(a));float h=b.R(.20f,.36f);var top=foot+new Vector3(b.R(-.03f,.03f),h,b.R(-.03f,.03f));b.Wood.Stick(foot,top,.010f,.008f,new("6f9150"),5);b.Leaf(foot+Vector3.Up*h*.4f,.07f,"7fa35a");
                        for(int k=0;k<5;k++){float c=k*MathF.Tau/5;b.Clay.Lump(T(top.X+.036f*MathF.Cos(c),top.Y,top.Z+.036f*MathF.Sin(c)),new(.03f,.014f,.03f),b.Shade(petals[(i+stage)%5],.05f),7,4);}b.Clay.Lump(T(top.X,top.Y+.012f,top.Z),new(.018f,.014f,.018f),new("d9a33c"),7,4);}
                }
                else foreach(var (x,z) in new[]{(-5.2f,24.0f),(5.3f,26.4f),(-5.4f,28.4f),(5.5f,22.6f)})
                {
                    float y=VillagePlan.Relief(x,z);b.Wood.Stick(new(x,y-.05f,z),new(x+.04f,y+1.25f,z),.055f,.035f,b.Shade("7a5d40"),9);b.Wood.Stick(new(x+.22f,y,z),new(x+.20f,y+.95f,z),.025f,.022f,b.NewWood(),6);b.Solid(new CylinderShape3D{Radius=.09f,Height=1.4f},T(x,y+.7f,z));
                    for(int i=0;i<7;i++){float a=i*2.4f;b.Straw.Lump(T(x+.30f*MathF.Cos(a)*(i%3+1)/3,y+1.35f+.13f*(i%4),z+.30f*MathF.Sin(a)*(i%3+1)/3,a),new(.36f,.27f,.34f),b.Shade(i%2==0 ? "86a45c" : "759650",.07f),12,7);}
                }
                break;
            }
            case "store":
            {
                (float X,float Z)[] posts={(-1.9f,-1.3f),(0,-1.3f),(1.9f,-1.3f),(-1.9f,1.3f),(0,1.3f),(1.9f,1.3f)};
                if(stage==1){b.Paving(b.Dark,-2.1f,2.1f,-1.5f,1.5f,size:.7f);foreach(var (x,z) in posts){float h=z<0 ? 1.95f : 2.5f;b.Wood.Stick(new(x,0,z),new(x,h,z),.085f,.07f,b.NewWood(),9);b.SolidBox(new(x,h/2,z),new(.18f,h,.18f));}}
                else if(stage==2){foreach(float z in new[]{-1.3f,1.3f}){float h=z<0 ? 1.97f : 2.52f;b.Wood.Beam(new(-2.2f,h,z),new(2.2f,h,z),.12f,.14f,b.NewWood());}for(float x=-2.1f;x<2.2f;x+=.7f)b.Wood.Beam(new(x,1.95f,-1.75f),new(x,2.68f,1.75f),.07f,.10f,b.NewWood());
                    for(int i=0;i<7;i++)b.Wood.Block(T(0,.14f+.24f*i,-1.36f),new(3.9f,.22f,.05f),b.NewWood(),.012f);b.SolidBox(new(0,.9f,-1.36f),new(3.9f,1.8f,.10f));}
                else if(stage==3){float lean=MathF.Atan2(.73f,3.5f);b.Shingles(new(new Basis(Vector3.Up,MathF.PI)*new Basis(Vector3.Right,lean),new(2.35f,2.03f,-1.85f)),4.7f,3.85f,tint:"9a7650");}
                else
                {
                    for(int i=0;i<8;i++){int row=i<4 ? 0 : i<7 ? 1 : 2,k=row==0 ? i : row==1 ? i-4 : 0;b.Wood.Stick(new(-1.7f,.15f+row*.22f,-1.05f+k*.25f+row*.12f),new(-.2f,.15f+row*.22f,-1.05f+k*.25f+row*.12f),.12f,.11f,b.Shade("8a6b48"),9);}
                    for(int i=0;i<9;i++)b.Stone.Block(T(.45f+.42f*(i%3),.15f+.28f*(i/3),-.9f,b.R(-.06f,.06f)),new(.38f,.26f,.34f),b.StoneShade(),.03f);
                    for(int i=0;i<4;i++)b.Basket(new(.4f+.44f*i,0,.55f),.19f,.24f);b.Furniture(new(-.95f,0,-.55f),new(1.6f,1.1f));b.Furniture(new(.9f,0,-.9f),new(1.35f,.5f));b.Furniture(new(1.05f,0,.55f),new(1.75f,.45f));b.Lamp(new(-.1f,2.15f,1.15f),.25f,5);
                }
                break;
            }
            default:
            {
                // A low round house at the scale of people: stone to the sill, timber above, a thatched cone; the door looks at the square.
                const float R0=2.6f;
                static Vector3 P(float a,float r,float y)=>new(MathF.Sin(a)*r,y,MathF.Cos(a)*r);
                int n=22;
                if(stage==1){b.Paving(b.Dark,-2.4f,2.4f,-2.4f,2.4f,keep:q=>q.Length()<2.45f,size:.7f);for(int row=0;row<3;row++)for(int i=0;i<n;i++){float a=(i+.5f*(row%2))*MathF.Tau/n;if(MathF.Abs(Mathf.AngleDifference(a,0))<.30f)continue;var q=P(a,R0,.17f+.33f*row);b.Stone.Block(T(q.X,q.Y,q.Z,a),new(MathF.Tau*R0/n-.02f,.32f,.34f),b.StoneShade(),.04f);}
                    for(int i=0;i<n;i++){float a=i*MathF.Tau/n;if(MathF.Abs(Mathf.AngleDifference(a,0))<.30f)continue;b.SolidBox(P(a,R0,1.15f),new(MathF.Tau*R0/n,2.3f,.34f),a);}}
                else if(stage==2)for(int i=0;i<n;i++)
                {
                    float a=i*MathF.Tau/n,c=(i+1)*MathF.Tau/n;bool door=MathF.Abs(Mathf.AngleDifference(a,0))<.30f,window=i is 6 or 7 or 15 or 16;
                    if(!door)b.Wood.Stick(P(a,R0,1.0f),P(a,R0,2.35f),.06f,.055f,b.NewWood(),8);b.Wood.Beam(P(a,R0,2.35f),P(c,R0,2.35f),.15f,.13f,b.NewWood());
                    if(door || window){if(window)b.Wood.Beam(P(a,R0,1.05f),P(c,R0,1.05f),.16f,.08f,b.NewWood());continue;}
                    var q=P((a+c)/2,R0,1.67f);b.Clay.Block(T(q.X,q.Y,q.Z,(a+c)/2),new(MathF.Tau*R0/n+.02f,1.34f,.14f),b.Shade("e3d3b0",.03f),.01f);
                }
                else if(stage==3)
                {
                    for(int i=0;i<12;i++){float a=(i+.5f)*MathF.Tau/12;b.Wood.Stick(P(a,3.1f,2.18f),new(0,4.35f,0),.05f,.04f,b.NewWood());}
                    b.Straw.Sheet((u,v)=>{float a=u*MathF.Tau,r=3.25f*(1-v)+.10f;return P(a,r+.05f*MathF.Sin(a*9+v*20)*(1-v),2.14f+2.45f*MathF.Pow(v,.88f));},48,14,(u,v)=>b.Shade((int)(v*14)%3==0 ? "a98a4c" : "c9ab62",.06f));b.Solid(new CylinderShape3D{Radius=2.4f,Height=.3f},T(0,3.0f,0));
                }
                else
                {
                    b.Straw.Turned(T(0,4.50f,0),new[]{(.34f,0f),(.26f,.16f),(.10f,.30f),(0f,.34f)},b.Shade("8f7440"),14);
                    for(int i=0;i<4;i++){float a=1.15f+i*1.32f;b.Nest(P(a,1.75f,0),.46f,i%2==1);}b.Lamp(new(0,2.1f,0),.35f,6);b.Lamp(P(.38f,2.85f,1.95f),.1f,4);b.Basket(P(.62f,2.0f,0),.18f,.2f);b.Cloth.Block(T(0,.012f,.1f),new(1.5f,.02f,1.0f),new("b5765c"),.01f);
                    for(int i=0;i<6;i++){var q=new Vector3(.12f*MathF.Sin(i*2f),0,3.0f+.75f*i);b.Floor.Block(T(q.X,-.05f,q.Z,b.R(-.4f,.4f)),new(.66f,.15f,.52f),b.StoneShade(),.05f);}
                }
                break;
            }
        }
        b.Finish();
    }
}

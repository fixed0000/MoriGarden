using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// The wild plants of the arrival places. Every shape is made once; colour and light come with each single plant.
internal static class ArrivalPlants
{
    private static readonly Dictionary<string,Mesh> made=new();
    private static Mesh Once(string key,Func<SurfaceTool,int> draw)
    {
        if(made.TryGetValue(key,out var mesh) && GodotObject.IsInstanceValid(mesh))return mesh;
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);draw(s);return made[key]=s.Commit();
    }
    private static void Strip(SurfaceTool s,Vector3[] spine,Vector3 side,Func<float,float> wide,Color color)
    {
        for(int i=0;i+1<spine.Length;i++)
        {
            float a=i/(spine.Length-1f),b=(i+1)/(spine.Length-1f);var n=(spine[i+1]-spine[i]).Cross(side).Normalized();
            var q=new[]{(spine[i]-side*wide(a),a),(spine[i]+side*wide(a),a),(spine[i+1]+side*wide(b),b),(spine[i+1]-side*wide(b),b)};
            foreach(int k in b>=.999f ? new[]{0,1,2} : new[]{0,1,2,0,2,3}){s.SetNormal(n);s.SetColor(color);s.SetUV(new(.5f,q[k].Item2));s.AddVertex(q[k].Item1);}
        }
    }
    internal static Mesh Blades(int count,float low,float high,float spread,int seed,bool seeds=false)=>Once("blades"+seed,s=>
    {
        var r=new RandomNumberGenerator{Seed=(ulong)seed};
        for(int i=0;i<count;i++)
        {
            float yaw=r.Randf()*MathF.Tau,h=r.RandfRange(low,high),q=MathF.Sqrt(r.Randf())*spread,a=r.Randf()*MathF.Tau,lean=r.RandfRange(.10f,.42f)*h,w=r.RandfRange(.009f,.016f)*(h>.7f ? 1.25f : 1);
            var at=new Vector3(MathF.Cos(a)*q,-.03f,MathF.Sin(a)*q);var way=new Vector3(MathF.Sin(yaw),0,MathF.Cos(yaw));var side=new Vector3(way.Z,0,-way.X);float tone=r.RandfRange(.80f,1.16f);var color=new Color(tone*r.RandfRange(.95f,1.1f),tone,tone*.92f);
            var spine=new Vector3[4];for(int k=0;k<4;k++){float t=k/3f;spine[k]=at+way*lean*t*t+Vector3.Up*h*(t-.10f*t*t*lean/h);}
            Strip(s,spine,side,t=>w*(1-t*t*.9f),color);
            if(seeds && i%5==0){var top=spine[3];for(int k=0;k<5;k++)NatureModels.Leaf(s,top+Vector3.Up*(.028f*k-.03f)+way*.006f*k,.026f,yaw+k*1.9f,1.1f,new(1.45f,1.22f,.80f));}
        }
        return 0;
    });
    internal static Mesh Fern()=>Once("fern",s=>
    {
        var r=new RandomNumberGenerator{Seed=41};
        for(int f=0;f<11;f++)
        {
            float yaw=f*MathF.Tau/11+r.RandfRange(-.18f,.18f),len=r.RandfRange(.55f,.82f),rise=r.RandfRange(.34f,.55f);var way=new Vector3(MathF.Sin(yaw),0,MathF.Cos(yaw));var side=new Vector3(way.Z,0,-way.X);float tone=r.RandfRange(.82f,1.1f);var color=new Color(tone,tone,tone*.9f);
            Vector3 Spine(float t)=>way*len*t+Vector3.Up*rise*MathF.Sin(t*2.15f)*(1-.12f*t);
            for(int j=1;j<=13;j++)
            {
                float t=j/13.5f,w=.17f*MathF.Sin(MathF.Min(1,t*1.25f+.12f)*MathF.PI)*(1-.25f*t)+.012f;var p=Spine(t);var along=(Spine(t+.03f)-p).Normalized();
                foreach(int e in new[]{-1,1}){var tip=p+side*e*w+along*w*.45f-Vector3.Up*w*.22f;var a=p-along*.017f;var b=p+along*.020f;var m=(a+b)*.5f+(tip-p)*.5f+along*.022f;var n=Vector3.Up+side*e*.25f;foreach(var v in e>0 ? new[]{a,b,m,a,m,tip} : new[]{a,m,b,a,tip,m}){s.SetNormal(n);s.SetColor(color);s.SetUV(new(.5f,t));s.AddVertex(v);}}
            }
            Strip(s,new[]{Spine(0),Spine(.33f),Spine(.66f),Spine(1)},side,t=>.007f*(1-t*.8f),new(.8f,.72f,.5f));
        }
        return 0;
    });
    internal static Mesh Ivy()=>Once("ivy",s=>{NatureModels.Leaf(s,Vector3.Zero,1,0,0,new(1,1,.92f));s.GenerateNormals();return 0;});
    internal static Mesh Lily()=>Once("lily",s=>
    {
        var r=new RandomNumberGenerator{Seed=9};
        for(int i=0;i<5;i++)
        {
            float q=r.RandfRange(.10f,.20f),a=i*1.9f,cut=r.Randf()*MathF.Tau,tone=r.RandfRange(.8f,1.15f);var c=new Vector3(MathF.Cos(a),0,MathF.Sin(a))*r.RandfRange(.12f,.42f)+Vector3.Up*.002f*i;
            for(int k=0;k<15;k++){float u=cut+.22f+k*(MathF.Tau-.44f)/15,v=cut+.22f+(k+1)*(MathF.Tau-.44f)/15;foreach(var p in new[]{c,c+new Vector3(MathF.Cos(u),.012f/q,MathF.Sin(u))*q,c+new Vector3(MathF.Cos(v),.012f/q,MathF.Sin(v))*q}){s.SetNormal(Vector3.Up);s.SetColor(new(tone,tone,tone*.95f));s.SetUV(new(.5f,.5f));s.AddVertex(p);}}
        }
        for(int k=0;k<14;k++)NatureModels.Leaf(s,new Vector3(MathF.Sin(k*2.4f)*.035f*(1+k%2),.045f+k%2*.012f,MathF.Cos(k*2.4f)*.035f*(1+k%2))+new Vector3(.22f,0,.05f),.042f,k*2.4f,-.75f+.3f*(k%2),new(2.6f,2.1f,2.9f));
        return 0;
    });
    internal static Mesh Flower(int kind)=>Once("flower"+kind,s=>
    {
        var r=new RandomNumberGenerator{Seed=(ulong)(61+kind)};var hue=new[]{new Color("f4efdc"),new("e9a9bf"),new("f0cf5e"),new("a99ae0")}[kind];var stem=new Color("65853a");
        for(int i=0;i<5;i++)
        {
            float a=r.Randf()*MathF.Tau,q=r.RandfRange(.03f,.22f),h=r.RandfRange(.26f,.50f);var at=new Vector3(MathF.Cos(a)*q,0,MathF.Sin(a)*q);var lean=new Vector3(r.RandfRange(-.06f,.06f),0,r.RandfRange(-.06f,.06f));var top=at+lean+Vector3.Up*h;
            foreach(float t in new[]{0f,1.57f})Strip(s,new[]{at,at+lean*.4f+Vector3.Up*h*.5f,top},new(MathF.Cos(t),0,MathF.Sin(t)),_=>.0045f,stem);
            NatureModels.Leaf(s,at+Vector3.Up*h*.28f+new Vector3(.03f,0,0),.055f,a,.5f,stem);
            if(kind==3)for(int k=0;k<9;k++)NatureModels.Leaf(s,top-Vector3.Up*.014f*k+new Vector3(MathF.Sin(k*2.4f),0,MathF.Cos(k*2.4f))*(.008f+.0022f*k),.020f,k*2.4f,.5f,hue);
            else{for(int k=0;k<7;k++){float u=k*MathF.Tau/7;NatureModels.Leaf(s,top+new Vector3(MathF.Sin(u),0,MathF.Cos(u))*.030f,.030f,u,-.25f,hue);}NatureModels.Leaf(s,top+Vector3.Up*.008f,.014f,0,0,new("e6b23c"));NatureModels.Leaf(s,top+Vector3.Up*.009f,.014f,1.57f,0,new("e6b23c"));}
        }
        return 0;
    });
    internal static Mesh Mushrooms()=>Once("glow",s=>
    {
        var r=new RandomNumberGenerator{Seed=5};
        for(int i=0;i<6;i++)
        {
            var at=new Vector3(r.RandfRange(-.16f,.16f),0,r.RandfRange(-.16f,.16f));float h=r.RandfRange(.05f,.14f),q=h*.42f;
            for(int k=0;k<10;k++)
            {
                float a=k*MathF.Tau/10,b=(k+1)*MathF.Tau/10;Vector3 P(float t,float w,float y)=>at+new Vector3(MathF.Cos(t)*w,y,MathF.Sin(t)*w);
                foreach(var (w0,y0,w1,y1,c) in new[]{(.010f,0f,.007f,h,.62f),(q,h-.008f,q*.72f,h+q*.42f,1f),(q*.72f,h+q*.42f,0f,h+q*.66f,1.1f)})foreach(var v in new[]{P(a,w0,y0),P(b,w1,y1),P(b,w0,y0),P(a,w0,y0),P(a,w1,y1),P(b,w1,y1)}){s.SetNormal((v-at-Vector3.Up*(h-.02f)).Normalized());s.SetColor(new(c,c,c));s.SetUV(new(.5f,.5f));s.AddVertex(v);}
            }
        }
        return 0;
    });
    private static readonly Dictionary<int,(Mesh,Mesh)> trees=new();
    internal static (Color,Color) Crown(int kind)=>kind switch{0=>(new("4c7330"),new("8fa948")),1=>(new("557b35"),new("a2b052")),2=>(new("3f6a33"),new("7d9c46")),3=>(new("5f7d31"),new("b5b157")),4=>(new("456e2c"),new("93a948")),_=>(new("5a7a2f"),new("a9ac4e"))};
    // Old trees with a bent bole, roots that hold the ground and a crown of separate clouds of leaves.
    internal static (Mesh Trunk,Mesh Crown) Tree(int kind)
    {
        if(trees.TryGetValue(kind,out var known) && GodotObject.IsInstanceValid(known.Item1))return known;
        var r=new RandomNumberGenerator{Seed=(ulong)(880+kind*7)};var wood=new SurfaceTool();wood.Begin(Mesh.PrimitiveType.Triangles);wood.SetSmoothGroup(0);var leaves=new SurfaceTool();leaves.Begin(Mesh.PrimitiveType.Triangles);
        float height=kind%3==2 ? 4.6f : kind==1 ? 10.5f : 8.4f,thick=kind%3==2 ? .17f : .40f;var bend=new Vector3(r.RandfRange(-1.1f,1.1f),0,r.RandfRange(-1.1f,1.1f));
        Vector3 Bole(float t)=>new Vector3(bend.X*MathF.Sin(t*2.4f),height*t,bend.Z*t*t);wood.SetColor(Colors.White);
        for(int i=0;i<7;i++)NatureModels.Tube(wood,Bole(i/7f*.86f),Bole((i+1)/7f*.86f),thick*(1-i*.115f),thick*(1-(i+1)*.115f),10);
        for(int i=0;i<7;i++){float a=i*MathF.Tau/7+r.RandfRange(-.2f,.2f);var o=new Vector3(MathF.Cos(a),0,MathF.Sin(a));NatureModels.Tube(wood,Vector3.Up*thick*1.5f,o*thick*1.8f+Vector3.Up*.13f,thick*.55f,thick*.30f,7);NatureModels.Tube(wood,o*thick*1.8f+Vector3.Up*.13f,o*thick*3.6f-Vector3.Up*.12f,thick*.30f,thick*.08f,6);}
        int arms=kind%3==2 ? 8 : 12;var tips=new List<(Vector3 At,float Size)>();
        for(int i=0;i<arms;i++)
        {
            float t=.36f+.52f*i/arms,a=i*2.39996f+r.Randf()*.5f,reach=(kind==1 ? 2.0f : 3.0f)*(1.18f-.62f*i/arms)*(kind%3==2 ? .55f : 1);var from=Bole(t);var dir=new Vector3(MathF.Cos(a),r.RandfRange(.30f,.62f),MathF.Sin(a));var mid=from+dir*reach*.5f;var end=mid+new Vector3(MathF.Cos(a+.3f),.20f,MathF.Sin(a+.3f))*reach*.55f;
            NatureModels.Tube(wood,from,mid,thick*.36f*(1.1f-t*.6f),thick*.22f,6);NatureModels.Tube(wood,mid,end,thick*.22f,thick*.06f,5);tips.Add((end,r.RandfRange(.85f,1.25f)));tips.Add((mid+new Vector3(r.RandfRange(-.7f,.7f),.55f,r.RandfRange(-.7f,.7f)),r.RandfRange(.6f,.9f)));
        }
        tips.Add((Bole(.90f)+Vector3.Up*.5f,1.2f));float scale=kind%3==2 ? .70f : kind==1 ? 1.15f : 1.35f;
        foreach(var (at,size) in tips)
            for(int k=0;k<78;k++)
            {
                var d=new Vector3(r.RandfRange(-1,1),r.RandfRange(-.75f,1),r.RandfRange(-1,1)).Normalized();float q=MathF.Pow(r.Randf(),.42f);var p=at+d*new Vector3(1,.66f,1)*size*scale*q;float tone=.62f+.42f*q*(.55f+.45f*d.Y)+r.RandfRange(-.06f,.10f);
                int first=0;_=first;Cluster(leaves,p,r.RandfRange(.20f,.34f)*(kind%3==2 ? .72f : 1),d,r,tone);
            }
        wood.GenerateNormals();return trees[kind]=(wood.Commit(),leaves.Commit());
    }
    // A twig: three leaves that look away from the middle of their cloud.
    internal static void Cluster(SurfaceTool s,Vector3 at,float size,Vector3 outward,RandomNumberGenerator r,float tone)
    {
        var n=(outward+Vector3.Up*.45f).Normalized();
        for(int i=0;i<3;i++)
        {
            var b=Basis.FromEuler(new(r.RandfRange(-.8f,.8f),r.Randf()*MathF.Tau,r.RandfRange(-.5f,.5f)));var c=new Color(tone*r.RandfRange(.92f,1.12f),tone,tone*.90f);var o=at+b*new Vector3(0,0,-size*.5f);
            foreach(var p in new[]{new Vector3(0,0,-1),new(-.40f,.06f,0),new(0,0,1),new(0,0,-1),new(0,0,1),new(.40f,.06f,0)}){s.SetNormal(n);s.SetColor(c);s.SetUV(new(.5f,.6f));s.AddVertex(o+b*p*size);}
        }
    }
}

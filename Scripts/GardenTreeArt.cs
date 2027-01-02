using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// Wood and leaves of the garden's fruit trees and palms. The shapes fit the old bough, root and fruit places.
internal static class GardenTreeArt
{
    private static ShaderMaterial? wood,leaves,fronds;private static readonly Dictionary<int,Mesh> clouds=new();private static Mesh? root;
    private const string WoodCode=ArrivalShaders.Head+"""
        uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D nrm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D moss_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform vec3 tint=vec3(1.0);
        varying vec3 own; varying vec3 own_n;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; up_n=normalize(mat3(MODEL_MATRIX)*NORMAL); own=VERTEX; own_n=NORMAL; soft_light=pow(vec3(COLOR.r),vec3(1.0)); sunlit=1.0; data=vec4(UV,0.0,0.0); eye_far=0.0; }
        void fragment() {
            vec3 n=normalize(up_n); vec2 uv=vec2(data.x,own.y/2.6); vec4 t=texture(tex,uv*vec2(1.0,1.0)); vec3 k=texture(nrm,uv).xyz*2.0-1.0;
            float e=.006,wob=texture(macro,vec2(data.x,own.y*.21)).g*.16;
            #define FURROW(u) (abs(texture(macro,vec2((u)*3.0+wob,own.y*.17)).r-.5)*1.5+abs(texture(macro,vec2((u)*7.0+wob*2.0,own.y*.42)).b-.5)*1.1+texture(macro,vec2((u)*13.0,own.y*1.3)).g*.25)
            float groove=FURROW(data.x),slope=(FURROW(data.x+e)-groove);
            vec3 c=mix(vec3(.165,.118,.078),vec3(.40,.31,.215),smoothstep(.12,.72,groove*1.1+t.g*.25))*tint; c*=.45+.70*smoothstep(.10,.34,groove);
            vec3 side=normalize(cross(vec3(0.0,1.0,0.0),n)+.0001); vec3 nn=normalize(n+side*clamp(slope*9.0,-1.1,1.1)*(1.0-smoothstep(14.0,34.0,length(VERTEX)))+vec3(0.0,k.y*.35,0.0));
            vec4 m=texture(moss_tex,world.xz/1.1+world.y*.3); float cover=smoothstep(.55,.80,n.y*.45+.45*texture(macro,world.xz/3.1+world.y*.13).g+(m.a-.5)*.4+.30*smoothstep(1.3,.0,world.y)); c=mix(c,m.rgb*vec3(.72,.80,.60),cover*.75);
            NORMAL=normalize((VIEW_MATRIX*vec4(nn,0.0)).xyz); ALBEDO=c; ROUGHNESS=.92; SPECULAR=.25; EMISSION=c*soft_light*(1.05+.25*nn.y);
            FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """+ArrivalShaders.Body;
    internal static ShaderMaterial Wood
    {
        get
        {
            if(wood!=null)return wood;wood=new ShaderMaterial{Shader=ArrivalShaders.LiveShade("wood",WoodCode)};
            wood.SetShaderParameter("tex",ArrivalShaders.Picture("cliff"));wood.SetShaderParameter("nrm",ArrivalShaders.Picture("cliff_n"));wood.SetShaderParameter("moss_tex",ArrivalShaders.Picture("moss"));wood.SetShaderParameter("macro",GardenTextureLibrary.Get("macro_noise"));return wood;
        }
    }
    // Leaves on a single mesh: the light of the place is the sky's, the tone differs from tree to tree and bough to bough.
    private static ShaderMaterial Foliage(string name,Color low,Color high,float tall,float supple)
    {
        string code=ArrivalShaders.Leaves.Replace("max(INSTANCE_CUSTOM.rgb,vec3(0.0))","vec3(1.0)").Replace("hue=INSTANCE_CUSTOM.a;","hue=fract(MODEL_MATRIX[3].x*.371+MODEL_MATRIX[3].z*.713+MODEL_MATRIX[3].y*.19)*.7;").Replace("rise=clamp(VERTEX.y/tall,0.0,1.0);","rise=clamp(VERTEX.y/tall+.5,0.0,1.0);");
        var made=new ShaderMaterial{Shader=ArrivalShaders.LiveShade(name,code)};made.SetShaderParameter("tint",low);made.SetShaderParameter("tint2",high);made.SetShaderParameter("supple",supple);made.SetShaderParameter("tall",tall);return made;
    }
    internal static ShaderMaterial Leaves=>leaves??=Foliage("crown",new("466f2b"),new("6d893d"),2.4f,.35f);
    internal static ShaderMaterial Fronds=>fronds??=Foliage("crown",new("406a2b"),new("5d7839"),3.4f,.22f);

    // A tube along points, with its girth at each; the bark runs along it.
    private static void Pipe(SurfaceTool s,IReadOnlyList<Vector3> line,Func<float,float> girth,int sides,Func<float,float,float>? lumps=null,Func<Vector3,float>? shade=null)
    {
        int n=line.Count;var rings=new Vector3[n,sides+1];
        for(int i=0;i<n;i++)
        {
            var along=(line[Math.Min(n-1,i+1)]-line[Math.Max(0,i-1)]).Normalized();var x=(Mathf.Abs(along.Y)>.95f ? Vector3.Right : Vector3.Up).Cross(along).Normalized();if(Mathf.Abs(along.Y)>.95f)x=(Vector3.Right-along*along.X).Normalized();var z=x.Cross(along);float t=i/(n-1f);
            for(int k=0;k<=sides;k++){float a=k%sides*Mathf.Tau/sides;rings[i,k]=line[i]+(x*Mathf.Cos(a)+z*Mathf.Sin(a))*girth(t)*(1+(lumps?.Invoke(t,a) ?? 0));}
        }
        for(int i=0;i<n;i++)for(int k=0;k<=sides;k++)
        {
            var du=rings[Math.Min(n-1,i+1),k]-rings[Math.Max(0,i-1),k];var dv=rings[i,(k+1)%sides]-rings[i,(k+sides-1)%sides];var q=rings[i,k];var normal=du.Cross(dv).Normalized();if(normal.Dot(q-line[i])<0)normal=-normal;
            float c=shade?.Invoke(q) ?? .8f;s.SetColor(new(c,c,c));s.SetUV(new(k/(float)sides*Mathf.Max(1,Mathf.Round(girth(0)*3.2f)),0));s.SetNormal(normal);s.AddVertex(q);
        }
    }
    private static Mesh Pipes(params (Vector3[] Line,Func<float,float> Girth,int Sides,Func<float,float,float>? Lumps,Func<Vector3,float>? Shade)[] parts)
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);int start=0;
        foreach(var (line,girth,sides,lumps,shade) in parts)
        {
            Pipe(s,line,girth,sides,lumps,shade);int w=sides+1;
            for(int i=0;i+1<line.Length;i++)for(int k=0;k<sides;k++){int a=start+i*w+k;foreach(int v in new[]{a,a+1,a+w,a+1,a+w+1,a+w})s.AddIndex(v);}
            start+=line.Length*w;
        }
        return s.Commit();
    }
    // The bole stands on y=-2.8 and ends at 2.8, as the old one did; it bulges, leans a little and keeps its top in the middle.
    internal static Mesh Bole()
    {
        var line=new Vector3[23];for(int i=0;i<23;i++){float t=i/22f;line[i]=new(Mathf.Sin(t*Mathf.Pi)*.16f*Mathf.Sin(t*3.1f+.4f),-2.9f+5.7f*t,Mathf.Sin(t*Mathf.Pi)*.14f*Mathf.Cos(t*4.3f));}
        return Pipes((line,t=>Mathf.Lerp(.46f,.27f,Mathf.Pow(t,.8f))+.30f*Mathf.Exp(-t*13)+.05f*Mathf.Exp(-Mathf.Pow((t-.72f)*7,2)),30,(t,a)=>.10f*Mathf.Sin(a*5+t*3.4f)*Mathf.Exp(-t*2.6f)+.045f*Mathf.Sin(a*3-t*7)+.028f*Mathf.Sin(a*9+t*11)+.03f*Mathf.Sin(t*23+a*2),p=>Mathf.Lerp(.48f,.80f,Mathf.Clamp((p.Y+2.8f)/1.1f,0,1))*Mathf.Lerp(1,.55f,Mathf.Clamp((p.Y-.9f)/1.6f,0,1))));
    }
    internal static Mesh Limb(int index,float length)
    {
        var side=new Vector3(Mathf.Cos(index*2.4f),0,Mathf.Sin(index*2.4f));var line=new Vector3[9];for(int i=0;i<9;i++){float t=i/8f;line[i]=new Vector3(0,(t-.5f)*length,0)+side*.13f*Mathf.Sin(t*Mathf.Pi)+side.Cross(Vector3.Up)*.05f*Mathf.Sin(t*Mathf.Tau);}
        var fork=new Vector3[5];var turn=(side.Cross(Vector3.Up)+side*.4f).Normalized();for(int i=0;i<5;i++){float t=i/4f;fork[i]=line[5]+turn*.75f*t+Vector3.Up*length*.26f*t*(1.1f-t*.2f);}
        return Pipes((line,t=>Mathf.Lerp(.225f,.055f,Mathf.Pow(t,.75f)),11,(t,a)=>.07f*Mathf.Sin(a*3+t*9),_=>.52f),(fork,t=>Mathf.Lerp(.085f,.02f,t),7,null,_=>.50f));
    }
    // A root runs out along +X and dives into the ground.
    internal static Mesh Root=>root??=Pipes((new Vector3[]{new(-.25f,.42f,0),new(.0f,.26f,.02f),new(.22f,.13f,.05f),new(.48f,.055f,.02f),new(.74f,.01f,-.07f),new(.98f,-.05f,-.10f),new(1.15f,-.12f,-.06f)},t=>Mathf.Lerp(.19f,.045f,t),9,(t,a)=>.08f*Mathf.Sin(a*2+t*8),p=>.42f+.3f*Mathf.Clamp(p.Y*3,0,1)));

    // One cloud of a crown: 3.4 wide, 2.25 high, open below where the fruit hangs.
    internal static Mesh Cloud(int kind)
    {
        kind%=4;if(clouds.TryGetValue(kind,out var known))return known;
        var r=new RandomNumberGenerator{Seed=(ulong)(510+kind*13)};var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);var puffs=new List<(Vector3 At,float Size)>();
        for(int i=0;i<11;i++){float a=i*2.4f+r.Randf()*.6f,q=.30f+.85f*Mathf.Sqrt(i/10f);puffs.Add((new(Mathf.Cos(a)*q,r.RandfRange(-.28f,.52f)*(1.2f-q*.5f),Mathf.Sin(a)*q*.92f),r.RandfRange(.50f,.74f)));}
        puffs.Add((new(0,.38f,0),.80f));
        foreach(var (at,size) in puffs)for(int k=0;k<58;k++)
        {
            var d=new Vector3(r.RandfRange(-1,1),r.RandfRange(-.62f,1),r.RandfRange(-1,1)).Normalized();float q=Mathf.Pow(r.Randf(),.36f);var p=at+d*new Vector3(1,.78f,1)*size*q;if(p.Y<-.86f)continue;
            float tone=(.66f+.45f*q*(.55f+.45f*d.Y))*Mathf.Lerp(.62f,1.1f,Mathf.Clamp(p.Y*.55f+.55f,0,1))+r.RandfRange(-.05f,.10f);var outward=(p*new Vector3(1,1.2f,1)+d*.8f).Normalized();ArrivalPlants.Cluster(s,p,r.RandfRange(.15f,.25f),outward,r,tone);
        }
        return clouds[kind]=s.Commit();
    }

    private static readonly Dictionary<int,(Mesh,Mesh)> young=new();
    // The slim trees of the meadows, about four and a half metres: a bent bole that forks, a crown of small leaves.
    internal static (Mesh Trunk,Mesh Crown) Young(int kind)
    {
        kind%=3;if(young.TryGetValue(kind,out var known) && GodotObject.IsInstanceValid(known.Item1))return known;
        var r=new RandomNumberGenerator{Seed=(ulong)(3100+kind*29)};float height=3.5f+.35f*kind;var bend=new Vector3(r.RandfRange(-.5f,.5f),0,r.RandfRange(-.5f,.5f));
        Vector3 Stem(float t)=>new(bend.X*Mathf.Sin(t*2.7f),-.15f+height*t,bend.Z*t*t);
        var line=new Vector3[17];for(int i=0;i<17;i++)line[i]=Stem(i/16f);
        var parts=new List<(Vector3[],Func<float,float>,int,Func<float,float,float>?,Func<Vector3,float>?)>{(line,t=>Mathf.Lerp(.17f,.045f,Mathf.Pow(t,.85f))+.15f*Mathf.Exp(-t*15),16,(t,a)=>.11f*Mathf.Sin(a*5+t*3)*Mathf.Exp(-t*5)+.04f*Mathf.Sin(a*3-t*9),p=>.85f-.30f*Mathf.Clamp(p.Y-2.2f,0,1))};
        var tips=new List<(Vector3 At,float Size)>{(Stem(1)+Vector3.Up*.25f,.78f)};
        for(int i=0;i<8;i++)
        {
            float t=.45f+.47f*i/8,a=i*2.39996f+r.Randf()*.5f,reach=(1.75f-1.0f*(i/8f))*r.RandfRange(.85f,1.1f);var from=Stem(t);var way=new Vector3(Mathf.Cos(a),r.RandfRange(.35f,.62f),Mathf.Sin(a));
            var arm=new Vector3[6];for(int k=0;k<6;k++){float q=k/5f;arm[k]=from+way*reach*q+Vector3.Up*.16f*Mathf.Sin(q*3)+new Vector3(-way.Z,0,way.X)*.13f*Mathf.Sin(q*4+i);}
            parts.Add((arm,q=>Mathf.Lerp(.062f,.014f,q)*(1.15f-t*.4f),7,null,_=>.58f));tips.Add((arm[5],r.RandfRange(.60f,.80f)));tips.Add((arm[3]+new Vector3(r.RandfRange(-.3f,.3f),.30f,r.RandfRange(-.3f,.3f)),r.RandfRange(.45f,.60f)));
        }
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);
        foreach(var (at,size) in tips)for(int k=0;k<(int)(150*size);k++)
        {
            var d=new Vector3(r.RandfRange(-1,1),r.RandfRange(-.7f,1),r.RandfRange(-1,1)).Normalized();float q=Mathf.Pow(r.Randf(),.40f);var p=at+d*new Vector3(1,.68f,1)*size*q;
            ArrivalPlants.Cluster(s,p,r.RandfRange(.10f,.17f),d,r,(.64f+.42f*q*(.55f+.45f*d.Y))*Mathf.Lerp(.74f,1.08f,Mathf.Clamp((p.Y-1.6f)/2.6f,0,1))+r.RandfRange(-.05f,.09f));
        }
        return young[kind]=(Pipes(parts.ToArray()),s.Commit());
    }

    private static readonly Dictionary<int,(Mesh,Mesh)> palms=new();
    // The trunk leans east as its body does; ringed, with a skirt of dry leaf bases and eleven feathered fronds.
    internal static (Mesh Trunk,Mesh Crown) Palm(int seed)
    {
        seed=((seed%3)+3)%3;if(palms.TryGetValue(seed,out var known))return known;
        var r=new RandomNumberGenerator{Seed=(ulong)(77+seed)};var line=new Vector3[48];for(int i=0;i<48;i++){float t=i/47f;line[i]=new(-.36f+.72f*Mathf.Pow(t,1.25f)+.05f*Mathf.Sin(t*5),5.15f*t-.08f,.07f*Mathf.Sin(t*4+seed));}
        var trunk=Pipes((line,t=>Mathf.Lerp(.235f,.145f,t)+.12f*Mathf.Exp(-t*16)+.06f*Mathf.Exp(-Mathf.Pow((t-1)*9,2)),14,(t,a)=>.075f*(Mathf.PosMod(t*23,1)-.5f),p=>.80f-.25f*Mathf.Clamp(p.Y-4.1f,0,1)));
        var top=line[47];var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);
        for(int f=0;f<13;f++)
        {
            float yaw=f*2.39996f+r.Randf()*.2f,age=f/12f,len=r.RandfRange(2.3f,2.9f)*(1-.18f*age),rise=Mathf.Lerp(.05f,1.15f,age),drop=Mathf.Lerp(1.65f,.95f,age);var way=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));var side=new Vector3(-way.Z,0,way.X);
            Vector3 Spine(float t)=>top+way*len*(t-.10f*t*t)+Vector3.Up*(rise*t*1.5f-drop*t*t*1.15f);float tone=Mathf.Lerp(.72f,1.1f,age);
            for(int i=1;i<=34;i++)
            {
                float t=i/35f,w=.68f*Mathf.Pow(Mathf.Sin(Mathf.Min(1,t*.92f+.10f)*Mathf.Pi),.6f)*(1-.35f*t);var p=Spine(t);var along=(Spine(t+.02f)-p).Normalized();
                foreach(int e in new[]{-1,1})
                {
                    var tip=p+(side*e*.86f+along*.62f).Normalized()*w+Vector3.Down*w*(.34f+r.RandfRange(-.06f,.10f));var a=p-along*.026f;var b=p+along*.026f;var mid=(p+tip)*.5f+Vector3.Up*w*.09f;var n=(Vector3.Up+side*e*.35f).Normalized();var c=new Color(tone*r.RandfRange(.9f,1.1f),tone,tone*.85f);
                    foreach(var v in new[]{a,b,mid+along*.030f,a,mid+along*.030f,mid-along*.030f,mid-along*.030f,mid+along*.030f,tip}){s.SetNormal(n);s.SetColor(c);s.SetUV(new(.5f,t));s.AddVertex(v-top);}
                }
            }
            for(int i=0;i<10;i++){Vector3 a=Spine(i/10f)-top,b=Spine((i+1)/10f)-top;float w=.028f*(1-i*.08f);foreach(var v in new[]{a-side*w,a+side*w,b+side*w,a-side*w,b+side*w,b-side*w}){s.SetNormal(Vector3.Up);s.SetColor(new(1.1f,.95f,.55f));s.SetUV(new(.5f,.5f));s.AddVertex(v+Vector3.Up*.008f);}}
        }
        var crown=s.Commit();return palms[seed]=(trunk,Lift(crown,top));
    }
    private static Mesh Lift(Mesh mesh,Vector3 by){var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);s.AppendFrom(mesh,0,new(Basis.Identity,by));return s.Commit();}
}

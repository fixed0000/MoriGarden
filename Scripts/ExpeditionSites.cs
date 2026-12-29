using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// A small place of its own, reached from the meadow: its ground, its size and where somebody lost is put down.
internal sealed record ExpeditionSite(Rect2 Bounds,Func<float,float,float> Height,NaturalWaterBody Water,Vector2[] Landmarks,Action<Node3D> Build,Vector3 Arrival)
{
    internal static readonly IReadOnlyDictionary<string,ExpeditionSite> All=new Dictionary<string,ExpeditionSite>(StringComparer.Ordinal)
    { [WorldCatalog.Birches]=BirchGrove.Site,[WorldCatalog.SnowPass]=SnowPass.Site,[WorldCatalog.Shrine]=BambooShrine.Site,[WorldCatalog.Cove]=CoastalCove.Site };
    internal static ExpeditionSite? Of(string? area)=>area!=null && All.TryGetValue(area,out var site) ? site : null;
    // Dry ground has no water at all, but the walkers always ask for one.
    internal static NaturalWaterBody Dry(string id,Rect2 bounds,Func<float,float,float> height)=>new(id,bounds,-50,height,Area:_=>false);

    // The gates in the meadow keep some free ground around them.
    internal static readonly (string Title,Vector2 At)[] MeadowGates={("Birches",new(-44,30)),("Snow pass",new(-61,-51))};
    internal static bool Reserved(Vector2 at,float extra)=>MeadowGates.Any(g=>g.At.DistanceTo(at)<2.7f+extra) || FoxfireMission.Gate.DistanceTo(at)<5.4f+extra;

    // ---- Shared by the places ----
    internal static StaticBody3D Solid(Node3D root,Shape3D shape,Transform3D at)
    {
        var body=new StaticBody3D { Transform=at };body.SetMeta("no_step",true);body.AddChild(new CollisionShape3D { Shape=shape });root.AddChild(body);return body;
    }
    // Walls nobody sees, where the ground ends.
    internal static void Fence(Node3D root,Rect2 bounds)
    {
        var middle=bounds.GetCenter();var half=bounds.Size/2;
        foreach(var (at,size) in new[]{(new Vector3(bounds.Position.X-1,10,middle.Y),new Vector3(2,50,bounds.Size.Y+4)),(new Vector3(bounds.End.X+1,10,middle.Y),new Vector3(2,50,bounds.Size.Y+4)),
            (new Vector3(middle.X,10,bounds.Position.Y-1),new Vector3(bounds.Size.X+4,50,2)),(new Vector3(middle.X,10,bounds.End.Y+1),new Vector3(bounds.Size.X+4,50,2))})
            Solid(root,new BoxShape3D { Size=size },new(Basis.Identity,at));
    }
    internal static ShaderMaterial Ground(string colours,Func<Vector2,Color> masks,Rect2I around,float grain=16)
    {
        var skin=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            uniform sampler2D masks : filter_linear, repeat_disable;
            uniform vec2 mask_origin;
            uniform vec2 mask_size;
            varying vec3 world;
            float hash(vec2 p) { return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
            float noise(vec2 p) {
                vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f);
                return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
            }
            void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
            void fragment() {
                vec4 mask=texture(masks,(world.xz-mask_origin)/mask_size);
                float broad=noise(world.xz*.23), fine=noise(world.xz*GRAIN);
                vec3 base; ROUGHNESS=.96; SPECULAR=.15;
                COLOURS
                ALBEDO=base;
            }
            """.Replace("GRAIN",grain.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)).Replace("COLOURS",colours) } };
        NatureTerrain.CreateMaterial(masks,around,new(around.Size.X*3,around.Size.Y*3),skin);
        skin.SetShaderParameter("mask_origin",(Vector2)around.Position);skin.SetShaderParameter("mask_size",(Vector2)around.Size);return skin;
    }
    internal static void Berries(NatureModels models,string key,Material skin,Vector3 at,float spread,float size,int count,Random random)
    {
        for(int i=0;i<count;i++)
        {
            var p=at+new Vector3((float)random.NextDouble()-.5f,((float)random.NextDouble()-.5f)*.6f,(float)random.NextDouble()-.5f)*2*spread;
            models.Instance(key,ball,skin,new(Basis.Identity.Scaled(Vector3.One*size*(.8f+.4f*(float)random.NextDouble())),p));
        }
    }
    private static readonly SphereMesh ball=new(){Radius=1,Height=2,RadialSegments=10,Rings=6};
}

// A task that belongs to one of these places. The game hands it the keys, the time and the team.
internal abstract partial class PlaceMission : Node3D
{
    internal PetState SaveData { get; private set; }=null!;
    internal abstract string Area { get; }
    internal CompactMissionState Progress=>SaveData.Expedition.Mission(Area);
    internal Action SaveRequested { get; set; }=()=>{};
    internal Action<string,float> Message { get; set; }=(_,_)=>{};
    internal void RefreshOwner(PetState owner)=>SaveData=owner;
    internal virtual void Bind(PetState owner){SaveData=owner;Progress.Validate();}
    internal abstract bool Interact(CharacterBody3D player);
    internal abstract bool Ask(CharacterBody3D player,ExpeditionTeam team);
    internal abstract string Hint(CharacterBody3D player,ExpeditionTeam? team);
    internal abstract void Advance(float dt,CharacterBody3D player,ExpeditionTeam? team);
    protected static float Flat(Vector3 a,Vector3 b)=>ExpeditionCompanion.Flat(a,b);
    // Everybody keeps what happened here.
    protected void RememberAll(ExpeditionTeam? team,string source,string text,float joy,TamagochiEmotion? _=null)
    {
        if(team==null)return;
        foreach(var member in team.Members)
        {
            var state=member.Pet.State;state.EnjoyPlay(joy,source,source+"-"+member.Pet.Id+"-"+Progress.Revision);
            state.History.Record(TamagochiMemoryKind.Pleasant,source,Area,text,.8f,.7f);
        }
    }
}

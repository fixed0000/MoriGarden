using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Mori.VillageBuilder;

namespace Mori;

// The building sites of the village: how each of them looks at every stage, the places where material is found, and the
// Pets that help. Helping is a part of their free time like a walk or a song: each decides for itself, goes on its own
// feet by the village's ways, takes what it can carry, brings it to the site and knocks and sorts a little there.
internal sealed partial class VillageWorks : Node3D
{
    internal static VillageWorks? Here { get;private set; }
    internal const float Stop=3.4f;
    private sealed class Load { internal ResourceKind Kind;internal int Count;internal ResourceSource From=null!;internal Node3D Body=null!,Art=null!;internal float Age; }
    private sealed class Errand { internal ResourceSource? Source;internal VillageProject? Site;internal bool Acting,Done; }
    private readonly Dictionary<string,Load> loads=new(StringComparer.Ordinal);
    private readonly Dictionary<string,Errand> errands=new(StringComparer.Ordinal);
    private readonly Dictionary<string,double> rest=new(StringComparer.Ordinal);
    private readonly Dictionary<string,Node3D> sites=new(StringComparer.Ordinal),spots=new(StringComparer.Ordinal);
    private readonly Dictionary<string,int> stages=new(StringComparer.Ordinal),left=new(StringComparer.Ordinal);
    private readonly System.Random random=new(77);
    private float tick,knock;
    internal Func<ResourceBook> Book=()=>new();
    internal Func<double> Clock=()=>-1;
    internal int Delivered { get;private set; }
    internal int Strokes { get;private set; }
    internal int Carrying=>loads.Count;
    // Nothing is being built and nobody carries anything: free time is what it always was.
    internal bool Busy=>loads.Count>0 || Open.Any();
    internal int Helpers=>errands.Count;
    internal IEnumerable<VillageProject> Open=>VillageProjects.All.Where(p=>Book().Projects.TryGetValue(p.Id,out var r) && r.Begun && !r.Done);
    internal static Vector3 At(VillageProject p)=>p.Id switch { "bridge"=>VillagePlan.On(14.9f,3.6f),"paths"=>VillagePlan.On(11.4f,2.4f),"awning"=>VillagePlan.On(-6.0f,16.3f),"fountain"=>VillagePlan.On(-3.0f,-1.5f),"green"=>VillagePlan.On(1.7f,24.0f),"store"=>VillagePlan.On(-22.2f,-2.0f),_=>VillagePlan.On(-22.8f,-8.6f) };
    internal static Vector3 Spot(ResourceSource s)=>VillagePlan.On(s.X,s.Z);

    public override void _EnterTree()=>Here=this;
    public override void _ExitTree(){if(Here==this)Here=null;foreach(var l in loads.Values)Book().Return(l.From,l.Count,Clock());loads.Clear();}
    public override void _Process(double delta)
    {
        float dt=(float)delta;
        foreach(var (id,l) in loads.ToArray())
        {
            l.Age+=dt;if(IsInstanceValid(l.Body) && l.Body.IsInsideTree() && l.Age<150)continue;
            // Lost on the way: it lies where it came from.
            Book().Return(l.From,l.Count,Clock());if(IsInstanceValid(l.Art))l.Art.QueueFree();loads.Remove(id);
        }
        if((tick-=dt)>0)return;tick=.5f;Refresh();
    }
    internal void Refresh()
    {
        foreach(var s in VillageProjects.Sources)
        {
            // The water is the spring itself.
            if(s.Kind==ResourceKind.Water)continue;
            int n=Book().Left(s,Clock());if(left.TryGetValue(s.Id,out int was) && was==n)continue;
            left[s.Id]=n;if(spots.TryGetValue(s.Id,out var old))old.QueueFree();var art=CampStage.SourceArt(s,n);art.Position=Spot(s);AddChild(spots[s.Id]=art);
        }
        foreach(var p in VillageProjects.All)
        {
            var record=Book().Projects.TryGetValue(p.Id,out var r) ? r : null;int stage=record==null || !record.Begun ? -1 : VillageProjects.Stage(record)*100+(record.Done ? 0 : record.Delivered.Total);if(stages.TryGetValue(p.Id,out int was) && was==stage)continue;
            stages[p.Id]=stage;if(sites.Remove(p.Id,out var old))old.QueueFree();if(stage<0)continue;
            var site=new Node3D{Name="Project_"+p.Id};AddChild(site);sites[p.Id]=site;for(int i=1;i<=VillageProjects.Stage(record!);i++)Raise(site,p,i);if(!record!.Done)Yard(site,p,record);
        }
    }
    // The board with the plans beside the door of the research centre.
    public override void _Ready()
    {
        var b=new VillageBuilder(this,"PlansBoard",new(VillagePlan.Centre.Basis,GardenGame.PlansBoard),733);foreach(float s in new[]{-.62f,.62f}){b.Wood.Stick(new(s,0,0),new(s,1.62f,0),.05f,.042f,b.NewWood(),9);b.SolidBox(new(s,.8f,0),new(.12f,1.6f,.12f));}
        b.Wood.Block(T(0,1.12f,0),new(1.24f,.80f,.05f),b.Shade("c49a66",.05f),.012f);b.Wood.Beam(new(-.78f,1.66f,.02f),new(.78f,1.66f,.02f),.30f,.05f,b.NewWood());b.SolidBox(new(0,1.1f,0),new(1.3f,.9f,.1f));
        int i=0;foreach(var (x,y,w,h,tint) in new[]{(-.38f,1.24f,.34f,.40f,"f3ead4"),(.02f,1.18f,.30f,.44f,"dfe7e6"),(.38f,1.27f,.30f,.34f,"f3e0c0"),(.34f,.90f,.38f,.22f,"f3ead4"),(-.36f,.88f,.30f,.20f,"e6ecd6")}){b.Clay.Block(T(x,y,.032f,0,0,.05f*MathF.Sin(i++*2)),new(w,h,.006f),new(tint),.002f);b.Clay.Lump(T(x,y+h*.44f,.042f),new(.016f,.016f,.012f),new("b5493f"),8,5);
            for(int k=0;k<3;k++)b.Clay.Block(T(x,y+h*(.18f-.18f*k),.037f),new(w*.66f,.012f,.003f),new("6c7f8a"),.001f);}
        b.Finish();
    }
    internal Node3D? SiteOf(string id)=>sites.GetValueOrDefault(id);

    // ---- The Pets that help ----
    // Null: it has something else in mind. Otherwise the place where its feet should go.
    internal Vector3? Call(PetState s,string id)
    {
        if(id.Length==0)return null;double now=s.History.Seconds;
        if(loads.TryGetValue(id,out var load))
        {
            var to=Open.FirstOrDefault(p=>VillageProjects.Missing(p,Book().Project(p.Id),load.Kind)>0) ?? Open.FirstOrDefault();
            if(to==null){Drop(id);return null;}errands[id]=new(){Site=to};return Around(to,id);
        }
        if(rest.TryGetValue(id,out double until) && now<until && until-now<400)return null;
        var open=Open.ToList();if(open.Count==0)return null;
        // It chooses a site by its taste: what has material waits for hands, the others for material.
        var site=open[random.Next(open.Count)];var record=Book().Project(site.Id);var wanted=site.Cost.Parts().Where(c=>VillageProjects.Missing(site,record,c.Kind)>0).Select(c=>c.Kind).ToArray();bool hands=VillageProjects.Supplied(site,record)>record.Progress+.02f;
        var (goes,decision)=GatherRules.Wants(s,wanted.Length>0 ? wanted[0] : ResourceKind.Herbs,false,0,random);s.RecordGardenDecision(GardenDecisionStage.Leisure,decision);
        if(!goes || s.Fullness<25){rest[id]=now+45;return null;}
        if(hands && (wanted.Length==0 || random.NextDouble()<.35)){errands[id]=new(){Site=site};return Around(site,id);}
        var source=VillageProjects.Sources.Where(x=>wanted.Contains(x.Kind) && GatherRules.Reaches(s,x) && Book().Left(x,Clock())>0)
            .OrderByDescending(x=>GatherRules.Worth(s,x,Book().Left(x,Clock()),.25f*new Vector2(x.X-site.X,x.Z-site.Z).Length(),errands.Values.Count(e=>e.Source==x),random)).FirstOrDefault();
        if(source==null){rest[id]=now+45;return null;}
        errands[id]=new(){Source=source};return VillagePlan.On(source.X+.55f*MathF.Sign(-source.X+.01f),source.Z+.25f);
    }
    private static Vector3 Around(VillageProject p,string id){var at=At(p);int k=Math.Abs(id.Sum(c=>c)*7)%5;return VillagePlan.On(at.X+.5f*(k%3-1),at.Z+.45f*(k/3));}
    internal bool Loaded(string id)=>loads.ContainsKey(id);
    internal bool Begin(Node3D body,string id)
    {
        if(!errands.TryGetValue(id,out var e))return false;var at=e.Source is {} s ? Spot(s) : At(e.Site!);
        if(new Vector2(body.GlobalPosition.X-at.X,body.GlobalPosition.Z-at.Z).Length()>2)return false;e.Acting=true;return true;
    }
    internal void End(Node3D? body,string id){errands.Remove(id);}
    // Bends over it; in the middle of the stop the thing really happens.
    internal void Act(Node3D body,Node3D art,PetState s,string id,float t)
    {
        if(!errands.TryGetValue(id,out var e) || !e.Acting)return;
        var at=e.Source is {} from ? Spot(from) : e.Site is {} p ? new Vector3(p.Id=="bridge" ? 16.5f : p.Id=="paths" ? 12.6f : p.X,0,p.Id=="bridge" ? 4.2f : p.Z) : body.GlobalPosition;var to=at-body.GlobalPosition;
        if(new Vector2(to.X,to.Z).LengthSquared()>.01f)body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,Mathf.Atan2(to.X,to.Z),.12f),0);
        float w=Mathf.SmoothStep(0,.3f,t)*Mathf.SmoothStep(0,.3f,Stop-t),bend=Mathf.Pow(Mathf.Abs(Mathf.Sin(t*3.1f)),.7f);art.Rotation+=new Vector3(.34f*bend*w,0,0);
        foreach(string side in new[]{"L","R"})if(art.FindChild("Paddle"+side,true,false) is Node3D paw)paw.Rotation=paw.Rotation.Lerp(new(-.95f-.45f*bend,0,side=="L" ? .1f : -.1f),w);
        ImportedTamagochi.Express(art,this,TamagochiExpression.Focused,.3f,w);
        if(e.Done || t<Stop*.55f)return;e.Done=true;
        if(e.Source is {} source)
        {
            int n=Book().Pick(source,GatherRules.Load(s,source.Kind),Clock());if(n==0)return;
            var load=CampStage.Load(CampStage.LoadName(source.Kind,n));load.Position=new(0,.20f,.23f);body.AddChild(load);loads[id]=new(){Kind=source.Kind,Count=n,From=source,Body=body,Art=load};return;
        }
        var site=e.Site!;var record=Book().Project(site.Id);
        if(loads.Remove(id,out var brought))
        {
            int used=VillageProjects.Deliver(site,record,brought.Kind,brought.Count),kept=Book().Village.Add(brought.Kind,brought.Count-used,ResourceKit.VillageMost);Book().Return(brought.From,brought.Count-used-kept,Clock());
            if(IsInstanceValid(brought.Art))brought.Art.QueueFree();Delivered+=used+kept;record.Help(id,.4f*used);GatherRules.Delivered(s,brought.Kind,used+kept);
        }
        bool friend=errands.Any(o=>o.Key!=id && o.Value.Site==site && o.Value.Acting && s.SpecialMarks.Any(m=>m.TypeId==SpecialMarkCatalog.CloseFriendship && m.RelatedPetId==o.Key));
        float did=VillageProjects.Work(site,record,id,2*CampSources.Stroke(s,friend));
        if(did>0){Strokes++;var work=s.Work??=new();work.Building=Math.Min(1000,work.Building+.6f*did);if(record.Done)work.Works++;s.Energy=Math.Max(0,s.Energy-.6f);}
        s.EnjoyPlay(3,"village-work");rest[id]=s.History.Seconds+(GatherRules.Trips(s)>2 ? 25 : 60);tick=0;
        if(record.Done)s.History.Record(TamagochiMemoryKind.Pleasant,"village-built",WorldCatalog.Village,"Helped to build: "+site.Title.ToLowerInvariant()+".",.8f,.8f);
    }
    private void Drop(string id){if(!loads.Remove(id,out var l))return;Book().Return(l.From,l.Count,Clock());if(IsInstanceValid(l.Art))l.Art.QueueFree();}
}

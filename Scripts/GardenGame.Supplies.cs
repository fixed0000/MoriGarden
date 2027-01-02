using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Supplies outside the camp: what lies by the way and in the village, what the hero and the companions pick up, and the
// building plans of the village. Carried things, the store of a camp and the store of the village are three heaps.
public partial class GardenGame
{
    private SupplySpots? supplySpots;
    private VillagePlansUi? plansUi;
    private float supplyTick;
    private readonly Dictionary<string,(ResourceKind Kind,int Count,ResourceSource From,Node3D Art,float Age)> wayLoads=new(StringComparer.Ordinal);
    private readonly Dictionary<string,float> wayRest=new(StringComparer.Ordinal);
    private readonly Random wayRandom=new(4177);
    internal ResourceBook Supplies=>pet.Expedition.Resources??=new();
    internal SupplySpots? SuppliesHere=>supplySpots;
    private void AdvanceSupplies(float dt)
    {
        if(VillageWorks.Here is {} works && zone==GardenZone.Village && works.Clock()!=pet.GardenSeconds)
        {
            works.Book=()=>Supplies;works.Clock=()=>pet.GardenSeconds;works.Refresh();
            world.GetNodeOrNull<VillageCaretaker>("TamagochiVillage/VillageCaretaker")?.WorkAt(works.Open.FirstOrDefault(p=>VillageProjects.Supplied(p,Supplies.Project(p.Id))>Supplies.Project(p.Id).Progress));
            works.Clock=()=>pet.GardenSeconds;
        }
        bool way=OnWalk && !Camping && campTurn<0;
        if(way && (supplySpots==null || !IsInstanceValid(supplySpots) || supplySpots.Area!=WalkArea)){if(IsInstanceValid(supplySpots))supplySpots!.QueueFree();world.AddChild(supplySpots=new SupplySpots(WalkArea,()=>Supplies,()=>pet.GardenSeconds){Name="SupplySpots"});}
        else if(!OnWalk && supplySpots!=null){if(IsInstanceValid(supplySpots))supplySpots.QueueFree();supplySpots=null;DropWayLoads();}
        if(plansUi is {Visible:true} && !NearPlans())plansUi.Shut();
        if(!way || paused || (supplyTick-=dt)>0)return;
        supplyTick=.25f;WayFinds(.25f);
    }
    // Following, a Pet notices something useful close to its own feet; who likes it takes it along and brings it to the hero.
    private void WayFinds(float dt)
    {
        foreach(string id in wayRest.Keys.ToArray())wayRest[id]-=dt;
        if(expeditionTeam is not {Ended:false} team){DropWayLoads();return;}
        foreach(var m in team.Members)
        {
            string id=m.Pet.Id;
            if(wayLoads.TryGetValue(id,out var load))
            {
                load.Age+=dt;wayLoads[id]=load;if(load.Age<1.2f || FlatDistance(m.Body.Position,player.Position)>1.9f && load.Age<90)continue;
                wayLoads.Remove(id);if(IsInstanceValid(load.Art))load.Art.QueueFree();int laid=load.Age<90 ? Supplies.Carried.Add(load.Kind,load.Count,ResourceKit.Carried) : 0;Supplies.Return(load.From,load.Count-laid,pet.GardenSeconds);wayRest[id]=70;if(laid==0)continue;
                GatherRules.Delivered(m.Pet.State,load.Kind,laid);TamagochiSounds.Play(m.Art,"cheer");Notify($"{m.Pet.State.Name} brings you something: {Words.In(ResourceKit.Title(load.Kind))} +{laid}",3);continue;
            }
            if(m.Held || m.Layer.Asleep || wayRest.GetValueOrDefault(id)>0 || supplySpots?.Near(m.Body.Position,1.7f) is not {} at || Supplies.Carried.Room(at.Kind,ResourceKit.Carried)==0 || !GatherRules.Reaches(m.Pet.State,at))continue;
            if(!GatherRules.Wants(m.Pet.State,at.Kind,false,0,wayRandom).Goes){wayRest[id]=40;continue;}
            int n=Supplies.Pick(at,Math.Min(GatherRules.Load(m.Pet.State,at.Kind),Supplies.Carried.Room(at.Kind,ResourceKit.Carried)),pet.GardenSeconds);if(n==0)continue;
            var art=CampStage.Load(CampStage.LoadName(at.Kind,n));art.Position=new(0,.20f,.23f);m.Body.AddChild(art);wayLoads[id]=(at.Kind,n,at,art,0);
        }
    }
    private void DropWayLoads(){foreach(var l in wayLoads.Values){Supplies.Return(l.From,l.Count,pet.GardenSeconds);if(IsInstanceValid(l.Art))l.Art.QueueFree();}wayLoads.Clear();}

    // ---- The hero's own hands ----
    private ResourceSource? NearbySupply()
    {
        if(!HandsAvailable || Camping)return null;
        return zone==GardenZone.Village ? VillageProjects.Sources.FirstOrDefault(s=>FlatDistance(player.Position,VillageWorks.Spot(s))<1.5f) : IsInstanceValid(supplySpots) ? supplySpots!.Near(player.Position,1.5f,any:true) : null;
    }
    private VillageProject? NearbySite()=>zone==GardenZone.Village && HandsAvailable ? VillageWorks.Here?.Open.Where(p=>FlatDistance(player.Position,VillageWorks.At(p))<2.3f || FlatDistance(player.Position,new(p.X,0,p.Z))<2.6f).OrderBy(p=>FlatDistance(player.Position,VillageWorks.At(p))).FirstOrDefault() : null;
    // The plans hang by the door of the research centre, and lie on the desk of the town office in its hall.
    internal static readonly Vector3 PlansBoard=VillagePlan.In(VillagePlan.Centre,2.75f,5.75f),PlansDesk=VillagePlan.In(VillagePlan.Centre,.12f,-2.05f);
    private bool NearPlans()=>zone==GardenZone.Village && player.Position.Y<1.2f && (FlatDistance(player.Position,PlansBoard)<1.9f || FlatDistance(player.Position,PlansDesk)<1.7f);
    private string SupplyHint()
    {
        if(NearbySite() is {} site)
        {
            var r=Supplies.Project(site.Id);return VillageProjects.Supplied(site,r)>r.Progress+.001f ? $"E: Work on it ({(int)(r.Progress*100)} %)" : site.Cost.Parts().Any(c=>VillageProjects.Missing(site,r,c.Kind)>0 && Supplies.Carried.Count(c.Kind)+Supplies.Village.Count(c.Kind)>0) ? "E: Bring materials" : "More materials are needed here";
        }
        if(HandsAvailable && NearPlans())return "E: Look at the building plans";
        if(NearbySupply() is {} s){int left=Supplies.Left(s,pet.GardenSeconds);return left==0 ? "Nothing is left here for now" : Supplies.Carried.Room(s.Kind,ResourceKit.Carried)==0 ? "You cannot carry more of it" : "E: Take along: "+Words.In(ResourceKit.Title(s.Kind));}
        return "";
    }
    private bool UseSupplies()
    {
        if(NearbySite() is {} site)
        {
            var r=Supplies.Project(site.Id);Face(new(site.X,player.Position.Y,site.Z));
            if(VillageProjects.Supplied(site,r)>r.Progress+.001f){VillageProjects.Work(site,r,"hero/"+GameContext.ActiveCharacter,.9f);releasePose=Mathf.Max(releasePose,.35f);if(r.Done){Notify("Finished: "+site.Title+"!",5);VillageWorks.Here?.Refresh();Save();}return true;}
            int n=VillageProjects.Bring(site,r,Supplies.Carried)+VillageProjects.Bring(site,r,Supplies.Village);if(n>0){Notify($"Materials brought: {n}",3);VillageWorks.Here?.Refresh();Save();}else Notify("More materials are needed here",3);return true;
        }
        if(HandsAvailable && NearPlans()){OpenPlans();return true;}
        if(NearbySupply() is not {} s)return false;
        int got=Supplies.Pick(s,Math.Min(2,Supplies.Carried.Room(s.Kind,ResourceKit.Carried)),pet.GardenSeconds);if(got==0)return true;
        Supplies.Carried.Add(s.Kind,got,ResourceKit.Carried);Face(new(s.X,player.Position.Y,s.Z));releasePose=Mathf.Max(releasePose,.35f);Notify($"{Words.In(ResourceKit.Title(s.Kind))} +{got}",2);return true;
    }
    // What is carried along is put into the store of the camp as far as there is room.
    private int UnloadInCamp(){if(camp==null)return 0;int n=0;foreach(var kind in ResourceKit.All)n+=Supplies.Carried.Move(camp.Record.Store,kind,99,camp.Record.Most);if(n>0)campStage?.Show(camp.Record);return n;}

    // ---- The plans ----
    private void OpenPlans()
    {
        if(plansUi==null)
        {
            AddChild(plansUi=new VillagePlansUi{Name="VillagePlansUi"});plansUi.Book=()=>Supplies;plansUi.Named=WorkerName;
            plansUi.Start=p=>{var r=Supplies.Project(p.Id);if(!r.Begun){r.Begun=true;VillageWorks.Here?.Refresh();Notify("The work can begin: "+p.Title,4);}else{int n=VillageProjects.Bring(p,r,Supplies.Carried)+VillageProjects.Bring(p,r,Supplies.Village);Notify(n>0 ? $"Materials brought: {n}" : "More materials are needed here",3);VillageWorks.Here?.Refresh();}Save();};
            plansUi.Unload=()=>{int n=0;foreach(var kind in ResourceKit.All)n+=Supplies.Carried.Move(Supplies.Village,kind,99,ResourceKit.VillageMost);if(n>0)Save();};
        }
        plansUi.Open();
    }
    private string WorkerName(string id)=>id.StartsWith("hero/") ? GameCharacters.Named(id[5..]) : id=="person/caretaker" ? Words.In("Caretaker") : GardenResidents.FirstOrDefault(r=>r.Data.Id==id)?.Tamagochi?.Name ?? "Friend";
    private bool PlansKey(Key code)
    {
        if(plansUi is not {Visible:true})return false;
        if(code is Key.Escape or Key.E){plansUi.Shut();return true;}
        if(code is >=Key.Key1 and <=Key.Key9){plansUi.Choose((int)(code-Key.Key1));return true;}
        if(code is Key.Enter or Key.Space or Key.B){plansUi.Press();return true;}
        if(code==Key.U){plansUi.Unload?.Invoke();return true;}
        return false;
    }
}

// A few useful things beside every camp of the area; the place is found on even ground once the area stands.
internal sealed partial class SupplySpots : Node3D
{
    internal string Area { get; }
    private readonly Func<ResourceBook> book;private readonly Func<double> clock;
    private readonly List<(ResourceSource Source,Node3D Art,int Left)> spots=new();private bool laid;private float tick;
    internal IEnumerable<ResourceSource> All=>spots.Select(s=>s.Source);
    internal SupplySpots(string area,Func<ResourceBook> book,Func<double> clock){Area=area;this.book=book;this.clock=clock;}
    public SupplySpots():this("",()=>new(),()=>0){}
    private static ResourceKind[] Kinds(CampKind kind)=>kind switch
    {
        CampKind.Shore=>new[]{ResourceKind.Brushwood,ResourceKind.Stone,ResourceKind.Fibre,ResourceKind.Seeds},CampKind.Mountain=>new[]{ResourceKind.Stone,ResourceKind.Timber,ResourceKind.Herbs,ResourceKind.Brushwood},
        CampKind.Snow=>new[]{ResourceKind.Brushwood,ResourceKind.Timber,ResourceKind.Stone},CampKind.Ruins=>new[]{ResourceKind.Stone,ResourceKind.Seeds,ResourceKind.Herbs,ResourceKind.Fibre},_=>new[]{ResourceKind.Timber,ResourceKind.Brushwood,ResourceKind.Berries,ResourceKind.Fibre,ResourceKind.Stone}
    };
    public override void _PhysicsProcess(double delta)
    {
        if(!laid){laid=true;Lay();return;}
        if((tick-=(float)delta)>0)return;tick=1;
        for(int i=0;i<spots.Count;i++){var (s,art,was)=spots[i];int left=book().Left(s,clock());if(left==was)continue;var fresh=CampStage.SourceArt(s,left);fresh.Position=art.Position;art.QueueFree();AddChild(fresh);spots[i]=(s,fresh,left);}
    }
    private void Lay()
    {
        var space=GetWorld3D().DirectSpaceState;
        foreach(var site in CampSites.In(Area))
        {
            int n=0;foreach(var kind in Kinds(site.Kind))for(int tries=0;tries<9;tries++)
            {
                float a=site.Yaw+.8f+n*1.31f+tries*.47f,far=5.2f+.55f*(tries%4);var at=new Vector3(site.X+far*Mathf.Sin(a),0,site.Z+far*Mathf.Cos(a));
                Godot.Collections.Dictionary Ray(float dx,float dz)=>space.IntersectRay(PhysicsRayQueryParameters3D.Create(at+new Vector3(dx,30,dz),at+new Vector3(dx,-12,dz),1|Barrier.Layer));
                var hits=new[]{(0f,0f),(.45f,0f),(-.45f,0f),(0f,.45f),(0f,-.45f)}.Select(o=>Ray(o.Item1,o.Item2)).ToArray();if(hits.Any(h=>h.Count==0 || h["normal"].AsVector3().Y<.9f))continue;
                var ys=hits.Select(h=>h["position"].AsVector3().Y).ToArray();if(ys.Max()-ys.Min()>.22f || spots.Any(s=>new Vector2(s.Source.X-at.X,s.Source.Z-at.Z).Length()<1.6f))continue;
                var source=new ResourceSource($"{site.Id}/way-{kind.ToString().ToLowerInvariant()}",Area,kind,at.X,at.Z,6,5);int left=book().Left(source,clock());var art=CampStage.SourceArt(source,left);art.Position=new(at.X,ys[0],at.Z);AddChild(art);spots.Add((source,art,left));n++;break;
            }
        }
    }
    internal ResourceSource? Near(Vector3 at,float reach,bool any=false)=>spots.Where(s=>(any || s.Left>0) && Mathf.Abs(s.Art.Position.Y-at.Y)<1.2f && new Vector2(s.Source.X-at.X,s.Source.Z-at.Z).Length()<reach).OrderBy(s=>new Vector2(s.Source.X-at.X,s.Source.Z-at.Z).Length()).Select(s=>s.Source).FirstOrDefault();
}

// The building plans of the village: the list at the left, the chosen one at the right with its parts and its helpers.
internal sealed partial class VillagePlansUi : CanvasLayer
{
    internal Func<ResourceBook> Book=()=>new();internal Func<string,string> Named=id=>id;internal Action<VillageProject>? Start;internal Action? Unload;
    private readonly List<Button> rows=new();private Label name=null!,about=null!,cost=null!,helpers=null!,heaps=null!;private ProgressBar bar=null!;private Button go=null!;private int chosen;private float tick;
    private static StyleBoxFlat Box(Color color,Color? edge=null,int round=12){var b=new StyleBoxFlat{BgColor=color,ContentMarginLeft=14,ContentMarginRight=14,ContentMarginTop=7,ContentMarginBottom=7};b.SetCornerRadiusAll(round);if(edge is {} line){b.BorderColor=line;b.SetBorderWidthAll(2);}return b;}
    private static Label Lab(int size,string color){var l=new Label{MouseFilter=Control.MouseFilterEnum.Ignore,AutowrapMode=TextServer.AutowrapMode.WordSmart};l.AddThemeFontSizeOverride("font_size",size);l.AddThemeColorOverride("font_color",new(color));return l;}
    private static Button Key(string text){var b=new Button{Text=text,FocusMode=Control.FocusModeEnum.None,CustomMinimumSize=new(0,42),Alignment=HorizontalAlignment.Left};b.AddThemeFontSizeOverride("font_size",16);b.AddThemeColorOverride("font_color",GameMenu.Cream);b.AddThemeStyleboxOverride("normal",Box(new(.11f,.17f,.16f,.95f)));b.AddThemeStyleboxOverride("hover",Box(new(.17f,.26f,.24f,1)));b.AddThemeStyleboxOverride("pressed",Box(new(.22f,.33f,.30f,1)));b.AddThemeStyleboxOverride("disabled",Box(new(.08f,.11f,.11f,.8f)));return b;}
    public override void _Ready()
    {
        Layer=8;Visible=false;var panel=new PanelContainer();panel.AddThemeStyleboxOverride("panel",Box(new(.045f,.08f,.08f,.93f),new("6f6a4e"),18));AddChild(panel);panel.SetAnchorsPreset(Control.LayoutPreset.Center);panel.OffsetLeft=-440;panel.OffsetRight=440;panel.OffsetTop=-245;panel.OffsetBottom=245;
        var all=new VBoxContainer();all.AddThemeConstantOverride("separation",12);panel.AddChild(all);var head=Lab(25,"f6ecd0");head.Text="Building plans of the village";all.AddChild(head);var both=new HBoxContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill};both.AddThemeConstantOverride("separation",22);all.AddChild(both);
        var list=new VBoxContainer{CustomMinimumSize=new(390,0)};list.AddThemeConstantOverride("separation",6);both.AddChild(list);for(int i=0;i<VillageProjects.All.Count;i++){int at=i;var b=Key("");b.Pressed+=()=>Choose(at);list.AddChild(b);rows.Add(b);}
        var side=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};side.AddThemeConstantOverride("separation",9);both.AddChild(side);name=Lab(21,"f6ecd0");about=Lab(16,"d9d2bb");cost=Lab(16,"f2c877");helpers=Lab(15,"a9c39a");heaps=Lab(14,"b9c2b4");bar=new ProgressBar{MaxValue=100,ShowPercentage=true,CustomMinimumSize=new(0,22)};
        foreach(var c in new Control[]{name,about,cost,bar,helpers})side.AddChild(c);side.AddChild(new Control{SizeFlagsVertical=Control.SizeFlags.ExpandFill});side.AddChild(heaps);var keys=new HBoxContainer();keys.AddThemeConstantOverride("separation",8);side.AddChild(keys);
        go=Key("");go.Pressed+=Press;keys.AddChild(go);var put=Key("U  Put down what you carry");put.Pressed+=()=>Unload?.Invoke();keys.AddChild(put);var close=Key("E  Close");close.Pressed+=Shut;keys.AddChild(close);
    }
    internal VillageProject Chosen=>VillageProjects.All[chosen];
    internal void Open(){Visible=true;Show();}
    internal void Shut()=>Visible=false;
    internal void Choose(int index){if(index>=0 && index<rows.Count)chosen=index;Show();}
    internal void Press(){if(!go.Disabled)Start?.Invoke(Chosen);Show();}
    public override void _Process(double delta){if(Visible && (tick-=(float)delta)<0){tick=.3f;Show();}}
    private new void Show()
    {
        var book=Book();for(int i=0;i<rows.Count;i++){var q=VillageProjects.All[i];var k=book.Projects.GetValueOrDefault(q.Id);string t=$"{i+1}  {Words.In(q.Title)}"+(k==null || !k.Begun ? "" : k.Done ? "  ✓" : $"  {(int)(k.Progress*100)} %");if(rows[i].Text!=t)rows[i].Text=t;rows[i].AddThemeStyleboxOverride("normal",Box(k?.Done==true ? new(.16f,.27f,.18f,.95f) : new(.11f,.17f,.16f,.95f),i==chosen ? GameMenu.Cream : null));}
        var p=Chosen;var r=book.Projects.GetValueOrDefault(p.Id) ?? new ProjectRecord();name.Text=p.Title;about.Text=p.Place;cost.Visible=!r.Done;cost.Text=string.Join("    ",p.Cost.Parts().Select(c=>$"{Words.In(ResourceKit.Title(c.Kind))} {Math.Min(c.Count,r.Delivered.Count(c.Kind))}/{c.Count}"));
        bar.Visible=r.Begun;bar.Value=100*r.Progress;float sum=r.Helpers.Values.Sum();helpers.Text=sum<=0 ? "" : string.Join("    ",r.Helpers.OrderByDescending(h=>h.Value).Take(8).Select(h=>$"{Named(h.Key)} {100*h.Value/sum:0} %"));
        string Heap(string title,ResourceStore s)=>Words.In(title)+": "+(s.Total==0 ? "–" : string.Join(", ",ResourceKit.All.Where(k=>s.Count(k)>0).Select(k=>$"{Words.In(ResourceKit.Title(k))} {s.Count(k)}")));heaps.Text=Heap("You carry",book.Carried)+"\n"+Heap("Store of the village",book.Village);
        go.Text=r.Done ? "It is finished" : r.Begun ? "B  Bring materials" : "B  Begin the work";go.Disabled=r.Done;
    }
}

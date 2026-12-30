using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal sealed record BerryKind(string Id,string Name,string Bush,string Color,string Shade);

// Food of the meadow. A hungry Pet looks for a bush by itself, a curious one tastes it, and the player can pick a handful.
// The berries grow again while the expedition lasts; nothing about a bush is saved.
internal partial class BerryBush : Node3D,IDiscoveryInteraction
{
    internal static readonly BerryKind Raspberry=new("raspberry","raspberries","Raspberry bush","dd4460","8f2140"),Blueberry=new("blueberry","blueberries","Blueberry bush","5468cf","2c3a86"),
        Cloudberry=new("cloudberry","cloudberries","Cloudberry bush","f3a63c","b9661f");
    internal static readonly (string Id,BerryKind Kind,Vector2 At)[] Places=
    {
        ("berry/gate",Raspberry,new(11.5f,13)),("berry/hill",Blueberry,new(-13.5f,-5.5f)),("berry/west-path",Cloudberry,new(-33.5f,16.5f)),("berry/clearing",Raspberry,new(-56,25)),
        ("berry/ridge",Blueberry,new(-71,-27)),("berry/north-woods",Raspberry,new(-3,-63.5f)),("berry/lake",Cloudberry,new(9,-37)),("berry/east",Blueberry,new(77,-17)),
        ("berry/south",Cloudberry,new(33,61)),("berry/south-path",Blueberry,new(-29,48.5f))
    };
    internal const int Full=12,Handful=2;
    internal const float Regrow=75,Fills=6,Reach=.64f,Bite=2.2f,Smell=1;
    internal static bool Reserved(Vector2 at,float extra)=>Places.Any(p=>p.At.DistanceTo(at)<1.5f+extra);
    internal BerryKind Kind { get; init; }=Raspberry;
    internal DiscoveryInterest Interest { get; private set; }=null!;
    internal string Title=>Kind.Bush;
    internal int Berries=>grown.Count(g=>g>=1);
    internal int Eaten { get; private set; }
    private readonly float[] grown=Enumerable.Repeat(1f,Full).ToArray();
    private readonly Vector3[] spots=new Vector3[Full];
    private MultiMesh? drawn;
    private float clock,regrow;

    internal static void Build(Node3D world)
    {
        foreach(var (id,kind,at) in Places)
        {
            var bush=new BerryBush { Name="BerryBush",Kind=kind,Position=new(at.X,WindfallMeadow.Height(at.X,at.Y),at.Y) };
            bush.Interest=new DiscoveryInterest { Name="Berries",Near=Reach,Spark=new(kind.Color),Interaction=bush,VisibilityRoot=bush,
                Definition=new(id,DiscoveryKind.Plant,new(bush.Position.X,bush.Position.Y,bush.Position.Z),11,.8f,DiscoveryReaction.Inspect|DiscoveryReaction.Touch|DiscoveryReaction.Share,LookHeight:.34f) };
            // Its stems stop a body; the leaves only bend.
            var stems=new StaticBody3D();stems.AddChild(new CollisionShape3D { Shape=new CylinderShape3D { Radius=.24f,Height=.4f },Position=Vector3.Up*.2f });bush.AddChild(stems);
            bush.AddChild(bush.Interest);world.AddChild(bush);
        }
    }
    public override void _Ready()
    {
        SetProcess(false);
        var random=new Random(Interest.Definition.Id.Length*31+Kind.Id.Length);
        for(int i=0;i<Full;i++)
        {
            // Three rings around the bush, none higher than a Pet can reach.
            float a=i*2.39996f+(float)random.NextDouble()*.3f,h=.15f+i%3*.115f,out_=(i%3) switch{0=>.405f,1=>.45f,_=>.415f};
            spots[i]=new(Mathf.Sin(a)*out_,h,Mathf.Cos(a)*out_);
        }
        MeadowFindArt.Attach(Interest,"berry-bush",new(Basis.FromEuler(new(0,(float)random.NextDouble()*6,0)),Vector3.Zero));
        drawn=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=Cluster(Kind),InstanceCount=Full };
        var berries=new MultiMeshInstance3D { Name="BerriesOnBush",Multimesh=drawn,MaterialOverride=Skin,VisibilityRangeEnd=45 };AddChild(berries);Interest.Along.Add(berries);Draw(); // they shake with the bush
    }
    private static StandardMaterial3D? skin;
    private static StandardMaterial3D Skin=>GodotObject.IsInstanceValid(skin) ? skin! : skin=new(){VertexColorUseAsAlbedo=true,Roughness=.42f};
    private static readonly Dictionary<string,Mesh> clusters=new();
    // Three round berries with a small leaf cap. The same mesh is what a Pet holds and what the player picks.
    internal static Mesh Cluster(BerryKind kind)
    {
        if(clusters.TryGetValue(kind.Id,out var known) && GodotObject.IsInstanceValid(known))return known;
        var tool=new SurfaceTool();tool.Begin(Mesh.PrimitiveType.Triangles);Color light=new(kind.Color),dark=new(kind.Shade);
        void Ball(Vector3 at,float r)
        {
            const int rings=7,sides=10;
            Vector3 P(int i,int j){float v=Mathf.Pi*i/rings,u=Mathf.Tau*j/sides;return new(Mathf.Sin(v)*Mathf.Sin(u),Mathf.Cos(v),Mathf.Sin(v)*Mathf.Cos(u));}
            void Put(Vector3 n){tool.SetColor(dark.Lerp(light,Mathf.SmoothStep(-1,.35f,n.Y)));tool.SetNormal(n);tool.AddVertex(at+n*r);}
            for(int i=0;i<rings;i++)for(int j=0;j<sides;j++){Vector3 a=P(i,j),b=P(i+1,j),c=P(i+1,j+1),d=P(i,j+1);foreach(var p in new[]{a,c,b,a,d,c})Put(p);}
        }
        Ball(new(0,-.016f,.006f),.026f);Ball(new(-.027f,.006f,-.004f),.023f);Ball(new(.026f,.010f,-.008f),.022f);
        for(int k=0;k<3;k++)
        {
            float a=k*Mathf.Tau/3;var tip=new Vector3(Mathf.Sin(a)*.040f,.030f,Mathf.Cos(a)*.040f);var side=new Vector3(Mathf.Cos(a),0,-Mathf.Sin(a))*.012f;var root=new Vector3(0,.036f,0);var mid=root.Lerp(tip,.55f)+Vector3.Up*.006f;
            foreach(var p in new[]{root,mid-side,tip,root,tip,mid+side,root,tip,mid-side,root,mid+side,tip}){tool.SetColor(new("6f9d47"));tool.SetNormal(Vector3.Up);tool.AddVertex(p);}
        }
        return clusters[kind.Id]=tool.Commit();
    }
    internal static MeshInstance3D Handfull(BerryKind kind)=>new() { Name="Berries",Mesh=Cluster(kind),MaterialOverride=Skin,Scale=Vector3.One*2.3f };
    private void Draw()
    {
        if(drawn==null)return;
        for(int i=0;i<Full;i++)
        {
            float g=grown[i],size=g<.15f ? .001f : .35f+.65f*Mathf.Min(1,g);
            drawn.SetInstanceTransform(i,new(Basis.FromEuler(new(0,i*2.1f,0)).Scaled(Vector3.One*size),spots[i]));
        }
    }
    // Time of the expedition, not of the machine: a pause stops the bush too.
    internal void Grow(float dt)
    {
        clock+=dt;if((regrow+=dt)<1)return;
        float step=regrow/Regrow;regrow=0;bool changed=false;
        // One berry after another, the longest empty first.
        for(int i=0;i<Full && step>0;i++)if(grown[i]<1){float add=Mathf.Min(step,1-grown[i]);grown[i]+=add;if(grown[i]>.999f)grown[i]=1;step-=add;changed=true;}
        if(changed)Draw();
    }
    // The two ripe berries nearest to a hand or a paw.
    internal int Take(Vector3 from,int count=Handful)
    {
        var local=ToLocal(from);
        var near=Enumerable.Range(0,Full).Where(i=>grown[i]>=1).OrderBy(i=>spots[i].DistanceSquaredTo(local)).Take(count).ToArray();
        foreach(int i in near)grown[i]=0;
        if(near.Length>0){Draw();FindSparks.Burst(Interest,DiscoveryKind.Plant,.4f);}
        return near.Length;
    }

    // ---- What a Pet does here. ----
    private sealed class Meal { internal int Planned,Eaten;internal float Seen,Time;internal MeshInstance3D? InPaws; }
    private readonly Dictionary<PetState,Meal> meals=new();
    internal static float Liking(string id,PetState pet,BerryKind kind)=>
        TamagochiFindReactions.Liking(id,pet,new("berry-taste/"+kind.Id,DiscoveryKind.Plant,new(0,0,0),1,1,DiscoveryReaction.Touch));
    internal static int Appetite(PetState pet)=>pet.Fullness>=95 ? 0 : Math.Clamp((int)Math.Ceiling((88-pet.Fullness)/Fills),1,6);
    private Meal For(PetState pet)
    {
        if(!meals.TryGetValue(pet,out var meal) || clock-meal.Seen>1.5f){Drop(pet);meals[pet]=meal=new(){Planned=Math.Min(Appetite(pet),(Berries+Handful-1)/Handful)};}
        meal.Seen=clock;return meal;
    }
    private void Drop(PetState pet){if(meals.Remove(pet,out var old) && old.InPaws is {} paws && IsInstanceValid(paws))paws.QueueFree();}
    public float Difficulty=>.12f;
    public float Risk=>.03f;
    public Vector3? ApproachPoint=>null;
    public bool Eases(TamagochiNeed need)=>need==TamagochiNeed.Hunger && Berries>0;
    public float InspectSeconds(PetState state)=>1.5f+For(state).Planned*Bite;
    public void Work(ExpeditionCompanion pet,float time,float dt)
    {
        var state=pet.Pet.State;var meal=For(state);meal.Time=time;int bite=(int)((time-1.5f)/Bite);
        if(time<1.5f || bite>=meal.Planned || meal.Eaten>bite || time-1.5f-bite*Bite<.62f)return;
        meal.Eaten=bite+1;
        if(Take(pet.Body.GlobalPosition+Vector3.Up*.3f)==0){meal.Planned=bite;return;}
        Eaten++;state.FeedBite(false,FruitKinds.Garden);
    }
    public (TamagochiFindGesture Gesture,float Time,float Seconds)? Gesture(ExpeditionCompanion pet,float time)
    {
        var meal=For(pet.Pet.State);
        if(time<1.5f || meal.Planned==0){Show(pet,meal,0);return (TamagochiFindGesture.Sniff,time,1.5f);}
        float t=(time-1.5f)%Bite;bool eating=t>=.75f && meal.Eaten>0;
        Show(pet,meal,eating ? 1-Mathf.SmoothStep(.95f,1.95f,t) : 0);
        return eating ? (TamagochiFindGesture.Munch,t-.75f,Bite-.75f) : (TamagochiFindGesture.Pick,t,.75f);
    }
    private void Show(ExpeditionCompanion pet,Meal meal,float size)
    {
        if(size<=.05f){meal.InPaws?.Hide();return;}
        if(meal.InPaws==null){meal.InPaws=new MeshInstance3D { Name="BerryInPaws",Mesh=Cluster(Kind),MaterialOverride=Skin };pet.Body.AddChild(meal.InPaws);}
        meal.InPaws.Show();meal.InPaws.Position=new(0,.188f,.138f);meal.InPaws.Scale=Vector3.One*Mathf.Lerp(.45f,1,size);
    }
    public TamagochiFindPlan? Opinion(ExpeditionCompanion pet,Random random)
    {
        float liking=Liking(pet.Pet.Id,pet.Pet.State,Kind);int planned=For(pet.Pet.State).Planned;
        var feeling=planned==0 ? TamagochiFindFeeling.Bored : liking>.42f ? TamagochiFindFeeling.Loves : liking>-.05f ? TamagochiFindFeeling.Likes : liking>-.28f ? TamagochiFindFeeling.Unsure : TamagochiFindFeeling.Dislikes;
        TamagochiFindBeat[] verdict=feeling switch
        {
            TamagochiFindFeeling.Loves=>new TamagochiFindBeat[]{new(TamagochiFindGesture.Smile,1.4f),new(random.NextDouble()<.5 ? TamagochiFindGesture.Twirl : TamagochiFindGesture.Cheer,1.7f)},
            TamagochiFindFeeling.Likes=>new TamagochiFindBeat[]{new(TamagochiFindGesture.Smile,2.4f)},TamagochiFindFeeling.Unsure=>new TamagochiFindBeat[]{new(TamagochiFindGesture.Puzzle,2.2f)},
            TamagochiFindFeeling.Dislikes=>new TamagochiFindBeat[]{new(TamagochiFindGesture.ShakeOff,2.4f)},_=>new TamagochiFindBeat[]{new(TamagochiFindGesture.Shrug,1.8f)}
        };
        return new(feeling,liking,new TamagochiFindBeat[]{new(TamagochiFindGesture.Sniff,1.5f)},verdict);
    }
    public string? Says(PetState pet,TamagochiFindPlan find)=>find.Feeling switch
    {
        TamagochiFindFeeling.Loves=>$"Yum! Loves {Kind.Name}!",TamagochiFindFeeling.Likes=>$"Tasty {Kind.Name}",TamagochiFindFeeling.Unsure=>"Hm, a strange taste",
        TamagochiFindFeeling.Dislikes=>"Too sour!",_=>"Not hungry now"
    };
    public string? Doing(PetState pet)=>"Eats "+Kind.Name;
    public bool Inspected(ExpeditionCompanion pet,bool requested)
    {
        var state=pet.Pet.State;bool ate=meals.TryGetValue(state,out var meal) && meal.Eaten>0;Drop(state);if(!ate)return false;
        // The end of a meal is felt once, like the last bite of a fruit in the garden.
        state.ObserveEvent(TamagochiStateEvent.MealFinished,"food-berries");
        float liking=Liking(pet.Pet.Id,state,Kind);if(liking>-.05f)state.Delight(liking>.42f ? 5 : 2,Kind.Name);
        return true;
    }
    public void Pose(ExpeditionCompanion pet,float time)=>DiscoveryPresentation.Look(pet,Interest.LookPoint,1f/60);
    public void EndPose(ExpeditionCompanion pet)=>Drop(pet.Pet.State);
}

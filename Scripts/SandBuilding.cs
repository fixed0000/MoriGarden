using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// A Pet pats something out of the sand: a little castle or a turtle, whichever is its own taste. A bold builder works
// close to the sea, a careful one higher up. What a wave reaches is washed away bit by bit, and the builder, if it sees
// that, laughs or is sorry. Lives as long as the walk; nothing of it is saved but the memory.
internal sealed class SandBuilding : MeadowPlay
{
    internal sealed class Work
    {
        internal string Builder="",Kind="";
        internal Vector3 At;
        internal float Turn,Built,Left=1;
        internal bool Finished,Wet,Mourned;
        internal Node3D? Art;
    }
    internal const float BuildSeconds=15;
    private const float Reach=.56f,Size=1.3f;
    private const int Most=4;
    private readonly List<Work> works=new();
    private readonly Dictionary<Runner,Work> hands=new();
    private readonly Dictionary<string,float> readyAt=new(StringComparer.Ordinal);
    private readonly HashSet<string> told=new(StringComparer.Ordinal);
    private float clock,tick;
    internal IReadOnlyList<Work> Works=>works;
    internal int Built { get; private set; }
    internal int Washed { get; private set; }
    internal int Mourners { get; private set; }
    internal SandBuilding(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed)
    { foreach(var pet in team)readyAt[pet.Pet.Id]=16+26*(float)random.NextDouble(); }

    // 0 = never by itself.
    internal static float Wish(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(1.1f*(TamagochiCreativeSkills.Individual(id,"taste/sand")-.35f)+.22f*t.Curious+.12f*t.Solitude-.15f*t.Energetic,0,1);
    }
    // How far from the sea it builds: the bold where the higher waves come, the careful out of their reach.
    internal static float Inland(string id,PetState pet)=>Mathf.Lerp(1.05f,2.5f,Mathf.Clamp(.5f+.9f*(TamagochiCreativeSkills.Individual(id,"sand/careful")-.5f)+.8f*TamagochiFindReactions.Temper(pet).Timid-.25f*TamagochiPersonalityActivityWeights.Normalize(pet.Personality).Carefree,0,1));
    internal static string Taste(string id)=>TamagochiCreativeSkills.Individual(id,"sand/kind")<.5f ? "pet-castle" : "pet-turtle";

    internal void Step(float dt,Vector3 middle,bool waiting,bool calm)
    {
        if(nav.Area!=WorldCatalog.Cove)return;
        centre=middle;room=waiting ? 6 : 8;clock+=dt;
        foreach(var work in works.ToArray())Wash(work,dt);
        if((tick-=dt)<=0)
        {
            tick=.5f;
            if(Enabled && calm && runners.Count<2)
                foreach(var pet in team)
                {
                    string id=pet.Pet.Id;if(clock<readyAt.GetValueOrDefault(id) || !Free(pet) || random.NextDouble()>.05f*Wish(id,pet.Pet.State))continue;
                    if(Send(pet))break;
                }
        }
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
    }
    internal bool Send(ExpeditionCompanion pet)
    {
        if(!Free(pet) || Place(pet) is not {} at)return false;
        var work=new Work { Builder=pet.Pet.Id,Kind=Taste(pet.Pet.Id),At=at,Turn=Mathf.Atan2(1,0)+(-.5f+(float)random.NextDouble()) };
        var runner=Begin(pet,"building in the sand","Build","sand","Good wet sand","Would like to make something");runner.Stage=Stage.Notice;runner.Spot=Stand(at);hands[runner]=work;return true;
    }
    private Vector3 Stand(Vector3 at){var p=at+Vector3.Right*Reach;p.Y=nav.Height(p.X,p.Z);return p;}
    private Vector3? Place(ExpeditionCompanion pet)
    {
        var from=pet.Body.Position;float inland=Inland(pet.Pet.Id,pet.Pet.State);
        foreach(float along in new[]{.4f,-.8f,1.5f,-2f,2.8f,-3.4f})
        {
            float z=from.Z+along;if(Mathf.Abs(z)>17)continue;
            float x=CoastalCove.Shore(z)+inland;var p=new Vector3(x,nav.Height(x,z),z);var stand=Stand(p);
            if(ExpeditionCompanion.Flat(p,centre)>room || !nav.Safe(p) || !nav.Safe(stand) || BeachDiscoveries.Reserved(new(x,z),.35f) || works.Any(w=>ExpeditionCompanion.Flat(w.At,p)<.95f) ||
                team.Any(m=>m!=pet && ExpeditionCompanion.Flat(m.Body.Position,p)<.6f))continue;
            if(ExpeditionCompanion.Flat(from,stand)<.5f || nav.Plan(pet.Body,stand,null,out _).Length>0)return p;
        }
        return null;
    }
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;var state=pet.Pet.State;string id=pet.Pet.Id;
        if(runner.Dropped || Broken(runner,room+4,"The player has gone on")){readyAt[id]=clock+25;return;}
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;var work=hands[runner];
        switch(runner.Stage)
        {
            case Stage.Notice:
                pet.Face(work.At,dt*3);Show(runner,TamagochiFindGesture.Spot,t,.9f,dt);
                if(t>=.9f){Enter(runner,Stage.Seek,false);pet.TargetTolerance=.2f;pet.UpdateGoal(runner.Spot);}
                break;
            case Stage.Seek:
                if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.30f){Enter(runner,Stage.Search);break;}
                if(t>14 || pet.NavigationFailure>4){readyAt[id]=clock+25;Abandon(runner,"No way to the place");}
                break;
            // Pat, look at it, pat again: it grows under its hands.
            case Stage.Search:
            {
                pet.Face(work.At,dt*5);
                if(!works.Contains(work)){works.Add(work);if(works.Count>Most)Remove(works[0]);}
                float part=t%5;bool looks=part>=3.9f;Show(runner,looks ? TamagochiFindGesture.Peek : TamagochiFindGesture.Pat,looks ? part-3.9f : part%1.3f,looks ? 1.1f : 1.3f,dt);
                if(!looks)work.Built=Mathf.Min(1,work.Built+dt/(BuildSeconds*.78f));
                if(work.Wet){Mourn(runner,work);break;}
                Pose(work);if(t<BuildSeconds)break;
                work.Built=1;work.Finished=true;Pose(work);Built++;
                // Remembered at once: a call may cut the joy short.
                state.EnjoyPlay(8,"sand",EventId("sand",pet));readyAt[id]=clock+70+60*(float)random.NextDouble();
                if(told.Add(id))
                {
                    state.History.Record(TamagochiMemoryKind.Pleasant,"sand-built",nav.Area,work.Kind=="pet-castle" ? "Built a castle of sand." : "Made a turtle of sand.",.65f,.5f);
                    finds.Tell(state.Name+(work.Kind=="pet-castle" ? " · Built a sand castle!" : " · Made a sand turtle!"),TamagochiFindFeeling.Loves);
                }
                Idea(runner,"♥",true);Enter(runner,Stage.Proud);
                break;
            }
            case Stage.Proud:
                pet.Face(work.At,dt*3);Show(runner,TamagochiFindGesture.Cheer,t,1.5f,dt);if(t<1.5f)break;
                Finish(runner,"Built something of sand",3);break;
            // The sea has taken it: funny or a pity.
            case Stage.Tell:
            {
                bool laughs=Laughs(state);pet.Face(work.At,dt*4);Show(runner,laughs ? TamagochiFindGesture.Smile : TamagochiFindGesture.Shrug,t,2,dt);
                if(!laughs)ImportedTamagochi.Express(pet.Art,runner,TamagochiExpression.Sad,.3f,action:runner.Action);
                if(t<2)break;
                Idea(runner,null);if(laughs)state.EnjoyPlay(2,"sand",EventId("sand-gone",pet));
                readyAt[id]=clock+35;Finish(runner,laughs ? "Laughed at the wave" : "Was sorry for it",1);break;
            }
        }
    }
    private static bool Laughs(PetState pet){var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);return .5f*t.Carefree+.3f*t.Energetic-.5f*TamagochiFindReactions.Temper(pet).Timid>=0;}
    private void Mourn(Runner runner,Work work){work.Mourned=true;Mourners++;Idea(runner,"!");Enter(runner,Stage.Tell);}

    // Every wave that reaches it takes a third.
    private void Wash(Work work,float dt)
    {
        bool under=BeachWaves.Covers(work.At+Vector3.Right*.05f);
        if(under)work.Left=Mathf.Max(0,work.Left-dt*.22f);
        if(under && !work.Wet && !work.Mourned && work.Finished && team.FirstOrDefault(p=>p.Pet.Id==work.Builder) is {} builder && ExpeditionCompanion.Flat(builder.Body.Position,work.At)<6 && Free(builder,15))
        {
            var runner=Begin(builder,"looking at the wave","Look","sand","A wave has come over it","That was its own work");runner.Spot=builder.Body.Position;hands[runner]=work;Mourn(runner,work);
        }
        work.Wet=under;if(under)Pose(work);
        if(work.Left>.06f)return;
        Washed++;Remove(work);
    }
    private void Pose(Work work)
    {
        if(DisplayServer.GetName()=="headless")return;
        if(work.Art==null || !GodotObject.IsInstanceValid(work.Art))
        { work.Art=new Node3D { Name="SandWork" };world.AddChild(work.Art);MeadowFindArt.Attach(work.Art,work.Kind,Transform3D.Identity); }
        // Grows out of a flat heap; the water makes it lower and broader again.
        float high=Mathf.Lerp(.10f,1,work.Built)*Mathf.Lerp(.06f,1,work.Left),wide=Mathf.Lerp(.72f,1,work.Built)*Mathf.Lerp(1.14f,1,work.Left);
        work.Art.Transform=new(new Basis(Vector3.Up,work.Turn).Scaled(new Vector3(wide,high,wide)*Size),work.At-Vector3.Up*.006f);
    }
    private void Remove(Work work){works.Remove(work);if(work.Art!=null && GodotObject.IsInstanceValid(work.Art))work.Art.QueueFree();work.Art=null;}
    protected override void Dropped(Runner runner)=>hands.Remove(runner);
    internal override void End(){base.End();hands.Clear();foreach(var work in works.ToArray())Remove(work);}
}

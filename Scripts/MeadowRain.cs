using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What the Pets make of a shower. One holds its face up and dances, another runs under the nearest tree and waits there;
// thunder frightens the timid; and when the sun is back they all look at the rainbow.
internal sealed class MeadowRain : MeadowPlay
{
    private readonly Dictionary<string,float> readyAt=new(StringComparer.Ordinal);
    private readonly HashSet<string> sawArch=new(StringComparer.Ordinal),told=new(StringComparer.Ordinal);
    private float clock,tick;
    private int shower=-1,thunders;
    private bool wasRaining;
    internal int Dances { get; private set; }
    internal int Shelters { get; private set; }
    internal int Arches { get; private set; }
    internal MeadowRain(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed)
    {room=8;thunders=MeadowWeather.Thunders;}

    // -1 (hates it) .. 1 (nothing better than a shower). It belongs to the Pet like every taste.
    internal static float Liking(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.10f+.48f*(TamagochiCreativeSkills.Individual(id,"taste/rain")*2-1)+.24f*pet.SwimAbility/990f+.18f*t.Energetic+.16f*t.Carefree-.30f*TamagochiFindReactions.Temper(pet).Timid,-1,1);
    }
    internal void Step(float dt,Vector3 middle,bool waiting,bool calm)
    {
        if(nav.Area!=WorldCatalog.Meadow)return;
        MeadowWeather.Advance(dt);centre=middle;room=waiting ? 5 : 8;clock+=dt;
        if(!Enabled)return;
        bool raining=MeadowWeather.Raining;
        if(raining && shower!=MeadowWeather.Showers)
        {
            shower=MeadowWeather.Showers;sawArch.Clear();told.Clear();
            foreach(var pet in team)readyAt[pet.Pet.Id]=clock+.6f+3.5f*(float)random.NextDouble();
        }
        if(thunders!=MeadowWeather.Thunders)
        {
            thunders=MeadowWeather.Thunders;
            foreach(var pet in team)if(TamagochiFindReactions.Temper(pet.Pet.State).Timid>.30f)
            {
                if(runners.FirstOrDefault(r=>r.Pet==pet && r.Stage is not Stage.Seek) is {} busy)Enter(busy,Stage.Fright);
                else if(Free(pet))Begin(pet,"frightened","Thunder","rain","It thunders","Afraid of the thunder").Stage=Stage.Fright;
            }
        }
        if((tick-=dt)<=0)
        {
            tick=.4f;
            foreach(var pet in team)
            {
                string id=pet.Pet.Id;if(runners.Any(r=>r.Pet==pet) || clock<readyAt.GetValueOrDefault(id) || !Free(pet,20))continue;
                if(raining && MeadowWeather.Now==MeadowWeather.Phase.Rain)Rains(pet,calm);
                else if(MeadowWeather.Rainbow>.55f && calm && sawArch.Add(id)){var r=Begin(pet,"looking at the rainbow","Rainbow","rainbow","A rainbow stands in the sky","Looks at the rainbow");r.Stage=Stage.Rainbow;r.Time=-.8f*(float)random.NextDouble();}
            }
        }
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);wasRaining=raining;
    }
    private void Rains(ExpeditionCompanion pet,bool calm)
    {
        string id=pet.Pet.Id;float liking=Liking(id,pet.Pet.State);
        if(liking>=0)
        {
            if(!calm)return;
            // The first drops always call it out; later it dances again when it likes.
            if(told.Contains(id) && random.NextDouble()>.25+.5*liking){readyAt[id]=clock+9;return;}
            Begin(pet,"enjoying the rain","Dance","rain","It rains","Loves the rain").Stage=Stage.LookUp;Dances++;
        }
        else if(Cover(pet) is {} spot)
        {
            var runner=Begin(pet,"sheltering","Shelter","tree","A tree stands near","Does not like to get wet");
            runner.Stage=Stage.Dry;runner.Turn=0;runner.Spot=spot;Shelters++;
        }
        else readyAt[id]=clock+3; // nothing near: it goes on with the player and looks again
    }
    // A dry place at the foot of a tree, on the side it comes from, that no other Pet has taken.
    internal Vector3? Cover(ExpeditionCompanion pet)
    {
        var from=pet.Body.Position;
        foreach(var (at,size) in WindfallMeadow.Trees.Where(t=>t.At.DistanceSquaredTo(new(centre.X,centre.Z))<room*room+16).OrderBy(t=>t.At.DistanceSquaredTo(new(from.X,from.Z))).Take(4))
            for(int i=0;i<7;i++)
            {
                float turn=(i+1)/2*(i%2==0 ? 1 : -1)*.7f;var way=(new Vector2(from.X,from.Z)-at).Normalized().Rotated(turn)*(.43f*size+.55f);var p=new Vector3(at.X+way.X,0,at.Y+way.Y);p.Y=nav.Height(p.X,p.Z);
                if(!nav.Safe(p) || ExpeditionCompanion.Flat(p,centre)>room+1.5f || runners.Any(r=>r.Pet!=pet && r.Stage is Stage.Dry or Stage.Seek or Stage.Shelter && ExpeditionCompanion.Flat(r.Spot,p)<.7f))continue;
                if(nav.Plan(pet.Body,p,null,out _).Length>0)return p;
            }
        return null;
    }
    private static readonly (TamagochiFindGesture Gesture,float Seconds)[] Dance={(TamagochiFindGesture.Twirl,1.5f),(TamagochiFindGesture.Splash,2.0f),(TamagochiFindGesture.Twirl,1.4f),(TamagochiFindGesture.Cheer,1.6f),(TamagochiFindGesture.Splash,1.6f)};
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;var state=pet.Pet.State;string id=pet.Pet.Id;
        if(runner.Dropped || Broken(runner,room+3.5f,"The player has gone on")){readyAt[id]=clock+4;return;}
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;
        switch(runner.Stage)
        {
            case Stage.LookUp:
                Show(runner,TamagochiFindGesture.Gaze,Mathf.Max(0,t),1.8f,dt);if(t>=1.8f){runner.Turn=random.Next(Dance.Length);runner.Look=0;Enter(runner,Stage.Dance);Idea(runner,"♥",true);}
                break;
            case Stage.Dance:
            {
                var (gesture,seconds)=Dance[runner.Turn%Dance.Length];Show(runner,gesture,t,seconds,dt);
                if(t<seconds)break;
                runner.Turn++;runner.Look+=seconds;
                if(runner.Look<6.5f && MeadowWeather.Raining){Enter(runner,Stage.Dance);break;}
                Idea(runner,null);Remember(pet,"rain-dance","Danced in the rain.",.7f,.5f,12,"Danced in the rain!",TamagochiFindFeeling.Loves);
                readyAt[id]=clock+14+14*(float)random.NextDouble();Finish(runner,"Danced in the rain");break;
            }
            case Stage.Dry: // the first drops, and again when it comes out
                Show(runner,TamagochiFindGesture.ShakeOff,t,1.3f,dt);if(t<1.3f)break;
                if(runner.Turn==0){runner.Turn=1;Enter(runner,Stage.Seek,false);pet.UpdateGoal(runner.Spot);}
                else {Remember(pet,"rain-shelter","Waited out the rain under a tree.",.25f,.35f,2,"Waited out the rain under a tree",TamagochiFindFeeling.Likes);readyAt[id]=clock+6;Finish(runner,"The rain is over",1);}
                break;
            case Stage.Seek:
                ImportedTamagochi.Express(pet.Art,runner,TamagochiExpression.Annoyed,.3f,action:runner.Action);
                if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.5f)Enter(runner,Stage.Shelter);
                else if(t>16 || pet.NavigationFailure>5){readyAt[id]=clock+6;Abandon(runner,"No way to the tree");}
                break;
            case Stage.Shelter:
            {
                // Watches the drops, sighs, looks out whether it has stopped.
                pet.Face(centre,dt);float k=t%9;
                if(k<4.5f)Show(runner,TamagochiFindGesture.Watch,k,4.5f,dt);else if(k<6.4f)Show(runner,runner.Turn%2==1 ? TamagochiFindGesture.Shrug : TamagochiFindGesture.Yawn,k-4.5f,1.9f,dt);else Show(runner,TamagochiFindGesture.Gaze,k-6.4f,2.6f,dt);
                if(MeadowWeather.Rain<.25f){runner.Turn=2;Enter(runner,Stage.Dry);}
                break;
            }
            case Stage.Fright:
                Show(runner,t<.8f ? TamagochiFindGesture.Recoil : TamagochiFindGesture.Cower,t<.8f ? t : t-.8f,t<.8f ? .8f : 2.4f,dt);
                if(t<3.2f)break;
                if(runner.Turn>0 && MeadowWeather.Raining && ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.7f)Enter(runner,Stage.Shelter);
                else {readyAt[id]=clock+1;Finish(runner,"The thunder is over",1);}
                break;
            case Stage.Rainbow:
            {
                if(t<0)break;
                var arch=pet.Body.Position+GardenSky.RainbowDirection(GardenSky.SunDirection)*30+Vector3.Up*14;pet.Face(arch,dt*2.4f);
                Show(runner,t<4 ? TamagochiFindGesture.Gaze : TamagochiFindGesture.Wonder,t<4 ? t : t-4,t<4 ? 4 : 2.8f,dt);if(t is >1 and <1.2f)Idea(runner,"!",true);
                if(t<6.8f)break;
                Idea(runner,null);Arches++;Remember(pet,"rainbow","Saw a rainbow over the meadow.",.8f,.75f,6,"Saw a rainbow!",TamagochiFindFeeling.Amazed);Finish(runner,"Saw a rainbow");break;
            }
        }
    }
    private void Remember(ExpeditionCompanion pet,string source,string text,float valence,float importance,float fun,string says,TamagochiFindFeeling feeling)
    {
        finds.Mark(pet,source=="rain-shelter" ? "shelter" : source);var state=pet.Pet.State;string e=EventId(source,pet);state.EnjoyPlay(fun,"rain",e);
        state.History.Record(TamagochiMemoryKind.Pleasant,source,nav.Area,text,valence,importance);
        if(told.Add(pet.Pet.Id+"/"+source)){told.Add(pet.Pet.Id);finds.Tell(state.Name+" · "+says,feeling);}
    }
}

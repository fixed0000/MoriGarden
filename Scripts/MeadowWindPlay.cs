using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// A gust reaches a Pet. One spreads its arms and flies on the spot, then runs with the leaves; another holds its nose
// into it, what does the wind bring?; a third makes itself small and waits until it is over.
internal sealed class MeadowWindPlay : MeadowPlay
{
    private readonly Dictionary<string,int> met=new(StringComparer.Ordinal);
    private readonly Dictionary<string,float> readyAt=new(StringComparer.Ordinal);
    private readonly HashSet<string> told=new(StringComparer.Ordinal);
    private float clock;
    internal int Rides { get; private set; }
    internal int Braced { get; private set; }
    internal int Sniffs { get; private set; }
    internal int Runs { get; private set; }
    internal MeadowWindPlay(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){room=9;}

    // -1 (would rather be indoors) .. 1 (wants to fly)
    internal static float Liking(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.10f+.46f*(TamagochiCreativeSkills.Individual(id,"taste/wind")*2-1)+.24f*pet.FlyAbility/990f+.20f*t.Carefree+.16f*t.Energetic-.34f*TamagochiFindReactions.Temper(pet).Timid,-1,1);
    }
    internal void Step(float dt,Vector3 middle,bool waiting,bool calm)
    {
        if(nav.Area!=WorldCatalog.Meadow)return;
        MeadowWind.Advance(dt,middle);centre=middle;room=waiting ? 6 : 9;clock+=dt;
        if(Enabled && MeadowWind.Blowing && calm)
            foreach(var pet in team)
            {
                string id=pet.Pet.Id;if(met.GetValueOrDefault(id)==MeadowWind.Gusts || MeadowWind.GustAt(pet.Body.Position)<.42f)continue;
                if(clock<readyAt.GetValueOrDefault(id) || !Free(pet,22))continue;
                met[id]=MeadowWind.Gusts;
                float liking=Liking(id,pet.Pet.State);
                if(liking>=.12f){Begin(pet,"riding the wind","Ride","wind","A gust of wind","Loves the wind").Stage=Stage.Ride;Rides++;}
                else if(liking>-.12f){Begin(pet,"smelling the wind","Smell","wind","A gust of wind","Wonders what the wind brings").Stage=Stage.Smell;Sniffs++;}
                else {Begin(pet,"holding on in the wind","Brace","wind","A gust of wind","Does not like the wind").Stage=Stage.Brace;Braced++;}
            }
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
    }
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;var state=pet.Pet.State;string id=pet.Pet.Id;
        if(runner.Dropped || Broken(runner,room+4,"The player has gone on")){readyAt[id]=clock+6;return;}
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;var body=pet.Body.Position;var into=body-MeadowWind.Along*6;
        switch(runner.Stage)
        {
            case Stage.Ride:
                pet.Face(into,dt*3);if(t is >.5f and <.6f)Idea(runner,"♪",true);
                Show(runner,TamagochiFindGesture.Soar,t,4.4f,dt);if(t<4.4f)break;
                if(Downwind(pet) is {} spot){Runs++;runner.Spot=spot;Enter(runner,Stage.Run,false);pet.UpdateGoal(spot);}else Enter(runner,Stage.Leap);
                break;
            case Stage.Run: // with the leaves
                if(ExpeditionCompanion.Flat(body,runner.Spot)<.5f || t>5 || pet.NavigationFailure>4)Enter(runner,Stage.Leap);
                break;
            case Stage.Leap:
                Show(runner,TamagochiFindGesture.Leap,t,1.0f,dt);if(t<1.0f)break;
                Idea(runner,null);Remember(pet,"wind-ride","Rode on the wind.",.65f,10,"Rode on the wind!",TamagochiFindFeeling.Loves);readyAt[id]=clock+45+40*(float)random.NextDouble();Finish(runner,"Rode on the wind",1);break;
            case Stage.Smell:
                pet.Face(into,dt*3);Show(runner,t<2.6f ? TamagochiFindGesture.Sniff : TamagochiFindGesture.Gaze,t<2.6f ? t : t-2.6f,t<2.6f ? 2.6f : 2.2f,dt);if(t<4.8f)break;
                Remember(pet,"wind-smell","Wondered what the wind had brought.",.3f,3,"What does the wind bring?",TamagochiFindFeeling.Likes);readyAt[id]=clock+60+40*(float)random.NextDouble();Finish(runner,"Smelled the wind",1);break;
            case Stage.Brace:
            {
                // Holds on until it has gone over; then puts itself in order again.
                if(runner.Turn==0)
                {
                    pet.Face(into,dt*3);Show(runner,TamagochiFindGesture.Brace,Mathf.Min(t,1.2f)+.0001f*t,6,dt);
                    if(MeadowWind.GustAt(body)<.22f && t>1.6f || t>9){runner.Turn=1;Enter(runner,Stage.Brace);}
                    break;
                }
                Show(runner,TamagochiFindGesture.ShakeOff,t,1.3f,dt);if(t<1.3f)break;
                Remember(pet,"wind-brace","Held on until the gust was over.",.1f,0,"Did not like that gust",TamagochiFindFeeling.Unsure);readyAt[id]=clock+30;Finish(runner,"The gust is over",1);break;
            }
        }
    }
    private Vector3? Downwind(ExpeditionCompanion pet)
    {
        var from=pet.Body.Position;
        for(int i=0;i<8;i++)
        {
            var p=from+MeadowWind.Along.Rotated(Vector3.Up,(i%2==0 ? .16f : -.16f)*i)*(4.6f-.25f*i);p.Y=nav.Height(p.X,p.Z);
            if(!nav.Safe(p) || ExpeditionCompanion.Flat(p,centre)>room+2.5f)continue;
            var path=nav.Plan(pet.Body,p,null,out _);if(path.Length>0 && nav.CrossingOn(path)==null)return p;
        }
        return null;
    }
    private void Remember(ExpeditionCompanion pet,string source,string text,float valence,float fun,string says,TamagochiFindFeeling feeling)
    {
        if(source=="wind-ride")finds.Mark(pet,"wind");var state=pet.Pet.State;string e=EventId(source,pet);if(fun>0)state.EnjoyPlay(fun,"wind",e);
        state.History.Record(TamagochiMemoryKind.Pleasant,source,nav.Area,text,valence,.35f);
        if(told.Add(pet.Pet.Id+"/"+source))finds.Tell(state.Name+" · "+says,feeling);
    }
}

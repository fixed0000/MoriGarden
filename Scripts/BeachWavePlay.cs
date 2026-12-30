using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Tag with the waves. A Pet that likes the wet runs after the water when it slides back and flees when the next wave
// comes; now and then the wave is quicker.
internal sealed class BeachWavePlay : MeadowPlay
{
    private const float Dry=2.15f,Nearest=.42f,Gap=.34f;
    // Now and then on a long afternoon, not again and again.
    private readonly Dictionary<string,float> readyAt=new(StringComparer.Ordinal);
    private readonly HashSet<string> told=new(StringComparer.Ordinal);
    private float clock,tick;
    // Stretches of the shore where somebody has built something.
    internal Func<float,bool>? Taken { get; init; }
    internal int Visits { get; private set; }
    internal int Escapes { get; private set; }
    internal int Caught { get; private set; }
    internal int Wonders { get; private set; }
    private readonly HashSet<string> wondered=new(StringComparer.Ordinal);
    internal BeachWavePlay(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed)
    { foreach(var pet in team)readyAt[pet.Pet.Id]=45+90*(float)random.NextDouble(); }
    // 0 = never by itself.
    internal static float Wish(string id,PetState pet)=>MeadowPuddlePlay.Wish(id,pet);
    private static float From(Vector3 at)=>at.X-CoastalCove.Shore(at.Z);
    private Vector3 At(float inland,float z){float x=CoastalCove.Shore(z)+inland;return new(x,nav.Height(x,z),z);}
    internal void Step(float dt,Vector3 middle,bool waiting,bool calm)
    {
        centre=middle;room=waiting ? 5 : 7.5f;clock+=dt;
        if(!Enabled || nav.Area!=WorldCatalog.Cove)return;
        if((tick-=dt)<=0)
        {
            tick=.5f;
            if(calm && runners.Count<3)
                foreach(var pet in team)
                {
                    string id=pet.Pet.Id;if(runners.Any(r=>r.Pet==pet) || clock<readyAt.GetValueOrDefault(id) || !Free(pet))continue;
                    // Once on a walk everybody stops before the shining sea, also who would never go near the water.
                    if(BeachWaves.Glow>.6f && !wondered.Contains(id) && random.NextDouble()<.10f && Place(pet) is {} view){Marvel(pet,view);break;}
                    float wish=Wish(id,pet.Pet.State);if(random.NextDouble()<wish*(runners.Count>0 ? .06f : .015f) && Place(pet) is {} spot){Join(pet,spot);break;}
                }
        }
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
    }
    internal bool Send(ExpeditionCompanion pet){if(!Free(pet) || Place(pet) is not {} spot)return false;Join(pet,spot);return true;}
    private void Join(ExpeditionCompanion pet,Vector3 spot)
    {
        var runner=Begin(pet,"playing with the waves","Play","waves","The waves run up the sand","Wants to run from them");
        runner.Stage=Stage.Notice;runner.Spot=spot;runner.Turn=2+random.Next(2);Visits++;
    }
    internal bool SendToGlow(ExpeditionCompanion pet){if(!Free(pet) || Place(pet) is not {} spot)return false;Marvel(pet,spot);return true;}
    private void Marvel(ExpeditionCompanion pet,Vector3 spot)
    {
        wondered.Add(pet.Pet.Id);
        var runner=Begin(pet,"looking at the shining sea","Look","waves","The foam shines in the dark","Has never seen such a sea");
        runner.Stage=Stage.LookUp;runner.Spot=spot;Wonders++;
    }
    // A free stretch of the waterline nearby, not where somebody else plays already.
    private Vector3? Place(ExpeditionCompanion pet)
    {
        var from=pet.Body.Position;
        foreach(float along in new[]{0f,.9f,-.9f,1.8f,-1.8f,2.8f,-2.8f})
        {
            float z=from.Z+along;var p=At(Dry,z);
            if(Mathf.Abs(z)>17 || Taken?.Invoke(z)==true || ExpeditionCompanion.Flat(p,centre)>room || ExpeditionCompanion.Flat(p,from)>7 || runners.Any(r=>r.Pet!=pet && Mathf.Abs(r.Spot.Z-z)<.75f))continue;
            bool open=true;for(float d=Nearest;d<=Dry && open;d+=.3f)open=nav.Safe(At(d,z)) && !BeachDiscoveries.Reserved(new(At(d,z).X,z),0);
            if(open && (ExpeditionCompanion.Flat(from,p)<.5f || nav.Plan(pet.Body,p,null,out _).Length>0))return p;
        }
        return null;
    }
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;var state=pet.Pet.State;string id=pet.Pet.Id;
        if(runner.Dropped || Broken(runner,room+3.5f,"The player has gone on")){readyAt[id]=clock+8;return;}
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time,z=runner.Spot.Z,front=BeachWaves.Front(z),inland=From(pet.Body.Position);var sea=At(-3,z);
        switch(runner.Stage)
        {
            case Stage.Notice:
                pet.Face(sea,dt*2);Show(runner,TamagochiFindGesture.Spot,t,.9f,dt);
                if(t>=.9f){Enter(runner,Stage.Seek,false);pet.UpdateGoal(runner.Spot);}
                break;
            // The shining sea: it goes nearer, stands and looks.
            case Stage.LookUp:
                pet.Face(sea,dt*2);Idea(runner,"!");Show(runner,TamagochiFindGesture.Spot,t,1.1f,dt);
                if(t>=1.1f){Idea(runner,null);Enter(runner,Stage.Smell,false);pet.UpdateGoal(runner.Spot);}
                break;
            case Stage.Smell:
                if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.62f)Enter(runner,Stage.Watch);
                else if(t>12 || pet.NavigationFailure>4)Abandon(runner,"No way to the water");
                break;
            case Stage.Watch:
            {
                pet.Face(sea,dt*2);if(t<2.6f)Show(runner,TamagochiFindGesture.Wonder,t,2.6f,dt);
                else
                {
                    if(t-dt<2.6f)ImportedTamagochi.EndFindPose(pet.Art,runner);
                    ImportedTamagochi.Attend(pet.Art,Owner(runner),At(Mathf.Clamp(front,-.6f,1.4f),z+.5f*Mathf.Sin(t*.7f)),70,action:runner.Action);
                    ImportedTamagochi.Express(pet.Art,runner,TamagochiExpression.Delighted,.3f,action:runner.Action);
                }
                if(t<8.5f)break;
                state.Delight(3,"shining sea",EventId("sea-glow",pet));state.History.Record(TamagochiMemoryKind.Pleasant,"sea-glow",nav.Area,"Saw the sea shine in the dark.",.7f,.55f);
                finds.Tell(state.Name+" · Saw the sea shine!",TamagochiFindFeeling.Amazed);Finish(runner,"Looked at the shining sea",1);break;
            }
            case Stage.Seek:
                if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.62f)Enter(runner,Stage.Hold);
                else if(t>12 || pet.NavigationFailure>4){readyAt[id]=clock+12;Abandon(runner,"No way to the water");}
                break;
            // Ready to jump off, until the water slides back.
            case Stage.Hold:
                pet.Face(sea,dt*2);ImportedTamagochi.Attend(pet.Art,Owner(runner),At(Mathf.Max(front,-.5f),z),70,action:runner.Action);
                if(front<inland-.55f && !BeachWaves.Rising(z)){Enter(runner,Stage.Creep,false);runner.Look=0;}
                else if(t>BeachWaves.Period*2)Finish(runner,"The waves stayed out");
                break;
            // After the water, as near as it dares.
            case Stage.Creep:
                ImportedTamagochi.Express(pet.Art,runner,TamagochiExpression.Delighted,.3f,action:runner.Action);
                if((runner.Look-=dt)<=0){runner.Look=.18f;pet.UpdateGoal(At(Mathf.Clamp(front+Gap,Nearest,Dry),z));}
                if(BeachWaves.Rising(z) && front>-.55f){Enter(runner,Stage.Run,false);runner.Look=0;Idea(runner,"!");TamagochiSounds.Play(pet.Art,"voice");}
                break;
            // Away from it!
            case Stage.Run:
                if((runner.Look-=dt)<=0){runner.Look=.3f;pet.UpdateGoal(At(Dry+.25f,z));}
                if(inland<front-.03f)
                {
                    Caught++;Idea(runner,null);MeadowPuddles.Throw(pet.Body.Position,pet.Body.Position.Y+.02f,.45f);runner.Lucky=true;Enter(runner,Stage.Leap);break;
                }
                if(front>=Mathf.Min(inland-.02f,.9f) && !BeachWaves.Rising(z) || t>4 || inland>Dry-.15f && !BeachWaves.Rising(z)){Escapes++;Idea(runner,"♥",true);Enter(runner,Stage.Proud);}
                break;
            // Wet feet are the best part of it.
            case Stage.Leap:
                Show(runner,TamagochiFindGesture.Splash,t,1.6f,dt);
                if(t-dt<.8f && t>=.8f)MeadowPuddles.Throw(pet.Body.Position,pet.Body.Position.Y+.02f,.35f);
                if(t>=1.6f)Round(runner);
                break;
            case Stage.Proud:
                pet.Face(sea,dt*2.5f);Show(runner,TamagochiFindGesture.Cheer,t,1.3f,dt);if(t>=1.3f){Idea(runner,null);Round(runner);}
                break;
            case Stage.Dry:
                pet.Face(centre,dt);Show(runner,TamagochiFindGesture.ShakeOff,t,1.3f,dt);if(t<1.3f)break;
                Over(runner);break;
        }
    }
    private void Round(Runner runner)
    {
        if(--runner.Turn>0){Enter(runner,Stage.Hold);return;}
        if(runner.Lucky)Enter(runner,Stage.Dry);else Over(runner);
    }
    private void Over(Runner runner)
    {
        var pet=runner.Pet;var state=pet.Pet.State;string id=pet.Pet.Id;state.EnjoyPlay(9,"waves",EventId("waves",pet));
        if(told.Add(id)){state.History.Record(TamagochiMemoryKind.Pleasant,"wave-tag",nav.Area,"Played tag with the waves.",.65f,.45f);finds.Tell(state.Name+" · Played tag with the waves!",TamagochiFindFeeling.Loves);}
        readyAt[id]=clock+240+240*(float)random.NextDouble();Finish(runner,"Played tag with the waves",1);
    }
}

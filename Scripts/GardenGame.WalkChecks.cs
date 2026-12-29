using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --long-walk-check: a whole walk with everything switched on, through a day, a shower and a night. The small events of the
// meadow must leave the Pets time for the finds, and nothing may get stuck.
public partial class GardenGame
{
    private bool longWalkStarted;
    private void RunLongWalkCheck(){if(longWalkStarted)return;longWalkStarted=true;CheckLongWalk();}
    private async void CheckLongWalk()
    {
        try
        {
            SetPhysicsProcess(false);GetWindow().Title="MoriGarden — Isolated long walk check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("WALK: "+description);}
            PetState Someone(string name,int lively){var p=new TamagochiPersonality();p.Validate();p.Energetic=lively;return new(){Name=name,Personality=p};}
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="walk-a",Hatched=true,Color="Yellow",Tamagochi=Someone("Fern",70)});pet.GardenEggs.Add(new(){Id="walk-b",Hatched=true,Color="Blue",Tamagochi=Someone("Pip",-70)});
            var all=new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!)).ToArray();foreach(var p in all){p.Run=300;p.Bond=70;p.Energy=95;p.Fullness=95;p.Fun=60;p.Curiosity=60;p.Initiative=500;}
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;MeadowWeather.Clear();pet.GardenSeconds=60;
            var places=team.Discoveries.Perception.Interests.Where(i=>i.Definition.Id.StartsWith("meadow/",StringComparison.Ordinal)).Select(i=>i.GlobalPosition).ToList();
            var time=new Dictionary<string,float>();var runs=new Dictionary<string,int>();float played=0,studied=0,longest=0,seconds=0;string worst="";
            var since=team.Members.ToDictionary(m=>m,_=>0f);var last=team.Members.ToDictionary(m=>m,_=>(string?)null);
            Vector3 goal=player.Position;float stay=0;
            for(int i=0;i<60*60*14;i++)
            {
                seconds+=dt;pet.GardenSeconds+=dt;if(i%6==0)gardenSky.Advance(pet.GardenSeconds,false);
                // From find to find at a walk; half a minute at each.
                float left=ExpeditionCompanion.Flat(player.Position,goal);
                if(left<1.2f){if((stay-=dt)<=0 && places.Count>0){var next=places.OrderBy(p=>ExpeditionCompanion.Flat(p,player.Position)).First();places.Remove(next);goal=nav.Nearest(next+new Vector3(1.6f,0,1.6f));stay=30;}}
                else {var p=player.Position.MoveToward(goal with{Y=player.Position.Y},1.5f*dt);p.Y=nav.Height(p.X,p.Z);player.Position=p;}
                team.Step(dt,player.Position,camera);
                foreach(var m in team.Members)
                {
                    if(team.Discoveries.Sessions.Any(s=>s.Pet==m))studied+=dt;
                    if(m.Play!=last[m]){last[m]=m.Play;since[m]=0;if(m.Play!=null)runs[m.Play]=runs.GetValueOrDefault(m.Play)+1;}
                    if(m.Play==null)continue;
                    played+=dt;since[m]+=dt;time[m.Play]=time.GetValueOrDefault(m.Play)+dt;if(since[m]>longest){longest=since[m];worst=m.Play;}
                }
                if(i%240==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            float whole=seconds*team.Members.Count;
            foreach(var (what,sum) in time.OrderByDescending(t=>t.Value))GD.Print($"WALK_PLAY {what}: {runs[what]} times, {sum:0} s");
            int visits=team.Members.Sum(m=>pet.Expedition.Memory(m.Pet.Id).Objects.Sum(o=>o.Visits));
            GD.Print($"WALK_SUMMARY {seconds/60:0} min, plays {played/whole:P0}, finds {studied/whole:P0}, {visits} visits, longest {worst} {longest:0} s, moments {pet.Expedition.Moments.Count}, gifts {pet.Expedition.Keepsakes.Count}, birds {team.Birds.Landings}, fish {team.Fish.Leaps}, stars {team.Stars.Fallen}");
            Check(visits>=8,$"The finds are not forgotten: {visits} visits");
            Check(runs.Count>=4,$"The meadow is alive: {runs.Count} kinds of events");
            Check(played<whole*.4f,$"They leave time for the rest: {played/whole:P0} of the walk");
            Check(longest<65,$"Nothing gets stuck: the longest was {worst}, {longest:0} s");
            Check(team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,player.Position)<22),"Nobody has been left behind");
            team.End("The check is over");Check(team.Members.All(m=>m.Play==null) && world.FindChild("LeapingFish",true,false)==null && world.FindChild("FallingStar",true,false)==null,"The end of a walk leaves nothing behind");
            GD.Print($"LONG_WALK_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("LONG_WALK_CHECK_FAILED: "+error);GD.Print("LONG_WALK_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}

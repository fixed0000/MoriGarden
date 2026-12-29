using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class LifeCycleChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var p=PetState.NewEgg();p.GardenEggs.Clear();p.RecentAnimalSkill="Power";p.AdultSeconds=1234;
        string Identity()=>JsonSerializer.Serialize(new{p.Name,p.Personality,p.LearnedPreferences,p.ActivityHabits,p.History,p.SocialLinks,p.Stadium,p.FavoriteFruit,p.FavoriteToy,p.FavoriteInstrument});
        string identity=Identity();check(p.SecondEvolutionProgress==0 && !p.Evolve(),"egg cannot evolve directly or show adult development");
        check(!p.AdvanceLife(10) && p.AdvanceLife(18) && p.LifeStage=="Child" && !p.Hatch(),"one egg timer transition and idempotent hatching");
        p.TrainProgress("Power",1300,new Random(1));
        string before=JsonSerializer.Serialize(p);bool rejected=false;try{p.AdvanceLife(float.NaN);}catch(ArgumentException){rejected=true;}
        check(rejected && JsonSerializer.Serialize(p)==before && !p.AdvanceLife(0),"invalid time is rejected and zero time cannot trigger a transition");
        for(int i=0;i<4;i++)p.FeedBite(i==3);check(p.EvolutionFoodSeconds==210,"existing four-bite fruit acceleration remains 210 child seconds");
        identity=Identity();int points=p.Stat("Power").Points,level=p.Stat("Power").Level,grade=p.Stat("Power").Grade;
        var allStats=TamagochiStatistics.Names.ToDictionary(n=>n,n=>(p.Stat(n).Grade,p.Stat(n).Level,p.Stat(n).Points,p.Stat(n).Progress));
        check(p.AdvanceLife(PetState.FirstEvolutionSeconds-210) && p.InCocoon && !p.CanAct,"food-adjusted child threshold starts the existing nine-second cocoon");
        float food=p.EvolutionFoodSeconds;p.FeedBite(true);
        check(!p.Evolve() && p.EvolutionFoodSeconds==food && !p.Feed(),"cocoon cannot eat or prematurely bypass its remaining duration");
        var cocoon=SaveStore.Snapshot(p);check(cocoon.CocoonSeconds==9 && !cocoon.CanAct,"cocoon state survives a canonical snapshot");
        check(!p.AdvanceLife(8) && p.AdvanceLife(1) && p.Form=="stone" && p.LifeStage=="Adult","exact cocoon duration leads to the trained Power form");
        check(p.AdultSeconds==0 && p.SecondEvolutionProgress==0 && !p.Evolve(),"first adult clock starts at zero and first evolution cannot repeat");
        check(p.Stat("Power").Points==points && p.Stat("Power").Level==level && p.Stat("Power").Grade==Math.Min(5,grade+1),"existing one-time grade promotion retains points and levels");
        check(allStats.All(k=>p.Stat(k.Key).Level==k.Value.Level && p.Stat(k.Key).Points==k.Value.Points && p.Stat(k.Key).Progress==k.Value.Progress && p.Stat(k.Key).Grade==(k.Key=="Power" ? Math.Min(5,k.Value.Grade+1) : k.Value.Grade)),"all seven statistics retain levels, points and progress except the established grade promotion");
        check(Identity()==identity,"name, personality, memory, preferences, habits, relationships, fixed favorites and prizes survive evolution");
        check(!p.AdvanceLife(PetState.SecondEvolutionSeconds-1) && p.SecondEvolutionProgress<1 && p.AdvanceLife(1) && p.LifeStage=="Second evolution","second evolution crosses its existing threshold once without a new cocoon");
        check(!p.AdvanceLife(1) && !p.InCocoon && p.SecondEvolutionProgress>=1,"subsequent adult ticks do not repeat the second threshold");
        p.AgeSeconds=PetState.SecondsPerTamagochiYear*20d+123;
        check(p.AgeYears==20 && p.CanAct && p.Form=="stone","large age has no death, deletion or reincarnation path");
        string dir=Path.Combine(Path.GetTempPath(),"MoriLifeCycle-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            foreach(string stage in new[]{"Egg","Child","Cocoon","Adult","Second evolution"})
            {
                var state=PetState.NewEgg();state.GardenEggs.Clear();
                if(stage!="Egg")state.Hatch();
                if(stage is "Cocoon" or "Adult" or "Second evolution")state.AdvanceLife(PetState.FirstEvolutionSeconds);
                if(stage is "Adult" or "Second evolution")state.AdvanceLife(9);
                if(stage=="Second evolution")state.AdvanceLife(PetState.SecondEvolutionSeconds);
                state.AgeSeconds=state.IsEgg ? 0 : 12000;
                string path=Path.Combine(dir,stage.Replace(' ','-')+".json");SaveStore.Save(path,state);var loaded=SaveStore.Load(path,out _);
                check(loaded.LifeStage==stage && loaded.AgeSeconds==state.AgeSeconds && loaded.SecondEvolutionProgress==state.SecondEvolutionProgress && JsonSerializer.Serialize(loaded.Statistics)==JsonSerializer.Serialize(state.Statistics),"save/load preserves "+stage+" and its existing statistics");
            }
        }
        finally{Directory.Delete(dir,true);}
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --bath-check: the player wades into the river; who comes in, who paddles, who watches, who worries.
// --bath-review (graphical) also takes pictures.
public partial class GardenGame
{
    private bool bathCheckStarted;
    private void RunBathCheck(){if(bathCheckStarted)return;bathCheckStarted=true;CheckBathing();}
    private async void CheckBathing()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool review=OS.GetCmdlineUserArgs().Contains("--bath-review") && DisplayServer.GetName()!="headless";
            int checks=0;const float dt=1f/60;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("BATH: "+text);}
            // Who would do what: many characters, with and without swimming.
            var tally=new Dictionary<string,int>();
            for(int i=0;i<240;i++)
            {
                var r=new Random(i);int T()=>r.Next(-90,91);
                var state=new PetState{Personality=new(){Energetic=T(),Carefree=T(),Kindness=T(),Solitude=T(),Curious=T()},Aggressiveness=T(),Swim=i%3==0 ? 0 : r.Next(120,900),Bond=r.Next(0,100),Energy=80};
                string choice=ExpeditionCompanion.ChooseBath("bath-"+i,state,"").ToString();tally[choice]=tally.GetValueOrDefault(choice)+1;
                if(state.Swim==0 && choice=="Join")throw new Exception("A Pet that cannot swim jumped in");
            }
            Check(tally.Count==5 && tally.Values.All(v=>v>=8),"Characters differ at the water: "+string.Join(", ",tally.OrderByDescending(p=>p.Value).Select(p=>p.Key+" "+p.Value)));

            pet.GardenEggs.Clear();
            string Fits(string what,Action<PetState> make){for(int i=0;i<400;i++){var s=new PetState{Bond=70,Energy=90};make(s);if(ExpeditionCompanion.ChooseBath(what+i,s,"").ToString()==what)return what+i;}throw new Exception("Nobody would "+what);}
            void Swimmer(PetState s){s.Personality=new(){Energetic=70,Carefree=40};s.Swim=500;}
            void Timid(PetState s){s.Personality=new(){Energetic=-90,Kindness=40};s.Aggressiveness=-60;s.Swim=0;}
            void Curious(PetState s){s.Personality=new(){Curious=80};s.Swim=0;}
            foreach(var (name,color,what,make) in new (string,string,string,Action<PetState>)[]{("Reed","Blue","Join",Swimmer),("Fern","Yellow","Worry",Timid),("Pip","Pink","Paddle",Curious)})
            {
                var state=new PetState{Name=name};make(state);pet.GardenEggs.Add(new(){Id=Fits(what,make),Hatched=true,Color=color,Tamagochi=state});
            }
            foreach(var p in pet.GardenEggs.Select(e=>e.Tamagochi!)){p.Run=400;p.Fly=0;p.Power=0;p.Bond=70;p.Energy=p.Fullness=90;p.Joy=60;p.Fun=60;}
            pet.Expedition.LastTeamIds=pet.GardenEggs.Select(e=>e.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(12);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;team.Discoveries.AutoScan=false;team.Plays=false;
            Check(team.Members.Count==3 && team.Members.All(m=>m.Pet.Id!="main"),"Three residents came along");
            // A place in the river a few metres from a bank, away from the bridge and the stones.
            Vector3 deep=default,bank=default;
            for(float z=-20;z<24 && deep==default;z+=1f)for(float x=24;x<60;x+=.5f)
            {
                var xz=new Vector2(x,z);if(nav.Water.Depth(xz)<.3f || nav.Crossings.Any(c=>ExpeditionCompanion.Flat(new(x,0,z),c.West.Lerp(c.East,.5f))<9))continue;
                var side=nav.Nearest(new(x,0,z));if(ExpeditionCompanion.Flat(side,new(x,0,z))>2.6f || !nav.Safe(side))continue;
                deep=new(x,nav.Water.LevelAt(xz)-.3f,z);bank=side;break;
            }
            Check(deep!=default,$"The hero stands in the river at {deep}");
            var away=(bank-deep) with{Y=0};var start=nav.Nearest(bank+away.Normalized()*3);
            for(int i=0;i<3;i++){var m=team.Members[i];m.ResetWaterTravel();m.Body.Position=nav.Nearest(start+new Vector3(0,0,-1.4f+1.4f*i));m.Body.ResetPhysicsInterpolation();}
            Vector3 hero=start;player.Position=hero;team.Command("Follow",hero);
            async System.Threading.Tasks.Task Run(int frames,Func<bool>? until=null)
            {
                for(int i=0;i<frames && until?.Invoke()!=true;i++)
                {
                    team.Step(dt,hero,camera);
                    if(i%240==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
            }
            string Now()=>string.Join(" | ",team.Members.Select(m=>$"{m.Pet.State.Name} {m.LastBath} {m.BathDebug} {m.Intent} {m.WaterDebug} {m.Body.Position}"));
            await Run(60);hero=deep;player.Position=hero;var by=team.Members.ToDictionary(m=>m.Pet.State.Name);
            await Run(60*30,()=>team.Members.All(m=>m.AtTheWater && !m.BathDebug.StartsWith("Approach") && !m.BathDebug.StartsWith("Think")));
            Check(by["Reed"].LastBath==ExpeditionCompanion.BathChoice.Join && by["Fern"].LastBath==ExpeditionCompanion.BathChoice.Worry && by["Pip"].LastBath==ExpeditionCompanion.BathChoice.Paddle,"Each decides for itself: "+Now());
            await Run(60*9);
            float Depth(ExpeditionCompanion m)=>nav.Water.Depth(new(m.Body.Position.X,m.Body.Position.Z));
            Check(Depth(by["Reed"])>.12f && ExpeditionCompanion.Flat(by["Reed"].Body.Position,hero)<2.6f,$"The swimmer is in the water beside the hero ({ExpeditionCompanion.Flat(by["Reed"].Body.Position,hero):0.0} m)");
            Check(Depth(by["Fern"])<.02f,"The timid one stays on the bank");Check(Depth(by["Pip"]) is >.015f and <.14f,$"The curious one only wets its feet ({Depth(by["Pip"]):0.00} m)");
            if(review)
            {
                teamUi.Visible=false;foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
                var seen=away.Normalized();var across=seen.Cross(Vector3.Up);
                for(int shot=0;shot<6;shot++)
                {
                    await Run(100);camera.GlobalPosition=deep+across*3.4f+seen*2.2f+Vector3.Up*2.3f;camera.LookAt(deep+seen*1.1f+Vector3.Up*.25f);
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,$"bath-{shot}.jpg"),.92f);
                }
            }
            hero=start;player.Position=hero;await Run(60*40,()=>team.Members.All(m=>!m.AtTheWater));
            await Run(60*3);
            Check(team.Members.All(m=>!m.Bathing && Depth(m)<.03f),"When the hero comes out, everybody is on dry land again: "+string.Join(" ",team.Members.Select(m=>Depth(m).ToString("0.00")))+" "+Now());
            Check(team.Members.All(m=>m.Pet.State.History.Events.Any(e=>e.Source=="bath")),"They remember the river: "+string.Join(" ",team.Members.Select(m=>m.Pet.State.History.Events.First(e=>e.Source=="bath").Description)));
            // Over to the other bank through the water: the swimmer comes along with the hero.
            hero=deep;player.Position=hero;by["Reed"].Pet.State.Energy=95;foreach(var m in team.Members){m.ResetWaterTravel();m.Body.Position=nav.Nearest(start);}team.Command("Follow",hero);
            await Run(60*20,()=>by["Reed"].Bathing);var far=deep;float step=away.X>0 ? -1 : 1;for(int i=0;i<400 && nav.Water.Depth(new(far.X,far.Z))>.01f;i++)far.X+=step*.1f;far=nav.Nearest(far+Vector3.Right*step*.8f);
            for(int i=0;i<240;i++){hero=deep.Lerp(far,i/240f);team.Step(dt,hero,camera);}hero=far;player.Position=hero;await Run(60*40,()=>!by["Reed"].AtTheWater);
            Check(Depth(by["Reed"])<.03f && (by["Reed"].Body.Position.X-deep.X)*step>0,$"The swimmer gets out on the hero's side of the river (hero {hero}, from {start}): "+Now());
            GD.Print($"BATH_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("BATH_CHECK_FAILED: "+error);GD.Print("BATH_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}

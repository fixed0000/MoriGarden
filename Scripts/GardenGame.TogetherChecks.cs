using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// `--together-check`: every game of the circle with three to six real Pets of the garden; with `--together-pictures` a strip of each.
public partial class GardenGame
{
    private bool togetherCheckStarted;
    private void RunTogetherCheck(){if(togetherCheckStarted)return;togetherCheckStarted=true;CheckTogether();}
    private async void CheckTogether()
    {
        try
        {
            SetPhysicsProcess(false);Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);bool pictures=OS.GetCmdlineUserArgs().Contains("--together-pictures");
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("TOGETHER: "+text);}
            void Live(double seconds){for(double s=0;s<seconds;s+=4)together.Present(pet.GardenSeconds+=4);}
            SetupStadiumDemo();stadium?.Leave();foreach(var (name,color) in new[]{("Lulu","Pink"),("Bibi","Yellow"),("Momo","Blue"),("Kiki","White")})pet.GardenEggs.Add(new(){Id="ring-"+name.ToLowerInvariant(),Color=color,Hatched=true,X=20,Z=16,Tamagochi=new(){Name=name,Run=200,Swim=200,Power=200,Stamina=200,Energy=100}});petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);double clock=40000;
            async Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            await Frames(3);var pets=BallParticipants().Where(c=>c.Pet.Stage!=PetState.Egg).ToArray();Check(pets.Length>=6,$"{pets.Length} Pets are there");
            string folder=ProjectSettings.GlobalizePath("res://artifacts/together/");Directory.CreateDirectory(folder);var home=new Vector3(20.5f,0,14);
            void Set(int count)
            {
                pet.GardenSeconds=clock+=900;
                for(int i=0;i<pets.Length;i++)
                {
                    var c=pets[i];c.Actor.Position=i<count ? home+new Vector3(1.5f*Mathf.Sin(i*2.1f+.3f),0,1.5f*Mathf.Cos(i*2.1f+.3f)) : new(33+i%4,0,24+i);c.Pet.Energy=80;c.Pet.Fullness=80;c.Pet.Fun=50;c.Pet.SocialNeed=60;c.Pet.Joy=70;(c.Pet.Personality??=new()).Solitude=0;
                    ImportedTamagochi.StandForAction(c.Art);ImportedTamagochi.MovePose(c.Art,0,false,false,false,false,false,false);AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");
                    for(int j=0;j<i;j++){var link=pet.SocialLink(c.Id,pets[j].Id,true)!;link.Met=link.Introduced=true;link.SetScoreFrom(c.Id,40);link.SetScoreFrom(pets[j].Id,40);}
                }
            }
            bool Begin(int count)=>together.TryStart(pet,pets[0],pets.Skip(1).ToArray(),c=>LayerOf(c.Actor)?.Motion,false,false);
            TamagochiTogether.Trace=true;int[] sizes={5,4,6,3,5};player.Position=new(40,0,30);
            foreach(var kind in Enum.GetValues<TogetherKind>())
            {
                int count=sizes[(int)kind];Set(count);together.Asked=kind;await Frames(2);Check(Begin(count) && together.Kind==kind && together.Guests.Count==count,$"{kind}: {together.Guests.Count} of {count} come");
                int done=together.Completed;bool tuned=false;float worst=0,near=9,jump=0,far=0,touch=0;int shot=0;string where="",paws="";Vector3[] was=together.Guests.Select(g=>g.Actor.Position).ToArray();float whole=TamagochiTogetherPlan.Seconds(kind,count),gathered=0;var before=pets.Take(count).Select(c=>(c.Pet.SocialNeed,c.Pet.Fun)).ToArray();
                for(int f=0;f<3600 && together.Active;f++)
                {
                    pet.GardenSeconds+=1/60.0;together.Advance(1/60f,pet,_=>true);if(f%3==0)await Frames(1);if(!together.Active)break;var here=together.Guests;ResolveTamagochiContacts();
                    for(int i=0;i<count;i++){if(was[i].DistanceTo(here[i].Actor.Position) is var hop && hop>jump && together.Phase!="Gathering"){jump=hop;where=$"{here[i].Id} {together.Phase} {f} {was[i]} -> {here[i].Actor.Position}";}was[i]=here[i].Actor.Position;}
                    if(together.Phase=="Gathering"){gathered+=1/60f;continue;}float t=together.Seconds;tuned|=together.Tuneful;
                    for(int i=0;i<count;i++)
                    {
                        for(int j=0;j<i;j++)near=Mathf.Min(near,here[i].Actor.Position.DistanceTo(here[j].Actor.Position));far=Mathf.Max(far,here[i].Actor.Position.DistanceTo(together.Middle));
                        foreach(var paw in new[]{"PaddleL","PaddleR"})if(here[i].Art.FindChild(paw,true,false) is Node3D limb)worst=Mathf.Max(worst,((ImportedTamagochi)here[i].Art).PaddleShift(limb));
                        if(t>1.5f && t<whole-1.5f && (kind==TogetherKind.RingDance || kind==TogetherKind.Train && i>0))foreach(var reach in ((ImportedTamagochi)here[i].Art).LastReach.Values)if(reach.Weight>.95f)if(reach.Gap>touch){touch=reach.Gap;paws=$"{here[i].Id} {t:0.0} s, arm {reach.Length:0.000}";}
                    }
                    if(pictures && shot<4 && t>=(kind==TogetherKind.WaveRound ? new[]{1.4f,2.4f,5.9f,7.9f}[shot] : whole*(.16f+.24f*shot)))
                    {
                        camera.Fov=kind==TogetherKind.Train ? 34 : 27;camera.GlobalPosition=together.Middle+new Vector3(-.6f,kind==TogetherKind.SkyGazing ? 2.3f : 1.45f,kind==TogetherKind.Train ? -3.1f : -2.1f);camera.LookAt(together.Middle+Vector3.Up*.12f);gardenHudRoot.Visible=false;fpsLabel?.Hide();
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(folder+$"{(int)kind}-{kind}-{shot++}.png");
                    }
                }
                Check(together.Completed==done+1,$"{kind}: finished ({together.LastEnd}), {gathered:0.0} s to come together");Check(near>.28f,$"{kind}: nobody stands in another ({near:0.00} m)");
                Check(jump<.05f && worst<=ImportedTamagochi.ArmGive+.01f,$"{kind}: nothing jumps ({jump:0.000} m a frame, {where}), every arm stays in its shoulder ({worst:0.00})");
                Check(tuned==(kind is TogetherKind.RingDance or TogetherKind.Train) && !together.Tuneful,$"{kind}: {(tuned ? "its own tune, and silence afterwards" : "no tune")}");
                if(touch>0)Check(touch<.05f,$"{kind}: paws reach ({touch:0.000} m, {paws})");
                for(int i=0;i<count;i++){foreach(var c in pets)((ImportedTamagochi)c.Art).LastReach.Clear();Check(pets[i].Pet.SocialNeed<before[i].SocialNeed && pets[i].Pet.Fun>before[i].Fun && pet.SocialLink(pets[0].Id,pets[Math.Max(1,i)].Id,false)!.ScoreFrom(pets[0].Id)>=40,$"{kind}: {pets[i].Id} had fun and company");}
                Live(200);Check(!together.Due(pet.GardenSeconds),$"{kind}: then a pause");Live(44);Check(together.Due(pet.GardenSeconds),$"{kind}: and later there may be another");
            }
            Check(pet.SocialLink(pets[0].Id,pets[1].Id,false)!.ScoreFrom(pets[0].Id)==41,"one point fonder of each other, once");
            // Whoever is taken out ends the circle, and all are free again.
            Set(4);together.Asked=TogetherKind.RingDance;await Frames(2);Check(Begin(4),"a circle to be disturbed");for(int f=0;f<900 && together.Seconds<3;f++){pet.GardenSeconds+=1/60.0;together.Advance(1/60f,pet,_=>true);if(f%3==0)await Frames(1);}
            CancelSharedFor(pets[2].Actor,"Picked up");Check(!together.Active && pets.Take(4).All(c=>SharedSessions.For(c.Id)==null && !GardenSocialUses(c.Actor)),"one is taken away: the circle ends, nobody stays tied ("+together.LastEnd+")");
            // Too few, too tired, cross with each other.
            Set(2);Check(!Begin(2),"two are too few");Set(3);pets[1].Pet.Energy=20;Check(!Begin(3),"who is tired does not come");Set(3);pet.SocialLink(pets[1].Id,pets[2].Id,false)!.SetScoreFrom(pets[1].Id,-20);Check(!Begin(3),"two who are cross do not stand in one circle");
            Set(4);foreach(var c in pets)c.Actor.Position=GardenArt.Pond+new Vector3(c.Actor.GetIndex()%3,.1f,0);Check(!Begin(4),"not in the pond");
            // By themselves: the ordinary choice of company starts a circle once the first quiet minute is over.
            Set(5);together.Asked=null;await Frames(2);bool own=false;pet.GardenSeconds=clock+=2000;together.Present(pet.GardenSeconds);Check(!together.Due(pet.GardenSeconds),"time that passed without them does not count");Live(104);Check(together.Due(pet.GardenSeconds),"after a quiet while a circle may come");for(int i=0;i<60 && !own;i++){own=StartSocialActivity(pets[0].Actor) && together.Active;if(!own)CancelSharedSessions("again");Live(30);}clock=pet.GardenSeconds;
            Check(own,$"they begin it by themselves: {together.Kind} with {together.Guests.Count}");together.Cancel();
            GD.Print($"TOGETHER_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("TOGETHER_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}

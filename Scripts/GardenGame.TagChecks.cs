using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool tagCheckStarted;
    private void RunTagCheck(){if(tagCheckStarted)return;tagCheckStarted=true;CheckTagScene();}
    private async void CheckTagScene()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_TAG_INPUT");if(!File.Exists(input))throw new Exception("Explicit safe MORI_TAG_INPUT required");
            TamagochiIntroductions.Candidate[] actors=Array.Empty<TamagochiIntroductions.Candidate>();double clock=40000;int checks=0;
            bool review=OS.GetCmdlineUserArgs().Contains("--tag-review");
            GetWindow().Title="MoriGarden — Isolated tag check";

            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("TAG: "+description);}
            async Task Fixture()
            {
                tag.Cancel();companionWalk.Cancel();casualSocial.Cancel();introductions.Cancel();musicGroup.Cancel();ballGame.Cancel();
                pet=SaveStore.Load(input,out _);clock+=400;pet.GardenSeconds=clock;
                foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))
                {p.Fullness=p.Energy=85;p.Fun=25;p.Joy=90;p.Run=1400;p.SocialNeed=90;p.CourtshipReadiness=0;p.BloomRemaining=0;}
                mainActivity=null;carrying=false;callTime=0;sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                friend.Visible=true;friend.Position=new(20,0,14);friend.Rotation=new(0,Mathf.Pi/2,0);tamagochiMotion.Reset();player.Position=new(40,0,30);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                actors=BallParticipants().OrderBy(c=>c.Id=="main" ? "" : c.Id,StringComparer.Ordinal).ToArray();
                for(int i=1;i<actors.Length;i++){actors[i].Actor.Position=i==1 ? new(20,0,15.3f) : new(35+i*3,0,20);actors[i].Actor.Rotation=friend.Rotation;}
                foreach(var c in actors){AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
                for(int i=0;i<actors.Length;i++)for(int j=i+1;j<actors.Length;j++)
                {var l=pet.SocialLink(actors[i].Id,actors[j].Id,true)!;l.Met=l.Introduced=true;l.SetScoreFrom(actors[i].Id,65);l.SetScoreFrom(actors[j].Id,65);}
                GD.Seed(1802);camera.GlobalPosition=new(22,4,20);camera.LookAt(new Vector3(22,.2f,14));
            }
            await Fixture();
            var a=actors[0];var b=actors[1];
            bool Start(int i,int j)=>tag.Start(pet,actors[i],actors[j],Motion(actors[i]),Motion(actors[j]),(_,_)=>{});
            TamagochiMotion Motion(TamagochiIntroductions.Candidate c)=>LayerOf(c.Actor)!.Motion;
            const float dt=1f/60;
            void Step()
            {
                pet.GardenSeconds+=dt;tag.Advance(dt,pet,c=>{
                    bool ok=CasualReady(c,continuing:true);
                    if(!ok)GD.Print($"TAG_BLOCKED {c.Actor.Position} ready={LayerOf(c.Actor)!.SocialReady(true)} floor={CanSocializeHere(c.Actor)} pause={ImportedTamagochi.Pausing(c.Art)} air={Motion(c).Airborne}");
                    return ok;
                });ResolveTamagochiContacts();
            }
            b.Pet.Energy=10;
            Check(!InviteTag(a,b) && !tag.Active,"Tired partner refuses");
            b.Pet.Energy=85;
            actors[2].Actor.Position=new(16,0,14);actors[3].Actor.Position=new(16,0,15.3f);
            Check(Start(0,1) && !Start(1,2) && Start(2,3),"Two pairs, no duplicate seats");
            Step();player.Position=friend.Position+Vector3.Back*.6f;Interact();
            Check(carrying && !tag.Uses(a.Actor) && !tag.Uses(b.Actor) && tag.Uses(actors[2].Actor),"Pickup releases only the interrupted pair");
            tag.Cancel();
            await Fixture();a=actors[0];b=actors[1];
            a.Pet.Run=3000;b.Pet.Run=400;
            Check(Start(0,1),"Start pursuit");
            Check(TamagochiWalkingPace.Evaluate(a.Pet.Run,a.Pet.RunAbility,true)>TamagochiWalkingPace.Evaluate(b.Pet.Run,b.Pet.RunAbility,true),"Different running abilities");
            var start=a.Actor.Position;float distance=0;
            for(int f=0;f<1800 && tag.Active;f++)
            {
                Step();distance+=a.Actor.Position.DistanceTo(start);start=a.Actor.Position;
                if(f%120==0)GD.Print($"TAG_FRAME {f} {tag.Describe(a.Id)} {start} {b.Actor.Position}");
                if(review && f<660 && f%3==0)
                {
                    var mid=(a.Actor.Position+b.Actor.Position)*.5f;
                    var offset=new Vector3(1.3f,1.5f,2.2f)*Mathf.Max(1,a.Actor.Position.DistanceTo(b.Actor.Position)*.57f);
                    camera.GlobalPosition=mid+offset;camera.LookAt(mid+Vector3.Up*.25f);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var image=GetViewport().GetTexture().GetImage();
                    if(image.SavePng(Path.Combine(directory,$"tag-{f/3:D4}.png"))!=Error.Ok)throw new IOException("Tag capture failed");
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                }
            }
            GD.Print("TAG_END "+tag.Describe(a.Id));
            Check(distance>2 && tag.Touches>0 && !tag.Active,"Travel and role swap");
            Check(tag.Completed==1 && a.Pet.Fun>25 && a.Pet.Energy<85 && pet.SocialLink(a.Id,b.Id,false)!.ScoreFrom(a.Id)>65,"Completion and shared effects");
            Check(!Start(0,1),"Cooldown");
            int score=pet.SocialLink(a.Id,b.Id,false)!.ScoreFrom(a.Id);
            Step();tag.Cancel();
            Check(score==pet.SocialLink(a.Id,b.Id,false)!.ScoreFrom(a.Id) && tag.Completed==1,"No duplicate relationship reward");
            int prior=tag.Starts;
            for(int seed=2;seed<12 && tag.Starts==prior;seed++)
            {
                await Fixture();actors[2].Actor.Position=new(20,0,16.7f);actors[3].Actor.Position=new(21.3f,0,16.7f);
                foreach(var c in actors)
                {
                    c.Pet.Fun=71;c.Pet.SocialNeed=98;
                    c.Pet.SocialSelection=new(new Random(seed+Array.IndexOf(actors,c)));
                }
                for(int f=0;f<160 && tag.Starts==prior;f++)
                {
                    pet.GardenSeconds+=.05;_PhysicsProcess(.05);
                    if(f%60==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                GD.Print($"TAG_AUTO {seed} {socialStartAttempts} {string.Join(",",actors.Select(c=>c.Pet.SocialSelection.LastInteraction))}");
            }
            Check(tag.Starts>prior,"Autonomous invitation accepted");
            for(int frame=0;frame<40;frame++){pet.GardenSeconds+=dt;_PhysicsProcess(dt);}
            Check(tag.Active,"Autonomous pair retains shared control");
            SwitchZone(GardenZone.CoastalCove,restoring:true);
            Check(!tag.Active,"Scene exit");
            GD.Print($"TAG_GAME_OK {checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("TAG_GAME_FAILED: "+e);GetTree().Quit(1);}
    }
}

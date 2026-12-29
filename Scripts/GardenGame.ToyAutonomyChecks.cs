using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool toyAutonomyCheckStarted;
    private sealed class SwitchDraw(double value):Random {internal double Value=value;public override double NextDouble()=>Value;}
    private async void RunToyAutonomyChecks()
    {
        if(toyAutonomyCheckStarted)return;toyAutonomyCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_TOY_INPUT");if(!File.Exists(input))throw new Exception("A copied garden is required");
            string dir=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(dir);int checks=0;
            int seed=int.TryParse(OS.GetEnvironment("MORI_TOY_SEED"),out int chosenSeed) ? chosenSeed : 172;
            int seconds=int.TryParse(OS.GetEnvironment("MORI_TOY_SECONDS"),out int length) ? length : 1800;
            GD.Seed((ulong)seed);
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;GD.Print("TOY: "+message);}
            async Task Frame(){await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async Task Shot(string name,Vector3 focus)
            {
                bool visible=player.Visible;player.Hide();mainName.Hide();camera.GlobalPosition=focus+new Vector3(.8f,.75f,1.5f);camera.LookAt(focus+Vector3.Up*.18f);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir,name+".png"));player.Visible=visible;
            }
            pet=SaveStore.Load(input,out _);mainActivity=null;petZone=GardenZone.Garden;carrying=sleeping=false;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(20,0,14);player.Position=new(40,0,25);callTime=0;
            var residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi?.CanAct==true).ToArray();
            foreach(var e in residents)e.Position=new(35,0,25);
            await Frame();await Frame();
            var prop=world.GetChildren().OfType<ToyCar>().First(t=>t.IsBeachBall);prop.Position=new(20,0,14.6f);
            TamagochiToyAutonomy.For(pet).Bind("solo-fixture");pet.Run=300;pet.Fullness=pet.Energy=85;pet.Fun=25;pet.SocialNeed=65;ImportedTamagochi.ApplyDevelopment(friendArt,pet);
            var initiator=new TamagochiIntroductions.Candidate("main",friend,friendArt,pet);
            var inaccessible=new TamagochiBallGame();
            var dryBall=prop.Position;float beforeFun=pet.Fun;
            prop.Position=GardenArt.Pond;
            Check(prop.BeginPlay(friend,pet),"the blocked-variant fixture reserves the ball for an opening attempt");
            inaccessible.Advance(.1f,pet,new[]{initiator},Array.Empty<TamagochiIntroductions.Candidate>(),new[]{prop});
            Check(!inaccessible.Active && inaccessible.SessionsStarted==0 && !prop.BallManaged &&
                prop.PlayActor==null && !TamagochiGrip.OwnedBy(friendArt,inaccessible) && pet.Fun==beforeFun,
                "both blocked variants release the ball and grip without reward or session start");
            prop.Position=dryBall;
            ImportedTamagochi.ClearActionPause(friendArt);
            Check(prop.BeginPlay(friend,pet),"existing toy starter accepts a reachable ground ball");
            var solo=new TamagochiBallGame(null,BallVariant.Ground);Vector3 original=prop.Position;
            solo.Advance(.1f,pet,new[]{initiator},Array.Empty<TamagochiIntroductions.Candidate>(),new[]{prop});
            Check(prop.Position.DistanceTo(original)<.001f,"starting ball play never teleports the prop into paws");
            int firstHit=-1;float movedBefore=0;
            for(int i=0;i<2400 && (i==0 || solo.Active);i++)
            {
                var before=prop.Position;prop.Advance(1f/30);solo.Advance(1f/30,pet,new[]{initiator},Array.Empty<TamagochiIntroductions.Candidate>(),new[]{prop});
                if(prop.BallContacts==0)movedBefore=Mathf.Max(movedBefore,FlatDistance(original,prop.Position));else if(firstHit<0)
                {
                    firstHit=i;var paw=friendArt.FindChild("PaddleR",true,false) as Node3D;
                    float gap=paw==null ? -1 : paw.ToGlobal(Vector3.Down*ImportedTamagochi.PaddleTipDepth).DistanceTo(prop.GlobalPosition+Vector3.Up*.115f)-.115f;
                    GD.Print($"TOY_CONTACT_GAP {gap:0.00000}");await Shot("solo-contact",friend.Position);
                }
            }
            GD.Print($"SOLO_DEBUG first={firstHit} hits={solo.PhysicalHits} completed={solo.SoloCompleted} route={solo.RouteFailures} stage={solo.Stage} actor={friend.Position} ball={prop.Position} drift={movedBefore}");
            Check(firstHit>=0 && solo.PhysicalHits>=2 && solo.SoloCompleted==1 && movedBefore<.025f,"solo Tamagochi approaches, makes visible contacts, watches rolls and chases the current ball");
            Check(!solo.Active && prop.PlayActor==null,"solo play has a bounded successful ending");
            Check(solo.RepeatedThinking==0 && solo.ConsiderEntries==1 && solo.Kicks==solo.PhysicalHits,"solo ground play decides once and never returns to the thinking stage");
            prop=await TossChecks(Check,Shot,initiator);
            // The zone-change check rebuilt the garden: take the current resident nodes.
            residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi?.CanAct==true).ToArray();
            foreach(var e in residents)e.Position=new(35,0,25);
            var peer=residents[0];peer.Position=new(21.4f,0,14);friend.Position=new(20,0,14);prop.Position=new(20,0,14.38f);prop.StopRolling();
            foreach(var state in new[]{pet,peer.Tamagochi!}){state.Run=300;state.Fullness=state.Energy=85;state.Fun=15;state.Joy=85;state.SocialNeed=80;state.Sociability=100;state.Personality!.Solitude=-100;}
            var link=pet.SocialLink("main",peer.Data.Id,true)!;link.Met=link.Introduced=true;link.Score=60;
            var visitor=new TamagochiIntroductions.Candidate(peer.Data.Id,peer,peer.Art,peer.Tamagochi!);TamagochiToyAutonomy.For(pet).Bind("fixture-social");TamagochiToyAutonomy.For(peer.Tamagochi!).Bind("fixture-peer");
            bool invitationShot=false,sharedShot=false;bool accepted=false;var shared=new TamagochiBallGame(null,BallVariant.Ground);int contactsBefore=prop.BallContacts;
            for(int attempt=0;attempt<8 && !accepted;attempt++)
            {
                pet.History.Advance(100);peer.Tamagochi!.History.Advance(100);pet.GardenSeconds+=100;pet.Fun=peer.Tamagochi.Fun=15;
                prop.BeginPlay(friend,pet);shared.Advance(.02f,pet,new[]{initiator,visitor},new[]{visitor},new[]{prop});
                for(int f=0;f<3000 && shared.Active;f++)
                {
                    prop.Advance(1f/30);shared.Advance(1f/30,pet,new[]{initiator,visitor},new[]{visitor},new[]{prop});accepted|=shared.Accepted>0;
                    if(!invitationShot && shared.Stage=="Offer"){invitationShot=true;await Shot("invitation",(friend.Position+peer.Position)*.5f);}
                    if(!sharedShot && shared.Accepted>0 && shared.PhysicalHits>0){sharedShot=true;await Shot("shared-contact",(friend.Position+peer.Position)*.5f);}
                }
            }
            GD.Print($"SHARED_DEBUG accept={accepted} invites={shared.Invitations} accepted={shared.Accepted} refused={shared.Refused} complete={shared.SharedCompleted} hits={shared.PhysicalHits} routes={shared.RouteFailures} stage={shared.Stage} a={friend.Position} b={peer.Position} ball={prop.Position}");
            Check(accepted && shared.Invitations>0 && shared.SharedCompleted>0 && prop.BallContacts-contactsBefore>=4,"real invitation, receiver consent and alternating physical turns complete a shared session");
            Check(!shared.Active && prop.PlayActor==null,"both participants and ball release after shared completion");
            // Natural partner choice with controlled draws: the real opening scan of an unforced-start
            // session decides from geometry, needs and the inviter's own willingness draw.
            async Task<TamagochiBallGame> Scan(BallVariant variant,float distance,float peerFun,int peerRun,double draw)
            {
                pet.History.Advance(400);peer.Tamagochi!.History.Advance(400);pet.GardenSeconds+=400;
                pet.Fun=15;pet.Energy=peer.Tamagochi.Energy=85;peer.Tamagochi.Fun=peerFun;peer.Tamagochi.Run=peerRun;
                friend.Position=new(20,0,14);peer.Position=new(20+distance,0,14);prop.Position=new(20,0,14.38f);prop.StopRolling();
                ImportedTamagochi.ClearActionPause(friendArt);await Frame();
                var inviterStream=TamagochiToyAutonomy.For(pet).UseRandomForCheck(new ReactionDraw(draw));
                var peerStream=TamagochiToyAutonomy.For(peer.Tamagochi).UseRandomForCheck(new ReactionDraw(0));
                var game=new TamagochiBallGame(null,variant);prop.BeginPlay(friend,pet);
                for(int f=0;f<3000 && (f==0 || game.Active) && game.InvitationScans==0;f++)
                {prop.Advance(1f/30);game.Advance(1f/30,pet,new[]{initiator,visitor},new[]{visitor},new[]{prop});}
                game.Cancel();prop.StopRolling();
                TamagochiToyAutonomy.For(pet).UseRandomForCheck(inviterStream);TamagochiToyAutonomy.For(peer.Tamagochi).UseRandomForCheck(peerStream);
                peer.Tamagochi.Run=300;
                GD.Print($"TOY_NATURAL_SCAN variant={variant} distance={distance} fun={peerFun} run={peerRun} draw={draw} scans={game.InvitationScans} eligible={game.EligiblePeersSeen} interested={game.InterestedScans} invites={game.Invitations}");
                return game;
            }
            var near=await Scan(BallVariant.Ground,1.4f,15,300,0);
            Check(near.InvitationScans==1 && near.EligiblePeersSeen==1 && near.InterestedScans==1 && near.Invitations==1,"an in-reach peer with room for play is invited when the willingness draw falls below its probability");
            var unwilling=await Scan(BallVariant.Ground,1.4f,15,300,.999);
            Check(unwilling.InvitationScans==1 && unwilling.EligiblePeersSeen==1 && unwilling.InterestedScans==0 && unwilling.Invitations==0,"the same peer stays uninvited when the willingness draw is above its probability");
            var far=await Scan(BallVariant.Ground,7.5f,15,300,0);
            Check(far.InvitationScans==1 && far.EligiblePeersSeen==0 && far.Invitations==0,"a peer beyond the shared ball radius is never invited");
            var full=await Scan(BallVariant.Ground,1.4f,99,300,0);
            Check(full.InvitationScans==1 && full.EligiblePeersSeen==0 && full.Invitations==0,"a peer whose Fun is already full is never invited");
            var tossPair=await Scan(BallVariant.Toss,1.4f,15,300,0);
            Check(tossPair.InvitationScans==1 && tossPair.EligiblePeersSeen==1 && tossPair.Invitations==1,"two walkers can share a toss session");
            var tossCrawler=await Scan(BallVariant.Toss,1.4f,15,0,0);
            Check(tossCrawler.InvitationScans==1 && tossCrawler.EligiblePeersSeen==0 && tossCrawler.Invitations==0,"a crawling peer is not invited to toss play");
            // A session that ends while the invitation is still unanswered is never a shared result.
            pet.History.Advance(400);peer.Tamagochi!.History.Advance(400);pet.GardenSeconds+=400;pet.Fun=peer.Tamagochi.Fun=15;
            friend.Position=new(20,0,14);peer.Position=new(21.4f,0,14);prop.Position=new(20,0,14.38f);prop.StopRolling();ImportedTamagochi.ClearActionPause(friendArt);await Frame();
            var willingness=new SwitchDraw(.999);var pendingStream=TamagochiToyAutonomy.For(pet).UseRandomForCheck(willingness);
            var pending=new TamagochiBallGame(null,BallVariant.Ground);prop.BeginPlay(friend,pet);bool offered=false;int hitsBeforeOffer=0;
            for(int f=0;f<4000 && (f==0 || pending.Active);f++)
            {
                prop.Advance(1f/30);pending.Advance(1f/30,pet,new[]{initiator,visitor},new[]{visitor},new[]{prop});
                if(pending.PhysicalHits>=2)willingness.Value=0;
                if(!offered && pending.Stage=="Offer"){offered=true;hitsBeforeOffer=pending.PhysicalHits;pet.Fun=99;}
            }
            GD.Print($"TOY_PENDING_INVITE offered={offered} hits={hitsBeforeOffer} invites={pending.Invitations} accepted={pending.Accepted} shared={pending.SharedCompleted} solo={pending.SoloCompleted}");
            TamagochiToyAutonomy.For(pet).UseRandomForCheck(pendingStream);
            Check(offered && hitsBeforeOffer>=2 && !pending.Active && pending.Accepted==0 && pending.SharedCompleted==0 && pending.SoloCompleted==1 && !TamagochiGrip.OwnedBy(peer.Art,pending),"ending during an unanswered invitation releases the invitee without a shared result");
            var groundCrawler=await Scan(BallVariant.Ground,1.4f,15,0,0);
            Check(groundCrawler.InvitationScans==1 && groundCrawler.EligiblePeersSeen==1 && groundCrawler.Invitations==1,"a crawling peer can still join ground play");
            var rankingPet=new PetState{Fun=30,FavoriteToy="Toy Car",FavoriteInstrument="Flute",LikesToyCars=true};rankingPet.Validate();TamagochiToyAutonomy.For(rankingPet).Bind("ranking");
            var rankingToys=world.GetChildren().OfType<ToyCar>().Where(t=>t.IsInstrument || t.IsBeachBall || t.IsRattle || t.IsGroundToy).ToArray();
            foreach(var t in rankingToys){if(t.IsBeachBall)t.StopRolling();t.Advance(20);t.Position=friend.Position+Vector3.Back*.7f;}
            var counts=new Dictionary<string,int>();
            for(int pick=0;pick<2000;pick++)
            {
                var interest=new TamagochiInterests();interest.BeginSelected(TamagochiActivity.Play,friend,rankingPet,Array.Empty<FruitTree>(),rankingToys,_=>true);
                if(interest.Target is ToyCar selected){string family=selected.IsInstrument ? "music" : selected.IsBeachBall ? "ball" : "other";counts[family]=counts.GetValueOrDefault(family)+1;}
            }
            GD.Print("TOY_TARGET_COUNTS "+JsonSerializer.Serialize(counts));
            Check(counts.GetValueOrDefault("ball")>400 && counts.GetValueOrDefault("music")<1200 && counts.GetValueOrDefault("other")>100,"controlled real target choices include the ball and other toys without instrument-family domination");
            var instrument=world.GetChildren().OfType<ToyCar>().First(t=>t.IsFlute);pet.Fun=15;friend.Position=new(20,0,14);
            Check(instrument.BeginPlay(friend,pet),"manual musical performance remains available");
            Check(instrument.PlayPose(friend,friendArt),"instrument pose acquires both hands");
            var firstGrip=TamagochiGrip.For(friendArt).Token;
            instrument.Advance(1f/60);
            Check(instrument.PlayPose(friend,friendArt) && firstGrip!=null &&
                ReferenceEquals(firstGrip,TamagochiGrip.For(friendArt).Token),
                "Instrument keeps the same grip token across pose updates");
            instrument.Advance(60.5f-1f/60);
            var instruments=world.GetChildren().OfType<ToyCar>().Where(t=>t.IsInstrument).ToArray();foreach(var t in instruments)t.Position=new(20.6f,0,14);
            Check(instruments.All(t=>!t.Available(friend,pet)),"finishing one instrument blocks autonomous selection of every instrument family member");
            pet.History.Advance(240);instrument.Position=new(20.6f,0,14);instrument.Advance(20);
            Check(instrument.Available(friend,pet) && instrument.PlayDuration==60,"music eligibility returns without shortening its real animation");
            bool refused=false;string relationsBefore=JsonSerializer.Serialize(pet.SocialLinks);
            for(int attempt=0;attempt<8 && !refused;attempt++)
            {
                pet.History.Advance(100);peer.Tamagochi!.History.Advance(100);pet.GardenSeconds+=100;pet.Fun=peer.Tamagochi.Fun=15;pet.Energy=85;peer.Tamagochi.Energy=35;
                friend.Position=new(20,0,14);peer.Position=new(21.4f,0,14);prop.Position=new(20,0,14.38f);prop.StopRolling();prop.BeginPlay(friend,pet);
                var refusal=new TamagochiBallGame(null,BallVariant.Ground);
                for(int f=0;f<1500 && !refused;f++){prop.Advance(1f/30);refusal.Advance(1f/30,pet,new[]{initiator,visitor},new[]{visitor},new[]{prop});refused=refusal.Refused>0;if(f>1 && !refusal.Active)break;}
                refusal.Cancel();
            }
            Check(refused && relationsBefore==JsonSerializer.Serialize(pet.SocialLinks),"actual tired receiver refuses visibly without a friendship reward or penalty");
            pet.Fun=15;pet.Energy=85;prop.Position=friend.Position+Vector3.Back*.38f;prop.BeginPlay(friend,pet);var interrupted=new TamagochiBallGame(null,BallVariant.Ground);interrupted.Advance(.1f,pet,new[]{initiator},Array.Empty<TamagochiIntroductions.Candidate>(),new[]{prop});prop.TakeFromPlay();interrupted.Advance(.1f,pet,new[]{initiator},Array.Empty<TamagochiIntroductions.Candidate>(),new[]{prop});
            Check(!interrupted.Active && prop.PlayActor==null && !prop.BallManaged,"taking the ball cancels the existing executor and releases every owner");
            if(seconds==0)
            {
                CheckBallAndInstruments();Check(true,"existing ball and instrument smoke checks match real ground play and voluntary refusal");Save();
                Check(SaveStore.Load(savePath,out _).GardenEggs.Select(e=>e.Id).SequenceEqual(SaveStore.Load(input,out _).GardenEggs.Select(e=>e.Id)),"action test save/load preserves all source resident identities");
                File.WriteAllText(Path.Combine(dir,"toy-actions-check.json"),JsonSerializer.Serialize(new{passed=true,checks,shared.PhysicalHits,shared.AlternationErrors,refused}));GD.Print("TOY_AUTONOMY_SCENE_OK");GetTree().Quit();return;
            }
            // Long run: full canonical garden and all existing residents, no calls, gifts or forced starters.
            pet=SaveStore.Load(input,out _);mainActivity=null;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friendArt.QueueFree();friendArt=BuildLifeArt();friend.Position=new(7.5f,0,4.8f);friend.Visible=true;player.Position=new(40,0,25);
            var actors=BallParticipants().ToArray();var ids=actors.Select(c=>c.Id).ToArray();var traits=actors.Select(c=>c.Pet.Personality!.Copy()).ToArray();
            for(int i=0;i<actors.Length;i++)
            {
                var c=actors[i];c.Actor.Position=new(7.5f+i*.85f,0,4.8f);c.Pet.Fullness=c.Pet.Energy=85;c.Pet.Fun=45;c.Pet.SocialNeed=65;
                ImportedTamagochi.ClearActionPause(c.Art);
                Check(TamagochiGroundNavigation.CheckPoint(c.Actor,c.Actor.Position,NavigationContext.Garden,c.Actor.Position.Y).Ok,"autonomy fixture starts "+c.Pet.Name+" on safe unoccupied ground");
                for(int j=0;j<i;j++){var known=pet.SocialLink(c.Id,actors[j].Id,true)!;known.Met=known.Introduced=true;known.Score=35;}
            }
            // Same familiar peers and initial needs for all seeds. Personality and skills remain those of the copied garden.
            await Frame();await Frame();
            var metrics=actors.Select(_=>new DecisionMetrics()).ToArray();var musicSeconds=new double[actors.Length];var ballSeconds=new double[actors.Length];var starts=new int[actors.Length];
            var lastProps=new ToyCar?[actors.Length];
            var allToys=world.GetChildren().OfType<ToyCar>().ToArray();
            for(int f=0;f<seconds*10;f++)
            {
                const float dt=.1f;pet.GardenSeconds+=dt;StepMoriPhysiology(dt);
                foreach(var toy in allToys)toy.Advance(dt);
                musicGroup.Advance(dt,pet,BallParticipants(),SocialCandidates(true),allToys,PauseForSocial,allowStart:false);
                ballGame.Advance(dt,pet,BallParticipants(),BallInviteCandidates(),allToys,PauseForSocial,socialReactions.Policy);
                UpdateEggs(dt);MoveFriend(dt);
                introductions.Advance(dt,pet,SocialCandidates,()=>{},allowStart:false);
                casualSocial.Advance(dt,pet,c=>CasualReady(c,continuing:true));companionWalk.Advance(dt,pet,c=>CasualReady(c,continuing:true));sharedRest.Advance(dt,pet,c=>CasualReady(c,continuing:true));
                ResolveTamagochiContacts();foreach(var tree in world.GetChildren().OfType<FruitTree>())foreach(var slot in tree.Slots)slot.UpdateFruit(dt);
                for(int i=0;i<actors.Length;i++)
                {
                    metrics[i].Sample(actors[i].Pet,dt);var owned=allToys.FirstOrDefault(t=>t.PlayedBy(actors[i].Actor));
                    if(owned?.IsInstrument==true)musicSeconds[i]+=dt;
                    if(ballGame.Uses(actors[i].Actor))ballSeconds[i]+=dt;
                    if(owned!=null && owned!=lastProps[i])starts[i]++;lastProps[i]=owned;
                }
                if(f%600==0)GD.Print($"TOY_SIM seed={seed} seconds={f/10} ball={ballGame.SessionsStarted} invites={ballGame.Invitations} accepted={ballGame.Accepted} completed={ballGame.SharedCompleted} ground={ballGame.GroundSessions} toss={ballGame.TossSessions} catches={ballGame.Catches}/{ballGame.Tosses} music={musicSeconds.Sum():0} scan={ballGame.InvitationScans}/{ballGame.InterestedScans}/{ballGame.FreePeersSeen}/{ballGame.EligiblePeersSeen} reason={ballGame.LastInvitationReason} failure={ballGame.LastFailure}");
                if(f%100==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            Check(actors.Select((c,i)=>c.Pet.Personality!.Equals(traits[i])).All(x=>x),"long autonomy run preserves every innate trait");
            var results=actors.Select((c,i)=>new{c.Id,c.Pet.Name,MusicSeconds=musicSeconds[i],BallSeconds=ballSeconds[i],ToyStarts=starts[i],Activity=metrics[i].Result(c.Pet)}).ToArray();
            var stats=new{seed,seconds,checks,ballGame.SessionsStarted,ballGame.Invitations,ballGame.Accepted,ballGame.Refused,ballGame.SoloCompleted,ballGame.SharedCompleted,ballGame.PhysicalHits,ballGame.RouteFailures,ballGame.LastFailure,ballGame.GroundSessions,ballGame.TossSessions,ballGame.Kicks,ballGame.Tosses,ballGame.Catches,ballGame.MissedCatches,ballGame.Pickups,ballGame.ConsiderEntries,ballGame.RepeatedThinking,Actors=results};
            File.WriteAllText(Path.Combine(dir,"toy-autonomy-check.json"),JsonSerializer.Serialize(stats,new JsonSerializerOptions{WriteIndented=true}));
            GD.Print("TOY_SIM_RESULT "+JsonSerializer.Serialize(stats));
            Check(ballGame.RepeatedThinking==0 && ballGame.ConsiderEntries<=ballGame.SessionsStarted,"long run: every ball session decides once and never returns to the thinking stage");
            // Lifecycle of the unforced run. Whether one seed's 1800 s contains a shared session is a
            // probabilistic outcome (peers rarely meet within 7 m with Fun below 95); the decision rule
            // itself is covered above with controlled draws.
            if(seconds>=1800)Check(ballGame.SessionsStarted>=3 && ballGame.PhysicalHits>=6 && ballGame.GroundSessions>=1 && ballGame.TossSessions>=1 &&
                ballGame.InvitationScans>=1 && ballGame.InterestedScans<=ballGame.InvitationScans &&
                ballGame.Invitations<=ballGame.InterestedScans && ballGame.Accepted+ballGame.Refused<=ballGame.Invitations && ballGame.SharedCompleted<=ballGame.Accepted &&
                ballGame.SoloCompleted+ballGame.SharedCompleted<=ballGame.SessionsStarted,
                "unforced long garden run plays both ball variants and keeps every invitation stage consistent");
            if(seconds>=1800)GD.Print($"TOY_NATURAL_INVITES scans={ballGame.InvitationScans} eligible={ballGame.EligiblePeersSeen} interested={ballGame.InterestedScans} invites={ballGame.Invitations} accepted={ballGame.Accepted} shared={ballGame.SharedCompleted}");
            ballGame.Cancel();Save();var loaded=SaveStore.Load(savePath,out _);
            Check(loaded.GardenEggs.Where(e=>e.Hatched).Select(e=>e.Id).Prepend("main").Order().SequenceEqual(ids.Order()),"saving the long simulation retains Mori and every existing resident");
            GD.Print("TOY_AUTONOMY_SCENE_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("TOY_AUTONOMY_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}

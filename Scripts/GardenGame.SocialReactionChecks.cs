using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private sealed class ReactionDraw(double value):Random {public override double NextDouble()=>value;}
    private bool socialReactionCheckStarted;
    private async void RunSocialReactionChecks()
    {
        if(socialReactionCheckStarted)return;socialReactionCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_REACTIONS_INPUT");if(!File.Exists(input))throw new Exception("Copied garden input required");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;double clock=50000;
            TamagochiIntroductions.Candidate a=null!,b=null!;
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;GD.Print("SOCIAL_REACTION: "+message);}
            async Task Fixture(int forward=50,int reverse=0)
            {
                casualSocial.Cancel();companionWalk.Cancel();sharedRest.Cancel();introductions.Cancel();musicGroup.Cancel();ballGame.Cancel();socialReactions.ClearPresentation();
                pet=SaveStore.Load(input,out _);pet.GardenSeconds=clock+=1000;mainActivity=null;carrying=sleeping=false;callTime=releasePose=0;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);friend.Visible=true;friend.Position=new(20,0,14);friendArt.QueueFree();friendArt=BuildLifeArt();player.Position=new(45,0,30);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var roster=BallParticipants().OrderBy(c=>c.Id=="main" ? "" : c.Id,StringComparer.Ordinal).ToArray();a=roster[0];b=roster[1];
                for(int i=1;i<roster.Length;i++)roster[i].Actor.Position=i==1 ? new(20,0,15.4f) : new(40+i*3,0,20);
                foreach(var c in roster)
                {c.Pet.Energy=c.Pet.Fullness=85;c.Pet.SocialNeed=80;c.Pet.Fun=100;c.Pet.CourtshipReadiness=0;c.Pet.BloomRemaining=0;c.Pet.Personality!.Solitude=0;AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);c.Pet.SocialSelection=new(new ReactionDraw(0));}
                var link=pet.SocialLink(a.Id,b.Id,true)!;link.Met=link.Introduced=true;link.SetScoreFrom(a.Id,forward);link.SetScoreFrom(b.Id,reverse);
                tamagochiMotion.Reset();friend.Rotation=Vector3.Zero;b.Actor.Rotation=new(0,Mathf.Pi,0);
            }
            TamagochiMotion Motion(TamagochiIntroductions.Candidate c)=>c.Actor is GardenEgg egg ? egg.Motion : tamagochiMotion;
            void StartGreeting(SocialContactPermission permission)
            {
                if(!casualSocial.TryStart(pet,a,b,CasualReady(a,initiator:true),CasualReady(b),(x,y)=>CompleteSocialReaction(permission,x,y),permission.Reconciliation))throw new Exception("Checked greeting could not start");
                PauseForSocial(a);PauseForSocial(b);socialReactions.Began(pet,a,b,permission);
            }
            void FinishGreeting()
            {
                int old=casualSocial.Runtime.Successful;
                for(int i=0;i<500 && casualSocial.Active;i++){pet.GardenSeconds+=.02;casualSocial.Advance(.02f,pet,c=>CasualReady(c,continuing:true));}
                Check(casualSocial.Runtime.Successful==old+1,"existing real greeting and alternating voices finish successfully");
            }
            await Fixture();var permission=RequestSocial(a,b);
            Check(permission!=null && TamagochiSocialReactions.Evaluate(pet,b.Id,a.Id,a.Pet,true).Response==SocialResponse.Friendly && TamagochiSocialReactions.Evaluate(pet,a.Id,b.Id,b.Pet,true).Response==SocialResponse.Accept,"directional friendly consent is evaluated before reserving either actor");
            StartGreeting(permission!);Check(pet.Mood.ActiveReactions.Any(r=>r.Source=="social-welcome"),"friend recognition uses real existing happy mood/presentation");FinishGreeting();
            Check(pet.SocialLink(a.Id,b.Id,false)!.ScoreFrom(a.Id)==50 && pet.SocialLink(a.Id,b.Id,false)!.ScoreFrom(b.Id)==0,"ordinary friendly greeting does not award duplicate friendship");
            await Fixture();permission=RequestSocial(a,b);
            Check(permission!=null && companionWalk.TryStart(pet,a,b,Motion(a),Motion(b),true,true,onCompleted:(x,y)=>CompleteSocialReaction(permission!,x,y)),"accepted invitation can acquire existing companion walk");PauseForSocial(a);PauseForSocial(b);companionWalk.Cancel();
            await Fixture();permission=RequestSocial(a,b);
            Check(permission!=null && sharedRest.TryStart(pet,a,b,Motion(a),Motion(b),true,true,(x,y)=>CompleteSocialReaction(permission!,x,y)),"accepted invitation can acquire existing shared rest");PauseForSocial(a);PauseForSocial(b);sharedRest.Cancel();
            await Fixture();b.Pet.Energy=45;string links=JsonSerializer.Serialize(pet.SocialLinks);int refusals=socialReactions.Refused;
            Check(!StartSocialActivity(friend) && socialReactions.Refused==refusals+1 && !GardenSocialUses(a.Actor) && !GardenSocialUses(b.Actor),"real Socialize starter receives refusal before reserving or starting any executor");
            Check(!InvitationAvailable(a,b) && !SocialLeaseable(b),"refusal blocks immediate repeat and ball/social fallback invitation");
            AdapterFor(b.Actor).Coordinator.Adopt(TamagochiActivity.Wander,"TamagochiWander",ActivityInterruptibility.LongOptional);
            float yaw=b.Actor.Rotation.Y;
            for(int i=0;i<16;i++){pet.GardenSeconds+=.05;socialReactions.Advance(.05f,pet,FreeSocialReaction);}
            Check(Math.Abs(Mathf.AngleDifference(yaw,b.Actor.Rotation.Y))>.15f && links==JsonSerializer.Serialize(pet.SocialLinks),"recipient visibly turns away without moving or changing friendship");
            AdapterFor(b.Actor).Coordinator.Adopt(TamagochiActivity.Eat,"protected meal",ActivityInterruptibility.Atomic);
            Check(!CasualReady(b),"protected eating cannot receive a reaction or invitation");
            await Fixture(-25,10);b.Actor.Position=new(21.4f,0,14);var originalGoal=new Vector3(24,0,14);
            MainActivity.Coordinator.Adopt(TamagochiActivity.Wander,"TamagochiWander",ActivityInterruptibility.LongOptional);
            var away=SocialWanderGoal(friend,friendArt,pet,a.Id,originalGoal,moriWander);
            Check(MainActivity.Coordinator.MinimumRemaining>0 && socialReactions.Avoided>0 && away.X<friend.Position.X && TamagochiGroundNavigation.CheckSegment(friend,friend.Position,away,NavigationContext.Garden)==GroundRejection.None,"ordinary Wander receives a safe alternative away from a disliked peer");
            Check(SocialWanderGoal(friend,friendArt,pet,a.Id,originalGoal,moriWander)==away,"avoidance holds one route target instead of jittering every frame");
            float gap=FlatDistance(friend.Position,b.Actor.Position);for(int i=0;i<35;i++){var toward=moriWander.Next(friend,away)-friend.Position;toward.Y=0;tamagochiMotion.Step(friend,toward,pet,false,false,.03f,false,out _);}
            Check(FlatDistance(friend.Position,b.Actor.Position)>gap+.1f,"avoidance uses actual collision-aware locomotion, no teleport");
            pet.GardenSeconds+=3;Check(SocialWanderGoal(friend,friendArt,pet,a.Id,originalGoal,moriWander)==originalGoal,"avoidance releases the goal and cannot continuously block ordinary activity");
            await Fixture(-10,-6);permission=RequestSocial(a,b);Check(permission is {Reconciliation:true},"moderately negative acquainted pair can mutually accept a rare cautious greeting");
            StartGreeting(permission!);FinishGreeting();var relation=pet.SocialLink(a.Id,b.Id,false)!;
            Check(relation.ScoreFrom(a.Id)==-9 && relation.ScoreFrom(b.Id)==-5,"successful physical contact improves each negative direction by only one point");
            CompleteSocialReaction(permission!,a,b);Check(relation.ScoreFrom(a.Id)==-9 && relation.ScoreFrom(b.Id)==-5,"duplicate completion does not increase friendship again");
            pet.GardenSeconds+=301;foreach(var c in new[]{a,b}){AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
            permission=RequestSocial(a,b);Check(permission!=null,"later cautious attempt can be accepted after cooldown");StartGreeting(permission!);casualSocial.Cancel();
            Check(relation.ScoreFrom(a.Id)==-9 && relation.ScoreFrom(b.Id)==-5,"cancelled reconciliation gives no reward");
            pet.GardenSeconds+=301;foreach(var c in new[]{a,b}){AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
            permission=RequestSocial(a,b);StartGreeting(permission!);FinishGreeting();
            Check(relation.ScoreFrom(a.Id)==-8 && relation.ScoreFrom(b.Id)==-4,"a later completed encounter improves relationships gradually, not to instant friends");
            Save();var loaded=SaveStore.Load(savePath,out _);var saved=loaded.SocialLink(a.Id,b.Id,false)!;
            Check(saved.ScoreFrom(a.Id)==-8 && saved.ScoreFrom(b.Id)==-4 && loaded.GardenEggs.Select(e=>e.Id).SequenceEqual(pet.GardenEggs.Select(e=>e.Id)),"canonical save/load preserves exact directional scores and every resident ID");
            relation.SetScoreFrom(b.Id,-60);pet.GardenSeconds+=301;socialReactions.Policy.Clock(pet.GardenSeconds);
            Check(!InvitationAvailable(a,b) && RequestSocial(a,b)==null,"strong negative reverse relationship prevents automatic reconciliation");
            File.WriteAllText(Path.Combine(directory,"social-reactions-check.json"),JsonSerializer.Serialize(new{passed=true,checks,socialReactions.Accepted,socialReactions.Refused,socialReactions.Avoided,socialReactions.Reconciled}));
            GD.Print("SOCIAL_REACTIONS_SCENE_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("SOCIAL_REACTIONS_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}

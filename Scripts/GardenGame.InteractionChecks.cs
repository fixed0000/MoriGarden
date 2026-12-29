using System;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private void CheckSocialAndAnimationCorrections()
    {
        introductions.Cancel(); musicGroup.Cancel(); ballGame.Cancel();
        MainActivity.CancelAction("Shared play fixture setup");
        moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt); moriFruitReaction.Interrupt(friendArt);
        moriRest.Cancel(); moriIslandNap.Cancel(friendArt); moriPillar.Cancel(); moriDistress.Reset();
        sleeping=carrying=moriInFlight=swimmingTrip=false; callTime=pettingTime=releasePose=0;
        tamagochiMotion.Reset(); FinishOffer();
        pet=new PetState { Run=80,Fun=20,Energy=90,Fullness=80,Sociability=90 };
        friend.Visible=true; friend.Position=new(22,0,14.4f); friend.Rotation=Vector3.Zero;
        ImportedTamagochi.ApplyDevelopment(friendArt,pet); ImportedTamagochi.StandForAction(friendArt);
        ImportedTamagochi.ClearActionPause(friendArt);
        var guest=new GardenEgg { Data=new GardenEggState { Hatched=true,Tamagochi=new PetState { Run=80,Fun=20 } },Position=new(22,0,15) };
        world.AddChild(guest);
        var food=new FruitTree { IsFeeder=true,SingleUse=true }; world.AddChild(food);
        player.Position=new(22,0,16); Face(guest.Position); heldFruit=food; food.Hold(HandPosition());
        UpdateOffering(.016f);
        if(offeredResident!=guest || offerTime<=0) throw new Exception("Gift skipped the nearest resident for Mori");
        FinishOffer(); offerTime=0;
        friend.Position=new(22,0,15.1f); guest.Position=new(22,0,14.8f);
        UpdateOffering(.016f);
        if(offeredResident!=null || offerTime<=0) throw new Exception("Gift skipped nearby Mori for a farther resident");
        FinishOffer(); offerTime=0; heldFruit=null; world.RemoveChild(food); food.QueueFree();
        var car=world.GetNode<ToyCar>("ToyCar"); var carAt=car.Position;
        car.Position=new(22,0,15.7f);
        if(NearestPickup()!=car) throw new Exception("A nearby object lost priority to a farther Tamagochi");
        car.Position=new(22,0,17.2f);
        if(NearestPickup()!=friend) throw new Exception("A farther toy overrides the nearest Tamagochi");
        car.Position=carAt;
        friend.Position=new(22,0,15); guest.Position=new(24,0,15);
        player.Position=new(28,0,17); ImportedTamagochi.ClearActionPause(friendArt);
        moriLeisure.BeginRoute(0);
        MainActivity.Coordinator.Advance(8);
        if(!SocialCandidates(true).Any(c=>c.Actor==friend) || !SocialCandidates(true).Any(c=>c.Actor==guest))
            throw new Exception("Walking Tamagochi are still unavailable for shared play");
        var ball=world.GetNode<ToyCar>("BeachBall"); ball.FinishBall();
        var link=pet.SocialLink("main",guest.Data.Id,true)!; link.Met=link.Introduced=true;
        if(!ball.BeginPlay(friend,pet)) throw new Exception("Leader cannot start ball play");
        // The candidate selector is checked on the ground game (a crawling leader never offers shared toss play).
        ballGame=new TamagochiBallGame(null,BallVariant.Ground);
        bool tossing=false;
        for(int i=0;i<2000;i++)
        {
            var free=SocialCandidates(true);
            ballGame.Advance(1f/60,pet,BallParticipants(),free,new[]{ball},PauseForSocial);
            if(ballGame.Stage=="Toss" && ballGame.Active) { tossing=true; break; }
        }
        if(!tossing) throw new Exception("The garden's actual candidate selector never started shared ball play");
        ballGame.Cancel(); ballGame=new TamagochiBallGame(); moriLeisure.Cancel(friendArt);
        friend.Position=new(22,0,15); ImportedTamagochi.ClearActionPause(friendArt);
        var quick=new TamagochiGreeting(); ImportedTamagochi.StandForAction(friendArt);
        ImportedTamagochi.MovePose(friendArt,0,false,false,false,false,false,false);
        quick.Begin(friendArt); friend.Rotation=Vector3.Zero;
        bool ready=false; float footRange=0,firstFoot=0;
        for(int i=0;i<30;i++)
        {
            ready=quick.Step(friend,friendArt,friend.Position+Vector3.Forward,1f/60);
            var foot=(Node3D)friendArt.FindChild("FootL",true,false);
            if(i==0)firstFoot=foot.Rotation.X;
            footRange=Mathf.Max(footRange,Mathf.Abs(firstFoot-foot.Rotation.X));
        }
        if(!ready || footRange<.05f) throw new Exception("Gift greeting is too slow or turns without stepping");
        ImportedTamagochi.ApplyDevelopment(friendArt,new PetState { Run=0 });
        // SA2 crawl: the legs lie back behind the body and move with the crawl cycle. The crawl places every limb on
        // its real contact (ImportedTamagochi.Crawl, checked in detail by --crawl-held-check), so this is measured on the
        // actual limb tips along the heading: over the cycle the feet stay behind the paws (a foot swinging forward may
        // briefly reach the rear paw, as in a diagonal crawl), never ahead of the head, move with the cycle and take
        // turns on the ground.
        var crawler=(ImportedTamagochi)friendArt;var facing=friend.Rotation;friend.Rotation=Vector3.Zero;
        int frames=0,plantSwitches=0,aheadOfHead=0;bool? lastPlanted=null;float lo=float.MaxValue,hi=float.MinValue,feetSum=0,pawSum=0;
        for(int i=0;i<150;i++)
        {
            friend.Position+=Vector3.Back*.01f;ImportedTamagochi.MovePose(friendArt,i*.15f,true,false,false,false,false,false);crawler._PhysicsProcess(1f/60);
            // Measured once the body has settled into the crawl (its blend-in takes 0.35 s).
            var limbs=crawler.CrawlContactDiagnostics().ToArray();if(limbs.Length<4 || i<30)continue;
            float Along(Vector3 at)=>(at-friend.GlobalPosition).Dot(friend.GlobalBasis.Z);
            pawSum+=limbs.Where(l=>l.Name.StartsWith("Paddle")).Average(l=>Along(l.Actual));
            feetSum+=limbs.Where(l=>l.Name.StartsWith("Foot")).Average(l=>Along(l.Actual));
            float head=Along(((Node3D)friendArt.FindChild("HeadPivot",true,false)).GlobalPosition);
            if(limbs.Where(l=>l.Name.StartsWith("Foot")).Any(l=>Along(l.Actual)>head))aheadOfHead++;
            frames++;
            var left=limbs.First(l=>l.Name=="FootL");float rel=Along(left.Actual);lo=Mathf.Min(lo,rel);hi=Mathf.Max(hi,rel);
            if(lastPlanted!=null && lastPlanted!=left.Planted)plantSwitches++;lastPlanted=left.Planted;
        }
        friend.Rotation=facing;
        float feetBehindPaws=frames==0 ? 0 : (pawSum-feetSum)/frames;
        if(frames<100 || feetBehindPaws<.03f || aheadOfHead>0 || hi-lo<.01f || plantSwitches<2)
            throw new Exception($"Crawling legs must trail behind and move with the cycle (feet {feetBehindPaws:0.000} m behind the paws on average, {aheadOfHead} frames ahead of the head, stride {hi-lo:0.000} m, {plantSwitches} contact changes)");
        ImportedTamagochi.StandForAction(friendArt); ImportedTamagochi.ApplyDevelopment(friendArt,pet);
        ImportedTamagochi.MovePose(friendArt,0,false,false,false,false,false,false);
        var paw=(Node3D)friendArt.FindChild("PaddleL",true,false); var size=paw.Scale;
        var drums=world.GetNode<ToyCar>("Drums"); drums.CancelPlay(friend);
        if(!drums.BeginPlay(friend,new PetState { Fun=20 })) throw new Exception("Drums cannot start");
        for(int i=0;i<100;i++)
        {
            drums.Advance(1f/60); drums.PlayPose(friend,friendArt);
            if(paw.Scale.DistanceTo(size)>.001f) throw new Exception("Instrument grip enlarges the Tamagochi's paw");
        }
        drums.CancelPlay(friend); world.RemoveChild(guest); guest.QueueFree();
        ImportedTamagochi.ClearActionPause(friendArt);
        GD.Print("INTERACTION_OK: real shared-play selection, nearest gifts, quick stepping turn, crawl feet, drum paw size");
    }
}

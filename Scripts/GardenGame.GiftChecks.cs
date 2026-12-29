using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --gift-check: a Pet finds something, carries it to the player, holds it out; taking, teasing, refusing, the journal;
// --gift-review keeps pictures.
public partial class GardenGame
{
    private bool giftsStarted;
    private void RunGiftCheck(){if(giftsStarted)return;giftsStarted=true;CheckGifts();}
    private async void CheckGifts()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--gift-review");
            GetWindow().Title="MoriGarden — Isolated gift check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("GIFT: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            TamagochiPersonality Someone(int kind){var p=new TamagochiPersonality();p.Validate();p.Kindness=kind;return p;}
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="gift-a",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern",Energy=95,Fullness=90,Personality=Someone(95)}});pet.GardenEggs.Add(new(){Id="gift-b",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip",Energy=95,Fullness=90,Personality=Someone(5)}});
            pet.Energy=95;pet.Fullness=90;pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var gifts=team.Gifts;team.Discoveries.AutoScan=false;team.Plays=false;MeadowWeather.Clear();MeadowWind.Still();
            if(review)foreach(var layer in GetChildren().OfType<CanvasLayer>().Where(l=>l is not ExpeditionJournalUi))layer.Visible=false;
            var fern=team.Members.Single(m=>m.Pet.Id=="gift-a");var pip=team.Members.Single(m=>m.Pet.Id=="gift-b");var progress=pet.Expedition;
            bool slow=review;
            async System.Threading.Tasks.Task<bool> Until(float seconds,Func<bool> done)
            {
                for(int i=0;i<seconds*60;i++){if(done())return true;team.Step(dt,player.Position,camera);if(i%(slow ? 1 : 4)==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
                return done();
            }
            async System.Threading.Tasks.Task Shot(string name,ExpeditionCompanion who,Vector3 side)
            {
                if(!review)return;var at=who.Body.GlobalPosition;camera.GlobalPosition=at+side;camera.LookAt(at+Vector3.Up*.3f);await Frames(2);camera.GlobalPosition=at+side;camera.LookAt(at+Vector3.Up*.3f);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            bool Holding(ExpeditionCompanion who)=>who.Body.FindChildren("*GiftInPaws*","",true,false).Any(n=>!n.IsQueuedForDeletion());
            void Place(Vector2 at){player.Position=nav.Nearest(new(at.X,0,at.Y));team.Reposition(player.Position);foreach(var (m,i) in team.Members.Select((m,i)=>(m,i)))m.Body.Position=nav.Nearest(player.Position+new Vector3(-1.2f+1.2f*i,0,1.6f));}
            Check(ExpeditionKeepsakes.All.All(k=>MeadowFindArt.Has(k.Model)) && ExpeditionKeepsakes.All.All(k=>MeadowFindArt.Bounds(k.Model).Size is var s && s.Length() is >.06f and <.24f),"Twelve small models");
            Check(ExpeditionKeepsakes.All.Select(k=>k.Place).Distinct().All(p=>{for(float x=-60;x<60;x+=2)for(float z=-60;z<60;z+=2)if(nav.Safe(new(x,nav.Height(x,z),z)) && MeadowGifts.PlaceAt(new(x,z))==p)return true;return false;}),"The meadow has every kind of place");
            Place(new(1,20));bool Ready()=>fern.Pet.State.CanAct && gifts.Begin(fern,"feather");
            Check(await Until(20,Ready),"Fern notices something");
            Check(await Until(14,()=>gifts.Giver?.Stage==MeadowPlay.Stage.Search),"It goes there");for(int i=0;i<50;i++)await Until(1f/60,()=>false);await Shot("1-search",fern,new(.7f,.6f,1.1f));
            Check(await Until(5,()=>gifts.Giver?.Stage==MeadowPlay.Stage.Found) && fern.Body.HasNode("GiftInPaws"),"Holds it up");await Until(.7f,()=>false);await Shot("2-found",fern,fern.Body.GlobalTransform.Basis.Z.Normalized()*1.15f+new Vector3(.25f,.42f,0));
            Check(NearestPickup() is not MeadowGifts.Item,"Nothing to take while it is still far away");
            await Until(9,()=>gifts.Giver?.Stage==MeadowPlay.Stage.Carry);await Until(.4f,()=>false);await Shot("3-carry",fern,fern.Body.GlobalTransform.Basis.Z.Normalized()*1.2f+new Vector3(.4f,.4f,0));
            Check(await Until(25,()=>gifts.Offered!=null) && ExpeditionCompanion.Flat(fern.Body.Position,player.Position)<1.5f,"Brings it to the player and holds it out");Check(gifts.Short<.02f,$"In both paws (short by {gifts.Short:0.000})");await Until(1.0f,()=>false);
            await Shot("4-offer",fern,fern.Body.GlobalTransform.Basis.Z.Normalized().Rotated(Vector3.Up,.9f)*1.5f+Vector3.Up*.5f);
            Check(NearestPickup() is MeadowGifts.Item && ContextActions().Contains("E: Take a blue feather"),"E takes the present, not the Pet: "+ContextActions());
            player.Position=nav.Nearest(player.Position+new Vector3(-3.4f,0,-1));
            Check(await Until(3,()=>gifts.Giver?.Stage==MeadowPlay.Stage.Carry) && await Until(20,()=>gifts.Offered!=null),"It comes after the player who walks on");
            float joy=fern.Pet.State.Joy;int tries=0;while(gifts.Given==0 && tries++<3){releasePose=0;Interact();if(gifts.Given==0)await Until(3,()=>gifts.Offered!=null);}
            Check(gifts.Given==1 && progress.Keepsakes["feather"] is {Pet:"gift-a",Times:1} && toast.Text.Contains("Fern gave you a blue feather") && toast.Text.Contains("1 of 12") && !Holding(fern),"The feather is in the journal: "+toast.Text);
            Check(heldCompanion==null && heldFruit==null && fern.Pet.State.Joy>=joy && fern.Pet.State.History.Events.Any(m=>m.Description=="Gave you a blue feather."),"The hands stay free, the Pet is glad and remembers");
            await Until(.8f,()=>false);await Shot("5-glad",fern,fern.Body.GlobalTransform.Basis.Z.Normalized()*1.3f+Vector3.Up*.45f);
            Check(await Until(6,()=>gifts.Giver==null) && fern.Play==null,"Then it goes its own way");
            slow=false;gifts.JokeForCheck=true; // a second one of the same kind only counts
            Check(await Until(30,()=>gifts.Begin(pip,"feather")) && await Until(45,()=>gifts.Offered!=null),"Pip brings one too");
            Check(MeadowGifts.Sly("gift-a",fern.Pet.State)<MeadowGifts.Sly("gift-a",pip.Pet.State),"A kind Pet teases less");
            tries=0;while(gifts.Given==1 && tries++<3){releasePose=0;Interact();if(gifts.Given==1){Check(gifts.Teases==1 && toast.Text.Contains("Not so fast") && gifts.Offered==null,"It pulls it back once");await Until(3,()=>gifts.Offered!=null);}}
            Check(gifts.Given==2 && progress.Keepsakes["feather"] is {Pet:"gift-a",Times:2} && ExpeditionKeepsakes.Seen(progress)==1,"The first giver stays in the journal");Check(gifts.Teases==1,"One joke is enough");await Until(6,()=>gifts.Giver==null);
            // Nobody takes it.
            Check(await Until(30,()=>gifts.Begin(fern,"bell")) && await Until(45,()=>gifts.Offered!=null),"A bell this time");
            Check(await Until(90,()=>gifts.Giver==null) && gifts.Kept==1 && !progress.Keepsakes.ContainsKey("bell"),"Fern keeps what nobody takes");
            // Interrupted: picked up, called away, end of the walk.
            Check(await Until(30,()=>gifts.Begin(fern,"acorn")) && await Until(45,()=>gifts.Giver?.Stage==MeadowPlay.Stage.Carry),"An acorn is on its way");
            PickUpCompanion(fern);await Until(.2f,()=>false);Check(gifts.Giver==null && gifts.Offered==null && !Holding(fern),"A Pet in the arms has dropped it");
            for(int i=0;i<120 && heldCompanion!=null;i++){if(i==40){releasePose=0;Interact();}_PhysicsProcess(dt);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            // By itself.
            if(heldCompanion!=null)SetCompanionDown();foreach(var m in team.Members){m.Pet.State.Energy=95;m.Pet.State.Fullness=90;}
            gifts.Enabled=true;int found=gifts.Found;Check(await Until(200,()=>gifts.Found>found),"Sooner or later somebody finds something without being told");gifts.Enabled=false;gifts.End();
            // The journal.
            foreach(var gift in ExpeditionKeepsakes.All.Where((_,i)=>i%3!=2))ExpeditionKeepsakes.Give(progress,new[]{"main","gift-a","gift-b"}[gift.Id.Length%3],gift.Id);
            SetProcess(true);OpenJournal();journal.TurnToGifts();await Frames(drawn ? 30 : 3);
            Check(journal.GiftsOpen && !journal.MomentsOpen && journal.GiftText("feather").StartsWith("Blue feather | Which bird has lost it? | From Fern",StringComparison.Ordinal) && journal.GiftText("glass").Contains("?") && journal.ProgressText.Contains("of 12 gifts"),"The Gifts page: "+journal.GiftText("feather"));
            if(drawn)Check(journal.GiftPictures==12,"Every gift has its picture");
            if(review){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,"6-journal.jpg"),.94f);}
            journal.TurnToMoments();Check(!journal.GiftsOpen,"Another page");journal.TurnToGifts();journal.TurnToPhotos();Check(!journal.GiftsOpen,"And another");journal.Close();
            GD.Print($"GIFT_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("GIFT_CHECK_FAILED: "+error);GD.Print("GIFT_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}

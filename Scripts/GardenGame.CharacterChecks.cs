using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--characters-check`: the hero and the heroine are two people for the Pets, in the garden, at school, on the way
// between them, on an expedition and after a restart. The relationships are changed only by what happens in the game.
public partial class GardenGame
{
    private bool characterCheckStarted;
    private void RunCharacterCheck(){if(characterCheckStarted)return;characterCheckStarted=true;CheckCharacters();}
    private async void CheckCharacters()
    {
        try
        {
            SetPhysicsProcess(false);bool drawn=DisplayServer.GetName()!="headless";string folder=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(folder);int checks=0;const float dt=1f/60;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("CHARACTERS: "+text);}
            async System.Threading.Tasks.Task Pass(int frames=1){for(int i=0;i<frames;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async System.Threading.Tasks.Task Run(float seconds,Func<bool>? until=null){for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++){pet.GardenSeconds+=dt;_PhysicsProcess(dt);if(i%20==0)await Pass();}}
            async System.Threading.Tasks.Task Shot(string name,Node3D who){if(!drawn)return;gardenHudRoot.Hide();fpsLabel?.Hide();var middle=(who.Position+player.Position)/2;var side=(player.Position-who.Position) with{Y=0};side=side.LengthSquared()>.01f ? side.Normalized().Rotated(Vector3.Up,Mathf.Pi/2) : Vector3.Back;camera.Fov=40;camera.GlobalPosition=middle+side*2.9f+Vector3.Up*1.1f;camera.LookAt(middle+Vector3.Up*.55f);for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder,name+".png"));gardenHudRoot.Show();}
            string Tie(PetState p,string who)=>$"{p.BondWith(who)}/{p.RelationshipWith(who):0.00}/{p.TrustIn(who):0.00}/{p.FamiliarityWith(who):0.0}/{p.Tie(who)?.Good ?? 0}+{p.Tie(who)?.Bad ?? 0}-/{p.MemoriesOf(who).Count()}";
            const string Him=GameCharacters.Hero,Her=GameCharacters.Heroine;
            void Be(string who){if(!WearHero(who))throw new Exception("the model of "+who+" did not load");}

            pet=new PetState{Name="Mori",Run=300,Energy=95,Fullness=90,Joy=60,Fun=70,Initiative=500,GardenSeconds=60};
            foreach(var (id,name,color) in new[]{("people-a","Fern","Yellow"),("people-b","Pip","Blue")})
                pet.GardenEggs.Add(new(){Id=id,Hatched=true,Color=color,X=id=="people-a" ? 9 : -9,Z=16,Tamagochi=new(){Name=name,Run=300,Energy=95,Fullness=90,Joy=60,Fun=70,Initiative=500}});
            mainActivity=null;carrying=sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);friend.Visible=true;friendArt.QueueFree();friendArt=BuildLifeArt();await Pass(2);
            var home=new Vector3(4,.03f,6);Be(Him);
            Check(GameContext.ActiveCharacter==Him && pet.AttitudeTo(Him)==CharacterAttitude.Stranger && pet.AttitudeTo(Her)==CharacterAttitude.Stranger,"Both begin as strangers");

            // ---- The garden. The hero pets it many times; the heroine shouts at it and throws it.
            void Beside(float distance){MainLayer.Owner.AdapterIfCreated?.CancelAction("Check");friend.Position=home;friend.Rotation=Vector3.Zero;MainLayer.Motion.Reset();player.Position=home+new Vector3(0,0,distance);player.ResetPhysicsInterpolation();Face(friend.Position);}
            for(int i=0;i<12;i++){Beside(1.1f);MainLayer.PetCooldown=0;MainLayer.Upset=0;int before=pet.BondWith(Him);PetFriend();await Run(6,()=>pettedTamagochi==null);if(i==0)Check(pet.BondWith(Him)>before,"Petting by the hero makes it fond of the hero");}
            Check(pet.BondWith(Him)>=12 && pet.RelationshipWith(Him)>0 && pet.TrustIn(Him)>0 && pet.FamiliarityWith(Him)>5,"Twelve strokes later: "+Tie(pet,Him));
            Check(pet.Tie(Her)==null && pet.RelationshipWith(Her)==0 && !pet.MemoriesOf(Her).Any(),"The heroine is still a stranger for it");
            string his=Tie(pet,Him);
            Be(Her);Check(GameContext.ActiveCharacter==Her && pet.Bond==0 && Tie(pet,Him)==his,"Changing the character carries nothing over");
            Beside(6);await Run(.3f);MainLayer.Upset=0;Beside(1.4f);await Run(3,()=>MainLayer.Autonomy.People.Curious>0);
            Check(MainLayer.Autonomy.People.Curious==1 && MainLayer.Autonomy.People.Last==CharacterAttitude.Stranger,"It looks at the newcomer with curiosity");
            Check(!MainLayer.Call(player.Position),"It does not come when a stranger calls");
            for(int i=0;i<12;i++)pet.Upset(TamagochiUpset.Thrown,"people-check-"+i,Her);
            Check(pet.WaryOf(Her) && pet.AttitudeTo(Her)==CharacterAttitude.Wary && !pet.WaryOf(Him),"Twelve bad landings: wary of the heroine ("+Tie(pet,Her)+"), not of the hero");
            Check(Tie(pet,Him)==his,"What the heroine did costs the hero nothing");
            Check(pet.MemoriesOf(Her).Any(m=>m.Kind==TamagochiMemoryKind.Unpleasant && m.Description.Contains("the heroine")) && !pet.MemoriesOf(Him).Any(m=>m.Kind==TamagochiMemoryKind.Unpleasant),"The bad memories are about the heroine only");

            // Approach, petting, lifting and the call, the same Pet and the same place, one person after the other.
            pet.SetBond(80,Him);pet.Tie(Him)!.Trust=60;pet.CharacterRelationships[Him]=50;
            foreach(var who in new[]{Him,Her})
            {
                Be(who);pet.Energy=95;pet.Joy=60;bool dear=who==Him;string title=GameCharacters.Named(who);var people=MainLayer.Autonomy.People;
                MainLayer.Upset=0;Beside(6);await Run(.3f);MainLayer.Upset=0;Beside(1.4f);int greeted=people.Greeted,avoided=people.Avoided;
                await Run(3,()=>people.Greeted+people.Avoided>greeted+avoided);await Run(.5f);await Shot("garden-approach-"+who,friend);await Run(2.5f);
                float apart=((friend.Position-home) with{Y=0}).Length();
                Check(dear ? people.Greeted==greeted+1 && people.Avoided==avoided : people.Avoided==avoided+1 && people.Greeted==greeted,$"Approach of {title}: {people.Last}, it moved {apart:0.0} m");
                Check(!dear || people.Last==CharacterAttitude.Devoted,"It is devoted to the hero");
                Beside(1.1f);MainLayer.PetCooldown=0;float joy=pet.Joy;int bond=pet.BondWith(who);PetFriend();await Run(.8f);await Shot("garden-petting-"+who,friend);await Run(6,()=>pettedTamagochi==null);
                Check(dear ? pet.BondWith(who)>bond && pet.Joy>joy+4 : pet.BondWith(who)==bond && pet.Joy<joy+4,$"Petting by {title}: Bond {bond} to {pet.BondWith(who)}, Joy {joy:0} to {pet.Joy:0}");
                Beside(1);await Run(.1f);friend.Position=home;heldTamagochi=MainLayer;MainLayer.PickUp();pickingItem=false;pickupTime=PickupDuration;await Run(1.2f);var face=((ImportedTamagochi)MainLayer.Art).HeldFace;await Shot("garden-held-"+who,friend);
                Check(dear ? face is not (TamagochiExpression.Annoyed or TamagochiExpression.Afraid) : face is TamagochiExpression.Annoyed or TamagochiExpression.Afraid,$"In the arms of {title}: {face}");
                player.Position=home;ReleaseHeldTamagochi(false);await Run(2.5f);
                MainLayer.Upset=0;Beside(7);await Run(.1f);friend.Position=home;bool heard=false;for(int i=0;i<30 && !heard;i++)heard=MainLayer.Call(player.Position);
                Check(heard==dear,$"The call of {title}: "+(heard ? "it comes" : "it stays"));MainLayer.Owner.AdapterIfCreated?.CancelAction("Check");
            }
            string hisGarden=Tie(pet,Him),hersGarden=Tie(pet,Her);

            // A meal belongs to whoever gave it, even if somebody else is there when it is finished.
            var fern=pet.GardenEggs.Single(e=>e.Id=="people-a").Tamagochi!;Be(Him);fern.SetBond(10,Him);fern.SetBond(10,Her);fern.Fullness=20;fern.FeedBite(false,"Garden Fruit",Him);Be(Her);fern.FeedBite(true,"Garden Fruit",Him);
            Check(fern.BondWith(Him)>10 && fern.BondWith(Her)==10,$"A meal of the hero: hero {fern.BondWith(Him)}, heroine {fern.BondWith(Her)}");

            // ---- On the way and at school.
            GardenEgg Node(string id)=>GardenResidents.Single(e=>e.Data.Id==id);
            var pip=pet.GardenEggs.Single(e=>e.Id=="people-b");pip.Tamagochi!.SetBond(40,Him);pip.Tamagochi!.Tie(Him)!.Familiarity=60;pip.Tamagochi!.Tie(Him)!.Trust=30;string pipHis=Tie(pip.Tamagochi!,Him);
            Be(Her);var node=Node(pip.Id);heldEgg=node;node.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;await Run(1);
            SwitchZone(GardenZone.Lobby);await Run(.5f);SwitchZone(GardenZone.Academy);await Run(.5f);
            Check(zone==GardenZone.Academy && Tie(pip.Tamagochi!,Him)==pipHis && pip.Tamagochi!.FamiliarityWith(Her)>0,"Carried to school by the heroine: heroine "+Tie(pip.Tamagochi!,Her)+", the hero as before");
            player.Position=AcademyArt.ClassDesk+new Vector3(.9f,0,-.6f);LeaveTamagochiAtSchool();LeaveTamagochiAtSchool();for(int i=0;i<40 && deskHandoff!=null;i++){UpdateEggs(.05f);AdvanceAcademyFrame(.05f);}
            Check(TamagochiAcademy.AtSchool(pet,pip.Id),"The heroine enrols it");Be(Him);for(int i=0;i<1300;i++)AdvanceAcademyFrame(.5f);
            string atSchool=Tie(pip.Tamagochi!,Him);Check(atSchool==pipHis,"The whole lesson changes nothing with either of them: "+atSchool);
            pip.Tamagochi!.Acquaint(Him,1);pip.Tamagochi!.ChangeRelationship(1,Him);Check(pip.Tamagochi!.MemoriesOf(Him).All(m=>m.Participants.Contains(Him)),"A visit to school is remembered with the visitor");
            string pipHers=Tie(pip.Tamagochi!,Her);Be(Her);Check(Tie(pip.Tamagochi!,Her)==pipHers,"and not with the other one");
            await Shot("school",player);

            // ---- An expedition: the same Pet follows both, but keeps its distance from one of them.
            Check(Tie(pet,Him)==hisGarden && Tie(pet,Her)==hersGarden,"Mori's two relationships are as they were in the garden");
            petZone=GardenZone.Garden;friend.Visible=true;pet.Expedition.LastTeamIds=new(){"main","people-a"};travel.ExpeditionArea=WorldCatalog.Meadow;SwitchZone(GardenZone.Expedition,restoring:true);await Pass(2);
            var team=expeditionTeam!;team.Discoveries.AutoScan=false;var mori=team.Members.Single(m=>m.Pet.State==pet);
            foreach(var who in new[]{Him,Her})
            {
                Be(who);bool dear=who==Him;string title=GameCharacters.Named(who),before=Tie(pet,dear ? Her : Him);pet.Energy=95;pet.Joy=60;mori.Layer.Upset=0;mori.Layer.PetCooldown=0;
                var place=team.Navigation.Nearest(mori.Body.Position+new Vector3(0,0,1.1f));player.Position=place;player.ResetPhysicsInterpolation();Face(mori.Body.Position);int bond=pet.BondWith(who);
                mori.Layer.Pet();await Run(.7f);await Shot("expedition-petting-"+who,mori.Body);await Run(4.5f);
                Check(dear ? pet.BondWith(who)>bond : pet.BondWith(who)==bond,$"Expedition, petting by {title}: Bond {bond} to {pet.BondWith(who)}");
                bool heard=false;for(int i=0;i<30 && !heard;i++)heard=mori.Layer.Call(mori.Body.Position+Vector3.Back*4);Check(heard==dear,$"Expedition, the call of {title}: "+(heard ? "it comes" : "it stays"));
                var face=TamagochiExpressiveness.HeldReaction(pet).Face;Check((face is TamagochiExpression.Annoyed or TamagochiExpression.Afraid)!=dear,$"Expedition, in the arms of {title}: {face}");
                Check(Tie(pet,dear ? Her : Him)==before,"The other one's relationship does not move");
            }
            SwitchZone(GardenZone.Garden);await Pass(2);

            // ---- A restart, and other people later.
            string hisEnd=Tie(pet,Him),hersEnd=Tie(pet,Her);Be(Her);Save();var again=SaveStore.Load(savePath,out string note);
            Check(Tie(again,Him)==hisEnd && Tie(again,Her)==hersEnd,$"After a restart: hero {hisEnd}, heroine {hersEnd}");
            Check(again.GardenEggs.Count==pet.GardenEggs.Count && again.BagFruit==pet.BagFruit && again.Stars==pet.Stars,"Gardens, Pets, bags and stars are the same for both");
            using(var settings=new ConfigFile()){settings.Load(DisplaySettingsPath);Check(GameCharacters.Known(settings.GetValue("hero","look",GameCharacters.Hero).AsString()),"The choice of the character is a setting, not a part of the save");}
            var guests=new[]{"guest-1","guest-2","guest-3","guest-4"};foreach(string id in guests)GameCharacters.Add(new(id,id,"the "+id,"res://Assets/hero-boy.glb"));
            try
            {
                foreach(string id in guests){GameContext.Activate(id);again.Pet();again.Pet();}
                Check(guests.All(id=>again.BondWith(id)>0 && again.MemoriesOf(id).Any()) && Tie(again,Him)==hisEnd && Tie(again,Her)==hersEnd,"Four more characters need no change in the relationships");
                Check(System.Text.Json.JsonSerializer.SerializeToNode(TamagochiEditorCharacters.Capture(again))!.AsArray().Count==6,"The editor shows all six");
            }
            finally{foreach(string id in guests)GameCharacters.Remove(id);GameContext.Activate(gardener);}
            GD.Print($"CHARACTERS_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("CHARACTERS_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}

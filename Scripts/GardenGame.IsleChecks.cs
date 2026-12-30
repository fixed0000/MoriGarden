using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --isle-check: the marble island. Who may live there, that it is saved, and that nobody gets stuck or falls off.
public partial class GardenGame
{
    private bool isleCheckStarted;
    private void RunIsleCheck(){if(isleCheckStarted)return;isleCheckStarted=true;CheckIsle();}
    private async void CheckIsle()
    {
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool review=OS.GetCmdlineUserArgs().Contains("--isle-review") && DisplayServer.GetName()!="headless";
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("ISLE: "+text);}
            async System.Threading.Tasks.Task Steps(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            pet.GardenEggs.Clear();pet.Kindness=0;
            void Add(string id,string name,string color,int kind,string? home){var s=new PetState{Name=name,Personality=new TamagochiPersonality{Kindness=kind,Curious=30,Energetic=20,Chatty=30},Energy=92,Fullness=92,Bond=40};pet.GardenEggs.Add(new(){Id=id,Hatched=true,Color=color,X=30,Z=30,Home=home,Tamagochi=s});}
            Add("isle-a","Fern","Yellow",60,WorldCatalog.Isle);Add("isle-b","Pip","Pink",45,WorldCatalog.Isle);Add("isle-c","Reed","Blue",70,WorldCatalog.Isle);Add("isle-d","Lily","White",50,null);Add("isle-e","Grim","Purple",-50,null);
            SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Garden);await Steps(4);friend.Visible=false;
            Check(GardenResidents.Select(e=>e.Tamagochi!.Name).OrderBy(n=>n).SequenceEqual(new[]{"Grim","Lily"}),"Only those who live in Mori Garden are there");
            GardenEgg Node(string name)=>GardenResidents.Single(e=>e.Tamagochi?.Name==name);
            void Hold(GardenEgg e){heldEgg=e;e.Layer.PickUp();}
            void Go(string route){var r=WorldCatalog.Default.Routes.Single(x=>x.Id==route);player.Position=WorldTravel.Point(r.Entrance)+Vector3.Up*.02f;var found=travel.Detect(zone,player.Position,pet.Expedition);if(found==null){travel.Detect(zone,new(999,0,999),pet.Expedition);found=travel.Detect(zone,player.Position,pet.Expedition);}if(found?.Id!=route)throw new Exception("No gate "+route+" at "+player.Position);SwitchZone(WorldTravel.Zone(r.To));travel.Arrived();}
            Hold(Node("Grim"));Go("garden-plaza");await Steps(2);Check(heldEgg?.Tamagochi?.Name=="Grim" && RefuseResidentRoute(WorldCatalog.Isle),"Grim, who is not kind, is not let in: "+toast.Text);
            Go("plaza-garden");await Steps(3);heldEgg?.Layer.LeaveHands("check");heldEgg=null;await Steps(2);
            Hold(Node("Lily"));Go("garden-plaza");await Steps(2);Check(!RefuseResidentRoute(WorldCatalog.Isle),"Kind Lily may come along");Go("plaza-isle");await Steps(4);
            Check(zone==GardenZone.MarbleIsle && travel.Title(zone)=="MARBLE ISLE" && player.Position.DistanceTo(new(0,0,-13.6f))<1.2f,"The gate in the plaza leads to the island");
            Check(heldEgg?.Tamagochi?.Name=="Lily" && heldEgg.Data.Home==WorldCatalog.Isle && GardenResidents.Count()==4 && !RefuseSetDownHere(),"Lily arrives in the arms, meets the three who live here and may be set down");
            var lily=heldEgg!;heldEgg=null;lily.Layer.LeaveHands("check");lily.Position=new(1.4f,.02f,-10.5f);lily.Layer.ParkAt(lily.Position);await Steps(3);
            var names=new[]{"Fern","Pip","Reed","Lily"};float Far(Vector3 p)=>new Vector2(p.X,p.Z).Length();
            Check(names.All(n=>Far(Node(n).Position)<MarbleIsle.Edge && Far(Node(n).Position)>MarbleIsle.Basin && Node(n).Position.Y<.4f),"All stand on the island, whatever place the save gave them");
            foreach(var d in LeisureDestinationCatalog.Isle)for(int i=0;i<d.Points.Count;i++)
            {
                var at=new Vector3(d.Points[i].X,0,d.Points[i].Z);var probe=TamagochiGroundNavigation.CheckPoint(Node("Fern"),at,LeisureAreas.Context(WorldCatalog.Isle),0,checkBody:true);
                if(!probe.Ok)throw new Exception($"{d.Id} point {i} {at}: {probe.Reason}");
            }
            Check(true,"Every walk and every view of the island is on free ground");
            // Two and a half minutes of life.
            int speed=review ? 3 : 8;Engine.MaxFps=0;Engine.PhysicsTicksPerSecond=60*speed;Engine.TimeScale=speed;Engine.MaxPhysicsStepsPerFrame=12;player.Position=new(2.5f,.02f,-12);
            var been=names.ToDictionary(n=>n,_=>new System.Collections.Generic.HashSet<(int,int)>());var does=new System.Collections.Generic.HashSet<string>();float walked=0,worst=0,lowest=0,highest=0;var last=names.ToDictionary(n=>n,n=>Node(n).Position);bool social=false;
            for(int i=0;i<150*60;i++)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);if(i%30!=0)continue;
                foreach(var n in names)
                {
                    var e=Node(n);var p=e.Position;walked+=p.DistanceTo(last[n]);last[n]=p;been[n].Add(((int)MathF.Floor(p.X/2),(int)MathF.Floor(p.Z/2)));worst=Math.Max(worst,Far(p));lowest=Math.Min(lowest,p.Y);highest=Math.Max(highest,p.Y);
                    var c=e.ActivityAdapter.Coordinator;does.Add(c.SelectedActivity.ToString());if(e.Layer.Autonomy.Leisure.Active)does.Add("on a leisure walk");if(e.Layer.Autonomy.Leisure.Observation.Active)does.Add("watching something");social|=GardenSocialUses(e);
                }
            }
            GD.Print($"ISLE LIFE: walked {walked:0} m, farthest {worst:0.0}, height {lowest:0.00}..{highest:0.00}, places {string.Join(" ",been.Select(b=>b.Key+" "+b.Value.Count))}, together {social}, does {string.Join(", ",does.OrderBy(d=>d))}");
            Check(worst<MarbleIsle.Edge+.4f && lowest>-.2f,"In two and a half minutes nobody left the island");Check(been.Values.All(b=>b.Count>=4) && walked>60,"Everybody moves about");Check(social,"They meet each other here too");
            // Somebody hungry finds a fruit under one of the two small trees and eats it.
            var trees=GardenTrees;Check(trees.Length==4 && trees.All(t=>t.CanShake),"The four fruit trees bear fruit");foreach(var t in trees)t.Shake();
            foreach(var n in names){Node(n).Tamagochi!.Fullness=22;Node(n).Tamagochi!.Energy=90;}
            bool dropped=false,meal=false;float before=names.Sum(n=>Node(n).Tamagochi!.Fullness);string eater="";
            for(int i=0;i<120*60 && eater=="";i++)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);dropped|=FruitSlots().Any(s=>s.HasFruitOnGround);
                foreach(var n in names){meal|=Node(n).Layer.Autonomy.Interests.HasMeal;if(Node(n).Tamagochi!.Fullness>24)eater=n;}
            }
            Check(dropped && FruitSlots().All(s=>Far(s.FruitPosition)<MarbleIsle.Edge && s.FruitPosition.Y>-.1f),"The fruit falls on the lawn");
            Check(meal && eater!="","Hungry "+eater+" ate on the island: "+string.Join(" ",names.Select(n=>$"{n} {Node(n).Tamagochi!.Fullness:0} {Node(n).ActivityAdapter.Coordinator.SelectedActivity}")));
            Engine.PhysicsTicksPerSecond=60;Engine.TimeScale=1;
            // The water: dolphins by day, a light for each resident by night. Time runs by hand here.
            var wonders=world.GetNode<IsleWonders>("IsleWonders");wonders.SetProcess(false);int leaps=wonders.Leaps;float top=-9,close=99;
            for(int i=0;i<90*30;i++){wonders.Advance(1/30f,0);if(wonders.Dolphin is {} d){top=Math.Max(top,d.Y);close=Math.Min(close,Far(d));}}
            Check(wonders.Leaps>leaps && top>.6f && close>MarbleIsle.Edge+3 && wonders.Lights==0,$"By day dolphins leap ({wonders.Leaps-leaps} times, {top:0.0} m high, never nearer than {close:0} m)");
            var rail=new Vector3(MarbleIsle.Edge-1,0,0);bool Sees(Vector3 p)=>TamagochiPerception.Check(Node("Fern"),p,observerPosition:rail).Visible;Check(Sees(MarbleIsle.SeaFocus(rail)),"The sea can be seen between the posts of the balustrade");
            var gazer=Node("Fern");gazer.Position=new(MarbleIsle.Edge-1.8f,.02f,.6f);var watch=new TamagochiGardenObservation();watch.Bind(world,WorldCatalog.Isle,"check",1000);watch.Bind(world,WorldCatalog.Isle,"check",1100);Check(watch.Targets(gazer).Any(t=>t.Kind==GardenObservationKind.Sea),"The Pets find the sea worth watching");
wonders.LeapNow(Mathf.Pi/2);for(int i=0;i<20;i++)wonders.Advance(1/30f,0);Check(wonders.Catch(rail) is {} eye && eye.DistanceTo(wonders.Dolphin!.Value)<.01f && Sees(eye) && wonders.Catch(-rail)==null,"Whoever looks out over the sea there follows the dolphin with the eyes");
            for(int i=0;i<12*30;i++)wonders.Advance(1/30f,0);leaps=wonders.Leaps;for(int i=0;i<60*30;i++)wonders.Advance(1/30f,1);
            Check(wonders.Catch(rail) is {} far && far.Y<0 && Sees(far),"and at night the nearest light");Check(wonders.Lights==4 && wonders.LightPlaces.All(p=>Far(p)>MarbleIsle.Edge+3 && Far(p)<MarbleIsle.Edge+26.6f) && wonders.Leaps<=leaps+4,"By night a light drifts out for each of the four who live here");
            for(int i=0;i<10*30;i++)wonders.Advance(1/30f,0);Check(wonders.Lights==0,"In the morning the lights are gone");wonders.SetProcess(true);
            Save();var saved=SaveStore.Load(savePath,out _);Check(saved.GardenEggs.Count(e=>e.Home==WorldCatalog.Isle)==4 && saved.GardenEggs.Single(e=>e.Id=="isle-e").Home==null,"The save remembers who lives where");
            Go("isle-plaza");await Steps(2);Go("plaza-garden");await Steps(4);Check(GardenResidents.Select(e=>e.Tamagochi!.Name).SequenceEqual(new[]{"Grim"}) && NavigationContext.Garden.GardenPond,"Back in Mori Garden its own rules hold and Lily has moved out");
            if(review)
            {
                Go("garden-plaza");await Steps(2);SetProcess(false);foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;
                async System.Threading.Tasks.Task Shot(string file,Vector3 from,Vector3 to,double clock=60,float fov=55)
                {
                    camera.Fov=fov;camera.GlobalPosition=from;camera.LookAt(to);pet.GardenSeconds=clock;gardenSky.Advance(clock,LivingGarden);horizonLightWait=0;UpdateHorizon(1);
                    for(int i=0;i<4;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,file+".jpg"),.93f);
                }
                player.Position=new(2,0,3);await Shot("0-plaza-gate",new(1.5f,2.2f,3),new(0,1.9f,10));
                Go("plaza-isle");await Steps(30);HideNameTags();MeadowWeather.Clear();player.Position=new(.6f,.02f,-11.2f);
                await Shot("1-arrival",new(0,2.4f,-15.6f),new(0,2.0f,0));await Shot("2-over",new(-17,14,-21),new(0,0,1));await Shot("3-fountain",new(4.6f,2.2f,-7.4f),new(0,2.1f,0),60,50);
                await Shot("4-statue",new(3.4f,1.7f,-3.3f),new(5.2f,1.55f,-5.2f),60,45);await Shot("5-statue-b",new(-3.5f,1.7f,3.2f),new(-5.2f,1.55f,5.2f),60,45);await Shot("5-statue-c",new(3.5f,1.7f,3.3f),new(5.2f,1.55f,5.2f),60,45);await Shot("5-statue-d",new(-3.5f,1.7f,-3.2f),new(-5.2f,1.55f,-5.2f),60,45);
                await Shot("5-tree",new(4.6f,2.0f,-9.4f),new(9.4f,1.7f,-3.1f));await Shot("6-sea",new(12.4f,1.7f,1.2f),new(40,.6f,-3));await Shot("7-temple",new(4.4f,2.3f,8.2f),new(0,2.2f,14.2f));await Shot("8-top",new(1.4f,4.3f,-2.7f),new(0,4.05f,0),60,34);
                await Shot("9-dusk",new(-7,3.2f,-15),new(0,1.6f,0),252);await Shot("9-night",new(8.5f,2.6f,-13),new(0,1.7f,0),355);
                var show=world.GetNode<IsleWonders>("IsleWonders");show.SetProcess(false);for(int i=0;i<70*30;i++)show.Advance(1/30f,1);
                await Shot("9-lights",new(15.4f,2.6f,1.2f),new(40,-3.5f,-1),355);await Shot("9-lights-near",new(17,1.6f,4),new(24,-1.0f,0),355);
                for(int i=0;i<10*30;i++)show.Advance(1/30f,0);show.LeapNow(Mathf.Pi/2);for(int i=0;i<29;i++)show.Advance(1/30f,0);await Shot("8-dolphins",new(14.4f,1.9f,1.2f),new(30,.4f,0),60,40);
            }
            GD.Print($"ISLE_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("ISLE_CHECK_FAILED: "+error);GD.Print("ISLE_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}

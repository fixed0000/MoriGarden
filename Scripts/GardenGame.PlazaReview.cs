using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--plaza-review`: the plaza from all sides, empty and with a gallery of one's own. `--gate-views` first makes the pictures
// that stand in the gates (Assets/Plaza), from the places themselves.
public partial class GardenGame
{
    private bool plazaReviewStarted;
    private void RunPlazaReview(){if(plazaReviewStarted)return;plazaReviewStarted=true;ReviewPlaza();}
    private void DressPlaza()=>world.GetNodeOrNull<PlazaHall>("PlazaHall")?.Show(pet,ExpeditionPhotos.Folder(savePath));
    private async void ReviewPlaza()
    {
        try
        {
            SetPhysicsProcess(false);string folder=ProjectSettings.GlobalizePath("res://artifacts/plazapics/");Directory.CreateDirectory(folder);Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("PLAZA: "+text);}
            async System.Threading.Tasks.Task<Image> Shot(Vector3 from,Vector3 to,float fov=60)
            {
                camera.Fov=fov;player.Visible=false;for(int i=0;i<6;i++){camera.GlobalPosition=from;camera.LookAt(to);gardenHudRoot.Hide();fpsLabel?.Hide();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);return GetViewport().GetTexture().GetImage();
            }
            SetupStadiumDemo();stadium?.Leave();petZone=GardenZone.Garden;pet.GardenSeconds=60;friend.Visible=false;
            if(OS.GetCmdlineUserArgs().Contains("--gate-views"))
            {
                string views=ProjectSettings.GlobalizePath("res://Assets/Plaza/");Directory.CreateDirectory(views);
                foreach(var (area,from,to,fov) in new (string,Vector3,Vector3,float)[]{("garden",new(2,2.6f,5),new(-10,3.4f,-16),58),("coastal-cove",new(-11,4.6f,-13),new(1,.6f,5),60),(WorldCatalog.Isle,new(4.6f,2.6f,-9.4f),new(-.3f,2.1f,1),56),
                    ("stadium",new(0,2.6f,-7.6f),new(0,1.5f,4),62),(WorldCatalog.Academy,new(1.4f,2.2f,-5),new(0,1.1f,5),62),(WorldCatalog.Meadow,new(0,3.4f,17),new(2,2.4f,-14),58)})
                {
                    if(WorldCatalog.Default.IsExpedition(area))travel.ExpeditionArea=area;SwitchZone(WorldTravel.Zone(area));foreach(var label in world.FindChildren("*",nameof(Label3D),true,false).OfType<Label3D>())if(label.Billboard==BaseMaterial3D.BillboardModeEnum.Enabled)label.Visible=false;
                    if(zone==GardenZone.Expedition)foreach(var c in expeditionTeam?.Members.ToArray() ?? Array.Empty<ExpeditionCompanion>())c.Body.Visible=false;friend.Visible=false;player.Position=from+Vector3.Up*9;
                    var image=await Shot(from,to,fov);int h=image.GetHeight(),w=(int)(h*3.25f/3.8f);image=image.GetRegion(new((image.GetWidth()-w)/2,0,w,h));image.Resize(657,768,Image.Interpolation.Lanczos);image.SaveJpg(views+area+".jpg",.88f);
                }
            }
            Check(new[]{"garden","coastal-cove",WorldCatalog.Isle,"stadium",WorldCatalog.Academy,WorldCatalog.Meadow}.All(a=>PortalArt.GateView(a)!=null),"every gate has its view");
            SwitchZone(GardenZone.Lobby);var hall=world.GetNode<PlazaHall>("PlazaHall");Check(hall.Shown==0,"a new garden: views of the places hang on the walls");
            (string,Vector3,Vector3)[] looks={("0-arrival",new(0,2.3f,-10.2f),new(0,1.7f,2)),("1-west",new(1.5f,1.9f,0),new(-11,1.9f,0)),("2-shop",new(-3,1.7f,5.4f),new(-6,1.5f,10)),("3-over",new(11.6f,5.6f,-11.4f),new(-2,.4f,2)),("4-east",new(-1.5f,1.9f,0),new(11,1.9f,0)),("5-wall",new(7.6f,2.2f,1.4f),new(12.6f,2.4f,-1.2f)),("6-news",new(6,3.0f,8.9f),new(6,3.0f,11.6f)),("7-corner",new(-9.4f,1.9f,-9),new(-12,1.4f,-11.4f))};
            foreach(var (name,from,to) in looks)(await Shot(from,to,62)).SavePng(folder+name+".png");
            // A gallery of one's own: drawings of two Pets and one picture from a walk.
            int made=0;foreach(var member in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!)))for(int i=0;i<3;i++)
                member.Drawings.Add(new TamagochiDrawingRecord{Id=$"plaza-{made}",AuthorName=member.Name,AuthorId=made<3 ? "main" : "r"+made/3,Theme=TamagochiDrawingThemes.All[made%TamagochiDrawingThemes.All.Count],Level=3+made%3,Seed=4100+made*37,CreatedAt=100+made++});
            string photos=ExpeditionPhotos.Folder(savePath);ExpeditionPhotos.Save(photos,ExpeditionPhotos.Crop(PortalArt.GateView(WorldCatalog.Meadow)!.GetImage()),new("Windfall Meadow",new[]{"Mori"},"at noon","now"));
            SwitchZone(GardenZone.Garden);SwitchZone(GardenZone.Lobby);hall=world.GetNode<PlazaHall>("PlazaHall");var clock=System.Diagnostics.Stopwatch.StartNew();DressPlaza();long took=clock.ElapsedMilliseconds;GD.Print($"PLAZA: hanging the gallery takes {took} ms");Check(took<200,"entering does not wait for the chalk");for(int i=0;i<600 && !hall.Ready;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);Check(hall.Ready,"every drawing is hung in the end");Check(hall.Shown==8,$"{made} drawings and a picture of a walk: the gallery shows {hall.Shown}");
            foreach(var (name,from,to) in new (string,Vector3,Vector3)[]{("8-gallery",new(6.8f,2.4f,-3),new(12.6f,2.7f,-.4f)),("9-gallery",new(-7.4f,2.3f,3.4f),new(-12.6f,2.7f,2.6f))})(await Shot(from,to,62)).SavePng(folder+name+".png");
            // Every corner can be walked into, and nobody is let out.
            foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1}){var corner=KeepInZone(GardenZone.Lobby,new(x*12,0,z*11.4f));Check(corner.DistanceTo(new(x*12,0,z*11.4f))<.01f,$"The corner {x} {z} belongs to the hall");}
            Check(Mathf.Abs(KeepInZone(GardenZone.Lobby,new(40,0,0)).X)<12.5f,"The walls hold");
            // Coming out of a gate the camera is on the player's side of it.
            foreach(var route in WorldCatalog.Default.Routes.Where(r=>r.To=="plaza" && r.From!="garden"))
            {
                var gate=WorldTravel.Point(WorldCatalog.Default.Routes.First(r=>r.From=="plaza" && r.To==route.From).Entrance);var at=WorldTravel.Point(route.Arrival);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                cameraRig.Yaw=route.ArrivalYaw+Mathf.Pi;cameraRig.Follow(at,0,true);var eye=cameraRig.View.GlobalPosition;var outward=(at-gate).Normalized();float side=(eye-gate).Dot(outward),far=eye.DistanceTo(at);Check(side>.2f && far>1.8f,$"From {route.From}: the camera stands {side:0.0} m before the gate, {far:0.0} m from the player");
            }
            // The ways to all gates are free.
            var space=world.GetWorld3D().DirectSpaceState;foreach(var gate in new Vector3[]{new(0,.5f,-9.6f),new(0,.5f,9.6f),new(10.2f,.5f,6),new(-10.2f,.5f,6),new(10.2f,.5f,-6),new(-10.2f,.5f,-6),ZoneArt.PlazaShop+new Vector3(0,.5f,-1.2f)})
                Check(space.IntersectRay(PhysicsRayQueryParameters3D.Create(new(0,.5f,1),gate,1)).Count==0,$"a free way to {gate}");
            GD.Print($"PLAZA_REVIEW_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("PLAZA_REVIEW_FAILED: "+e);GetTree().Quit(1);}
    }
}

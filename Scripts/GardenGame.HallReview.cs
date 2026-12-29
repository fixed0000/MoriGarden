using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--hall-review`: the place in front of the competitions, empty at first and with everything won; checks what it shows.
public partial class GardenGame
{
    private bool hallReviewStarted;
    private void RunHallReview(){if(hallReviewStarted)return;hallReviewStarted=true;ReviewHall();}
    private async void ReviewHall()
    {
        try
        {
            SetPhysicsProcess(false);string folder=ProjectSettings.GlobalizePath("res://artifacts/hallpics/");Directory.CreateDirectory(folder);Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("HALL: "+text);}
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to,float fov=60)
            {
                camera.Fov=fov;for(int i=0;i<5;i++){camera.GlobalPosition=from;camera.LookAt(to);gardenHudRoot.Hide();fpsLabel?.Hide();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(folder+name+".png");
            }
            SetupStadiumDemo();stadium?.Leave();pet.GardenSeconds=60;pet.Stadium.Won.Clear();foreach(var p in ExpeditionRoster.Available(pet)){p.State.Athletics.Results.Clear();p.State.Athletics.Medals.Clear();}
            SwitchZone(GardenZone.Stadium);var hall=world.GetNode<StadiumHall>("StadiumHall");Check(hall.MedalsShown==0 && hall.StarsShown==0,"a new garden: no medal and no star");
            await Shot("0-new",new(0,2.6f,-8.6f),new(0,1.5f,4));
            foreach(var c in SportsCatalog.In(SportsCatalog.Beginner))for(int l=1;l<=3;l++)pet.Stadium.Won.Add($"race-{c.Id}-{l}");foreach(var c in SportsCatalog.In(SportsCatalog.Jewel))for(int l=1;l<=(c.Id=="onyx" ? 3 : 5);l++)pet.Stadium.Won.Add($"race-{c.Id}-{l}");
            var team=ExpeditionRoster.Available(pet).ToArray();for(int i=0;i<4;i++)team[i%team.Length].State.Athletics.Medals.Add(JewelMedals.All[i].Id);
            SwitchZone(GardenZone.Garden);SwitchZone(GardenZone.Stadium);hall=world.GetNode<StadiumHall>("StadiumHall");Check(hall.MedalsShown==4 && hall.StarsShown==40,$"what has been won is on show: {hall.MedalsShown} medals, {hall.StarsShown} stars");
            await Shot("1-arrival",new(0,2.6f,-8.6f),new(0,1.5f,4));await Shot("2-over",new(-13,9.5f,-13),new(0,.4f,6));await Shot("3-medals",new(0,1.9f,8.2f),new(0,1.25f,14),62);await Shot("4-boards",new(4.4f,1.8f,1.4f),new(9.2f,1.4f,4.2f));
            await Shot("5-beginner",new(-4.6f,1.8f,-2),new(-9.4f,1.4f,1));await Shot("6-desk",new(1.6f,1.7f,1.2f),new(0,1.7f,5));await Shot("7-stands",new(6,3.2f,16),new(22,2.6f,28));await Shot("8-medal",new(2.6f,1.7f,11.2f),new(3.7f,1.5f,13.2f),40);
            pet.GardenSeconds=355;gardenSky.Advance(pet.GardenSeconds,false);await Shot("9-evening",new(0,2.6f,-8.6f),new(0,1.5f,4));
            // Nothing stands in the way from the gate to the desk and round it to the medals.
            var probe=new Vector3(0,.5f,-7);var space=world.GetWorld3D().DirectSpaceState;foreach(var to in new[]{new Vector3(0,.5f,3.2f),new Vector3(-3.4f,.5f,4),new Vector3(-3.2f,.5f,10.5f),new Vector3(3.2f,.5f,10.5f),new Vector3(3.4f,.5f,2)})
            {Check(space.IntersectRay(PhysicsRayQueryParameters3D.Create(probe,to,1)).Count==0,$"free way to {to}");probe=to;}
            stadium!.Start(team[0].Id,"race-crab-pool-1");Check(!hall.Visible,"during a race the hall is not drawn");stadium.Leave();Check(hall.Visible,"and it is back afterwards");
            GD.Print($"HALL_REVIEW_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("HALL_REVIEW_FAILED: "+e);GetTree().Quit(1);}
    }
}

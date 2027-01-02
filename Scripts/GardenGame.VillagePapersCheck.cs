using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool villagePapersStarted;
    // Who has the character for it throws the papers of the research centre about, a careful one gathers them, others let them lie.
    private async void RunVillagePapersCheck()
    {
        if(villagePapersStarted)return;villagePapersStarted=true;bool drawn=DisplayServer.GetName()!="headless";
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            void Check(bool ok,string text){if(!ok)throw new Exception(text);GD.Print("VILLAGE_PAPERS: "+text);}
            int fast=drawn ? 3 : 8;Engine.MaxFps=0;Engine.PhysicsTicksPerSecond=60*fast;Engine.TimeScale=fast;Engine.MaxPhysicsStepsPerFrame=16;
            pet.GardenSeconds=125;SwitchZone(GardenZone.Village);friend.Visible=false;player.Position=VillagePlan.On(4,24);gardenSky.Advance(pet.GardenSeconds,true);MeadowWeather.Clear();
            async Task Frames(float seconds,Func<bool>? until=null){for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async Task Shot(string name,Vector3 eye,Vector3 target)
            {
                if(!drawn)return;gardenHudRoot.Hide();fpsLabel.Hide();player.Visible=false;double scale=Engine.TimeScale;Engine.TimeScale=.05f;
                for(int i=0;i<3;i++){camera.Fov=56;camera.GlobalPosition=VillagePlan.Centre*eye;camera.LookAt(VillagePlan.Centre*target);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(directory,name+".png"));Engine.TimeScale=scale;player.Visible=true;
            }
            var all=GardenResidents;GardenEgg One(string id)=>all.Single(r=>r.Data.Id==id);var office=VillagePapers.Here!;var pip=One("village-pip");var mallow=One("village-mallow");var fern=One("village-fern");
            Check(VillagePapers.Mischief(pip.Tamagochi!)>=32 && VillagePapers.Mischief(mallow.Tamagochi!)<0 && VillagePapers.Care(mallow.Tamagochi!)>=28,"The Pets of the village have natures of their own");
            Check(office.Wish(new PetState(),"x")==VillagePapers.Deed.None && office.Wish(mallow.Tamagochi!,"y")==VillagePapers.Deed.None,"Without the character for it, or without a mess, nobody does anything");
            foreach(var r in all){r.Tamagochi!.Energy=90;r.Tamagochi.Fullness=90;r.Tamagochi.Fun=60;r.Layer.Autonomy.Leisure.Cancel(r.Art,"Checks");}
            foreach(var r in all.Where(r=>r!=pip && r!=mallow && r!=fern))r.Position=VillagePlan.On(-12,-4);
            async Task Visit(GardenEgg who,Func<bool> until)
            {
                who.Layer.Autonomy.Leisure.Cancel(who.Art,"Checks");who.Position=VillagePlan.In(VillagePlan.Centre,0,3.1f);who.Velocity=Vector3.Zero;await Frames(.3f);
                for(int tries=0;tries<12 && !until();tries++){if(who.Layer.Autonomy.Leisure.CurrentDestinationId?.EndsWith("research-centre")!=true){who.Layer.Autonomy.Leisure.Cancel(who.Art,"Checks");who.Layer.Autonomy.Leisure.Begin(LeisureDestinationCatalog.Find("tamagochi-village/leisure/research-centre")!);}await Frames(6,until);var l=VillagePlan.Centre.AffineInverse()*who.Position;GD.Print($"PAPERS_WAY {who.Tamagochi!.Name} {l.X:0.0},{l.Y:0.00},{l.Z:0.0} {who.Layer.Autonomy.Leisure.CurrentDestinationId} stop {who.Layer.Autonomy.Leisure.WaypointIndex} {who.ActivityAdapter.Coordinator.SelectedActivity} wish {office.Wish(who.Tamagochi,who.Data.Id)} fail {who.Layer.Autonomy.Leisure.LastFailureReason}");}
            }
            await Visit(pip,()=>office.Scattered>0);Check(office.Scattered==1 && office.Loose is >=6 and <=13,$"Pip throws an armful of paper up: {office.Loose} sheets");
            await Frames(.35f);await Shot("1-throw",new(.4f,1.35f,2.6f),new(-2.5f,.75f,.5f));await Frames(3);await Shot("2-mess",new(.3f,1.6f,2.3f),new(-2.5f,.1f,.3f));
            Check(office.Wish(pip.Tamagochi!,"village-pip")==VillagePapers.Deed.None,"Once is enough for a while");
            fern.Tamagochi!.Personality=new();Check(office.Wish(fern.Tamagochi,"village-fern")==VillagePapers.Deed.None,"An even character walks past the mess");
            pip.Layer.Autonomy.Leisure.Cancel(pip.Art,"Checks");pip.Position=VillagePlan.On(0,0);int before=office.Loose;
            await Visit(mallow,()=>office.Gathered>0);await Frames(1.6f);await Shot("3-gather",new(.2f,1.2f,2.2f),new(-2.5f,.25f,.5f));await Frames(3);
            Check(office.Gathered==1 && office.Loose==Math.Max(0,before-16),"Mallow puts them together again");
            for(int i=0;i<4;i++){pip.Tamagochi!.History.Seconds+=VillagePapers.Again+1;int was=office.Scattered;await Visit(pip,()=>office.Scattered>was);}
            Check(office.Count<=44 && office.Scattered>=3,$"However often, there are never too many sheets: {office.Count} after {office.Scattered} times");
            GD.Print("VILLAGE_PAPERS_CHECK_OK");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("VILLAGE_PAPERS_CHECK_FAILED: "+error);GetTree().Quit(1);}
    }
}

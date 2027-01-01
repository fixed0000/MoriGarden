using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool villageLifeStarted;
    // The Pets of the village live by themselves: they walk, play, eat, go in when it rains and lie down in a nest.
    private async void RunVillageLifeCheck()
    {
        if(villageLifeStarted)return;villageLifeStarted=true;bool drawn=DisplayServer.GetName()!="headless";
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            void Check(bool ok,string text){if(!ok)throw new Exception(text);GD.Print("VILLAGE_LIFE: "+text);}
            pet.GardenSeconds=60;SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Village);friend.Visible=false;player.Position=VillagePlan.On(4,24);
            int fast=drawn ? 4 : 10;Engine.MaxFps=0;Engine.PhysicsTicksPerSecond=60*fast;Engine.TimeScale=fast;Engine.MaxPhysicsStepsPerFrame=16;
            async Task Seconds(float s,Func<bool>? until=null,Action? each=null)
            {
                for(int i=0;i<s*60 && until?.Invoke()!=true;i++)
                {
                    pet.GardenSeconds+=1/60d;AdvanceGardenWeather(1/60f);each?.Invoke();if(i%4==0)gardenSky.Advance(pet.GardenSeconds,true);
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                }
            }
            async Task Shot(string name,Vector3 eye,Vector3 target)
            {
                if(!drawn)return;gardenHudRoot.Hide();fpsLabel.Hide();player.Visible=false;double scale=Engine.TimeScale;Engine.TimeScale=.02f;
                for(int i=0;i<3;i++){camera.Fov=58;camera.GlobalPosition=eye;camera.LookAt(target);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(directory,name+".png"));Engine.TimeScale=scale;player.Visible=true;
            }
            var locals=GardenResidents;var map=GroundMap.For(WorldCatalog.Village)!;
            string All()=>string.Join(" | ",locals.Select(l=>$"{l.Tamagochi!.Name} {l.Position.X:0.0},{l.Position.Y:0.00},{l.Position.Z:0.0} {l.ActivityAdapter.Coordinator.SelectedActivity} {l.Layer.Autonomy.Leisure.CurrentDestinationId} {l.Layer.Autonomy.Rest.NestId} {l.Layer.Autonomy.Rest.LastFailureReason} {l.Layer.Autonomy.Interests.Target?.Name} {l.Layer.Autonomy.Interests.Target?.Position}"));
            foreach(var l in locals){var s=l.Tamagochi!;s.Energy=s.Fullness=90;s.Fun=40;}
            // One of them is grown, one afraid of rain: both kinds use the same houses.
            locals[3].Tamagochi!.Stage=PetState.Adult;ImportedTamagochi.ApplyDevelopment(locals[3].Art,locals[3].Tamagochi!);
            var seen=new HashSet<string>();var walked=locals.ToDictionary(l=>l,_=>0f);var before=locals.ToDictionary(l=>l,l=>l.Position);int lost=0,below=0;
            void Watch(){foreach(var l in locals){walked[l]+=new Vector2(l.Position.X-before[l].X,l.Position.Z-before[l].Z).Length();before[l]=l.Position;if(l.ActivityAdapter.Coordinator.SelectedActivity is {} a)seen.Add(a.ToString());if(l.Layer.Autonomy.Leisure.CurrentDestinationId is {} d)seen.Add(d);
                if(new Vector2(l.Position.X,l.Position.Z).Length()>34 && Mathf.Abs(l.Position.X)>4)lost++;if(l.Position.Y<VillagePlan.Floor(l.Position.X,l.Position.Z,l.Position.Y)-.25f)below++;}}
            MeadowWeather.Clear();await Seconds(100,each:Watch);
            Check(lost==0 && below==0 && walked.Values.All(w=>w>4),"All walk about and stay in the village: "+string.Join(", ",walked.Select(w=>$"{w.Key.Tamagochi!.Name} {w.Value:0} m"))+" :: "+All()+" "+string.Join("/",locals.Select(l=>l.Tamagochi!.Stage+l.Tamagochi.CanAct)));
            Check(seen.Count>=4,"They choose different things: "+string.Join(", ",seen));
            // Hungry beside the grove.
            var hungry=locals[0];hungry.Position=VillagePlan.In(VillagePlan.Hall,4.2f,-1.0f);hungry.Tamagochi!.Fullness=22;hungry.Tamagochi.Energy=90;
            await Seconds(70,()=>hungry.Tamagochi.Fullness>32);Check(hungry.Tamagochi.Fullness>32,"A hungry one finds the fruit on the low step by itself: "+hungry.Tamagochi.Fullness.ToString("0")+" :: "+All()+string.Join(",",GardenTrees.Where(t=>t.IsFeeder).Select(t=>$"{t.Position} ground {t.HasFruitOnGround} at {t.FruitPosition}")));
            // Rain: nobody has to get wet who does not like it.
            foreach(var l in locals){l.Tamagochi!.Energy=90;l.Tamagochi.Fullness=90;l.Tamagochi.Aggressiveness=-70;l.Tamagochi.Personality=new(){Energetic=-90,Carefree=-80};}
            var starts=new[]{new Vector3(0,0,1),new(-9,0,8.5f),new(11,0,5.4f),new(14,0,15)};for(int i=0;i<4;i++){locals[i].Layer.Autonomy.Leisure.Cancel(locals[i].Art,"Checks");locals[i].Position=VillagePlan.On(starts[i].X,starts[i].Z);}
            bool Play(GardenEgg l)=>l.Layer.Autonomy.Leisure.Weather.Shelters>0;
            MeadowWeather.Turn(MeadowWeather.Phase.Gathering,4);await Seconds(60,()=>MeadowWeather.Raining);Check(MeadowWeather.Rain>.3f,"It rains in the village");
            RainCover.Gather(world);var rainHaters=locals.Where(l=>WeatherTaste.For(l.Data.Id,l.Tamagochi!).Weather[SkyKind.Rain]<-.2f).ToArray();
            await Seconds(55,()=>rainHaters.Length>0 && rainHaters.All(Play));
            string Felt()=>string.Join(", ",locals.Select(l=>$"{l.Tamagochi!.Name} rain {WeatherTaste.For(l.Data.Id,l.Tamagochi!).Weather[SkyKind.Rain]:0.0} shelters {l.Layer.Autonomy.Leisure.Weather.Shelters} dry {RainCover.Over(l.Position+Vector3.Up*.3f)}"));
            Check(rainHaters.Length>0 && rainHaters.All(l=>Play(l) && RainCover.Over(l.Position+Vector3.Up*.3f)),"Whoever dislikes the rain goes under a roof: "+Felt()+" :: "+All());
            Check(!RainCover.Over(new(0,.3f,3)) && RainCover.Over(VillagePlan.On(1,-18.5f)+Vector3.Up) && RainCover.Over(VillagePlan.Tower+Vector3.Up),"On the square it is wet, in the houses dry");
            await Shot("village-rain",new(-6.5f,2.6f,5.5f),new(1.5f,1.2f,-14));
            foreach(var l in rainHaters){var p=l.Position;var place=map.Places.OrderBy(q=>q.Spot.DistanceTo(p)).First();await Shot("rain-"+l.Tamagochi!.Name,p+((map.Nodes[place.Node]-p) with{Y=0}).Normalized()*2.3f+Vector3.Up*.9f,p+Vector3.Up*.3f);}
            MeadowWeather.Clear();
            // Tired in the evening: each finds its own place, in the houses as well as in the old corners.
            pet.GardenSeconds=Math.Ceiling(pet.GardenSeconds/600)*600+310;gardenSky.Advance(pet.GardenSeconds,true);
            starts=new[]{new Vector3(0,0,-7),new(-10,0,8),new(-11.6f,0,-3.4f),VillagePlan.In(VillagePlan.Centre,2.6f,-.8f)};
            // Somebody already lies in both beds downstairs in the research centre: the fourth one has to climb the stair.
            var taken=new[]{"centre-hall","centre-lab"}.Select(id=>{var body=new CharacterBody3D{Position=map.Places.Single(p=>p.Id==id).Spot};body.AddChild(new CollisionShape3D{Shape=new SphereShape3D{Radius=.3f},Position=Vector3.Up*.35f});world.AddChild(body);return body;}).ToArray();await Seconds(.2f);
            for(int i=0;i<4;i++){var l=locals[i];l.Layer.Autonomy.Leisure.Cancel(l.Art,"Checks");l.Layer.Autonomy.Rest.Cancel();l.Position=VillagePlan.On(starts[i].X,starts[i].Z);l.Tamagochi!.Energy=14;l.Tamagochi.Fullness=90;}
            bool Asleep(GardenEgg l)=>l.Layer.Autonomy.IsAsleep(l.Tamagochi);var nests=new Dictionary<GardenEgg,string>();
            await Seconds(75,()=>locals.All(l=>nests.ContainsKey(l)),()=>{foreach(var l in locals)if(Asleep(l) && l.Layer.Autonomy.Rest.NestId is {} id)nests[l]=id;});
            Check(nests.Count==4 && nests.Values.Distinct().Count()==4,"Tired ones walk to a nest or a low bed and sleep, each in its own: "+string.Join(", ",nests.Select(n=>n.Key.Tamagochi!.Name+" "+n.Value))+" :: "+All());
            Check(nests[locals[3]]=="centre-home" && locals[3].Position.Y>VillageCentre.Up-.1f,"With both beds below taken, a grown one climbs the stair to the home: "+nests[locals[3]]);foreach(var body in taken)body.QueueFree();
            Check(nests.All(n=>map.Places.Single(p=>p.Id==n.Value).Spot is var spot && new Vector2(n.Key.Position.X-spot.X,n.Key.Position.Z-spot.Z).Length()<.6f && Mathf.Abs(n.Key.Position.Y-spot.Y)<.15f),"They lie in the nests, not beside them");
            foreach(var (l,id) in nests)
            {
                var place=map.Places.Single(p=>p.Id==id);var back=(map.Nodes[place.Node]-place.Spot) with{Y=0};back=back.Length()<.3f ? Vector3.Back : back.Normalized();await Shot("sleep-"+id,place.Spot+back*2.3f+Vector3.Up*1.25f,place.Spot+Vector3.Up*.2f);
            }
            foreach(var l in locals)l.Tamagochi!.Energy=96;await Seconds(50,()=>locals.All(l=>!Asleep(l)));Check(locals.All(l=>!Asleep(l)),"Rested, they get up again");
            foreach(var l in locals)before[l]=l.Position;foreach(var l in locals)walked[l]=0;await Seconds(45,each:Watch);
            Check(walked.Values.Count(w=>w>1.5f)>=3,"and walk out by themselves: "+string.Join(", ",walked.Select(w=>$"{w.Key.Tamagochi!.Name} {w.Value:0} m"))+" :: "+All());
            Engine.TimeScale=1;GD.Print("VILLAGE_LIFE_CHECK_OK");GetTree().Quit();
        }
        catch(Exception error){Engine.TimeScale=1;GD.PushError("VILLAGE_LIFE_CHECK_FAILED: "+error);GD.Print("VILLAGE_LIFE_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}

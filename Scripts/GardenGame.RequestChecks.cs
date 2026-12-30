using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --requests-check --part=...: things the player found while playing, looked at in the game as it really runs
// (its own frames, only quicker): animals, the way to the balcony and down, the grove of the birches and more.
public partial class GardenGame
{
    private bool requestsCheckStarted;
    private int requestChecks;
    private void Asked(bool ok,string text){if(!ok)throw new Exception(text);requestChecks++;GD.Print("REQUESTS: "+text);}
    private void RunRequestsCheck(){if(requestsCheckStarted)return;requestsCheckStarted=true;CheckRequests();}
    // The real game at several times its speed: every step stays a sixtieth of a second.
    private void Quicken(int times){GetViewport().Disable3D=!Pictures;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);Engine.TimeScale=times;Engine.PhysicsTicksPerSecond=60*times;Engine.MaxPhysicsStepsPerFrame=6;}
    private async Task Live(float seconds,Func<bool>? until=null,Action? each=null)
    {
        for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++){each?.Invoke();await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
    }
    private bool Pictures=>DisplayServer.GetName()!="headless" && OS.GetEnvironment("MORI_PICTURES")=="1";
    private async Task Picture(string name,Vector3 from,Vector3 to,float fov=50)
    {
        if(!Pictures)return;
        var eye=new Camera3D{Fov=fov};AddChild(eye);eye.GlobalPosition=from;eye.LookAt(to);eye.MakeCurrent();gardenHudRoot.Visible=false;
        for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Path.GetDirectoryName(savePath)!,name+".png"));
        camera.MakeCurrent();eye.QueueFree();
    }
    private void Press(Key key)=>_UnhandledKeyInput(new InputEventKey{PhysicalKeycode=key,Pressed=true});
    private async void CheckRequests()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);cinema.Close();GD.Seed(11);
            string part=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--part="))?[7..] ?? "";
            pet.GardenEggs.Clear();pet.Name="Mori";
            if(part is "animals")await AskAnimals();
            else if(part is "climb")await AskClimb();
            else if(part is "ramp")await AskRamp();
            else if(part is "grove")await AskGrove();
            else if(part is "bridge")await AskBridge();
            else if(part is "school")await AskSchool();
            else if(part is "home")await AskHome();
            else if(part is "fruit")await AskFruit();
            else if(part is "shell")await AskShell();
            else if(part is "card")await AskCard();
            else if(part is "gait")await AskGait();
            else if(part is "sounds"){TamagochiSounds.SnoreSound().SaveToWav(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,"snore.wav"));TamagochiSounds.FountainLoop.SaveToWav(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,"fountain.wav"));Asked(true,"Written");}
            else if(part is "prints")await AskPrints();
            else if(part is "words")await AskWords();
            else if(part is "dawn")await AskDawn();
            else if(part is "isle")await AskIsle();
            else if(part is "busy")await AskBusy();
            else if(part is "week")await AskPlaying();
            else throw new Exception("Unknown part "+part);
            GD.Print($"REQUESTS_CHECK_OK: {part} {requestChecks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("REQUESTS_CHECK_FAILED: "+error);GD.Print("REQUESTS_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
    private static void Hatch(PetState p){p.Bond=80;p.Energy=p.Fullness=95;p.Joy=p.Fun=70;}
    private float SurfaceUnder(Vector3 at,float above=.5f,Godot.Collections.Array<Rid>? without=null)
    {
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*above,at+Vector3.Down*3,1,without ?? new()));
        return hit.Count==0 ? float.NaN : ((Vector3)hit["position"]).Y;
    }

    // Every animal goes its own way, on the ground, and stays to be seen wherever it was put.
    private async Task AskAnimals()
    {
        Quicken(8);await Live(1);
        var animals=GardenAnimals.ToArray();var tracks=animals.ToDictionary(a=>a,_=>new List<Vector3>());
        float worst=0;string where="";
        void Look(){foreach(var a in animals){var p=a.Position;tracks[a].Add(p);if(a.Flying)continue;float ground=SurfaceUnder(p,.35f);if(GardenArt.IsPondWater(p with{Y=0}) && p.Y<0)continue;float off=Mathf.Abs(p.Y-ground);if(!(off<worst)){if(off>worst || float.IsNaN(off)){worst=float.IsNaN(off) ? 9 : off;where=$"{a.AnimalName} at {p} ground {ground}";}}}}
        await Live(90,each:Look);
        Asked(worst<.12f,$"Feet on the ground: at most {worst:0.00} m off ({where})");
        // The shape of the way: its steps turned to the same start and compared.
        foreach(var a in animals)
        {
            var way=tracks[a];float gone=0;for(int i=1;i<way.Count;i++)gone+=FlatDistance(way[i],way[i-1]);var turns=0;for(int i=120;i<way.Count-60;i+=60){var x=way[i]-way[i-60];var y=way[i+60]-way[i];x.Y=y.Y=0;if(x.Length()>.05f && y.Length()>.05f && x.Normalized().Dot(y.Normalized())<.9f)turns++;}
            int still=0;for(int i=1;i<way.Count;i++)if(FlatDistance(way[i],way[i-1])<.0005f)still++;
            GD.Print($"ANIMAL {a.AnimalName}: {gone:0.0} m, at rest {100f*still/way.Count:0} %, reach {way.Max(p=>FlatDistance(p,a.Home)):0.0} m, turns {turns}");
            if(gone<1.2f || way.Max(p=>FlatDistance(p,a.Home))<.8f)throw new Exception(a.AnimalName+" hardly moves");
        }
        float Alike(List<Vector3> x,List<Vector3> y){float sum=0;int n=0;for(int i=0;i<Math.Min(x.Count,y.Count);i+=30,n++)sum+=FlatDistance(x[i]-x[0],y[i]-y[0]);return sum/n;}
        float nearest=9;for(int i=0;i<animals.Length;i++)for(int j=i+1;j<animals.Length;j++)nearest=Mathf.Min(nearest,Alike(tracks[animals[i]],tracks[animals[j]]));
        Asked(nearest>.35f,$"No two go the same way: the most alike are {nearest:0.00} m apart on average");
        // On the slab of the way up to the balcony, on a ledge, on the balcony.
        foreach(var (name,at) in new[]{("the ramp",GardenArt.BalconyRampStart.Lerp(GardenArt.BalconyRampEnd,.5f)+Vector3.Forward*.3f),("the landing",GardenArt.BalconyLanding),("the balcony",GardenArt.Balcony),("the first rock",GardenArt.Ledges[0].Center+Vector3.Up*.4f),("the foot of the ramp",GardenArt.BalconyRampStart+Vector3.Right*.3f)})
            {
                float top=SurfaceUnder(at,1.2f);worst=0;where="";foreach(var a in animals){a.Position=at with{Y=top+.5f};a.ReleaseHere(top);}
                await Live(16,each:()=>{foreach(var a in animals){var p=a.Position;if(a.Flying)continue;float ground=SurfaceUnder(p,.45f),off=float.IsNaN(ground) ? 9 : Mathf.Abs(p.Y-ground);if(off>worst && p.Y<=top+.05f && a.Roams){worst=off;where=$"{a.AnimalName} {p} ground {ground:0.00}";}}});
                if(animals.Any(a=>!a.Visible) || worst>.17f)throw new Exception($"On {name}: {worst:0.00} m off the stone, {where}");
                GD.Print($"ANIMAL on {name}: {worst:0.00} m, "+string.Join(", ",animals.Select(a=>$"{a.AnimalName} went {FlatDistance(a.Position,at):0.0} m to y {a.Position.Y:0.00}")));
            }
        Asked(true,"Put on the ramp, the landing, the balcony and the rocks, all of them stay on the stone, in sight");
    }

    // Up over the stone in the water and down from the balcony into the pond, never onto the island.
    private async Task AskClimb()
    {
        Quicken(4);await Live(1);var island=new Vector3(-13.2f,0,-10.8f);
        foreach(var (name,power,fly,wings) in new[]{("weak",0,0,false),("strong",900,0,false),("winged",120,900,true),("poor flier",0,160,true),("great flier",200,2600,true)})
        {
            Hatch(pet);pet.Power=power;pet.Fly=fly;pet.Swim=300;pet.Run=300;pet.Stamina=400;
            MainLayer.Motion.Reset();moriAutonomy.Rest.Cancel();friend.Position=new(1.9f,.02f,-9.2f);friend.ResetPhysicsInterpolation();
            float leap=0;Vector3 from=friend.Position;bool air=false,rail=false,stone=false;string fall="";Vector3? down=null;float t=0;SetPhysicsProcess(false);
            var motion=MainLayer.Motion;motion.ChooseNextTrip(true);motion.PlanSummitFlight(wings);const float dt=1f/60;
            Vector3? target=motion.CliffTarget(friend.Position,dt,true);
            for(int i=0;i<60*200 && down==null;i++,t+=dt)
            {
                pet.Energy=pet.Fullness=95;var at=friend.Position;bool water=motion.IsSwimmingAt(friend);
                if(i>0)target=motion.CliffTarget(at,dt,false);
                if(target==null && !motion.Airborne){fall="gave up: "+motion.RouteFailure+" at "+at;break;}
                var way=(target ?? at)-at;way.Y=0;motion.PlanSummitFlight(wings);
                motion.Step(friend,way,pet,false,water,dt,true,out _);
                if(motion.Airborne && !air){from=at;}
                if(!motion.Airborne && air)
                {
                    float far=FlatDistance(from,friend.Position);
                    if(rail && friend.Position.Y<5)down=friend.Position;
                    else if(motion.CliffLeg is >=1 and <=3)leap=Mathf.Max(leap,far);
                    if(motion.CliffLeg==1 && FlatDistance(friend.Position,GardenArt.SteppingStone)<.6f && friend.Position.Y>.2f)stone=true;
                }
                air=motion.Airborne;if(friend.Position.Y>GardenArt.BalconyRail.Y-.12f && FlatDistance(friend.Position,GardenArt.BalconyRail)<.42f)rail=true;
                if(i%4==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            SetPhysicsProcess(true);
            GD.Print($"CLIMB {name}: {t:0} s, longest leap below {leap:0.00} m, over the stone {stone}, rail {rail}, came down at {down} {fall}");
            Asked(rail && stone && leap<1.75f,$"{name}: over the stone and up, no leap longer than {leap:0.0} m {fall}");
            Asked(down is {} d && FlatDistance(d,island)>3.1f && (GardenArt.IsPondWater(d with{Y=0}) || wings),$"{name}: from the balcony {(wings ? "on wings" : "with a jump")} to {down}, {(down is {} e ? FlatDistance(e,island) : 0):0.0} m from the middle of the island");
        }
    }

    private void AddPet(string id,string name,string color,Vector3 at,Action<PetState>? more=null)
    {
        var state=new PetState{Name=name};Hatch(state);more?.Invoke(state);pet.GardenEggs.Add(new(){Id=id,Hatched=true,Color=color,Tamagochi=state,X=at.X,Z=at.Z});
    }
    // The Pets on every part of the way up to the balcony: what is drawn is where they stand, and nobody sinks into it.
    private async Task AskRamp()
    {
        string[] colors={"Yellow","Blue","Pink","Green","Red","White"};for(int i=0;i<6;i++){int k=i;AddPet("ramp-"+i,"Pet"+i,colors[i],new(20+i,0,20),p=>{p.Run=p.Power=k*160;p.Fly=k*140;});}
        SwitchZone(GardenZone.Garden,restoring:true);await Live(.3f);
        // Everything that is drawn there, as a surface of its own on a spare layer.
        const uint drawn=1u<<19;int copied=0;
        foreach(var mesh in world.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Where(m=>m.IsVisibleInTree() && m.Mesh!=null && m.GetParent() is not TrainingAnimal && !IsPartOfPet(m)).ToArray())
        {
            var box=mesh.GlobalTransform*mesh.GetAabb();if(!box.Intersects(new Aabb(new(-15,.1f,-23),new(16,10,16))) || box.Size.Length()>40)continue;
            var shape=mesh.Mesh.CreateTrimeshShape();if(shape==null)continue;shape.BackfaceCollision=true;var body=new StaticBody3D{CollisionLayer=drawn,CollisionMask=0};world.AddChild(body);body.GlobalTransform=mesh.GlobalTransform;body.AddChild(new CollisionShape3D{Shape=shape});body.SetMeta("of",mesh.GetPath().ToString()+" "+mesh.Mesh.GetClass());copied++;
        }
        if(Pictures)
        {
            var c=GardenArt.BalconyLanding;await Picture("ramp-1",c+new Vector3(.9f,.9f,1.6f),c+new Vector3(-1.2f,.4f,-1.8f),70);await Picture("ramp-2",c+new Vector3(.9f,1.2f,-.6f),c+new Vector3(-1.2f,.2f,-1.6f),75);
            await Picture("ramp-3",GardenArt.BalconyRampStart+new Vector3(1.2f,1.6f,.6f),c+new Vector3(.4f,.3f,-.3f),65);await Picture("ramp-4",c+new Vector3(-.4f,5.5f,4.5f),c+new Vector3(.2f,0,-.8f),60);await Picture("ramp-5",new(-1,6,2),new(-10,5,-19),50);
        }
        await Live(.1f);var space=GetWorld3D().DirectSpaceState;
        (float Y,string Of) Seen(Vector3 from,float down){var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(from,from+Vector3.Down*down,drawn));return hit.Count==0 ? (float.NaN,"") : (((Vector3)hit["position"]).Y,((GodotObject)hit["collider"]).GetMeta("of").AsString());}
        var stands=GardenArt.Ledges.Select(l=>(l.Center+Vector3.Up*l.Size.Y*.5f,new Vector2(l.Size.X*.42f,l.Size.Z*.42f))).Append((GardenArt.BalconyRampStart.Lerp(GardenArt.BalconyRampEnd,.5f)+Vector3.Forward*.3f,new Vector2(1.3f,1.1f))).Append((GardenArt.BalconyLanding,new Vector2(.95f,1.7f))).Append((GardenArt.Balcony,new Vector2(2.0f,1.1f))).ToArray();
        var points=new List<Vector3>();var worse=new List<(float Off,string Text)>();
        for(int k=0;k<stands.Length;k++)for(float u=-1;u<=1;u+=.25f)for(float v=-1;v<=1;v+=.25f)
        {
            var (c,half)=stands[k];var p=c+new Vector3(half.X*u,0,half.Y*v);float ground=SurfaceUnder(p,k==7 ? 1.25f : .5f);if(float.IsNaN(ground))continue;
            var (y,of)=Seen(p with{Y=ground+.55f},1.2f);if(!float.IsNaN(y) && Mathf.Abs(y-ground)>.03f)worse.Add((y-ground,$"stand {k} at {p with{Y=ground}} drawn {y-ground:+0.00;-0.00} {of[^Math.Min(60,of.Length)..]}"));var spot=p with{Y=ground};if(FlatDistance(SafeTamagochiSetDown(friend,pet,spot),spot)<.02f)points.Add(spot);
        }
        foreach(var (_,t) in worse.OrderByDescending(w=>Mathf.Abs(w.Off)).Take(12))GD.Print("RAMP "+t);
        GD.Print($"RAMP {copied} surfaces, {points.Count} places, {worse.Count(w=>w.Off>.05f)} where something drawn lies over the feet, {worse.Count(w=>w.Off<-.05f)} where they stand on nothing");
        await Picture("ramp-6",GardenArt.BalconyLanding+new Vector3(.9f,1.2f,-.6f),GardenArt.BalconyLanding+new Vector3(-1.2f,.2f,-1.6f),75);var random=new Random(5);var pets=GardenTamagochi().ToArray();var sunk=new Dictionary<string,int>();var steps=0;Quicken(4);
        for(int round=0;round<7;round++)
        {
            foreach(var t in pets){var at=points[random.Next(points.Count)];t.Body.Position=at+Vector3.Up*(TamagochiMotion.StandOffset(t.Body)+.02f);t.Body.ResetPhysicsInterpolation();t.State!.Energy=t.State.Fullness=95;}
            await Live(13,each:()=>
            {
                steps++;if(steps%6!=0)return;
                foreach(var t in pets)
                {
                    float feet=TamagochiBody.FeetY(t.Body);var p=t.Body.Position;if(p.Y<.3f || p.Y>GardenArt.Balcony.Y-.3f && p.Z>-16.95f)continue;
                    var (y,of)=Seen(p with{Y=feet+.45f},.40f);if(float.IsNaN(y) || t.Motion.WallClimbing)continue;
                    string key=$"{t.State!.Name} {of[^Math.Min(50,of.Length)..]} {(t.Motion.Airborne ? "air" : "ground")} {t.Motion.PhysicalPoseSource} near ({p.X:0.0}, {feet:0.0}, {p.Z:0.0})";sunk[key]=sunk.GetValueOrDefault(key)+1;
                }
            });
        }
        foreach(var (key,n) in sunk.OrderByDescending(s=>s.Value).Take(25))GD.Print($"SUNK {n} {key}");
        GD.Print($"SUNK altogether {sunk.Values.Sum()} of {steps/6*pets.Length}");Asked(sunk.Values.Sum()<=steps/6*pets.Length/200,"Nobody sinks into the stone on the way to the balcony");
    }
    private static bool IsPartOfPet(Node node){for(Node? n=node;n!=null;n=n.GetParent())if(n is CharacterBody3D)return true;return false;}
    // Through the real frames and keys, as a player does it.
    private void PutHero(Vector3 at,Vector3 toward){player.Position=at;verticalSpeed=0;player.ResetPhysicsInterpolation();Face(toward);cameraRig.Yaw=player.Rotation.Y+Mathf.Pi;cameraRig.Follow(player.Position,0,true);portalCooldown=0;}
    private async Task Through(string from,string to)
    {
        var way=WorldCatalog.Default.Routes.Single(r=>r.From==from && r.To==to);var gate=WorldTravel.Point(way.Entrance);PutHero(gate+Vector3.Up*.05f,gate+Vector3.Forward);
        if(expeditionTeam!=null)foreach(var m in expeditionTeam.Members.Where(m=>!m.Held)){m.Body.Position=expeditionTeam.Navigation.Nearest(gate+new Vector3(1,0,1));m.Body.ResetPhysicsInterpolation();}
        await Live(20,()=>travel.AreaId(zone)==to && transition<0);await Live(.3f);
        if(travel.AreaId(zone)!=to)throw new Exception($"{from} to {to}: still in {travel.AreaId(zone)}, {toast.Text}");
    }
    private async Task AskGrove()
    {
        Quicken(5);foreach(var (id,name,color) in new[]{("grove-a","Ann","rose"),("grove-b","Ben","blue")})AddPet(id,name,color,new(2,0,3),null);
        pet.Expedition.LastTeamIds.Clear();pet.Expedition.LastTeamIds.AddRange(new[]{"main","grove-a","grove-b"});
        travel.ExpeditionArea=WorldCatalog.Meadow;SwitchZone(GardenZone.Expedition,restoring:true);await Live(1);
        await Through(WorldCatalog.Meadow,WorldCatalog.Birches);var grove=(FawnMission)Place!;var finds=expeditionTeam!.Discoveries;
        GD.Print("GROVE interests: "+string.Join(", ",finds.Perception.Interests.Select(i=>i.Definition.Id)));
        Asked(finds.Perception.Interests.Count>=9,"The Pets know what there is to look into");
        foreach(var m in expeditionTeam.Members){m.Pet.State.Energy=95;m.Pet.State.Fullness=45;m.Pet.State.Joy=80;}
        // Every fruit: up with E, given to a Pet, and once set down again and taken up.
        foreach(var (kind,at,name,_) in BirchGrove.Foods)
        {
            var tree=BirchGrove.On(at);var spot=BirchGrove.On(at+new Vector2(1.5f,.9f));PutHero(spot+Vector3.Up*.05f,tree);await Live(.4f);string hint=ContextActions();
            Press(Key.E);await Live(PickupDuration+.4f);
            if(heldFruit?.Berry==null)throw new Exception($"No {name} in the hands ({hint}; {toast.Text})");
            Press(Key.E);await Live(SetDownDuration+.6f);if(heldFruit!=null || grove.InHand!=BirchGrove.Food.None)throw new Exception(name+" cannot be set down");
            Press(Key.E);await Live(PickupDuration+.4f);if(heldFruit?.Berry==null)throw new Exception(name+" cannot be taken again: "+ContextActions());
            var eater=expeditionTeam.Members[(int)kind-1];eater.Pet.State.Fullness=40;float before=eater.Pet.State.Fullness;var front=player.Position+((player.Position-tree) with{Y=0}).Normalized();
            eater.Cancel(TamagochiActionOutcome.Interrupted,"check");eater.Body.Position=BirchGrove.On(new(front.X,front.Z),.02f);eater.Body.ResetPhysicsInterpolation();Face(eater.Body.Position);
            await Live(45,()=>heldFruit==null,()=>{if(offerTime<=0 && thinkTime<=0 && eatTime<=0 && FlatDistance(eater.Body.Position,player.Position)>1.2f){eater.Body.Position=BirchGrove.On(new(front.X,front.Z),.02f);Face(eater.Body.Position);}});
            Asked(heldFruit==null && eater.Pet.State.Fullness>before,$"{hint} · set down, taken again, {eater.Pet.State.Name} ate it ({before:0} -> {eater.Pet.State.Fullness:0}); offer {offerTime:0.0} think {thinkTime:0.0} eat {eatTime:0.0} bites {heldFruit?.Bites} apart {FlatDistance(eater.Body.Position,player.Position):0.0}");
        }
        // U beside a trace and beside another find.
        foreach(var id in new[]{"supper","ferns"})
        {
            var item=finds.Perception.Interests.First(i=>i.Definition.Id==WorldCatalog.Birches+"/"+id);var at=item.GlobalPosition;var from=expeditionTeam.Navigation.Nearest(at+new Vector3(1.6f,0,2.2f));PutHero(from+Vector3.Up*.05f,at);
            int place=0;foreach(var m in expeditionTeam.Members){m.Cancel(TamagochiActionOutcome.Interrupted,"check");place++;m.Body.Position=expeditionTeam.Navigation.Nearest(from+new Vector3(.4f+place*.8f,0,.5f*place));m.Body.ResetPhysicsInterpolation();}
            await Live(1.5f);await Live(25,()=>finds.PlayerInvitationButton?.StartsWith("Invite")==true || finds.Sessions.Any(s=>s.Item==item));string? button=finds.PlayerInvitationButton;
            DiscoverySession? ran=finds.Sessions.FirstOrDefault(s=>s.Item==item);if(button?.StartsWith("Invite")==true)Press(Key.U);
            GD.Print($"GROVE {id}: pressed at {button}, says {toast.Text}, "+string.Join("; ",expeditionTeam.Members.Select(m=>$"{m.Pet.State.Name} {m.Intent} {m.Body.Position} {m.Pet.State.Energy:0}")));await Live(40,()=>ran!=null && ran.Phase==DiscoveryPhase.Inspect,()=>ran??=finds.Sessions.FirstOrDefault(s=>s.Item==item));
            GD.Print($"GROVE {id}: after it {finds.PlayerInvitationButton} {toast.Text}, "+string.Join("; ",expeditionTeam.Members.Select(m=>$"{m.Pet.State.Name} {m.Intent} {m.Body.Position} fails {m.NavigationFailure:0}"))+" item "+at+" events "+string.Join(", ",finds.Events.TakeLast(8)));
            Asked(ran!=null,$"{DiscoveryPresentation.Title(item)}: {button ?? "found by itself"}, {ran?.Pet.Pet.State.Name} looks into it");
        }
    }
    // Out through the gates with a Pet in the arms.
    private async Task AskHome()
    {
        Quicken(5);foreach(var (id,name,color) in new[]{("grove-a","Ann","rose"),("grove-b","Ben","blue")})AddPet(id,name,color,new(2,0,3),null);
        // Out through the gate with a Pet in the arms: here, home, and into the garden.
        foreach(var id in new[]{"main","grove-a"})
        {
            if(zone!=GardenZone.Expedition){pet.Expedition.LastTeamIds.Clear();pet.Expedition.LastTeamIds.AddRange(new[]{"main","grove-a","grove-b"});travel.ExpeditionArea=WorldCatalog.Birches;SwitchZone(GardenZone.Expedition,restoring:true);await Live(1);}
            var member=expeditionTeam!.Members.Single(m=>m.Pet.Id==id);var state=member.Pet.State;PickUpCompanion(member);await Live(PickupDuration+.4f);
            await Through(WorldCatalog.Birches,WorldCatalog.Meadow);if(heldCompanion?.Pet.Id!=id)throw new Exception("Lost on the way to the meadow");
            await Through(WorldCatalog.Meadow,"plaza");await Live(2);
            Asked(heldTamagochi?.State==state && heldTamagochi.Held && state.Carry.Held && heldCompanion==null && heldTamagochi.Body.GlobalPosition.DistanceTo(player.GlobalPosition)<1.6f,$"{state.Name} comes home in the arms");
            await Through("plaza","garden");PutHero(new(16,.05f,12),new(16,0,14));await Live(.5f);Press(Key.E);await Live(.1f);await Live(SetDownDuration+1);
            
            Asked(heldTamagochi==null && !state.Carry.Held && GardenTamagochi().Count(t=>t.State==state)==1,$"{state.Name} is set down in the garden, one of its kind");
        }
    }
    private async Task AskBridge()
    {
        Quicken(4);AddPet("grove-a","Ann","rose",new(2,0,3),null);pet.Expedition.LastTeamIds.Clear();pet.Expedition.LastTeamIds.AddRange(new[]{"main","grove-a"});
        travel.ExpeditionArea=WorldCatalog.Meadow;SwitchZone(GardenZone.Expedition,restoring:true);await Live(1);
        var team=expeditionTeam!;var nav=team.Navigation;team.Plays=false;
        foreach(var way in nav.Crossings)for(int k=0;k<way.Legs.Count;k++)
        {
            var leg=way.Legs[k];if(leg.Jump && way.HopImpulse<5)continue;
            var on=leg.From.Lerp(leg.To,.5f);PutHero(on+Vector3.Up*.25f,leg.To);await Live(.6f);if(FlatDistance(player.Position,on)>.8f)continue;
            var m=team.Members[k%2];PickUpCompanion(m);await Live(PickupDuration+.3f);var hero=player.Position;var hands=m.Body.Position;Press(Key.E);
            float jump=0;var last=m.Body.Position;await Live(SetDownDuration+3,each:()=>{jump=Mathf.Max(jump,FlatDistance(last,m.Body.Position));last=m.Body.Position;});
            Asked(!m.Held && jump<.6f,$"{way.Name}, part {k}: set down from {hands} beside the hero, no leap ({jump:0.00} m in a step), after 3 s at {m.Body.Position}, {(nav.CrossingUnder(m.Body.Position,TamagochiBody.FeetY(m.Body))!=null ? "on it" : nav.InWater(m.Body.Position) ? "in the water" : "ashore")}");
        }
        // Standing in the river.
        for(float x=26;x<60;x+=1)
        {
            var at=new Vector2(x,8);float deep=nav.Water.Depth(at);if(deep<.5f)continue;
            PutHero(new(x,nav.Water.LevelAt(at)-.5f,8),new(x,0,9));await Live(.6f);var m=team.Members[1];PickUpCompanion(m);await Live(PickupDuration+.3f);Press(Key.E);float jump=0;var last=m.Body.Position;bool swam=false;
            await Live(SetDownDuration+4,each:()=>{jump=Mathf.Max(jump,FlatDistance(last,m.Body.Position));last=m.Body.Position;swam|=!m.Held && nav.InWater(last);});
            Asked(!m.Held && jump<.3f && swam,$"In the river ({deep:0.0} m deep): it swims off, no leap ({jump:0.00} m), now at {last}");break;
        }
    }
    private async Task AskSchool()
    {
        Quicken(4);AddPet("grove-a","Ann","rose",new(2,0,3),null);var record=pet.GardenEggs.Single(e=>e.Id=="grove-a");record.Tamagochi!.Energy=record.Tamagochi.Fullness=90;
        SwitchZone(GardenZone.Garden,restoring:true);await Live(.5f);var node=GardenResidents.Single(e=>e.Data.Id=="grove-a");heldTamagochi=node.Layer;node.Layer.PickUp();BeginPickup(node.Position);await Live(PickupDuration+.4f);
        SwitchZone(GardenZone.Academy);await Live(1);
        async Task<float> Walk(Vector3 to,float near,float seconds)
        {
            await Live(seconds,()=>FlatDistance(player.Position,to)<near,()=>{var way=(to-player.Position) with{Y=0};player.Velocity=way.Normalized()*3.7f;player.MoveAndSlide();});return FlatDistance(player.Position,to);
        }
        float left=await Walk(AcademyArt.ClassDesk,1.6f,10);Asked(left<1.7f && AcademyHint().Contains("Class desk"),$"From the entrance straight to the desk with a Pet in the arms: {left:0.0} m, {AcademyHint()}");
        await Picture("school-1",new(-.6f,2.3f,-9.2f),new(1.2f,.8f,-3),70);await Picture("school-2",new(-1.2f,1.9f,-6.4f),AcademyArt.ClassDesk+Vector3.Up*.6f,60);await Picture("school-3",new(0,2.6f,.4f),new(-2.5f,.2f,-.2f),75);
        Press(Key.E);await Live(.3f);LeaveTamagochiAtSchool();LeaveTamagochiAtSchool();CloseAcademyDesk();float off=0;Vector3 seen=default;bool class_=false;
        await Live(25,()=>TamagochiAcademy.AtSchool(pet,"grove-a") && class_ && pupilArrivals.Count==0,()=>
        {
            if(world.GetNodeOrNull<Node3D>("AcademyClass/Pupils/Pupil_grove-a") is not {} pupil)return;var p=pupil.Position;if(seen!=default && seen.Z<-1.25f && p.Z>=-1.25f)off=Mathf.Abs(p.X);seen=p;class_=p.Z>1;
        });
        Asked(TamagochiAcademy.AtSchool(pet,"grove-a") && class_ && off<1.2f,$"Handed over at the desk it walks through the doorway ({off:0.0} m from its middle) to its seat at {seen}");
        await Walk(new(0,0,-3),.3f,6);left=await Walk(new(0,0,1.2f),.3f,6);Asked(left<.4f,$"The hero can walk into the class ({left:0.0} m left)");
        left=await Walk(AcademyArt.ObservationSpot,1.2f,6);Asked(left<1.3f && AcademyHint().Contains("Observe"),"and to the bench: "+AcademyHint());
    }

    // Paws on the fruit, for small and grown ones, whole and bitten.
    private async Task AskFruit()
    {
        Quicken(3);AddPet("f-small","Tiny","Yellow",new(3,0,6));AddPet("f-big","Big","Blue",new(6,0,6),p=>{p.CocoonSeconds=0;p.Swim=p.Fly=p.Run=p.Power=p.Stamina=700;});
        SwitchZone(GardenZone.Garden,restoring:true);await Live(1);
        foreach(var t in GardenTamagochi().ToArray())
        {
            foreach(var o in GardenTamagochi())if(o!=t)o.Body.Position=new(24,.02f,14);
            var spot=new Vector3(12,.02f,10);PutHero(spot,spot+Vector3.Back);t.State!.Fullness=30;t.State.Fun=60;var tree=new FruitTree{IsFeeder=true,SingleUse=true,Position=spot};world.AddChild(tree);
            t.Body.Position=spot+Vector3.Back*.95f;t.Body.Rotation=new(0,Mathf.Pi,0);t.Body.ResetPhysicsInterpolation();
            heldFruit=tree;tree.Hold(HandPosition());float worst=0,far=0;int shots=0,seen=0;await Live(.1f);
            await Live(60,()=>heldFruit==null || tree.Bites>=FruitTree.BiteCount-1,()=>
            {
                if(offerTime<=0 && thinkTime<=0 && eatTime<=0){t.Body.Position=player.Position+new Vector3(Mathf.Sin(player.Rotation.Y),0,Mathf.Cos(player.Rotation.Y))*.95f;return;}
                if(eatTime<=0 || fruitMeal.Gap==0)return;seen++;worst=Mathf.Max(worst,fruitMeal.Gap);
                if(Pictures && (shots==0 || shots==1 && tree.Bites==2)){shots++;var c=t.Body.GlobalPosition;var f=t.Body.GlobalBasis.Z;_=Picture($"fruit-{t.State.Name}-{shots}",c+f*.55f+t.Body.GlobalBasis.X*.55f+Vector3.Up*.35f,c+Vector3.Up*.2f+f*.1f,45);}
            });
            if(seen==0)GD.Print($"FRUIT none: {t.State.Name} receives {t.CanReceive} reserved {t.Reserved} asleep {t.Asleep} held {heldFruit!=null} at {t.Body.Position} hero {player.Position} facing {player.Rotation.Y:0.0} offer {offerTime} think {thinkTime} eat {eatTime} other {offeredTamagochi?.State?.Name} full {t.State.Fullness:0} {toast.Text} turn {t.Body.Rotation} up {t.Art.Basis.Y} art {t.Art.GetType().Name} uses {introductions.Uses(t.Body)} {UsingItem(t.Body)} {GardenSocialUses(t.Body)} pose {(t.Art as ImportedTamagochi)?.PoseKind} pausing {ImportedTamagochi.Pausing(t.Art)} action {AdapterFor(t.Body).Coordinator.SelectedActivity} physics {t.Body.IsPhysicsProcessing()}");
            GD.Print($"FRUIT {t.State.Name}: body {ToyCar.BodySize(t.Art)}, girth {tree.Girth:0.000}, gap {worst:0.000}, {seen} frames, stage {t.State.LifeStage}");
            Asked(seen>20 && worst<.03f,$"{t.State.Name}: paws at most {worst*100:0.0} cm from the fruit");
            heldFruit=null;offerTime=thinkTime=eatTime=0;if(t.Reserved)FinishOffer();if(IsInstanceValid(tree))tree.QueueFree();
        }
    }
    // Thrown against a wall both halves fly off; not on the ground, and not from one who has grown up in them.
    private async Task AskShell()
    {
        Quicken(3);AddPet("s-a","Ann","Yellow",new(3,0,6),p=>p.Intelligence=300);
        foreach(string id in new[]{"main","s-a"})pet.GardenEggShells.Add(new(){Id=Guid.NewGuid().ToString("N"),Lower=new(){OwnerId=id,WornAtSeconds=1,WornAs=id=="main" ? "Child" : "Child"},Upper=new(){OwnerId=id,WornAtSeconds=1,WornAs="Child"}});
        pet.GardenSeconds=Math.Max(pet.GardenSeconds,60);SwitchZone(GardenZone.Garden,restoring:true);await Live(1);
        int Worn(string id)=>pet.GardenEggShells.Count(p=>p.Half(true).OwnerId==id)+pet.GardenEggShells.Count(p=>p.Half(false).OwnerId==id);
        var tree=GardenTrees.First(t=>!t.IsFeeder);
        async Task Throw(TamagochiInteractionLayer t,Vector3 from,Vector3 impulse)
        {
            t.State!.Joy=80;foreach(var o in GardenTamagochi())if(o!=t)o.Body.Position=new(24,.02f,14);t.Body.Position=from;t.Body.ResetPhysicsInterpolation();t.TakeIntoHands();t.Release(impulse,true);await Live(4,()=>!t.InFlight);await Live(.5f);
        }
        foreach(var t in GardenTamagochi().ToArray())
        {
            if(Worn(t.Id)!=2)throw new Exception(t.State!.Name+" wears nothing at the start");
            var open=new Vector3(12,1,10);await Throw(t,open,new(1.2f,2,0));Asked(Worn(t.Id)==2,$"{t.State!.Name}: a fall on the ground leaves the shell on");
            var foot=tree.Position;var side=((Vector3.Zero-foot) with{Y=0}).Normalized();
            foreach(var p in pet.GardenEggShells)foreach(bool top in new[]{true,false})if(p.Half(top).OwnerId==t.Id)p.Half(top).WornAs="Egg";
            await Throw(t,foot+side*2+Vector3.Up*.9f,-side*7+Vector3.Up*1.5f);Asked(Worn(t.Id)==2,$"{t.State.Name}: grown up in it, it stays on");
            foreach(var p in pet.GardenEggShells)foreach(bool top in new[]{true,false})if(p.Half(top).OwnerId==t.Id)p.Half(top).WornAs=t.State.LifeStage;
            await Throw(t,foot+side*2+Vector3.Up*.9f,-side*7+Vector3.Up*1.5f);
            Asked(Worn(t.Id)==0 && ShellBodies.Count(s=>s.Visible && FlatDistance(s.GlobalPosition,foot)<5 && s.GlobalPosition.Y>-.1f)>=2,$"{t.State.Name}: against the tree both halves fly off and lie on the lawn: {toast.Text}");
            foreach(var s in ShellBodies.Where(s=>s.Visible).ToArray())s.GlobalPosition=new(20+GD.Randf()*3,.3f,-6);
        }
        SaveIntegrity.Validate(pet);
        // Carried and turned about, the feet only hang.
        var held=MainLayer;held.Body.Position=player.Position+Vector3.Right;heldTamagochi=held;held.PickUp();pickupTime=PickupDuration;await Live(.5f);
        var foot2=(Node3D)held.Art.FindChild("FootL",true,false);var home=foot2.Position;var angle=foot2.Rotation;float moved=0,turned=0;
        await Live(3,each:()=>{player.Rotation+=new Vector3(0,.05f,0);moved=Mathf.Max(moved,foot2.Position.DistanceTo(home));turned=Mathf.Max(turned,(foot2.Rotation-angle).Length());});
        Asked(held.Held && moved<.012f && turned<.12f,$"Turned round in the arms, the feet stay quiet: {moved*100:0.0} cm, {Mathf.RadToDeg(turned):0} degrees");
    }
    // Points from every animal at once, told to the player; one section of the card open at a time.
    private async Task AskCard()
    {
        Quicken(3);SwitchZone(GardenZone.Garden,restoring:true);await Live(1);
        foreach(string kind in new[]{"penguin","cheetah","gorilla"}.Where(k=>GardenAnimals.Any(a=>a.SpeciesId==k)).DefaultIfEmpty(GardenAnimals.First().SpeciesId))
        {
            int Sum()=>TamagochiStatistics.Names.Sum(n=>pet.Stat(n).Points);int before=Sum();string told=pet.TrainWithSpecies(kind,new Random(4));Asked(Sum()>before && told.Contains('+'),$"{kind}: {told}");
        }
        // Many lessons give the same as before: what came early is taken off the level.
        var levels=new List<int>();for(int s=0;s<60;s++){var p=new PetState();Hatch(p);var r=new Random(s);for(int i=0;i<40;i++){p.Energy=p.Fullness=95;p.TrainWithSpecies("penguin",r);}var swim=p.Stat("Swim");levels.Add(swim.Level==0 ? 0 : (swim.Points-swim.Early)*100/(swim.Level*(13+swim.Grade*3)));}
        Asked(levels.All(l=>l is >84 and <116),$"After forty lessons the points are those of the levels: {levels.Min()} to {levels.Max()} %");
        heldTamagochi=MainLayer;MainLayer.PickUp();pickupTime=PickupDuration;await Live(.5f);
        var names=new[]{"Relationships","Memories","Album","Competitions"};
        var buttons=names.Select(n=>gardenHudRoot.FindChildren("*","Button",true,false).OfType<Button>().FirstOrDefault(b=>b.Text.Contains(n)) ?? FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text.Contains(n))).ToArray();
        bool[] Open()=>new[]{relationshipSubject!=null,memoriesOpen,albumOpen,sportsCard.Visible};
        foreach(int first in new[]{0,1,2,3})foreach(int second in new[]{0,1,2,3})
        {
            if(first==second)continue;buttons[first].EmitSignal(BaseButton.SignalName.Pressed);await Live(.1f);buttons[second].EmitSignal(BaseButton.SignalName.Pressed);await Live(.1f);
            var open=Open();if(open.Count(o=>o)!=1 || !open[second])throw new Exception($"{names[first]}, then {names[second]}: open {string.Join(", ",open)}");
            if(Pictures && first==0 && second==3)GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Path.GetDirectoryName(savePath)!,"card.png"));
            // Each button of the card can still be reached while a section is open.
            foreach(var b in buttons)if(b.IsVisibleInTree() && b.GetGlobalRect().Size.X>1){var at=b.GetGlobalRect().GetCenter();foreach(var c in FindChildren("*","Panel*",true,false).OfType<Control>().Where(c=>c.IsVisibleInTree() && c.MouseFilter==Control.MouseFilterEnum.Stop && !c.IsAncestorOf(b) && c.GetGlobalRect().HasPoint(at)))GD.Print($"CARD {b.Text} lies under {c.GetPath()}");}
        }
        Asked(true,"Whatever section is opened, the one before closes");
    }
    // Steps in a second and the length of a step, walking, running, in a dash, in the water; the shoe against its print.
    private async Task AskGait()
    {
        SwitchZone(GardenZone.Garden,restoring:true);await Live(.5f);SetPhysicsProcess(false);foreach(var t in GardenTamagochi())t.Body.Position=new(24,.02f,14);
        foreach(var mesh in playerArt.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Where(m=>m.Mesh!=null))
        {
            var low=new Vector3(9,9,9);var high=-low;int n=0;for(int s=0;s<mesh.Mesh.GetSurfaceCount();s++)foreach(var v in mesh.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array())if(v.X>.01f && v.Y<.05f){low=low.Min(v);high=high.Max(v);n++;}
            if(n>20)GD.Print($"SHOE {mesh.Name}: {n} points, {high-low} scaled {(high-low)*playerArt.GlobalBasis.Scale}, middle {(high+low)/2}");
        }
        var rate=new Dictionary<string,float>();
        foreach(var (name,speed,wet,seconds) in new[]{("stroll",1.6f,false,6f),("walk",3.7f,false,6f),("run",5.5f,false,6f),("dash",10f,false,3f),("water",2.33f,true,6f)})
        {
            const float dt=1f/60;player.Rotation=Vector3.Zero;var start=player.Position=new(8,0,3);int steps=0;float slip=0,gone=0;var last=new Vector3?[2];int planted=0;
            for(int i=0;i<60*seconds;i++)
            {
                player.Position+=Vector3.Back*speed*dt;if(player.Position.Z>13){player.Position-=Vector3.Back*10;last=new Vector3?[2];}
                avatarWalk!.Step(dt,speed,true,false,0,wet,player,false);if(i<60)continue;gone+=speed*dt;steps+=System.Numerics.BitOperations.PopCount((uint)avatarWalk.FootContacts);
                // The lower foot stands still on the ground.
                var l=avatarWalk.FootPosition(false);var r=avatarWalk.FootPosition(true);int f=l.Y<r.Y ? 0 : 1;var at=f==0 ? l : r;if(last[f] is {} before && at.DistanceTo(before)<1){slip+=(at-before).Z*1;planted++;}last[f]=at;last[1-f]=null;
                if(Pictures && (i-60)%6==0 && i<60+48)await Picture($"gait-{name}-{(i-60)/6}",player.Position+new Vector3(2.4f,.7f,0),player.Position+Vector3.Up*.55f,36);
            }
            rate[name]=steps/(seconds-1);GD.Print($"GAIT {name}: {steps/(seconds-1):0.0} steps a second, {gone/steps:0.00} m each, the standing foot drifts {slip/Mathf.Max(1,planted)*60:0.00} m/s");
        }
        Asked(rate["run"]>rate["walk"]*1.35f && rate["walk"]>rate["stroll"]*1.35f && rate["dash"]>rate["run"],"The feet go faster the faster the hero is: "+string.Join(", ",rate.Select(r=>$"{r.Key} {r.Value:0.0}")));
    }
    // The hero over the sand of the cove: prints the size of the shoes.
    private async Task AskPrints()
    {
        travel.ExpeditionArea=WorldCatalog.Meadow;SwitchZone(GardenZone.CoastalCove,restoring:true);await Live(1);PutHero(CoastalCove.Restore(new(0,.05f,9)),new(20,0,9));await Live(.5f);
        float before=SandPrints.Live;cameraRig.Yaw=player.Rotation.Y+Mathf.Pi;Input.ParseInputEvent(new InputEventKey{Keycode=Key.W,PhysicalKeycode=Key.W,Pressed=true});var start=player.Position;await Live(2.6f);
        Input.ParseInputEvent(new InputEventKey{Keycode=Key.W,PhysicalKeycode=Key.W,Pressed=false});await Live(.6f);var at=player.Position;
        GD.Print($"PRINTS from {start} to {at}, {SandPrints.Live-before} prints");
        await Picture("prints-side",at+new Vector3(1.2f,1.7f,2.6f),at.Lerp(start,.25f),40);await Picture("prints-shoe",at+new Vector3(.6f,1.1f,1.1f),at.Lerp(start,.08f),36);
        Asked(SandPrints.Live-before>=4,"The hero leaves prints on the sand");
    }
    // The shadows in the garden at sunrise and after it.
    private async Task AskDawn()
    {
        AddPet("d-a","Ann","Yellow",new(4,0,7));SwitchZone(GardenZone.Garden,restoring:true);await Live(.5f);PutHero(new(5,.05f,9),new(5,0,0));await Live(.5f);
        foreach(double at in new[]{595.0,3,8,15,25,40,80,200,395,405})
        {
            pet.GardenSeconds=600+at-GardenDayCycle.ClockOffset;await Live(.4f);gardenSky.Advance(pet.GardenSeconds,true);
            await Picture($"dawn-{at:000}-a",new(5,2.6f,14.5f),new(5,.5f,5),62);await Picture($"dawn-{at:000}-b",new(-3,7,17),new(-2,0,0),62);
        }
    }
    // The larger isle: looked at from all sides, walked round by the hero, lived in by Pets.
    private async Task AskIsle()
    {
        Quicken(4);for(int i=0;i<4;i++)AddPet("i-"+i,"Pet"+i,new[]{"Yellow","Blue","Pink","White"}[i],new(8+i,0,3),p=>p.Kindness=40);foreach(var e in pet.GardenEggs)e.Home=WorldCatalog.Isle;
        SwitchZone(GardenZone.MarbleIsle,restoring:true);await Live(1);
        await Picture("isle-top",new(0,46,34),new(0,0,1),62);await Picture("isle-gate",new(0,2.2f,-26),new(0,1.6f,0),70);
        for(int q=0;q<4;q++){var c=MarbleIsle.Quarter(q);await Picture("isle-quarter-"+q,MarbleIsle.Quarter(q,17.2f,2.4f)+Vector3.Up*2.4f,c+Vector3.Up*.8f,65);}
        await Picture("isle-walk",new Vector3(Mathf.Sin(.12f),0,Mathf.Cos(.12f))*19.4f+Vector3.Up*1.7f,new Vector3(Mathf.Sin(.7f),0,Mathf.Cos(.7f))*19.4f+Vector3.Up*1.2f,68);
        // Along the ring walk and out to every place of the outer garden.
        async Task Walk(Vector3 to,float seconds)
        {
            await Live(seconds,()=>FlatDistance(player.Position,to)<.35f,()=>{var way=(to-player.Position) with{Y=0};MovePlayer(1f/60,way.Normalized());});
            if(FlatDistance(player.Position,to)>=.35f)throw new Exception($"The hero stops at {player.Position} on the way to {to}");
        }
        PutHero(new(0,.05f,-19.4f),new(5,0,-19));for(int i=1;i<=24;i++){float a=Mathf.Pi+i*Mathf.Tau/24;await Walk(new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*19.4f,9);}
        for(int q=0;q<4;q++){float a=q*Mathf.Pi/2+Mathf.Pi/4;PutHero(new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*19.4f+Vector3.Up*.05f,Vector3.Zero);await Walk(MarbleIsle.Quarter(q,q==3 ? 22.6f : 21.3f),6);}
        Asked(true,"The hero walks once round and to all four places");
        var been=new Dictionary<string,HashSet<Vector2I>>();float far=0;int inside=0;
        await Live(80,each:()=>{foreach(var t in GardenTamagochi()){var p=t.Body.Position;if(!been.TryGetValue(t.Id,out var set))been[t.Id]=set=new();set.Add(new((int)(p.X/4),(int)(p.Z/4)));far=Mathf.Max(far,new Vector2(p.X,p.Z).Length());if(FlatDistance(p,MarbleIsle.Quarter(0))<1.7f || FlatDistance(p,MarbleIsle.Quarter(1))<.45f)inside++;}});
        Asked(been.Values.All(b=>b.Count>=4) && far<MarbleIsle.Edge+.3f && inside==0,$"The Pets use the place: {string.Join(", ",been.Values.Select(b=>b.Count))} parts of it, at most {far:0.0} m from the fountain");
    }
    // Awake and busy with something, every one of them answers to a gift; asleep nobody does.
    private async Task AskBusy()
    {
        Quicken(3);AddPet("b-a","Ann","Yellow",new(3,0,6));SwitchZone(GardenZone.Garden,restoring:true);await Live(1);
        var spot=new Vector3(12,.02f,10);
        foreach(string doing in new[]{"toy","nothing","meeting","leisure","asleep"})
        {
            var t=MainLayer;var other=GardenTamagochi().First(o=>o!=t);foreach(var l in new[]{t,other}){l.State!.Energy=l.State.Fullness=70;l.State.Fun=40;l.State.PlayedAt=double.NegativeInfinity;}
            t.Body.Position=spot+Vector3.Back*.95f;t.Body.ResetPhysicsInterpolation();other.Body.Position=spot+new Vector3(1.4f,0,1.2f);PutHero(spot+Vector3.Forward*3,spot);await Live(.3f);
            var toy=GardenToys.First(x=>!x.IsBeachBall);
            if(doing=="toy"){toy.GlobalPosition=t.Body.Position;toy.BeginPlay(t.Body,t.State!);}
            else if(doing=="meeting"){introductions.TryStart(pet,new(t.Id,t.Body,t.Art,t.State!),new(other.Id,other.Body,other.Art,other.State!));await Live(.2f);if(!introductions.Uses(t.Body))throw new Exception($"They do not greet each other: {string.Join(", ",SocialCandidates(true,false).Select(c=>c.Id))}, met {pet.SocialLink("main","b-a")?.Met}");}
            else if(doing=="leisure")t.Autonomy.Leisure.Reconsider(t.Body);
            else if(doing=="asleep")t.Asleep=true;
            await Live(.6f);bool busy=UsingItem(t.Body) || t.Autonomy.Leisure.Active || t.Asleep || introductions.Uses(t.Body);
            foreach(string gift in new[]{"fruit","shell"})
            {
                if(gift=="shell" && doing!="toy")continue;
                PutHero(t.Body.Position+((player.Position-t.Body.Position) with{Y=0}).Normalized()*.95f,t.Body.Position);
                var tree=GardenTrees.First(f=>!f.IsFeeder);heldFruit=tree;tree.Hold(HandPosition());bool took=false;await Live(4,()=>took,()=>took|=offeredTamagochi==t);
                GD.Print($"BUSY {doing} with {gift}: busy {busy}, answered {took}, {toast.Text}");
                if(doing=="asleep" ? took : !took)throw new Exception($"While {doing}: answered {took}");
                heldFruit=null;offerTime=thinkTime=eatTime=0;if(t.Reserved)FinishOffer();tree.RestoreGrowth(0,null,0);t.Asleep=false;t.Autonomy.Rest.Cancel();break;
            }
        }
        Asked(true,"Busy ones answer, the sleeping one does not");
    }
    // Half an hour in the garden: how much of it is play, how often waves of play come.
    private async Task AskPlaying()
    {
        Quicken(8);for(int i=0;i<5;i++){int k=i;AddPet("p-"+i,"Pet"+i,new[]{"Yellow","Blue","Pink","White","Green"}[i],new(4+i*2,0,7),p=>{(p.Personality??=new()).Energetic=-60+k*30;p.Run=p.Power=p.Fly=p.Swim=200;});}
        SwitchZone(GardenZone.Garden,restoring:true);await Live(1);var time=new Dictionary<string,(int Play,int All,int Starts,bool Now)>();
        await Live(420,each:()=>{foreach(var t in GardenTamagochi()){var s=t.State!;s.Energy=s.Fullness=85;bool plays=tag.Uses(t.Body) || ballGame.Uses(t.Body) || together.Uses(t.Body) || musicGroup.Uses(t.Body) || GardenToys.Any(x=>x.PlayedBy(t.Body));var v=time.GetValueOrDefault(t.Id);time[t.Id]=(v.Play+(plays ? 1 : 0),v.All+1,v.Starts+(plays && !v.Now ? 1 : 0),plays);}});
        foreach(var (id,v) in time)GD.Print($"PLAY {id}: {100f*v.Play/v.All:0} % of the time, {v.Starts} times in seven minutes");
        Asked(time.Values.Average(v=>(double)v.Play/v.All)<.30,"Less than a third of the time is play");
    }
}

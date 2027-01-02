using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --first-meeting-views photographs moments of the scene, --first-meeting-film plays the whole episode with a hero who walks
// by himself (for a recording with --write-movie), --first-meeting-check measures it. All with --arrival-preview=station.
public partial class GardenGame
{
    private bool meetingMode;
    private bool RunFirstMeetingMode()
    {
        if(firstMeeting==null)return false;
        if(!meetingMode){meetingMode=true;var args=OS.GetCmdlineUserArgs();fpsLabel.Hide();if(args.Contains("--first-meeting-views"))MeetingViews();else if(args.Contains("--first-meeting-film"))MeetingFilm();else MeetingCheck();}
        return false; // the game goes on as always
    }
    private Vector3? meetingWay; // the direction the walking hero of the film and of the check takes
    private async Task MeetingFrames(int count){for(int i=0;i<count;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
    private string MeetingFolder(){string output=System.Environment.GetEnvironmentVariable("MORI_TEST_DIRECTORY") ?? ProjectSettings.GlobalizePath("res://artifacts/first-meeting");Directory.CreateDirectory(output);return output;}

    // MORI_MEETING_VIEWS: seconds of the scene, separated by commas.
    private async void MeetingViews()
    {
        try
        {
            string output=MeetingFolder();var culture=System.Globalization.CultureInfo.InvariantCulture;var times=(System.Environment.GetEnvironmentVariable("MORI_MEETING_VIEWS") ?? "2,5,8,11,14,18,20,22,25,27,30,33,36,40,43,45,47").Split(',').Select(t=>float.Parse(t,culture)).ToArray();
            player.Position=new(-26.2f,.02f,-51.6f);player.Rotation=new(0,-Mathf.Pi/2,0);player.ResetPhysicsInterpolation();cameraRig.Yaw=Mathf.Pi/2;cameraRig.Follow(player.Position,0,true);await MeetingFrames(30);
            firstMeeting!.Begin();
            foreach(float t in times)
            {
                while(firstMeeting.Scene is {} scene && scene.T<t){GetViewport().Disable3D=scene.T<t-.12f;await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}GetViewport().Disable3D=false;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();if(t is >20 and <23 && firstMeeting.Art is ImportedTamagochi shown)GD.Print($"REACH {t} "+string.Join("; ",shown.LastReach.Select(r=>r.Key+" "+r.Value))+$" head {shown.HeadPoint-FirstMeeting.Emblem} finger {avatarWalk!.FingerPoint(true)-FirstMeeting.Emblem}");image.SavePng(Path.Combine(output,$"{t:00.00}".Replace(',','.')+".png"));
            }
            GD.Print("FIRST_MEETING_VIEWS_OK");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("FIRST_MEETING_FAILED: "+error);GetTree().Quit(1);}
    }

    // ---- A hero who walks by himself ----
    private static readonly string[] MeetingRoute={"CourtDoor","PassageMid","RotundaWest","RotundaSouth","BridgeWest","BridgeTop","BridgeEast","RotundaEast","GateHall","GateSteps","Gate","Shore1","Shore2","Shore3","Exit"};
    // One tick of walking over the given places; true when the last one is reached.
    private bool MeetingWalk(IReadOnlyList<Vector3> way,ref int next,float pace=1)
    {
        while(next<way.Count){var to=way[next]-player.Position;to.Y=0;if(to.Length()>(next==way.Count-1 ? .35f : .75f))break;next++;}
        if(next>=way.Count){meetingWay=Vector3.Zero;return true;}
        var d=way[next]-player.Position;d.Y=0;var go=d.Normalized();if(d.Length()<2.2f && next+1<way.Count){var then=way[next+1]-player.Position;then.Y=0;go=go.Lerp(then.Normalized(),.35f*(1-d.Length()/2.2f)).Normalized();}
        meetingWay=(meetingWay ?? Vector3.Zero).Lerp(go*pace,.16f);
        float yaw=Mathf.Atan2(-go.X,-go.Z)+(player.Position.X is >40 and <51 ? .55f : 0);cameraRig.Yaw=Mathf.LerpAngle(cameraRig.Yaw,yaw,.030f);cameraRig.Pitch=Mathf.Lerp(cameraRig.Pitch,player.Position.X>24 ? .30f : .23f,.02f);return false;
    }
    private static Vector3 Node(string name)=>FloodedStation.Site.Place[name];

    private async void MeetingFilm()
    {
        try
        {
            pet.Expedition.FirstMeeting=new();BeginFirstMeeting();cameraRig.Distance=5.2f;player.Position=Node("CorridorUp")+new Vector3(0,.02f,1.5f);player.Rotation=new(0,Mathf.Pi,0);player.ResetPhysicsInterpolation();cameraRig.Yaw=0;cameraRig.Follow(player.Position,0,true);
            bool sceneOnly=OS.GetCmdlineUserArgs().Contains("--scene-only");meetingWay=Vector3.Zero;await MeetingFrames(40);
            var to=new[]{Node("CorridorUp"),Node("PassageMid"),Node("CourtDoor"),new Vector3(-31,0,-52)};int next=0;
            while(firstMeeting!.Scene==null){MeetingWalk(to,ref next,.78f);await MeetingFrames(1);}
            meetingWay=null;while(firstMeeting.Scene!=null)await MeetingFrames(1);
            var route=MeetingRoute.Skip(1).Select(Node).ToArray();next=0;int still=0;bool paused_=false;meetingWay=Vector3.Right*1.45f;
            while(!sceneOnly && firstMeeting.State.Phase!=FirstMeetingPhase.Done)
            {
                // Once the hero stops for a while and looks: the Pet waits and calls.
                if(!paused_ && next>=8 && player.Position.X>16){still++;meetingWay=(meetingWay ?? Vector3.Zero)*.8f;if(still>190)paused_=true;}
                else if(MeetingWalk(route,ref next,player.Position.X is <-9 or >22 and <56 ? 1.486f : 1) && firstMeeting.State.Phase!=FirstMeetingPhase.Done){var near=firstMeeting.Pet.Body.Position-player.Position;near.Y=0;meetingWay=near.Length()>1.6f ? near.Normalized()*.6f : Vector3.Zero;}
                await MeetingFrames(1);
            }
            for(int i=0;i<(sceneOnly ? 100 : 430);i++){meetingWay=(meetingWay ?? Vector3.Zero)*.85f;if(i>120)cameraRig.Yaw+=.0016f;await MeetingFrames(1);}
            GD.Print("FIRST_MEETING_FILM_OK");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("FIRST_MEETING_FAILED: "+error);GetTree().Quit(1);}
    }

    // MORI_MEETING_PART: way, scene, skip, follow, back (or nothing for all of them).
    private async void MeetingCheck()
    {
        int done=0;string part=System.Environment.GetEnvironmentVariable("MORI_MEETING_PART") ?? "";bool All(string name)=>part=="" || part==name;
        void Check(bool good,string what){if(!good)throw new InvalidOperationException(what);done++;GD.Print("MEETING: "+what);}
        int Pets()=>GetTree().GetNodesInGroup(FirstMeeting.StoryGroup).OfType<CharacterBody3D>().Count(b=>b.IsVisibleInTree() && !b.IsQueuedForDeletion() && !b.GetParent().IsQueuedForDeletion());
        async Task Anew(Vector3 at,float yaw)
        {
            meetingWay=Vector3.Zero;cinema.Close();pet.Expedition.FirstMeeting=new();BeginFirstMeeting();await MeetingFrames(2);player.Position=at+Vector3.Up*.02f;player.Rotation=new(0,yaw,0);verticalSpeed=0;player.ResetPhysicsInterpolation();cameraRig.Yaw=yaw+Mathf.Pi;cameraRig.Follow(player.Position,0,true);await MeetingFrames(20);
        }
        async Task ToCourt(){int next=0;var to=new[]{Node("CourtDoor"),new Vector3(-31,0,-52)};for(int i=0;i<1200 && firstMeeting!.Scene==null;i++){MeetingWalk(to,ref next);await MeetingFrames(1);}meetingWay=null;}
        try
        {
            await MeetingFrames(20);var space=GetViewport().World3D.DirectSpaceState;
            if(All("way"))
            {
                // The written movements of actors and camera.
                var track=new StageTrack().Key(0,0f).Key(1,1f).Key(2,1f).Key(3,4f);bool calm=true,rising=true;float before_=-1;
                for(float t=0;t<=3;t+=.01f){float v=track.One(t);rising&=v>=before_-1e-4f;before_=v;if(t is >1 and <2)calm&=Math.Abs(v-1)<1e-4f;}
                Check(calm,"Who stands still between two moments does not sway");Check(rising && track.One(9)==4 && track.One(-1)==0,"No overshoot, and the ends are held");
                bool refused=false;try{track.Key(2.5f,1f);}catch(ArgumentException){refused=true;}Check(refused,"Moments have to follow one another");

                var knots=new[]{new Vector3(0,0,0),new Vector3(4,0,0),new Vector3(4.3f,1,1),new Vector3(9,1,6)};var curve=new StageWay(knots);float worst=0,jump=0;var last=curve.Point(0);
                foreach(var p in knots)worst=Math.Max(worst,Enumerable.Range(0,(int)(curve.Length*100)+1).Min(i=>curve.Point(i*.01f).DistanceTo(p)));
                for(float s=.01f;s<=curve.Length;s+=.01f){var at=curve.Point(s);jump=Math.Max(jump,at.DistanceTo(last));last=at;}
                Check(worst<.02f,"A curved way passes all its knots");Check(jump<.0115f,"and is measured in real metres, so nobody speeds up in a bend");
                // The whole room the Pet needs along every stretch, not only the written places.
                using var body=new SphereShape3D{Radius=.27f};var wrong=new List<string>();int looks=0;
                for(int k=0;k<FirstMeeting.Legs.Length;k++)
                {
                    var leg=FirstMeeting.Legs[k];
                    for(float s=0;s<=leg.Way.Length;s+=.1f)
                    {
                        var at=leg.Way.Point(s);bool air=leg.Flies(s);float floor=float.NaN;using(var ray=PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.7f,at+Vector3.Down*30,1)){var hit=space.IntersectRay(ray);if(hit.Count>0)floor=hit["position"].AsVector3().Y;}
                        if(!air){if(float.IsNaN(floor) || Mathf.Abs(floor-at.Y)>.5f)wrong.Add($"leg {k} at {s:0.0}: floor {floor:0.00} for {at}");else at.Y=floor;}
                        float low=air ? .28f : .38f;if(!air)foreach(float near in new[]{-.3f,.3f}){var beside=leg.Way.Point(s+near);using var ray=PhysicsRayQueryParameters3D.Create(beside+Vector3.Up*.7f,beside+Vector3.Down*2,1);var hit=space.IntersectRay(ray);if(hit.Count>0){float over=hit["position"].AsVector3().Y-at.Y;if(over is >.05f and <.3f)low=Mathf.Max(low,.34f+over);}} // the lip of a step is stepped over
                        using var q=new PhysicsShapeQueryParameters3D{Shape=body,CollisionMask=1,Transform=new(Basis.Identity,at+Vector3.Up*low)};looks++;
                        if(space.IntersectShape(q,1).Count>0 && !(air && (leg.ToEdge(s,false)<.5f || s-leg.Way.Of(leg.Flights.Where(f=>leg.Way.Share(s)>f.Up).Max(f=>f.Up))<.5f))){var hit=space.IntersectShape(q,1)[0];var solid=hit["collider"].As<CollisionObject3D>();var shape=solid.ShapeOwnerGetOwner(solid.ShapeFindOwner(hit["shape"].AsInt32())) as CollisionShape3D;wrong.Add($"leg {k} at {s:0.0} {(air ? "air" : "ground")}: no room at {at}, {solid.Name} {(shape?.Shape as BoxShape3D)?.Size} at {shape?.Position} turned {shape?.RotationDegrees}");}
                        // Never on foot where there is water.
                        if(!air && at.Y<FloodedStation.Site.Place.Level(new(at.X,at.Z))-.03f)wrong.Add($"leg {k} at {s:0.0}: wet feet at {at}");
                    }
                    if(k>0)Check(FirstMeeting.Legs[k-1].Way.Point(99).DistanceTo(leg.Way.Point(0))<.02f,$"stretch {k} begins where the one before ends");
                }
                foreach(string w in wrong.Take(40))GD.Print("MEETING WRONG: "+w);Check(wrong.Count==0,$"room for the Pet at {looks} places of its way ({wrong.Count} wrong)");
                Check(firstMeeting!.State.Phase==FirstMeetingPhase.Explore && Pets()==1 && firstMeeting.Pet.Pet.Id==FirstMeetingState.StoryPet && firstMeeting.Pet.Pet.State.InChaosForm && firstMeeting.Pet.Pet.State.Specialization=="Fly","one wild flying Pet in its Chaos form waits in the court, with the story's own id");
                Check(!GardenTamagochi().Any(p=>p.Body.IsVisibleInTree()) && !GardenResidents.Any(r=>r.IsVisibleInTree()) ,"it does not belong to the garden and nobody was given it");
                foreach(string language in new[]{"ja","en"}){Words.Speak(language);foreach(var words in FirstMeeting.Stage.Lines.Select(l=>l.Words).Concat(new[]{"Follow it!","It waited for you.","Esc   Skip"}))if(language=="ja")Check(Words.In(words)!=words,"Japanese: "+words+" = "+Words.In(words));else Check(Words.In(words)==words,"English: "+words);}
            }
            if(All("scene"))
            {
                await Anew(Node("PassageMid"),-Mathf.Pi/2);await MeetingFrames(60);Check(firstMeeting!.Scene==null && !cinema.Active && avatarWalk!=null,"from the passage the hero may go where he likes");
                await ToCourt();Check(firstMeeting.Scene!=null && cinema.Active && cinema.EscapeOnly && ShowingScene,"the scene begins when the hero comes near");
                var stage=firstMeeting.Scene!;var body=firstMeeting.Pet.Body;Vector3 heroWas=player.Position,petWas=body.Position;float yawWas=player.Rotation.Y,leap=0,petLeap=0,spin=0,slip=0,gap=9,near=9,sink=0;string where="";var planted=new Dictionary<bool,Vector3>();var poses=new Dictionary<int,Quaternion>();float jerk=0,walkJerk=0;string jerkAt="";var bones=Enumerable.Range(0,avatarWalk!.Skeleton.GetBoneCount()).Where(b=>{string n=avatarWalk.Skeleton.GetBoneName(b);return !n.StartsWith("scarf") && !n.StartsWith("eye");}).ToArray();var takes=new HashSet<int>();var said=new HashSet<string>();bool lensIn=false;string lensAt="";using var eye=new SphereShape3D{Radius=.06f};float cameraRoll=0;
                Input.ParseInputEvent(new InputEventKey{Keycode=Key.W,PhysicalKeycode=Key.W,Pressed=true});await MeetingFrames(1);Input.ParseInputEvent(new InputEventKey{Keycode=Key.W,PhysicalKeycode=Key.W,Pressed=false});Check(firstMeeting.Scene!=null,"a key that is still held does not end the scene");
                heroWas=player.Position;petWas=body.Position;yawWas=player.Rotation.Y;
                while(firstMeeting.Scene!=null)
                {
                    float t=stage.T;takes.Add(stage.Take);if(cinema.SpokenWords!="")said.Add(cinema.SpokenWords);
                    float a=player.Position.DistanceTo(heroWas),b=body.Position.DistanceTo(petWas),c=Mathf.Abs(Mathf.AngleDifference(player.Rotation.Y,yawWas));if(a>leap){leap=a;where=$"{t:0.00}";}petLeap=Mathf.Max(petLeap,b);spin=Mathf.Max(spin,c);heroWas=player.Position;petWas=body.Position;yawWas=player.Rotation.Y;
                    if(t is >13.75f and <45.9f)foreach(bool right in new[]{false,true}){var foot=avatarWalk.FootPosition(right);if(planted.TryGetValue(right,out var first))slip=Mathf.Max(slip,foot.DistanceTo(first));else planted[right]=foot;sink=Mathf.Min(sink,foot.Y);}
                    if(t is >20.3f and <23 && firstMeeting.Art is ImportedTamagochi shown && shown.LastReach.TryGetValue("PaddleR",out var reach))gap=Mathf.Min(gap,reach.Gap);
                    if(t is >17 and <42.5f && firstMeeting.Art is ImportedTamagochi head)near=Mathf.Min(near,head.HeadPoint.DistanceTo(avatarWalk.PalmPoint(true)));
                    foreach(int bone in bones){var q=avatarWalk.Skeleton.GetBonePoseRotation(bone).Normalized();if(poses.TryGetValue(bone,out var old)){float turn=Mathf.RadToDeg(old.AngleTo(q));if(stage.Weight<.1f)walkJerk=Mathf.Max(walkJerk,turn);else if(turn>jerk){jerk=turn;jerkAt=$"{avatarWalk.Skeleton.GetBoneName(bone)} at {t:0.00}";}}poses[bone]=q;}
                    var lens=cinema.Lens.GlobalTransform;cameraRoll=Mathf.Max(cameraRoll,Mathf.Abs(lens.Basis.X.Y));using(var q=new PhysicsShapeQueryParameters3D{Shape=eye,CollisionMask=1,Transform=new(Basis.Identity,lens.Origin)})if(space.IntersectShape(q,1).Count>0 && !lensIn){lensIn=true;lensAt=$"{t:0.00} {lens.Origin}";}
                    await MeetingFrames(1);
                }
                GD.Print($"MEETING MEASURED: hero step {leap:0.000} at {where}, Pet step {petLeap:0.000}, hero turn {Mathf.RadToDeg(spin):0.0}, feet slip {slip:0.0000}, paw to finger {gap:0.000}, head to palm {near:0.000}, joint {jerk:0.0} deg a tick ({jerkAt}), {walkJerk:0.0} while walking, takes {takes.Count}");
                Check(leap<.11f && petLeap<.14f,"nobody jumps from one place to another");Check(spin<.30f,"the hero turns with his steps");Check(slip<.012f,"the feet stay where they stand while he kneels");Check(gap<.03f,"the paw lies on the fingers");Check(near>.16f,"the hand does not go through the head");
                Check(jerk<24,"no joint snaps: "+jerkAt);Check(!lensIn,"the camera is never inside a stone "+lensAt);Check(cameraRoll<.02f,"the horizon stays level");Check(takes.Count==18 && said.Count==4,"eighteen takes and four lines");
                Check(firstMeeting.State.Phase==FirstMeetingPhase.Following && Pets()==1 && player.Position.DistanceTo(FirstMeeting.Stage.HeroAtEnd)<.6f,$"after the scene the hero is at the door of the court: {player.Position}");
                meetingWay=Vector3.Right;var before=player.Position;await MeetingFrames(20);Check(player.Position.DistanceTo(before)>.5f,"the player has the hero back while the camera still swings behind him");await MeetingFrames(70);Check(!cinema.Active && camera.Current && !ShowingScene,"the game's own camera is back");
                await Anew(Node("PassageMid"),0);
            }
            if(All("skip"))
            {
                async Task<(Vector3 Hero,Vector3 Pet,int Leg,float Along)> End(float leaveAt)
                {
                    await Anew(Node("CourtDoor"),-Mathf.Pi/2);await ToCourt();var stage=firstMeeting!.Scene!;while(firstMeeting.Scene!=null && stage.T<leaveAt)await MeetingFrames(1);
                    if(firstMeeting.Scene!=null){_UnhandledKeyInput(new InputEventKey{Keycode=Key.Escape,PhysicalKeycode=Key.Escape,Pressed=true});for(int i=0;i<60 && firstMeeting.Scene!=null;i++)await MeetingFrames(1);}
                    Check(firstMeeting.Scene==null && firstMeeting.State.Phase==FirstMeetingPhase.Following && Pets()==1 && pet.Expedition.FirstMeeting==firstMeeting.State,$"left at {leaveAt:0.0}: following, one Pet");return (player.Position,firstMeeting.Pet.Body.Position,firstMeeting.At,firstMeeting.Along);
                }
                var whole=await End(999);
                foreach(float at in new[]{.4f,14f,43.6f})
                {
                    var left=await End(at);Check(left.Hero.DistanceTo(whole.Hero)<.6f && left.Pet.DistanceTo(whole.Pet)<.35f && left.Leg==whole.Leg && Mathf.Abs(left.Along-whole.Along)<.3f,$"Esc at {at:0.0} gives the same place as the end: {left.Hero} {left.Pet}, {whole.Hero} {whole.Pet}");
                    await MeetingFrames(60);Check(!cinema.Active && camera.Current,"and the game goes on");
                }
                var kept=MeetingProfile.Read();Check(kept is {Phase:FirstMeetingPhase.Following},"what was reached is kept");
                player.Position=Node("Court");await MeetingFrames(120);Check(firstMeeting!.Scene==null,"back in the court the scene does not run again");
            }
            if(All("back"))
            {
                // Loading: every kept place puts both back, with one Pet, in sight of each other.
                for(int k=0;k<=FirstMeetingState.LastPerch;k++)
                {
                    pet.Expedition.FirstMeeting=new(){Phase=FirstMeetingPhase.Following,Perch=k};MeetingProfile.Write(pet.Expedition.FirstMeeting);pet.Expedition.FirstMeeting=MeetingProfile.Read();BeginFirstMeeting();meetingWay=Vector3.Zero;await MeetingFrames(25);
                    Check(Pets()==1 && firstMeeting!.At==k && firstMeeting.InSight && firstMeeting.Pet.Body.Position.DistanceTo(player.Position) is >3 and <10 && player.Position.Y>FloodedStation.Site.Place.Level(new(player.Position.X,player.Position.Z))-.6f,$"kept place {k}: hero {player.Position}, Pet {firstMeeting!.Pet.Body.Position}");
                }
                // Left alone: it comes back to where it can be seen.
                pet.Expedition.FirstMeeting=new(){Phase=FirstMeetingPhase.Following,Perch=3};BeginFirstMeeting();await MeetingFrames(5);player.Position=Node("RotundaWest")+Vector3.Up*.02f;player.ResetPhysicsInterpolation();int seen=0,ticks=0;for(;ticks<2400 && seen<90;ticks++){await MeetingFrames(1);seen=firstMeeting.InSight && firstMeeting.Doing==FirstMeeting.Mode.Wait && firstMeeting.Pet.Body.Position.DistanceTo(player.Position)<20 ? seen+1 : 0;}
                Check(seen>=90,$"a hero who has gone back is looked for: seen again after {ticks/60f:0.0} s at {firstMeeting.Pet.Body.Position}");
                pet.Expedition.FirstMeeting=new(){Phase=FirstMeetingPhase.Done};BeginFirstMeeting();await MeetingFrames(30);Check(firstMeeting!.State.Phase==FirstMeetingPhase.Done && Pets()==1,"the finished episode stays finished");
            }
            // Walking and running by turns, always walking, always running.
            foreach(int fast in new[]{1,0,2})if(All("follow") || part=="follow"+fast)
            {
                await Anew(Node("CourtDoor"),-Mathf.Pi/2);await ToCourt();await MeetingFrames(10);_UnhandledKeyInput(new InputEventKey{Keycode=Key.Escape,PhysicalKeycode=Key.Escape,Pressed=true});for(int i=0;i<90 && cinema.Active;i++)await MeetingFrames(1);
                var route=MeetingRoute.Skip(1).Select(Node).ToArray();int next=0,ticks=0,hidden=0,longest=0,best=0,buried=0,flewOver=0,overPool=0;float far=0,step=0,closest=9;var body=firstMeeting!.Pet.Body;var was=body.Position;using var core=new SphereShape3D{Radius=.16f};var perches=new HashSet<int>();string buriedAt="",stepAt="",closeAt="";meetingWay=Vector3.Right;
                for(;ticks<9000 && firstMeeting.State.Phase!=FirstMeetingPhase.Done;ticks++)
                {
                    if(ticks is >1500 and <1900)meetingWay=Vector3.Zero; // a rest on the way
                    else if(MeetingWalk(route,ref next,fast==2 || fast==1 && firstMeeting.State.Perch%2==0 ? 1.486f : 1)){var near=body.Position-player.Position;near.Y=0;meetingWay=near.Length()>1.4f ? near.Normalized()*.7f : Vector3.Zero;}
                    await MeetingFrames(1);if(body.Position.DistanceTo(was)>step){step=body.Position.DistanceTo(was);stepAt=$"{firstMeeting.At}: {was} {body.Position} {firstMeeting.Doing}";}was=body.Position;far=Mathf.Max(far,body.Position.DistanceTo(player.Position));if(firstMeeting.State.Phase!=FirstMeetingPhase.Done && body.Position.DistanceTo(player.Position)<closest){closest=body.Position.DistanceTo(player.Position);closeAt=$"{firstMeeting.At} {firstMeeting.Doing} {firstMeeting.Along:0.0} {body.Position}";}hidden=firstMeeting.InSight ? 0 : hidden+1;longest=Math.Max(longest,hidden);perches.Add(firstMeeting.State.Perch);best=Math.Max(best,firstMeeting.At);
                    using var q=new PhysicsShapeQueryParameters3D{Shape=core,CollisionMask=1,Transform=new(Basis.Identity,body.Position+Vector3.Up*.34f)};if(space.IntersectShape(q,1).Count>0){buried++;if(buriedAt=="")buriedAt=body.Position.ToString();}
                    if(firstMeeting.Flying){flewOver++;if(new Vector2(body.Position.X,body.Position.Z+52).Length()<10)overPool++;}
                }
                GD.Print($"MEETING MEASURED: to the exit in {ticks/60f:0.0} s, furthest {far:0.0} m, closest {closest:0.0} m ({closeAt}), longest out of sight {longest/60f:0.0} s, Pet step {step:0.000} ({stepAt}), in the air {flewOver/60f:0.0} s, over the pool {overPool/60f:0.0} s");
                Check(firstMeeting.State.Phase==FirstMeetingPhase.Done && player.Position.DistanceTo(Node("Exit"))<5,$"the hero follows it to the exit: {player.Position}");Check(perches.Count==9,"it has waited at every place");Check(buried==0,"it never flies through a stone "+buriedAt);Check(step<.2f,"it never jumps from place to place");Check(closest>.55f,"the hero never runs through it");Check(longest<300,"it is never long out of sight");Check(overPool>120,"it crosses the round hall through the air");
                Check(MeetingProfile.Read() is {Phase:FirstMeetingPhase.Done},"the end is kept");var stood=player.Position;meetingWay=Vector3.Left;await MeetingFrames(30);Check(player.Position.DistanceTo(stood)>1,"the player goes on walking freely");Check(!pet.Expedition.LastTeamIds.Contains(FirstMeetingState.StoryPet) && !GardenTamagochi().Any(p=>p.Body.IsVisibleInTree()),"the Pet has not been given to the player");
            }
            GD.Print($"FIRST_MEETING_CHECK_OK: {done} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("FIRST_MEETING_FAILED: "+error);GetTree().Quit(1);}
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

// G.6: dancing in the running game, on a copied profile (MORI_DANCING_INPUT, an old save without
// dancing). The parts can run side by side: --dancing-poses (every level, family, age and form measured
// frame by frame: footprints, soles, joints, nothing inside the ground), -garden (one whole dance as one
// action, all levels, a sitting dancer, several at once), -watchers, -places (unsuitable ground),
// -interrupt (pick-up, sleep, hunger, zone, editor, obstacle, save and load), -lesson (the academy) and
// -free (long reproducible garden runs, TamagochiDanceAudit). Without a part name all but -free run.
public partial class GardenGame
{
    // Frame-by-frame measurements of one danced performance (metres; joints in model units).
    internal sealed class DanceMeasure
    {
        internal int Frames,PlantedFrames;
        internal string FastMove="",SlipMove="",DeepMove="";
        internal float Slip,SoleGap,SoleDeep,Below,FootError,JointGap,Lift,FeetGap=99,HeadDeep,PawStep,BodyStep,FootStep,Travel,SeatGap;
        internal readonly List<float> Rolls=new(),Raises=new(),Opens=new(),HeadYaws=new();
        private readonly Dictionary<string,(bool Down,Vector3 At)> prints=new();
        private readonly Dictionary<string,Quaternion> turns=new();
        private readonly Dictionary<string,Vector3> feetWere=new();
        private Vector3? bodyWas;
        // Another phrase begins: the frame before belongs to something else.
        internal void Break(){prints.Clear();turns.Clear();feetWere.Clear();bodyWas=null;}
        private static readonly Dictionary<Mesh,Vector3[]> points=new();
        private static Vector3[] Points(Mesh mesh)
        {
            if(points.TryGetValue(mesh,out var known))return known;
            var list=new List<Vector3>();for(int i=0;i<mesh.GetSurfaceCount();i++)list.AddRange(mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array());
            return points[mesh]=list.Distinct().ToArray();
        }
        internal static IEnumerable<Vector3> Vertices(Node3D limb)
        {
            foreach(var mesh in limb.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Concat(limb is MeshInstance3D own ? new[]{own} : Array.Empty<MeshInstance3D>()))
                if(mesh.Mesh!=null && mesh.IsVisibleInTree())foreach(var v in Points(mesh.Mesh))yield return mesh.GlobalTransform*v;
        }
        // How deep a paw goes into the round of the head (0 = outside), as a share of the head's half width.
        internal static float PawInHead(Node3D art)
        {
            if(art.FindChild("HeadPivot",true,false) is not Node3D head)return 0;
            var skull=head.FindChildren("Head_*","MeshInstance3D",true,false).OfType<MeshInstance3D>().FirstOrDefault();if(skull==null)return 0;
            var box=skull.GetAabb();var centre=box.GetCenter();var half=box.Size/2;float deep=0;var into=skull.GlobalTransform.AffineInverse();
            foreach(string name in new[]{"PaddleL","PaddleR"})
                if(art.FindChild(name,true,false) is Node3D paw)
                    foreach(var v in Vertices(paw)){var p=(into*v-centre)/half;deep=Math.Max(deep,1-p.Length());}
            return deep;
        }
        internal void Add(ImportedTamagochi art,Node3D body,in DanceSample s,float floor,bool sitting,bool deep,Func<Vector3,float>? relief=null)
        {
            Frames++;float scale=ImportedTamagochi.DanceScale(art);
            Rolls.Add(s.Body.Roll);Raises.Add((s.Body.Left.Raise+s.Body.Right.Raise)/2);Opens.Add(Math.Max(s.Body.Left.Open,s.Body.Right.Open));HeadYaws.Add(s.Body.HeadYaw);
            FootError=Math.Max(FootError,sitting ? 0 : art.DanceFootError);
            if(bodyWas is {} was)BodyStep=Math.Max(BodyStep,(body.GlobalPosition-was).Length());
            bodyWas=body.GlobalPosition;
            Below=Math.Max(Below,(relief?.Invoke(body.GlobalPosition) ?? floor)-art.LowestPoint());
            foreach(var (name,mark) in new[]{("FootL",s.Left),("FootR",s.Right)})
            {
                var foot=(Node3D)art.FindChild(name,true,false);
                var at=foot.GlobalPosition;
                if(feetWere.TryGetValue(name,out var before)){float step=(at-before).Length();if(step>FootStep){FootStep=step;FastMove=$"{s.Move}@{s.Beat:0.00}";}}
                feetWere[name]=at;
                if(sitting)continue;
                float sole=art.LowestSole(foot);if(relief!=null)floor=relief(at);
                bool down=mark.Planted;
                if(down)
                {
                    PlantedFrames++;
                    SoleGap=Math.Max(SoleGap,sole-floor);if(floor-sole>SoleDeep){SoleDeep=floor-sole;DeepMove=$"{s.Move}@{s.Beat:0.00}#{Frames}";}
                    if(prints.TryGetValue(name,out var print) && print.Down){float slid=new Vector2(at.X-print.At.X,at.Z-print.At.Z).Length();if(slid>Slip){Slip=slid;SlipMove=$"{s.Move}@{s.Beat:0.00}#{Frames}";}}
                    else print=(true,at);
                    prints[name]=print.Down ? print : (true,at);
                }
                else {prints[name]=(false,at);Lift=Math.Max(Lift,sole-floor);}
            }
            if(!sitting)
            {
                var left=(Node3D)art.FindChild("FootL",true,false);var right=(Node3D)art.FindChild("FootR",true,false);
                var axis=right.GlobalPosition-left.GlobalPosition;axis.Y=0;axis=axis.Normalized();
                FeetGap=Math.Min(FeetGap,(Vertices(right).Min(v=>v.Dot(axis))-Vertices(left).Max(v=>v.Dot(axis)))/scale);
            }
            foreach(string name in new[]{"PaddleL","PaddleR"})
            {
                var paw=(Node3D)art.FindChild(name,true,false);
                JointGap=Math.Max(JointGap,art.PaddleShift(paw));
                if(turns.TryGetValue(name,out var q))PawStep=Math.Max(PawStep,q.AngleTo(paw.Quaternion));
                turns[name]=paw.Quaternion;
            }
            if(deep && sitting)
            {
                // What it sits on: the lowest point of the body itself (not of a foot or a paw).
                float seat=99;
                foreach(var mesh in art.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
                {
                    bool limb=false;for(Node? n=mesh;n!=null && n!=art;n=n.GetParent())limb|=n.Name.ToString().StartsWith("Foot") || n.Name.ToString().StartsWith("Paddle") || n.Name=="HeadPivot";
                    if(!limb && mesh.Mesh!=null && mesh.IsVisibleInTree())foreach(var v in Points(mesh.Mesh))seat=Math.Min(seat,(mesh.GlobalTransform*v).Y);
                }
                SeatGap=Math.Max(SeatGap,seat-floor);
            }
            if(deep)HeadDeep=Math.Max(HeadDeep,PawInHead(art));
            Travel=Math.Max(Travel,new Vector2(s.X,s.Z).Length());
        }
        private static double R(float v)=>Math.Round(v,4);
        internal object Json()=>new{Frames,PlantedFrames,slip=R(Slip),soleGap=R(SoleGap),soleDeep=R(SoleDeep),belowGround=R(Below),footError=R(FootError),jointShift=R(JointGap),lift=R(Lift),feetGap=R(FeetGap),
            pawInHead=R(HeadDeep),pawTurnPerFrame=R(PawStep),bodyPerFrame=R(BodyStep),footPerFrame=R(FootStep),seatGap=R(SeatGap),FastMove,SlipMove,DeepMove,travel=R(Travel),
            rollRange=R(Rolls.Count==0 ? 0 : Rolls.Max()-Rolls.Min()),pawRange=R(Raises.Count==0 ? 0 : Raises.Max()-Raises.Min()),openMost=R(Opens.DefaultIfEmpty(0).Max())};
    }
    private static ImportedTamagochi DanceModel(Node3D parent,string form,bool crawls,string id,float evolution=0)
    {
        var art=ImportedTamagochi.Build(parent,form);art.Name="Art";
        var state=new PetState{Name=id,Form=form,Run=crawls ? 0 : 300,Energy=90,Fullness=90};
        ImportedTamagochi.BindPresentation(art,state,false,id);ImportedTamagochi.ApplyDevelopment(art,state);
        return art;
    }

    private bool dancingCheckStarted;
    private async void RunDancingChecks()
    {
        if(dancingCheckStarted)return;dancingCheckStarted=true;
        var arguments=OS.GetCmdlineUserArgs();
        if(arguments.Contains("--dancing-free")){_=TamagochiDanceAudit.Run(this);return;}
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_DANCING_INPUT");
            if(!File.Exists(input))throw new Exception("Explicit copied profile required (MORI_DANCING_INPUT)");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            var log=new List<string>();var report=new Dictionary<string,object>();
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;log.Add(message);GD.Print("DANCING_CHECK: "+message);}
            void Info(string text)=>GD.Print("DANCING_CHECK_INFO "+text);
            var partNames=new[]{"poses","garden","sitting","together","watchers","places","interrupt","lesson"};
            var asked=partNames.Where(n=>arguments.Contains("--dancing-"+n)).ToArray();
            bool Part(string name)=>asked.Length==0 || asked.Contains(name);
            report["parts"]=asked.Length==0 ? partNames : asked;
            var raw=JsonNode.Parse(File.ReadAllText(input))!.AsObject();
            pet=SaveStore.Load(input,out _);mainActivity=null;carrying=sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(2,0,3);friendArt.QueueFree();friendArt=BuildLifeArt();
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            async System.Threading.Tasks.Task Shot(string name)
            {
                if(DisplayServer.GetName()=="headless")return;
                gardenSky.Advance(60,true);GardenHorizon.Lighting(world,GardenDayCycle.Evaluate(60),camera.Far);
                // Everybody holds still for the picture (the models would go on without their garden frame).
                var models=GetTree().Root.FindChildren("*","Node3D",true,false).OfType<ImportedTamagochi>().Where(m=>m.IsPhysicsProcessing()).ToArray();
                foreach(var m in models)m.SetPhysicsProcess(false);
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                var picture=GetViewport().GetTexture().GetImage();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); // back at the start of a physics frame
                foreach(var m in models)m.SetPhysicsProcess(true);
                picture.SavePng(Path.Combine(directory,name+".png"));
                gardenSky.Advance(pet.GardenSeconds,true);GardenHorizon.Lighting(world,GardenDayCycle.Evaluate(pet.GardenSeconds),camera.Far);
            }
            void View(Vector3 eye,Vector3 target){cameraRig.Follow(player.Position,0,true);camera.GlobalPosition=eye;camera.LookAt(target);}
            void Interface(bool on){foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=on;}

            if(Part("poses"))
            {
                // ---- Every level, family, age, form and posture, measured in every frame ----
                var centre=new Vector3(0,0,5);
                var ground=TamagochiGroundNavigation.CheckPoint(friend,centre,NavigationContext.Garden,0,.35f).Floor;
                var hidden=GardenTamagochi().Select(l=>l.Body).Where(n=>n.Visible).ToArray();foreach(var n in hidden)n.Visible=false;player.Position=new(12,0,12);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var measured=new Dictionary<string,object>();var failures=new List<string>();
                // What the accepted singing and idea poses of the same model do with their paws under the head.
                float accepted;
                {
                    var stand=new Node3D{Position=ground};world.AddChild(stand);var art=DanceModel(stand,"seed",false,"pose-reference");
                    accepted=0;
                    for(float t=0;t<4;t+=1/30f){ImportedTamagochi.SingPose(art,this,new(t,.5f,.5f+.5f*Mathf.Sin(t*2),5,false,1,false));art._PhysicsProcess(1/30.0);accepted=Math.Max(accepted,DanceMeasure.PawInHead(art));}
                    for(float t=0;t<1;t+=1/30f){ImportedTamagochi.IdeaPose(art,1);art._PhysicsProcess(1/30.0);accepted=Math.Max(accepted,DanceMeasure.PawInHead(art));}
                    stand.QueueFree();
                }
                var bodies=new (string Name,string Form,bool Crawls)[]{("child","seed",false),("adult","bloom",false),("adult stone","stone",false),("adult comet","comet",false),("child that cannot stand","seed",true),("adult that cannot stand","bloom",true)};
                float beatStep=1/60f;
                // The bodies can be measured side by side: --body=child,sitting ...
                string only=arguments.FirstOrDefault(x=>x.StartsWith("--body="))?[7..] ?? "";
                bool Wanted(string name)=>only.Length==0 || only.Split('+').Contains(name.Replace(' ','-'));
                foreach(var (name,form,crawls) in bodies.Where(b=>Wanted(b.Name)))
                    foreach(string family in TamagochiDanceBook.Families)
                        foreach(int level in form is "stone" or "comet" ? new[]{3,5} : new[]{1,2,3,4,5})
                        {
                            var stand=new Node3D{Position=ground};world.AddChild(stand);var art=DanceModel(stand,form,crawls,"pose-"+name);
                            var dance=TamagochiDanceBook.Perform(family,level,"pose-"+name,0,crawls);var m=new DanceMeasure();object owner=new();
                            for(int i=0;i<20;i++){ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);art._PhysicsProcess(beatStep);}
                            for(float t=0;t<.5f;t+=beatStep){ImportedTamagochi.DancePose(art,owner,new(dance.At(0),ground,0,crawls,Mathf.SmoothStep(0,1,t/.45f)));art._PhysicsProcess(beatStep);}
                            int frame=0;
                            for(float t=0;t<dance.Seconds;t+=beatStep,frame++)
                            {
                                var s=dance.At(t);
                                if(!crawls){var (at,yaw)=ImportedTamagochi.DancePlace(art,s,ground,0);stand.Position=at;stand.Rotation=new(0,yaw,0);}
                                bool posed=ImportedTamagochi.DancePose(art,owner,new(s,ground,0,crawls,1));
                                art._PhysicsProcess(beatStep);
                                if(!posed)failures.Add($"{name} {family} {level}: pose refused");
                                m.Add(art,stand,s,ground.Y,crawls,frame%6==0);
                            }
                            string key=$"{name}, {family}, level {level}";measured[key]=m.Json();
                            void Need(bool ok,string what){if(!ok)failures.Add($"{key}: {what}");}
                            Need(m.Slip<=.002f && m.FootError<=.002f,$"a planted foot slides {m.Slip*1000:0.0} mm (off its print {m.FootError*1000:0.0} mm, {m.SlipMove})");
                            Need(m.SoleGap<=.008f && m.SoleDeep<=.002f,$"soles {m.SoleGap*1000:0.0} mm above, {m.SoleDeep*1000:0.0} mm in the ground");
                            Need(m.Below<=.002f,$"something is {m.Below*1000:0.0} mm in the ground");
                            Need(m.JointGap<=ImportedTamagochi.ArmGive+1e-3f,$"a shoulder joint is {m.JointGap:0.000} away");
                            Need(crawls || m.Lift>=.008f*ImportedTamagochi.DanceScale(art) && m.Lift<=.06f,$"steps lift {m.Lift*1000:0} mm");
                            Need(crawls || m.FeetGap>=-.004f,$"the feet cross by {-m.FeetGap*1000:0.0} mm");
                            Need(m.HeadDeep<=accepted+.02f,$"a paw goes {m.HeadDeep:0.00} into the head (accepted poses {accepted:0.00})");
                            Need(m.PawStep<=.20f && m.BodyStep<=.008f && m.FootStep<=.012f,$"jerky: paw {m.PawStep:0.00} rad, body {m.BodyStep*1000:0} mm, foot {m.FootStep*1000:0} mm in one frame ({m.FastMove})");
                            Need(m.SeatGap<=.012f,$"the sitting body is {m.SeatGap*1000:0} mm above the ground");
                            Need(!crawls || dance.LeftSwings.Count==0 && m.BodyStep<1e-4f,"a sitting dancer stays where it sits");
                            stand.QueueFree();
                        }
                report["poses"]=measured;report["acceptedPawInHead"]=accepted;
                File.WriteAllText(Path.Combine(directory,"dancing-poses.json"),JsonSerializer.Serialize(new{accepted,measured,failures},new JsonSerializerOptions{WriteIndented=true}));
                foreach(var f in failures.Take(30))Info("pose failure: "+f);
                if(DisplayServer.GetName()!="headless")
                {
                    // Contact sheets: the whole dance of each level in eight moments, for the eye.
                    Interface(false);HideNameTags();
                    foreach(var (who,form,crawls) in new[]{("child","seed",false),("adult","bloom",false),("sitting","seed",true)}.Where(b=>Wanted(b.Item1)))
                        foreach(string family in TamagochiDanceBook.Families)
                            foreach(int level in new[]{1,2,3,4,5})
                            {
                                var sheet=Image.CreateEmpty(8*240,270,false,Image.Format.Rgb8);
                                var stand=new Node3D{Position=ground};world.AddChild(stand);var art=DanceModel(stand,form,crawls,"sheet-"+who);
                                var dance=TamagochiDanceBook.Perform(family,level,"sheet-"+who,0,crawls);object owner=new();float t=0;
                                for(int shot=0;shot<8;shot++)
                                {
                                    float until=dance.Seconds*(shot+.62f)/8;
                                    for(;t<until;t+=beatStep)
                                    {
                                        var s=dance.At(t);if(!crawls){var (at,yaw)=ImportedTamagochi.DancePlace(art,s,ground,0);stand.Position=at;stand.Rotation=new(0,yaw,0);}
                                        ImportedTamagochi.DancePose(art,owner,new(s,ground,0,crawls,1));
                                        ImportedTamagochi.Express(art,owner,level<=1 ? TamagochiExpression.Focused : level==2 ? TamagochiExpression.Neutral : TamagochiExpression.Happy,.3f,.7f);
                                        art._PhysicsProcess(beatStep);
                                    }
                                    art.SetPhysicsProcess(false);
                                    View(ground+new Vector3(.22f,.42f,1.05f),ground+new Vector3(0,.20f,0));
                                    gardenSky.Advance(60,true);GardenHorizon.Lighting(world,GardenDayCycle.Evaluate(60),camera.Far);
                                    for(int i=0;i<2;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                                    var image=GetViewport().GetTexture().GetImage();image.Convert(Image.Format.Rgb8);
                                    int h=(int)(image.GetHeight()*.52f),w=(int)(h*240f/270);image=image.GetRegion(new((image.GetWidth()-w)/2,(int)(image.GetHeight()*.22f),w,h));image.Resize(240,270,Image.Interpolation.Lanczos);
                                    sheet.BlitRect(image,new(0,0,240,270),new(shot*240,0));
                                }
                                sheet.SavePng(Path.Combine(directory,$"sheet-{who}-{family}-{level}.png"));
                                stand.QueueFree();
                            }
                    Interface(true);
                }
                foreach(var n in hidden)n.Visible=true;
                Check(failures.Count==0,$"poses: {measured.Count} dances (levels 1–5, both families, child and adult forms, sitting): footprints hold, soles stand on the ground, joints keep, nothing sinks or crosses"+(failures.Count==0 ? "" : ": "+string.Join("; ",failures.Take(6))));
            }
            // ---- Helpers of the garden parts ----
            var residents=pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
            if(residents.Length<2 || !pet.CanAct)throw new Exception("The copied profile needs Mori and two hatched residents");
            var a=residents[0];var b=residents[1];
            void Fresh(){foreach(var s in residents.Select(r=>r.Tamagochi!).Append(pet)){s.Energy=90;s.Fullness=90;s.Joy=70;s.Fun=60;}}
            Fresh();
            GardenEgg Node(GardenEggState record)=>GardenResidents.Single(e=>e.Data.Id==record.Id);
            TamagochiDancing DanceOf(GardenEggState r)=>Node(r).Layer.Autonomy.Leisure.Dancing;
            TamagochiDanceWatcher EyeOf(TamagochiInteractionLayer layer)=>layer==MainLayer ? moriAutonomy.DanceWatcher : layer.Autonomy.DanceWatcher;
            void SetLevel(PetState s,int level)=>s.Skills[TamagochiLessonCatalog.Dancing]=level;
            int Leases(string kind)=>TamagochiPerchChoice.Registry(friend).Entries.Count(e=>e.Request.Key.Kind==kind);
            int SpotLeases()=>Leases("DanceSpot");int WatchLeases()=>Leases(TamagochiDanceWatcher.PlaceKind);
            TamagochiInteractionLayer LayerOf(CharacterBody3D body)=>body==friend ? MainLayer : GardenResidents.First(e=>e==body).Layer;
            void GardenFrame(float dt)
            {
                foreach(var toy in GardenToys)toy.Advance(dt);
                if(zone==GardenZone.Garden && musicGroup.Active)
                    musicGroup.Advance(dt,pet,BallParticipants(),Array.Empty<TamagochiIntroductions.Candidate>(),GardenToys,PauseForSocial,allowStart:false);
                if(zone==GardenZone.Garden && (ballGame.Active || GardenToys.Any(t=>t.IsBeachBall && t.PlayActor!=null)))
                    ballGame.Advance(dt,pet,BallParticipants(),BallInviteCandidates(),GardenToys,PauseForSocial,socialReactions.Policy);
                UpdateEggs(dt);StepMainTamagochi(dt);AdvanceAcademyFrame(dt);TamagochiGroundDrawings.Advance(dt);
            }
            void Frames(float seconds,float dt=.05f){for(float t=0;t<seconds-1e-4f;t+=dt)GardenFrame(dt);}
            async System.Threading.Tasks.Task<float> Tick(){GardenFrame(1/60f);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);return 1/60f;}
            void Put(CharacterBody3D who,Vector3 at){who.Position=at;who.ResetPhysicsInterpolation();}
            void Free(CharacterBody3D who)
            {
                if(GardenSocialUses(who))CancelSharedFor(who,"Dancing check");
                LayerOf(who).Autonomy.Interests.Cancel(who,LayerOf(who).Art);
                AdapterFor(who).CancelAction("Dancing check: a free moment");
            }
            // Started in a free moment, as the leisure branch would.
            bool Begin(TamagochiDancing dance,Func<CharacterBody3D> body,Func<Node3D> art,PetState state,string? family=null)
            {
                for(float t=0;t<45;t+=.1f)
                {
                    var who=body();var layer=LayerOf(who);
                    if(GardenSocialUses(who) && t>=8)Free(who);
                    if(layer.Motion.OnCliffRoute && t>=8){layer.Autonomy.Perch.Cancel();layer.Motion.StopCliffRoute();Put(who,who==friend ? new(1,0,4) : new(-2,0,4));}
                    if(layer.Motion.IsSwimmingAt(who) || who.Position.Y>.15f && t>=4)Put(who,who==friend ? new(1,0,4) : new(-2,0,4));
                    if(GardenSocialUses(who) || layer.Motion.OnCliffRoute || state.Deliberation is {State:"Thinking"} || layer.Held || ImportedTamagochi.Pausing(art())){GardenFrame(.1f);continue;}
                    if(dance.TryBegin(who,art(),state,null,layer.Motion,family))return true;
                    // Busy with one thing after another: the dance begins in the very moment the Pet becomes free.
                    if(dance.LastAdmission=="Action slot unavailable" && t>=2){Free(who);if(dance.TryBegin(who,art(),state,null,layer.Motion,family))return true;}
                    GardenFrame(.1f);
                }
                Info($"refused: {dance.LastAdmission}; current {IndividualActionFor(body())?.Lifecycle.Current?.Type}");
                return false;
            }
            bool Dancing(TamagochiDancing dance,Func<CharacterBody3D> body,Func<Node3D> art,Func<PetState> state,string? family=null)
            {
                for(int i=0;i<5;i++)
                {
                    if(!Begin(dance,body,art,state(),family))return false;
                    for(float t=0;dance.Active && dance.Phase!="Dance" && t<20;t+=.05f)GardenFrame(.05f);
                    Frames(.6f);
                    if(dance.Active && dance.Phase=="Dance")return true;
                    Info($"retry after: {dance.LastReason} (phase {dance.Phase})");Frames(4,.1f);Fresh();
                }
                return false;
            }
            void Nothing(string what,TamagochiDancing dance,CharacterBody3D body,Node3D art,PetState state,int level,int completed)
            {
                Check(!dance.Active && TamagochiDanceStage.Active.All(d=>d.Body!=body) && SpotLeases()==0 && !ImportedTamagochi.Dances(art) && !TamagochiCreativeSkills.Performing(body==friend ? "main" : ((GardenEgg)body).Data.Id,TamagochiCreativeSkills.Dancing),
                    $"{what}: the dance ends at once; no stage, dance floor, pose or editor mark is left ({dance.LastReason})");
                Check(dance.Completed==completed && TamagochiAcademy.Level(state,TamagochiLessonCatalog.Dancing)==level && IndividualActionFor(body)?.Lifecycle.Current?.Type!="Dancing",
                    $"{what}: an unfinished dance does not count, the level is unchanged, the action is over");
            }
            var A=a.Tamagochi!;
            // --levels=1+3: the levels can run side by side.
            int[] LevelsAsked(){string only=arguments.FirstOrDefault(x=>x.StartsWith("--levels="))?[9..] ?? "1+2+3+4+5";return only.Split('+').Select(int.Parse).ToArray();}
            // The real ground under a point (the garden is not a table: a few millimetres up and down).
            float UnderFoot(Vector3 at){var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.25f,at-Vector3.Up*.25f,1));return hit.Count>0 ? ((Vector3)hit["position"]).Y : at.Y;}

            if(Part("garden"))
            {
                // ---- Old save ----
                Check(raw["Skills"]?.AsObject().ContainsKey(TamagochiLessonCatalog.Dancing)!=true && residents.Select(r=>r.Tamagochi!).Append(pet).All(s=>TamagochiAcademy.Level(s,TamagochiLessonCatalog.Dancing)==0),"an old save reads Dancing 0 for every Pet");
                Frames(60,.1f);
                Check(residents.All(r=>DanceOf(r).Started==0) && moriAutonomy.Leisure.Dancing.Started==0,"without the skill nobody dances in 60 s of garden time");
                Check(!DanceOf(a).TryBegin(Node(a),Node(a).Layer.Art,A,null,Node(a).Layer.Motion) && DanceOf(a).LastAdmission=="Dancing not learned","level 0 is refused by the executor itself");
                // ---- One whole dance per level, by two bodies: one action, all stages, measured on the live Pets ----
                var measured=new Dictionary<string,object>();
                var dancers=new List<(string Name,Func<CharacterBody3D> Body,Func<Node3D> Art,PetState State,TamagochiDancing Dance)>{(A.Name,()=>Node(a),()=>Node(a).Layer.Art,A,DanceOf(a)),(pet.Name+" (main)",()=>friend,()=>friendArt,pet,moriAutonomy.Leisure.Dancing)};
                int number=0;
                foreach(int level in LevelsAsked())
                {
                    var (name,body,art,state,dance)=dancers[level%2==1 ? 0 : 1];
                    if(ImportedTamagochi.CrawlsByNature(art()))state.Run=Math.Max(state.Run,300);
                    SetLevel(state,level);
                    for(int tries=0;;tries++)
                    {
                        Fresh();Put(body(),new(-2+.8f*level,0,4.6f));foreach(var r in residents)if(Node(r)!=body())Put(Node(r),new(6+residents.ToList().IndexOf(r)*1.4f,0,11));if(friend!=body())Put(friend,new(4,0,11));
                        Frames(.5f);
                        int done=dance.Completed,starts=dance.Started;float energy=state.Energy;int gained=TamagochiAcademy.Level(state,TamagochiLessonCatalog.Dancing);
                        Check(Begin(dance,body,art,state),$"level {level}: {name} starts a dance ({dance.Current?.Title})");
                        Check(SpotLeases()==1 && dance.Level==level && IndividualActionFor(body())?.Lifecycle.Current is {Type:"Dancing"},$"level {level}: one Leisure action with one reserved dance floor");
                        var phases=new List<string>{dance.Phase};var m=new DanceMeasure();var performance=dance.Current!;Vector3 floor=default;int doubled=0,shots=0;bool performing=false;float worstBody=0;
                        var where=body().Position;float t=0;
                        for(;dance.Active && t<75;)
                        {
                            t+=await Tick();
                            if(dance.Phase!=phases[^1])phases.Add(dance.Phase);
                            worstBody=Math.Max(worstBody,(body().Position-where).Length());where=body().Position;
                            doubled+=TamagochiSongStage.Active.Any(x=>x.Body==body()) || TamagochiDrawingStage.Active.Any(x=>x.Body==body()) ? 1 : 0;
                            if(dance.Phase!="Dance")continue;
                            performing|=TamagochiCreativeSkills.Performing(body()==friend ? "main" : a.Id,TamagochiCreativeSkills.Dancing);
                            floor=dance.Spot;
                            m.Add((ImportedTamagochi)art(),body(),performance.At(dance.DanceTime),floor.Y,performance.Sitting,m.Frames%8==0,UnderFoot);
                            float k=dance.DanceTime/performance.Seconds;
                            if(shots<4 && k>new[]{.12f,.38f,.64f,.93f}[shots])
                            {
                                Notify("",0);HideNameTags();Interface(false);
                                var front=new Basis(Vector3.Up,performance.Family.Length>0 ? body().Rotation.Y-performance.At(dance.DanceTime).Yaw : 0);View(floor+front*new Vector3(.30f,.48f,1.15f),floor+new Vector3(0,.19f,0));await Shot($"dancing-garden-level{level}-{++shots}");Interface(true);
                            }
                        }
                        if(phases[^1]!=dance.Phase)phases.Add(dance.Phase);
                        if(dance.Completed==done && tries<4){Info($"level {level}: taken over ({dance.LastReason}{(dance.LastInTheWay is {} w && dance.LastReason.StartsWith("Some") ? $": {LayerOf(w).Autonomy.Interests.GetType().Name} {IndividualActionFor(w)?.Lifecycle.Current?.Type}/{IndividualActionFor(w)?.Lifecycle.Current?.ExecutionPhase}, shared {GardenSocialUses(w)}, watching {EyeOf(LayerOf(w)).Watching}, {w.Position.DistanceTo(body().Position):0.00} m" : "")}), tried again");Frames(4,.1f);continue;}
                        measured[$"level {level}, {name}"]=new{performance.Family,seconds=Math.Round(performance.Seconds,1),phases,measure=m.Json()};
                        Check(dance.Completed==done+1 && phases.Where(p=>p is not "Approach").SequenceEqual(new[]{"Settle","Prepare","Dance","Finish","Inactive"}),$"level {level}: one whole dance: {string.Join(" → ",phases)}");
                        Check(performing && doubled==0,$"level {level}: the editor sees it; never dancing and singing or drawing at once");
                        Check(m.Slip<=.003f && m.FootError<=.003f && m.SoleGap<=.010f && m.SoleDeep<=.004f && m.Below<=.004f && m.JointGap<=ImportedTamagochi.ArmGive+1e-3f && worstBody<=.03f,
                            $"level {level}: on the real ground the footprints hold (slide {m.Slip*1000:0.0} mm), soles {m.SoleGap*1000:0.0} mm above / {m.SoleDeep*1000:0.0} mm in, joints in place, no teleport");
                        Check(TamagochiAcademy.Level(state,TamagochiLessonCatalog.Dancing)==gained && energy-state.Energy<6,$"level {level}: dancing teaches nothing and costs only ordinary energy");
                        Check(SpotLeases()==0 && TamagochiDanceStage.Active.Count==0 && !ImportedTamagochi.Dances(art()) && dance.ReadyIn is >178 and <241,$"level {level}: afterwards everything is released; next dance in {dance.ReadyIn:0} s at the earliest");
                        break;
                    }
                    number++;
                }
                report["garden"]=measured;
                Frames(2);
            }
            if(Part("sitting"))
            {
                // ---- A Pet that cannot stand dances sitting, without getting up or learning to walk ----
                {
                    Fresh();SetLevel(A,3);var run=A.Run;A.Run=0;Frames(1);var layer=Node(a).Layer;ImportedTamagochi.ApplyDevelopment(layer.Art,A);
                    Check(ImportedTamagochi.CrawlsByNature(layer.Art),$"{A.Name} cannot stand (Run 0)");
                    Put(Node(a),new(0,0,5));Frames(.5f);
                    Check(Dancing(DanceOf(a),()=>Node(a),()=>Node(a).Layer.Art,()=>A) && DanceOf(a).Sitting,"it dances sitting");
                    var m=new DanceMeasure();var d=DanceOf(a);var p=d.Current!;var at=Node(a).Position;bool shot=false;
                    for(float t=0;d.Phase=="Dance" && t<60;)
                    {
                        t+=await Tick();if(d.Phase!="Dance")break;m.Add((ImportedTamagochi)Node(a).Layer.Art,Node(a),p.At(d.DanceTime),d.Spot.Y,true,m.Frames%8==0);
                        if(!shot && d.DanceTime>p.Seconds*.6f){shot=true;Interface(false);View(d.Spot+Node(a).GlobalBasis*new Vector3(.30f,.42f,1.10f),d.Spot+new Vector3(0,.16f,0));await Shot("dancing-garden-sitting");Interface(true);}
                    }
                    Check((Node(a).Position-at).Length()<.01f && m.Below<=.004f && m.SeatGap<=.012f && A.Run<1,$"it stays where it sits, its body on the ground (gap {m.SeatGap*1000:0} mm); walking is not forced or learned by it");
                    Frames(4);A.Run=run;
                }
            }
            if(Part("together"))
            {
                // ---- Several at once: apart, each its own dance and phase, never more than three ----
                {
                    Fresh();foreach(var r in residents)SetLevel(r.Tamagochi!,3);SetLevel(pet,4);
                    var group=new List<(Func<CharacterBody3D> Body,Func<Node3D> Art,PetState State,TamagochiDancing Dance)>{(()=>friend,()=>friendArt,pet,moriAutonomy.Leisure.Dancing)};
                    group.AddRange(residents.Take(3).Select(r=>((Func<CharacterBody3D>)(()=>Node(r)),(Func<Node3D>)(()=>Node(r).Layer.Art),r.Tamagochi!,DanceOf(r))));
                    var spots=new[]{new Vector3(-3,0,3.5f),new Vector3(0,0,7),new Vector3(3.5f,0,3.5f),new Vector3(-1.5f,0,9.5f)};
                    for(int i=0;i<group.Count;i++)Put(group[i].Body(),spots[i]);
                    Frames(.5f);foreach(var g in group)Free(g.Body());
                    var before=group.Select(g=>g.Dance.Completed).ToArray();int most=0;float apart=99,phaseGap=0;bool consistent=true,single=true,refused=group.Count<4,shot=false;
                    foreach(var g in group){g.Dance.TryBegin(g.Body(),g.Art(),g.State,null,LayerOf(g.Body()).Motion);refused|=g.Dance.LastAdmission=="Enough dancers nearby";}
                    for(float t=0,retry=0;t<140 && group.Select((g,i)=>g.Dance.Completed>before[i]).Any(x=>!x);t+=.05f)
                    {
                        GardenFrame(.05f);retry+=.05f;
                        if(retry>=1)
                        {
                            retry=0;
                            for(int i=0;i<group.Count;i++)
                            {
                                var g=group[i];if(g.Dance.Active || g.Dance.Completed>before[i] || GardenSocialUses(g.Body()))continue;
                                g.State.Energy=Math.Max(g.State.Energy,60);g.State.Fullness=Math.Max(g.State.Fullness,60);
                                g.Dance.TryBegin(g.Body(),g.Art(),g.State,null,LayerOf(g.Body()).Motion);refused|=g.Dance.LastAdmission=="Enough dancers nearby";
                            }
                        }
                        var live=TamagochiDanceStage.Active;most=Math.Max(most,live.Count);consistent&=SpotLeases()==group.Count(g=>g.Dance.Active);
                        single&=live.All(d=>TamagochiSongStage.Active.All(x=>x.Body!=d.Body) && TamagochiDrawingStage.Active.All(x=>x.Body!=d.Body));
                        for(int i=0;i<live.Count;i++)for(int j=i+1;j<live.Count;j++)
                        {
                            apart=Math.Min(apart,new Vector2(live[i].Body.Position.X-live[j].Body.Position.X,live[i].Body.Position.Z-live[j].Body.Position.Z).Length());
                            if(live[i].Phase=="Dance" && live[j].Phase=="Dance")phaseGap=Math.Max(phaseGap,Math.Abs(live[i].Time/live[i].Performance.BeatSeconds-live[j].Time/live[j].Performance.BeatSeconds));
                        }
                        if(!shot && live.Count(d=>d.Phase=="Dance" && d.Time>4)>=2)
                        {
                            shot=true;await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);var mid=live.Aggregate(Vector3.Zero,(s,d)=>s+d.Spot)/live.Count;Interface(false);View(mid+new Vector3(.4f,2.4f,4.2f),mid);await Shot("dancing-garden-several");Interface(true);
                        }
                    }
                    report["several"]=new{most,apart=Math.Round(apart,2),phaseGap=Math.Round(phaseGap,2)};
                    Check(most>=2 && most<=TamagochiDanceStage.MaximumDancers && refused,$"several Pets dance at once on their own, at most three (seen {most})");
                    Check(apart>=.8f && consistent && single,$"each on its own reserved floor (closest {apart:0.00} m), one action per Pet");
                    Check(phaseGap>.3f,$"each in its own time (up to {phaseGap:0.0} beats apart)");
                    foreach(var g in group)g.Dance.Cancel("check");Frames(.4f);
                    Check(SpotLeases()==0 && TamagochiDanceStage.Active.Count==0,"all floors are released");
                }
            }

            if(Part("watchers"))
            {
                // Controlled choices (separate from how often they happen by themselves).
                var others=residents.Where(r=>r!=a).Select(r=>r.Tamagochi!).Append(pet).ToArray();
                {
                    PetState Of(int curious,int kindness,int solitude)=>new(){Name="W",Energy=90,Fullness=90,Joy=70,Fun=60,Personality=new TamagochiPersonality{Curious=curious,Kindness=kindness,Solitude=solitude}};
                    (int W,int G,int I) Count(PetState s,float affection,bool free=true){int w=0,g=0,n=0;for(int i=0;i<400;i++)switch(TamagochiDanceWatcher.Choose(s,"w"+i%20,"d",i,3,free,affection)){case "watch":w++;break;case "glance":g++;break;default:n++;break;}return (w,g,n);}
                    var curious=Count(Of(100,80,-100),0);var loner=Count(Of(-60,0,100),0);var plain=Count(Of(0,0,0),0);var fond=Count(Of(0,0,0),100);var cold=Count(Of(0,0,0),-100);var busy=Count(Of(100,80,-100),100,false);
                    report["choices"]=new{curious,loner,plain,fond,cold,busy};Info("choices "+JsonSerializer.Serialize(new{c=curious.W,l=loner.W,p=plain.W,f=fond.W,co=cold.W,b=busy.W}));
                    Check(curious.W>plain.W && plain.W>loner.W && loner.I>plain.I,$"character decides: of 400 dances a curious Pet watches {curious.W}, an ordinary one {plain.W}, a loner {loner.W}");
                    Check(fond.W>plain.W && plain.W>cold.W,$"relationship decides: a friend's dance is watched {fond.W}, a stranger's {plain.W}, an unloved one's {cold.W} times");
                    Check(busy.W==0 && plain.G>0 && plain.I>0,"a busy Pet never leaves its business; glancing and ignoring are ordinary choices");
                    Check(Enumerable.Range(0,50).All(i=>TamagochiDanceWatcher.Choose(Of(0,0,0),"x","d",i,3,true,0)==TamagochiDanceWatcher.Choose(Of(0,0,0),"x","d",i,3,true,0)),"one decision per dance, not a draw per frame");
                }
                foreach(var o in others){o.Personality.Curious=100;o.Personality.Kindness=80;o.Personality.Solitude=-100;}
                Fresh();SetLevel(A,3);
                var eyes=new List<(TamagochiDanceWatcher Eye,Func<CharacterBody3D> Body)>{(EyeOf(MainLayer),()=>friend)};
                eyes.AddRange(residents.Where(r=>r!=a).Select(r=>(EyeOf(Node(r).Layer),(Func<CharacterBody3D>)(()=>Node(r)))));
                int tries=0,mostWatchers=0,cancels=0;float closest=99;bool shot=false,cheered=false,leasesOk=true;var dance=DanceOf(a);
                while(tries<8 && !(shot && cheered))
                {
                    tries++;Put(Node(a),new(-2,0,4));
                    if(!Dancing(dance,()=>Node(a),()=>Node(a).Layer.Art,()=>A))continue;
                    var at=dance.Spot;var around=new[]{new Vector3(2.4f,0,1.0f),new Vector3(-2.4f,0,1.4f),new Vector3(.4f,0,2.8f)};
                    for(int i=0;i<eyes.Count;i++){var who=eyes[i].Body();Free(who);Put(who,at+around[i%around.Length]);var look=at-who.Position;who.Rotation=new(0,Mathf.Atan2(look.X,look.Z),0);}
                    var decided=eyes.Select(e=>e.Eye.FreeDecisions).ToArray();int cheers=eyes.Sum(e=>e.Eye.Cheered);
                    for(float t=0;(dance.Active || eyes.Any(e=>e.Eye.Watching)) && t<70;t+=.05f)
                    {
                        if(t<6)for(int i=0;i<eyes.Count;i++)if(eyes[i].Eye.FreeDecisions==decided[i])Free(eyes[i].Body());
                        GardenFrame(.05f);
                        int now=TamagochiDanceStage.OfId(a.Id)?.Watchers ?? 0;mostWatchers=Math.Max(mostWatchers,now);leasesOk&=WatchLeases()==eyes.Count(e=>e.Eye.Watching);
                        if(dance.Phase!="Dance")continue;
                        foreach(var (eye,body) in eyes)
                        {
                            if(!eye.Watching)continue;var who=body();
                            closest=Math.Min(closest,new Vector2(who.Position.X-Node(a).Position.X,who.Position.Z-Node(a).Position.Z).Length());
                            if(!shot && eye.Arrived){shot=true;for(int k=0;k<20;k++)await Tick();Interface(false);var mid=(at+who.Position)*.5f;var across=(who.Position-at).Cross(Vector3.Up).Normalized();if(across.Dot(Node(a).GlobalBasis.Z)<0)across=-across;View(mid+across*1.7f+Vector3.Up*.85f,mid+Vector3.Up*.12f);await Shot("dancing-garden-watchers");Interface(true);}
                        }
                    }
                    cheered|=eyes.Sum(e=>e.Eye.Cheered)>cheers;cancels=dance.Cancelled;Info($"watched dance {tries}: {dance.LastReason}, cheers {eyes.Sum(e=>e.Eye.Cheered)-cheers}, "+string.Join("; ",eyes.Select(e=>e.Eye.LastChoice+"/"+e.Eye.LastStop)));Frames(2);
                }
                report["watchers"]=new{tries,mostWatchers,closest=Math.Round(closest,2),cancels,eyes=eyes.Select(e=>e.Eye.Snapshot()).ToArray()};Info("watchers "+JsonSerializer.Serialize(report["watchers"]));
                Check(shot && cheered,$"curious Pets come over, watch from beside the floor and are glad at the end ({tries} dance(s))");
                Check(mostWatchers<=TamagochiDanceStage.MaximumWatchers && closest>=.5f && leasesOk,$"at most two watch, each on its reserved place (closest {closest:0.00} m), no crowd");
                Check(eyes.All(e=>!e.Eye.Watching) && WatchLeases()==0 && SpotLeases()==0,"afterwards they go back to their own business; no place stays reserved");
                // Uninterested ones carry on.
                foreach(var o in others){o.Personality.Curious=-100;o.Personality.Kindness=-60;o.Personality.Solitude=100;}
                int watchedBefore=eyes.Sum(e=>e.Eye.Watched),ignoredBefore=eyes.Sum(e=>e.Eye.Ignored+e.Eye.Glanced);
                for(int i=0;i<2;i++)
                {
                    Fresh();Put(Node(a),new(-2,0,4));if(!Dancing(dance,()=>Node(a),()=>Node(a).Layer.Art,()=>A))continue;var at=dance.Spot;
                    int n=0;foreach(var (_,body) in eyes){Put(body(),at+new Vector3(2.4f-2.4f*n++,0,2.2f));var look=at-body().Position;body().Rotation=new(0,Mathf.Atan2(look.X,look.Z),0);}
                    for(float t=0;dance.Active && t<60;t+=.05f)GardenFrame(.05f);
                }
                Check(eyes.Sum(e=>e.Eye.Ignored+e.Eye.Glanced)>ignoredBefore && eyes.Sum(e=>e.Eye.Watched)-watchedBefore<=1,$"uninterested Pets glance or carry on ({eyes.Sum(e=>e.Eye.Ignored+e.Eye.Glanced)-ignoredBefore} times, came over {eyes.Sum(e=>e.Eye.Watched)-watchedBefore})");
            }

            if(Part("places"))
            {
                // ---- Where a dance may take place ----
                SetLevel(A,5);Fresh();var d=DanceOf(a);var body=Node(a);foreach(var r in residents.Skip(1))Put(Node(r),new(9,0,11));Put(friend,new(7,0,11));Frames(.3f);
                float r5=TamagochiDancing.RadiusOf(TamagochiDanceBook.Perform(TamagochiDanceBook.Meadow,5,a.Id),body.Layer.Art);
                Vector3 Ground(Vector3 p)=>TamagochiGroundNavigation.CheckPoint(body,p,NavigationContext.Garden,0,.35f,false).Floor;
                int good=0;var reasons=new Dictionary<string,int>();var wrong=new List<string>();
                for(int x=0;x<26;x++)for(int z=0;z<24;z++)
                {
                    var p=new Vector3(-20+x*1.6f,0,-16+z*1.6f);
                    bool ok=d.Suitable(body,p,r5,out var floor,out var why);
                    if(!ok){string key=why;reasons[key]=reasons.GetValueOrDefault(key)+1;continue;}
                    good++;
                    // Checked again by itself, much finer: every point of the floor is dry and level.
                    for(int i=0;i<24;i++)foreach(float k in new[]{.5f,1f})
                    {
                        var q=floor+new Vector3(Mathf.Sin(Mathf.Tau*i/24),0,Mathf.Cos(Mathf.Tau*i/24))*r5*k;
                        var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(q+Vector3.Up*.5f,q-Vector3.Up*.5f,1));
                        if(GardenArt.IsPondWater(q+Vector3.Up*.1f))wrong.Add($"water at {q}");
                        else if(hit.Count==0)wrong.Add($"no ground at {q}");
                        else if(Mathf.Abs(((Vector3)hit["position"]).Y-floor.Y)>.08f)wrong.Add($"step of {((Vector3)hit["position"]).Y-floor.Y:0.00} m at {q}");
                    }
                }
                report["places"]=new{radius=Math.Round(r5,2),good,reasons,wrong=wrong.Take(12)};Info("places "+JsonSerializer.Serialize(report["places"]));
                Check(good>=20 && reasons.Values.Sum()>=20 && reasons.Count>=2,$"of 624 places all over the garden {good} are fit for a master's dance ({r5:0.00} m round); the rest is refused: {string.Join(", ",reasons.OrderByDescending(x=>x.Value).Take(6).Select(x=>x.Key+" "+x.Value))}");
                Check(wrong.Count<=good*48*.004f,$"a second, finer look finds every accepted floor dry and level ({wrong.Count} doubtful points of {good*48})");
                // The pond, a steep slope, an obstacle and a neighbour.
                Vector3? pond=null;for(float x=-20;x<20 && pond==null;x+=.5f)for(float z=-16;z<20 && pond==null;z+=.5f)if(GardenArt.IsPondWater(new(x,.1f,z)) && GardenArt.IsPondWater(new(x+.6f,.1f,z)))pond=new(x,0,z);
                Check(pond!=null && !d.Suitable(body,pond.Value,.4f,out _,out var wet) && wet=="Water",$"never in the pond ({pond})");
                var fit=Vector3.Zero;for(int i=0;i<60 && !d.Suitable(body,fit=new(-3+i%10*.9f,0,3+i/10*1.1f),r5,out _,out _);i++){}
                Check(d.Suitable(body,fit,r5,out var place,out _),$"an open place for the next checks: {place}");
                async System.Threading.Tasks.Task<string> With(Node3D thing,Vector3 at){world.AddChild(thing);thing.GlobalPosition=at;await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);string w=d.Suitable(body,place,r5,out _,out var why) ? "" : why;world.RemoveChild(thing);thing.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);return w;}
                StaticBody3D Box(Vector3 size,float tilt=0){var s=new StaticBody3D{CollisionLayer=1,Rotation=new(0,0,tilt)};s.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=size}});return s;}
                string rock=await With(Box(new(.3f,.8f,.3f)),place+new Vector3(r5*.8f,.3f,0));Check(rock.Length>0,$"not with a rock inside the steps ({rock})");
                string slope=await With(Box(new(3,.1f,3),.18f),place+Vector3.Up*.12f);Check(slope.Length>0,$"not on a slope ({slope})");
                Check(d.Suitable(body,place,r5,out _,out _),"the same place is fine again without them");
                Put(friend,place+new Vector3(r5+.3f,0,0));Check(!d.Suitable(body,place,r5,out _,out var near) && near.Contains("Some"),$"not with somebody standing there ({near})");Put(friend,new(7,0,11));
                var toy=GardenToys.First(t=>!t.IsBeachBall);var toyHome=toy.Position;toy.Position=place+new Vector3(r5*.5f,0,0);
                Check(!d.Suitable(body,place,r5,out _,out var lying) && lying=="Something lies there",$"not over a toy ({lying})");toy.Position=toyHome;
                Check(d.Suitable(body,place,r5,out _,out _),"and fine again when it is gone");
                // Moments that do not allow a dance.
                bool Refused(string expected,Action set,Action undo){set();bool started=d.TryBegin(body,body.Layer.Art,A,null,body.Layer.Motion);string why=d.LastAdmission;if(started)d.Cancel("check");undo();Info($"{expected}: {why}");return !started && why==expected;}
                Put(body,place);Frames(.2f);Free(body);
                Check(Refused("Too tired",()=>A.Energy=30,()=>A.Energy=90) && Refused("Too hungry",()=>A.Fullness=4,()=>A.Fullness=90) && Refused("Too hungry",()=>A.Fullness=24,()=>A.Fullness=90),"not when tired, hungry or starving");
                var n0=Node(a);heldEgg=n0;n0.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;bool heldStart=d.TryBegin(n0,n0.Layer.Art,A,null,n0.Layer.Motion);Check(!heldStart && d.LastAdmission=="Held",$"not in the player's arms ({d.LastAdmission})");heldEgg=null;n0.Layer.LeaveHands("check");Put(n0,place);n0.Layer.SetDownHere();Frames(3);Put(n0,place);Free(n0);
                TamagochiHealth.Infect(A,TamagochiIllnessCatalog.All[0].Id,600);
                Check(Refused("Showing a symptom",()=>A.Health!.ShowingSymptom="cough",()=>A.Health!.ShowingSymptom=null),"not while a symptom shows");TamagochiHealth.Cure(A);
                if(pond is {} pool)Check(Refused("No suitable place",()=>Put(body,pool with{Y=-.1f}),()=>Put(body,place)),"not from the water");
            }

            if(Part("interrupt"))
            {
                Fresh();SetLevel(A,4);var d=DanceOf(a);var n=Node(a);Vector3 home=new(-2,0,4);
                foreach(var r in residents.Skip(1))Put(Node(r),new(9,0,11));Put(friend,new(7,0,11));
                bool Go(string what){Fresh();Put(Node(a),home);Frames(1);bool ok=Dancing(d,()=>Node(a),()=>Node(a).Layer.Art,()=>A);if(!(ok && ImportedTamagochi.Dances(Node(a).Layer.Art)))Info($"no dance: begun {ok}, active {d.Active}, {d.LastReason} / {d.LastAdmission}; shared {GardenSocialUses(n)}, conflict {conflicts.Uses(n)}, {IndividualActionFor(n)?.Lifecycle.Last?.EndReason}");Check(ok && ImportedTamagochi.Dances(Node(a).Layer.Art),$"a dance starts ({what})");return ok;}
                int done=d.Completed;
                Go("pick-up");heldEgg=n;n.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;GardenFrame(.05f);
                Nothing("a pick-up",d,n,n.Layer.Art,A,4,done);Check(d.LastReason is "Picked up by player" or "Urgent physical state",$"a pick-up is a physical interruption ({d.LastReason})");
                heldEgg=null;n.Layer.LeaveHands("check");Put(n,home);n.Layer.SetDownHere();for(float t=0;t<1.5f;)t+=await Tick();
                Check(Mathf.Abs(n.Layer.Art.Rotation.Z)<.05f && ((Node3D)n.Layer.Art.FindChild("PaddleL",true,false)).Rotation.Length()<.6f,"set down again it stands normally, nothing stays bent");
                Go("sleep");n.Layer.Autonomy.FallAsleep(A);GardenFrame(.05f);Nothing("falling asleep",d,n,n.Layer.Art,A,4,done);Check(d.LastReason=="Fell asleep","sleep ends it in the same frame");n.Layer.Autonomy.SetAsleep(A,false);for(float t=0;t<3;)t+=await Tick(); // awake again: the model rises in its own frames
                Go("fatigue");A.Energy=10;GardenFrame(.05f);Nothing("critical fatigue",d,n,n.Layer.Art,A,4,done);
                Go("hunger");A.Fullness=4;GardenFrame(.05f);Nothing("critical hunger",d,n,n.Layer.Art,A,4,done);A.Fullness=90;
                Go("symptom");TamagochiHealth.Infect(A,TamagochiIllnessCatalog.All[0].Id,600);A.Health!.ShowingSymptom="cough";GardenFrame(.05f);Nothing("a symptom",d,n,n.Layer.Art,A,4,done);A.Health.ShowingSymptom=null;TamagochiHealth.Cure(A);
                Go("higher priority");AdapterFor(n).CancelAction("A higher-priority action");GardenFrame(.05f);Nothing("a higher-priority action",d,n,n.Layer.Art,A,4,done);
                Go("obstacle");
                var wall=new StaticBody3D{CollisionLayer=1};wall.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(.5f,.8f,3)}});world.AddChild(wall);wall.GlobalPosition=d.Spot+new Vector3(d.Radius*.8f+.2f,.35f,0);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                for(float t=0;d.Active && t<3;t+=.05f)GardenFrame(.05f);world.RemoveChild(wall);wall.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                Nothing("an obstacle on the floor",d,n,n.Layer.Art,A,4,done);
                Go("somebody in the way");for(float t=0;d.Active && t<1;t+=.05f){Put(friend,Node(a).Position+new Vector3(.2f,0,.1f));GardenFrame(.05f);} // it stays there (a passer-by who goes on by itself is no reason to stop)
                Put(friend,new(7,0,11));Nothing("somebody in the way",d,n,n.Layer.Art,A,4,done);
                Go("a ball under its feet");var ball=GardenToys.First(t=>t.IsBeachBall);var ballHome=ball.Position;ball.Position=Node(a).Position+new Vector3(.05f,0,.05f);for(float t=0;d.Active && t<1;t+=.05f)GardenFrame(.05f);
                string ended=d.LastReason;ball.Position=ballHome;Nothing("a ball under its feet",d,n,n.Layer.Art,A,4,done);Check(ended=="Something is in the way",$"it does not dance over the ball ({ended})");
                // A watcher's reaction goes with the dance.
                var eye=EyeOf(MainLayer);pet.Personality.Curious=100;pet.Personality.Solitude=-100;pet.Personality.Kindness=100;
                void Watched()
                {
                    Go("with a watcher");
                    for(int k=0;k<8 && !eye.Watching;k++){if(!d.Active)Go("with a watcher, again");Free(friend);Put(friend,d.Spot+new Vector3(0,0,2.2f));friend.Rotation=new(0,Mathf.Pi,0);int decided=eye.FreeDecisions;for(float t=0;t<3 && !eye.Watching;t+=.05f){if(eye.FreeDecisions==decided)Free(friend);GardenFrame(.05f);}if(!eye.Watching){Info($"no watcher yet: {eye.LastChoice}, free decisions {eye.FreeDecisions-decided}, {d.LastReason}");d.Cancel("check");Frames(1);}}
                }
                // A shared activity (an introduction, a game) takes the watcher: its place is free at once.
                Watched();Check(eye.Watching && WatchLeases()==1,"somebody is watching");
                AdapterFor(friend).YieldForShared("Shared activity took over");
                Check(!eye.Watching && WatchLeases()==0 && TamagochiDanceStage.OfId(a.Id) is {Watchers:0} && d.Active,"a shared activity takes the watcher away; its place is released at once and the dance goes on");
                d.Cancel("check");Frames(1);
                Watched();
                Check(eye.Watching && WatchLeases()==1,"somebody is watching");int cheers=eye.Cheered;d.Cancel("check");GardenFrame(.05f);GardenFrame(.05f);
                Check(!eye.Watching && WatchLeases()==0 && eye.Cheered==cheers,"an interrupted dance sends the watcher home without applause");Put(friend,new(7,0,11));
                // The editor.
                editor=new TamagochiEditorBridge(directory);
                void Poll(){editorClock=1;PollTamagochiEditor(0);}
                JsonNode State()=>JsonNode.Parse(File.ReadAllText(Path.Combine(directory,"tamagochi-editor-state.json")))!;
                JsonNode Row()=>State()["tamagochi"]!.AsArray().First(x=>x!["id"]!.GetValue<string>()==a.Id)!["lessons"]!["skills"]!.AsArray().First(x=>x!["id"]!.GetValue<string>()==TamagochiLessonCatalog.Dancing)!;
                int sent=0;
                void Send(JsonNode value,string? session=null)
                {
                    var request=new JsonObject{["session"]=session ?? State()["session"]!.GetValue<string>(),["id"]="dancing-check-"+(++sent),["target"]=a.Id,["skills"]=new JsonObject{[TamagochiLessonCatalog.Dancing]=value}};
                    File.WriteAllText(Path.Combine(directory,"tamagochi-editor-request.json"),request.ToJsonString());Poll();A=TamagochiAcademy.Resolve(pet,a.Id)!;
                }
                Poll();var row=Row();
                Check(row["title"]!.GetValue<string>()=="Dancing" && row["implemented"]!.GetValue<bool>() && row["level"]!.GetValue<int>()==4 && row["maxLevel"]!.GetValue<int>()==5 && row["creative"]!["dance"]!["description"]!.GetValue<string>()==TamagochiDanceBook.LevelText(4) &&
                      Mathf.Abs(row["creative"]!["accuracy"]!.GetValue<float>()-TamagochiCreativeSkills.Mastery(4).Accuracy)<1e-3f,"the editor publishes Dancing: level, maximum, meaning and the six qualities");
                Go("editor");Poll();var active=Row()["creative"]!["dance"]!["active"];
                Check(Row()["creative"]!["performing"]!.GetValue<bool>() && active!["title"]!.GetValue<string>()==d.Current!.Title && active["phase"]!.GetValue<string>()=="Dance","the editor sees the dance in progress");
                var others=residents.Skip(1).Select(r=>TamagochiAcademy.Level(r.Tamagochi!,TamagochiLessonCatalog.Dancing)).ToArray();
                Send(0);n=Node(a);d=DanceOf(a);GardenFrame(.05f);
                Check(State()["status"]!.GetValue<string>()=="Applied","the editor sets Dancing to 0");Nothing("the editor's level 0",d,n,n.Layer.Art,A,0,d.Completed);
                Check(d.LastReason=="Dancing level set to 0" && residents.Skip(1).Select(r=>TamagochiAcademy.Level(TamagochiAcademy.Resolve(pet,r.Id)!,TamagochiLessonCatalog.Dancing)).SequenceEqual(others),"only this Pet changes, nothing else happens");
                Send(6);Check(TamagochiAcademy.Level(A,TamagochiLessonCatalog.Dancing)==0 && State()["status"]!.GetValue<string>().Contains("between 0 and 5"),"6 is refused");
                Send(-1);Check(TamagochiAcademy.Level(A,TamagochiLessonCatalog.Dancing)==0,"−1 is refused");
                Send(5,"another-session");Check(TamagochiAcademy.Level(A,TamagochiLessonCatalog.Dancing)==0,"a request of another session changes nothing");
                Send(5);Check(TamagochiAcademy.Level(A,TamagochiLessonCatalog.Dancing)==5,"5 is accepted");
                n=Node(a);d=DanceOf(a);done=d.Completed;Frames(.4f);
                Go("level 5");Check(d.Level==5,"the next dance uses the level set in the editor");
                // Out of the zone and back; save and load.
                SwitchZone(GardenZone.Lobby);Check(!d.Active && TamagochiDanceStage.Active.Count==0 && !TamagochiCreativeSkills.Performing(a.Id,TamagochiCreativeSkills.Dancing),"leaving the garden ends the dance");
                SwitchZone(GardenZone.Garden);Frames(1);n=Node(a);d=DanceOf(a);
                Check(SpotLeases()==0 && !d.Active && !ImportedTamagochi.Dances(n.Layer.Art),"back in the garden nothing of it is left");
                Go("before saving");Save();var reload=SaveStore.Load(savePath,out _);
                Check(TamagochiAcademy.Level(reload.GardenEggs.Single(e=>e.Id==a.Id).Tamagochi!,TamagochiLessonCatalog.Dancing)==5,"the level is saved");
                pet=reload;residents=pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();a=residents.Single(e=>e.Id==a.Id);A=a.Tamagochi!;SwitchZone(GardenZone.Garden,restoring:true);Frames(1);
                Check(TamagochiDanceStage.Active.Count==0 && SpotLeases()==0 && !DanceOf(a).Active,"after loading nobody is left in the middle of a dance");
                n=Node(a);d=DanceOf(a);Go("after loading");d.Cancel("check");Frames(.3f);
            }

            if(Part("lesson"))
            {
                EmptyHandsOfTamagochi();
                pet.Academy.ActiveSeconds=3*AcademyConfig.Default.ScheduleSeconds+1;
                Check(TamagochiAcademy.Scheduled(pet).Id==TamagochiLessonCatalog.Dancing,"dancing is on the schedule after drawing");
                var pupils=residents.Take(4).ToArray();var levels=new[]{0,2,4,1};
                for(int i=0;i<pupils.Length;i++){SetLevel(pupils[i].Tamagochi!,levels[i]);pupils[i].Tamagochi!.Run=i==pupils.Length-1 && pupils.Length>2 ? 0 : 300;}
                string sitterId=pupils.Length>2 ? pupils[^1].Id : "";
                // The first one through the real desk, the others booked directly.
                heldEgg=Node(b);heldEgg.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Academy);
                void AcademyFrames(float seconds,float dt=.05f){for(float t=0;t<seconds-1e-4f;t+=dt){UpdateEggs(dt);StepMainTamagochi(dt);AdvanceAcademyFrame(dt);}}
                player.Position=AcademyArt.ClassDesk+new Vector3(.9f,0,-.6f);heldEgg=CarriedResidentNode(b.Id)!;heldEgg.Layer.PickUp();pickingItem=false;AcademyFrames(.3f);
                OpenAcademyDesk();CheckLessonForHeld();Check(academyMessage.Text.Contains("level 3"),"Check Lesson names the dancing level the Pet would learn (3)");
                await Shot("dancing-lesson-desk");
                LeaveTamagochiAtSchool();LeaveTamagochiAtSchool();academyPanel.Hide();CloseAcademyDesk();Notify("",0);
                foreach(var p in pupils.Where(p=>p.Id!=b.Id))TamagochiAcademy.Enroll(pet,p.Id,"garden");
                AcademyFrames(12);
                Check(pupils.All(p=>TamagochiAcademy.Enrollment(pet,p.Id) is {LessonId:TamagochiLessonCatalog.Dancing,Status:AcademyStudentStatus.Learning}) && TamagochiAcademy.Enrollment(pet,b.Id)!.Level==3 && pupilArrivals.Count==0,$"{pupils.Length} pupils are in the dancing class, the target levels fixed when they were booked");
                Check(TamagochiAcademy.CollectProblem(pet,b.Id) is {} early && early.Contains("still learning"),"nobody can be taken before the end");
                var before=pupils.ToDictionary(p=>p.Id,p=>TamagochiAcademy.Level(TamagochiAcademy.Resolve(pet,p.Id)!,TamagochiLessonCatalog.Dancing));var progress=TamagochiAcademy.Enrollment(pet,b.Id)!.ProgressSeconds;
                StopDancingClass();Interface(false);
                var phases=new List<string>();var teacher=new DanceMeasure();var measures=pupils.ToDictionary(p=>p.Id,_=>new DanceMeasure());float apart=99,teacherApart=99;int shots=0;var spread=new List<float>();
                ImportedTamagochi Pupil(string id)=>(ImportedTamagochi)world.GetNode<Node3D>($"AcademyClass/Pupils/Pupil_{id}/Art");
                var teacherArt=(ImportedTamagochi)world.GetNode<Node3D>("AcademyClass/Teacher/TeacherArt");
                double real=0;
                for(float t=0;t<60 && !(phases.Count(p=>p=="React")>=2);)
                {
                    UpdateEggs(1/60f);StepMainTamagochi(1/60f);AdvanceAcademyFrame(1/60f);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);t+=1/60f;real=t;
                    if(phases.Count==0 || phases[^1]!=DancingClassPhase){phases.Add(DancingClassPhase);teacher.Break();foreach(var m in measures.Values)m.Break();}
                    float time=DancingClassTime;
                    if(DancingClassPhase=="Demo" && DancingClassDemo is {} demo && time<demo.Seconds)
                    {
                        teacher.Add(teacherArt,(Node3D)teacherArt.GetParent(),demo.At(time),RugTop,false,teacher.Frames%8==0);
                        if(shots==0 && time>demo.Seconds*.45f){shots=1;View(new(1.1f,1.0f,3.9f),AcademyArt.TeacherSpot+Vector3.Up*.18f);await Shot("dancing-lesson-demo");}
                    }
                    if(DancingClassPhase=="Try")
                    {
                        var nodes=pupils.Select(p=>Pupil(p.Id)).ToArray();
                        for(int i=0;i<nodes.Length;i++)
                        {
                            for(int j=i+1;j<nodes.Length;j++)apart=Math.Min(apart,new Vector2(nodes[i].GlobalPosition.X-nodes[j].GlobalPosition.X,nodes[i].GlobalPosition.Z-nodes[j].GlobalPosition.Z).Length());
                            teacherApart=Math.Min(teacherApart,nodes[i].GlobalPosition.DistanceTo(teacherArt.GlobalPosition));
                            var dance=DancingClassTries[pupils[i].Id];if(time<dance.Seconds)measures[pupils[i].Id].Add(nodes[i],(Node3D)nodes[i].GetParent(),dance.At(time),RugTop,dance.Sitting,measures[pupils[i].Id].Frames%8==0);
                        }
                        float length=DancingClassTries.Values.Max(x=>x.Seconds);
                        foreach(var (at,index) in new[]{(.25f,1),(.55f,2),(.90f,3)})if(shots==index && time>length*at){shots++;View(new(.9f,1.15f,5.0f),new(-.65f,.10f,2.5f));await Shot($"dancing-lesson-pupils-{index}");}
                    }
                }
                Interface(true);
                report["lesson"]=new{seconds=Math.Round(real,1),phases,DancingClassCounts=DancingClassCounts.ToString(),apart=Math.Round(apart,2),teacher=teacher.Json(),pupils=pupils.Select(p=>new{p.Id,level=DancingClassTries[p.Id].Level,DancingClassTries[p.Id].Sitting,measure=measures[p.Id].Json()}).ToArray()};
                Check(phases.Take(6).SequenceEqual(new[]{"Gather","Demo","Ready","Try","React","Gather"}),"the class: come together, the teacher shows, everybody gets ready, tries and takes a breath: "+string.Join(" → ",phases.Take(6)));
                Check(apart>=1.1f && teacherApart>=2f,$"pupils dance well apart (closest {apart:0.00} m), away from the teacher ({teacherApart:0.0} m)");
                Info("lesson "+JsonSerializer.Serialize(report["lesson"]));
                foreach(var (name,m,sits) in pupils.Select(p=>(p.Tamagochi!.Name,measures[p.Id],DancingClassTries[p.Id].Sitting)).Prepend(("the teacher",teacher,false)))
                    Check(m.Frames>200 && m.Below<=.004f && m.JointGap<=ImportedTamagochi.ArmGive+1e-3f && (sits ? m.SeatGap<=.012f : m.Slip<=.003f && m.SoleGap<=.010f && m.SoleDeep<=.004f) && m.PawStep<=.20f && m.BodyStep<=.008f && m.FootStep<=.012f,
                        $"{name}{(sits ? " (sitting)" : "")}: {m.Frames} frames on the rug, slide {m.Slip*1000:0.0} mm, soles {m.SoleGap*1000:0.0} mm above / {m.SoleDeep*1000:0.0} mm in, joints in place, no jerk (paw {m.PawStep:0.00} rad per frame)");
                Check(DancingClassTries.Values.Select(x=>x.Level).Distinct().Count()>=Math.Min(3,pupils.Length) && DancingClassTries.Values.Select(x=>MathF.Round(x.Seconds,2)).Distinct().Count()==1,$"each repeats at its own level ({string.Join(", ",pupils.Select(p=>DancingClassTries[p.Id].Level))}) in one common time");
                if(sitterId.Length>0)Check(DancingClassTries[sitterId].Sitting,"the pupil that cannot stand joins in sitting");
                Check(pupils.All(p=>TamagochiAcademy.Level(TamagochiAcademy.Resolve(pet,p.Id)!,TamagochiLessonCatalog.Dancing)==before[p.Id]),"trying and watching teach nothing by themselves");
                Check(Math.Abs(TamagochiAcademy.Enrollment(pet,b.Id)!.ProgressSeconds-progress-real)<1.5,"looking at the class does not speed up the lesson");
                // Leave and come back: the class goes on, the lesson keeps its time.
                double at0=TamagochiAcademy.Enrollment(pet,b.Id)!.ProgressSeconds;SwitchZone(GardenZone.Lobby);Check(DancingClassPhase=="None","leaving the school stops the show");
                Save();var mid=SaveStore.Load(savePath,out _);Check(mid.Academy.Students.Single(s=>s.TamagochiId==b.Id) is {Level:3,LessonId:TamagochiLessonCatalog.Dancing,Status:AcademyStudentStatus.Learning},"the unfinished lesson is saved");
                SwitchZone(GardenZone.Academy);AcademyFrames(4);Check(DancingClassPhase!="None" && TamagochiAcademy.Enrollment(pet,b.Id)!.ProgressSeconds>=at0,"coming back the class is there again");
                pet.Academy.ActiveSeconds+=AcademyConfig.Default.ScheduleSeconds;Check(TamagochiAcademy.Enrollment(pet,b.Id)!.LessonId==TamagochiLessonCatalog.Dancing,"a schedule change does not alter the started lesson");
                for(int i=0;i<1300;i++)AdvanceAcademyFrame(.5f);
                Check(pupils.All(p=>TamagochiAcademy.Level(TamagochiAcademy.Resolve(pet,p.Id)!,TamagochiLessonCatalog.Dancing)==before[p.Id]+1),"the finished lesson gives every pupil exactly +1");
                Check(DancingClassPhase=="None" && pupils.All(p=>world.GetNode<Node3D>($"AcademyClass/Pupils/Pupil_{p.Id}").Position.DistanceTo(SeatPoint(TamagochiAcademy.Enrollment(pet,p.Id)!))<.02f),"after the lesson all sit on their cushions again");
                Save();var reload=SaveStore.Load(savePath,out _);Check(TamagochiAcademy.Level(TamagochiAcademy.Resolve(reload,b.Id)!,TamagochiLessonCatalog.Dancing)==3,"the level is saved");
                for(int i=0;i<300;i++)AdvanceAcademyFrame(.5f);Check(TamagochiAcademy.Level(TamagochiAcademy.Resolve(pet,b.Id)!,TamagochiLessonCatalog.Dancing)==3,"no second level later");
                foreach(var p in pupils)TamagochiAcademy.Collect(pet,p.Id);
                Check(TamagochiAcademy.Level(TamagochiAcademy.Resolve(pet,b.Id)!,TamagochiLessonCatalog.Dancing)==3 && pet.Academy.Students.Count==0,"collecting gives nothing more");
                SetLevel(TamagochiAcademy.Resolve(pet,b.Id)!,5);
                var danceNow=new AcademyConfig(600,1800,4,new[]{TamagochiLessonCatalog.Dancing});var fluteNow=new AcademyConfig(600,1800,4,new[]{TamagochiLessonCatalog.Flute});
                Check(TamagochiAcademy.EnrollProblem(pet,b.Id,danceNow) is {} top && top.Contains("top level (5)") && TamagochiAcademy.EnrollProblem(pet,b.Id,fluteNow)==null,"a master of level 5 is refused at dancing, other lessons stay open");
            }
            report["checks"]=checks;
            File.WriteAllText(Path.Combine(directory,"dancing-check.json"),JsonSerializer.Serialize(new{passed=true,checks,log,report},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"DANCING_CHECK_OK checks={checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("DANCING_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}

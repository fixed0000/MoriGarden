using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

// G.5: drawing in the running game, on a copied profile (MORI_DRAWING_INPUT, an old save without
// drawing): the old save reads level 0 and an empty album, and nobody draws; one garden drawing as one
// whole action (find a spot, walk, sit, lay out the paper, draw gradually with the paw on the crayon,
// look, react, keep it in the album); a young and an adult Tamagochi; several drawers apart; watchers beside
// (never on the paper); a pick-up, sleep, critical fatigue, a higher-priority action, a zone change, the
// editor's level 0 and a lost surface end it with nothing left behind; the album saved and loaded with
// old drawings unchanged; the editor; free garden time; the drawing lesson at the academy; screenshots.
public partial class GardenGame
{
    private bool drawingCheckStarted;
    private async void RunDrawingChecks()
    {
        if(drawingCheckStarted)return;drawingCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_DRAWING_INPUT");
            if(!File.Exists(input))throw new Exception("Explicit copied profile required (MORI_DRAWING_INPUT)");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            var log=new List<string>();var report=new Dictionary<string,object>();
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;log.Add(message);GD.Print("DRAWING_CHECK: "+message);}
            void Info(string text)=>GD.Print("DRAWING_CHECK_INFO "+text);
            var raw=JsonNode.Parse(File.ReadAllText(input))!.AsObject();
            pet=SaveStore.Load(input,out _);mainActivity=null;carrying=sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(2,0,3);friendArt.QueueFree();friendArt=BuildLifeArt();
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var residents=pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
            if(residents.Length<2 || !pet.CanAct)throw new Exception("The copied profile needs Mori and two hatched residents");
            var a=residents[0];var b=residents[1];
            void Fresh(){foreach(var s in residents.Select(r=>r.Tamagochi!).Append(pet)){s.Energy=90;s.Fullness=90;s.Joy=70;s.Fun=60;}}
            Fresh();
            async System.Threading.Tasks.Task Shot(string name)
            {
                if(DisplayServer.GetName()=="headless")return;
                // Pictures are taken in midday light (the sky only; the garden's clock is not touched).
                gardenSky.Advance(60,true);GardenHorizon.Lighting(world,GardenDayCycle.Evaluate(60),camera.Far);
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
                gardenSky.Advance(pet.GardenSeconds,true);GardenHorizon.Lighting(world,GardenDayCycle.Evaluate(pet.GardenSeconds),camera.Far);
            }
            // How deep the head (every vertex of its meshes) goes into the paper's plane over the sheet.
            float HeadInPaper(Node3D art,DrawingSheet sheet)
            {
                float deepest=0;
                if(art.FindChild("HeadPivot",true,false) is not Node3D head)return 1;
                foreach(var mesh in head.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
                    if(mesh.IsVisibleInTree() && mesh.Mesh!=null)
                        foreach(var v in mesh.Mesh.GetFaces())
                        {
                            var p=sheet.ToLocal(mesh.ToGlobal(v));
                            if(Math.Abs(p.X)<sheet.SheetWidth*.5f && Math.Abs(p.Z)<sheet.SheetDepth*.5f)deepest=Math.Max(deepest,-p.Y);
                        }
                return deepest;
            }
            void View(Vector3 eye,Vector3 target){cameraRig.Follow(player.Position,0,true);camera.GlobalPosition=eye;camera.LookAt(target);}
            GardenEgg Node(GardenEggState record)=>GardenResidents.Single(e=>e.Data.Id==record.Id);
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
            void AcademyFrames(float seconds,float dt=.05f){for(float t=0;t<seconds-1e-4f;t+=dt){UpdateEggs(dt);StepMainTamagochi(dt);AdvanceAcademyFrame(dt);}}
            TamagochiDrawing DrawOf(GardenEggState r)=>Node(r).Layer.Autonomy.Leisure.Drawing;
            TamagochiDrawingWatcher EyeOf(TamagochiInteractionLayer layer)=>layer==MainLayer ? moriAutonomy.DrawingWatcher : layer.Autonomy.DrawingWatcher;
            void SetLevel(PetState s,int level)=>s.Skills[TamagochiLessonCatalog.Drawing]=level;
            // Every sheet anywhere in the scene (Mori's body lives outside the zone's world node).
            int Sheets()=>TamagochiDrawingStage.SheetsIn(GetTree().Root);
            int SpotReservations()=>TamagochiPerchChoice.Registry(friend).Entries.Count(e=>e.Request.Key.Kind=="DrawingSpot");
            TamagochiInteractionLayer LayerOf(CharacterBody3D body)=>body==friend ? MainLayer : GardenResidents.First(e=>e==body).Layer;
            // A drawing is started in a free moment, as the leisure branch would (a Tamagochi busy with a
            // greeting, a game, a rock route or a thought finishes first or is called away by the player).
            bool Begin(TamagochiDrawing draw,Func<CharacterBody3D> body,Func<Node3D> art,PetState state,string? theme=null)
            {
                for(float t=0;t<45;t+=.1f)
                {
                    var walker=LayerOf(body());
                    if(GardenSocialUses(body()) && t>=8){AdapterFor(body()).CancelAction("Drawing check");CancelSharedFor(body(),"Drawing check");}
                    if(walker.Motion.OnCliffRoute && t>=8)
                    {walker.Autonomy.Perch.Cancel();walker.Motion.StopCliffRoute();body().Position=body()==friend ? new(1,0,4) : new(-2,0,4);body().ResetPhysicsInterpolation();}
                    if(walker.Motion.IsSwimmingAt(body()) || body().Position.Y>.15f && t>=4){body().Position=body()==friend ? new(1,0,4) : new(-2,0,4);body().ResetPhysicsInterpolation();}
                    if(GardenSocialUses(body()) || walker.Motion.OnCliffRoute || state.Deliberation is {State:"Thinking"} || walker.Held || ImportedTamagochi.Pausing(art())){GardenFrame(.1f);continue;}
                    if(draw.TryBegin(body(),art(),state,null,walker.Motion,theme))return true;
                    if(draw.LastAdmission=="Action slot unavailable" && t>=2)
                    {
                        var who=body();var autonomy=who==friend ? moriAutonomy : GardenResidents.First(e=>e==who).Layer.Autonomy;
                        autonomy.Interests.Cancel(who,art());AdapterFor(who).CancelAction("Drawing check: a free moment");
                    }
                    GardenFrame(.1f);
                }
                var current=IndividualActionFor(body())?.Lifecycle.Current;
                Info($"refused: {draw.LastAdmission}; current {current?.Type} by {current?.Owner} ({current?.Phase}, {current?.ExecutionPhase})");
                return false;
            }
            // Started and already drawing on the paper (retried when a greeting takes the Tamagochi over first).
            bool Drawing(TamagochiDrawing draw,Func<CharacterBody3D> body,Func<Node3D> art,Func<PetState> state,string? theme=null)
            {
                for(int i=0;i<5;i++)
                {
                    if(!Begin(draw,body,art,state(),theme))return false;
                    for(float t=0;draw.Active && draw.Phase!="Draw" && t<20;t+=.05f)GardenFrame(.05f);
                    Frames(.6f);
                    if(draw.Active && draw.Phase=="Draw")return true;
                    Info($"retry after: {draw.LastReason} (phase {draw.Phase})");
                    Frames(4,.1f);Fresh();
                }
                return false;
            }

            // The paw, the crayon and the paper while drawing: measured every frame of the Draw phase.
            var pawSamples=new Dictionary<string,object>();

            (float GapP95,float GapMax,float LeftP95,float CrayonMin,float CrayonMax,float Follow,float Below,int Frames) PawMetrics(List<(float Gap,float Left,float Crayon,float Below,Vector2 Pen,Vector2 Paw)> s)
            {
                if(s.Count==0)return (0,0,0,0,0,0,0,0);
                float P95(IEnumerable<float> v){var o=v.OrderBy(x=>x).ToArray();return o[Math.Min(o.Length-1,(int)(o.Length*.95f))];}
                float Corr(Func<Vector2,float> f)
                {
                    float mx=s.Average(p=>f(p.Pen)),my=s.Average(p=>f(p.Paw));
                    float sxy=s.Sum(p=>(f(p.Pen)-mx)*(f(p.Paw)-my)),sx=MathF.Sqrt(s.Sum(p=>(f(p.Pen)-mx)*(f(p.Pen)-mx))),sy=MathF.Sqrt(s.Sum(p=>(f(p.Paw)-my)*(f(p.Paw)-my)));
                    return sx*sy<1e-7f ? 1 : sxy/(sx*sy);
                }
                return (P95(s.Select(p=>p.Gap)),s.Max(p=>p.Gap),P95(s.Select(p=>p.Left)),s.Min(p=>p.Crayon),s.Max(p=>p.Crayon),Math.Min(Corr(v=>v.X),Corr(v=>v.Y)),s.Max(p=>p.Below),s.Count);
            }
            var probed=new HashSet<Node3D>();
            (float,float,float,float,Vector2,Vector2) Sample(Node3D art,DrawingSheet sheet)
            {
                // Sampled after the model's own physics frame (as the picture is rendered): the paw must
                // still be where the crayon's upper end was put, and the free paw on the paper.
                var model=(ImportedTamagochi)art;
                var paw=ImportedTamagochi.PawTip(art)!.Value;var pawL=ImportedTamagochi.PawTip(art,false)!.Value;
                float gap=Math.Max(model.LastReach.TryGetValue("PaddleR",out var r) ? r.Gap : 1,paw.DistanceTo(sheet.CrayonTop));
                var onPaper=sheet.ToLocal(pawL);
                float off=new Vector2(Math.Max(0,Math.Abs(onPaper.X)-sheet.SheetWidth*.5f),Math.Max(0,Math.Abs(onPaper.Z)-sheet.SheetDepth*.5f)).Length()+Math.Max(0,onPaper.Y-.02f);
                float left=Math.Max(model.LastReach.TryGetValue("PaddleL",out var l) ? l.Gap : 1,off);
                // A hidden crayon (a frame whose pose was refused) is counted by the refusals, not here.
                float crayon=!sheet.CrayonShown ? 1 : sheet.CrayonTop.DistanceTo(sheet.CrayonTip)/Math.Max(1e-4f,sheet.CrayonLength);
                // How far a paw tip or the crayon dips under the paper (clipping into the ground).
                float below=Math.Max(0,sheet.GlobalPosition.Y-Math.Min(Math.Min(paw.Y,pawL.Y),sheet.CrayonTip.Y));
                var pen=sheet.ToLocal(sheet.CrayonTip);var hand=sheet.ToLocal(paw);
                if(probed.Add(art) && ImportedTamagochi.ArmReach(art) is {} arm)
                {
                    var body=art.GetParent<Node3D>();var local=(Vector3 v)=>body.GlobalTransform.AffineInverse()*v;
                    Info($"arm {art.Name}: shoulder {local(arm.Shoulder)} reach {arm.Reach:0.000} target {local(r.Target)} dist {arm.Shoulder.DistanceTo(r.Target):0.000} "+
                         $"left shoulder {(ImportedTamagochi.ArmReach(art,false) is {} al ? local(al.Shoulder) : Vector3.Zero)} rest target {local(l.Target)} sheet {local(sheet.GlobalPosition)} width {sheet.SheetWidth:0.000} scale {art.GlobalBasis.Scale.Y:0.00} crayon {sheet.CrayonLength:0.000}");
                }
                return (gap,left,crayon,below,new(pen.X,pen.Z),new(hand.X,hand.Z));
            }
            // Paw failures are collected and fail the run at the end (so every body's numbers are reported).
            var pawFailures=new List<string>();float deepestHead=0;
            int refusalsSeen=0;
            void CheckPaws(string who,List<(float Gap,float Left,float Crayon,float Below,Vector2 Pen,Vector2 Paw)> s,float scale)
            {
                int refused=ImportedTamagochi.DrawRefusals-refusalsSeen;refusalsSeen=ImportedTamagochi.DrawRefusals;
                void Check(bool ok,string message){if(ok){checks++;log.Add(message);GD.Print("DRAWING_CHECK: "+message);}else{pawFailures.Add(message);GD.Print("DRAWING_CHECK_PAW_FAILED: "+message);}}
                var m=PawMetrics(s);
                pawSamples[who]=new{frames=m.Frames,gapP95=Math.Round(m.GapP95,4),gapMax=Math.Round(m.GapMax,4),leftP95=Math.Round(m.LeftP95,4),
                    crayonMin=Math.Round(m.CrayonMin,2),crayonMax=Math.Round(m.CrayonMax,2),follow=Math.Round(m.Follow,3),below=Math.Round(m.Below,4),scale};
                Info($"paws {who}: "+JsonSerializer.Serialize(pawSamples[who])+$" pose refusals so far {ImportedTamagochi.DrawRefusals} ({ImportedTamagochi.LastDrawRefusal})");
                Check(m.Frames>20,$"{who}: the drawing pose ran ({m.Frames} frames)");
                Check(refused<=Math.Max(1,m.Frames/100),$"{who}: the drawing pose holds the arms all along ({refused} refused frames: {ImportedTamagochi.LastDrawRefusal})");
                Check(m.GapP95<=.012f*scale,$"{who}: the right paw holds the crayon where it should (95 % gap {m.GapP95*100:0.0} cm)");
                Check(m.LeftP95<=.02f*scale,$"{who}: the left paw rests on the sheet (95 % gap {m.LeftP95*100:0.0} cm)");
                Check(m.CrayonMin>=.55f && m.CrayonMax<=1.6f,$"{who}: the crayon keeps its length between the paper and the paw ({m.CrayonMin:0.00}–{m.CrayonMax:0.00})");
                Check(m.Follow>=.85f,$"{who}: the paw moves with the lines being drawn (correlation {m.Follow:0.00})");
                Check(deepestHead<=.005f*scale,$"{who}: the face stays above the paper ({deepestHead*100:0.0} cm in)");deepestHead=0;
                Check(m.Below<=.006f,$"{who}: no paw or crayon goes into the ground ({m.Below*100:0.0} cm)");
            }
            // One drawing from where it is now to its end, measuring the paw and the sheet.
            // While the crayon moves, one garden frame per real physics frame (the model then runs its
            // own presentation update, as in the game).
            async System.Threading.Tasks.Task<float> Tick(bool live,Action<float> frame)
            {
                if(!live){frame(.05f);return .05f;}
                frame(1/60f);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);return 1/60f;
            }
            async System.Threading.Tasks.Task<(List<string> Phases,List<float> Ink,List<(float,float,float,float,Vector2,Vector2)> Paws)> Follow(TamagochiDrawing draw,Func<Node3D> art,float limit=90)
            {
                var phases=new List<string>{draw.Phase};var ink=new List<float>();var paws=new List<(float,float,float,float,Vector2,Vector2)>();
                for(float t=0;draw.Active && t<limit;)
                {
                    t+=await Tick(draw.Phase is "Draw" or "Prepare",GardenFrame);
                    if(phases[^1]!=draw.Phase)phases.Add(draw.Phase);
                    if(draw.Phase=="Draw" && draw.Sheet is {} sheet)
                    {
                        if(ink.Count%60==30)deepestHead=Math.Max(deepestHead,HeadInPaper(art(),sheet));
                        ink.Add(sheet.Shown);
                        if(sheet.Composition.Acted.PenAt(draw.DrawTime).Down)paws.Add(Sample(art(),sheet));
                    }
                }
                if(phases[^1]!=draw.Phase)phases.Add(draw.Phase);
                return (phases,ink,paws);
            }
            // G.5A: the finished drawing lies on the ground itself: transparent, on the relief, for its time only.
            async System.Threading.Tasks.Task GroundChecks(PetState author,TamagochiDrawing draw,TamagochiDrawingRecord record)
            {
                var left=TamagochiGroundDrawings.All.SingleOrDefault(d=>d.Id==record.Id);
                Check(left is {Finished:true,Fading:false} && left.Sheet.OnGround && left.Sheet.Lying && !left.Sheet.CrayonShown,"the finished drawing stays on the ground after the Tamagochi has got up, without the crayon");
                var s=left!.Sheet;var pixels=s.Canvas.Pixels;int empty=0,drawn=0;
                for(int i=3;i<pixels.Length;i+=4)if(pixels[i]==0)empty++;else drawn++;
                Check(s.FindChildren("Paper","",true,false).Count==0 && s.Canvas.Transparent && empty>0 && drawn>pixels.Length/4*.08f,$"there is no paper: what is not drawn is fully transparent ({100f*empty/(pixels.Length/4):0} % of the area)");
                var corners=new[]{0,s.Canvas.Width-1,(s.Canvas.Height-1)*s.Canvas.Width,s.Canvas.Height*s.Canvas.Width-1}.Count(i=>pixels[i*4+3]==0);
                Check(corners>=3,$"no rectangle shows: {corners} of 4 corners are empty");
                Check(Relief(s) is var worst && worst<=.004f && s.GroundHits>=(DrawingSheet.GroundColumns+1)*(DrawingSheet.GroundRows+1)*.98f,
                    $"the lines lie on the ground everywhere (largest gap to the surface {worst*1000:0.0} mm, {s.GroundHits} points, relief {(s.GroundRange.High-s.GroundRange.Low)*1000:0} mm)");
                int kept=author.Drawings.Count;string album=JsonSerializer.Serialize(author.Drawings);
                await ViewDrawing(s,"g5a-ground-finished");
                float before=left.Left;TamagochiGroundDrawings.Advance(10);
                Check(Math.Abs(before-left.Left-10)<.01f && s.Strength==1,"it lies at full strength for its configured time ("+TamagochiGroundDrawings.Config.LifetimeSeconds+" s)");
                TamagochiGroundDrawings.Advance(left.Left+.01f);TamagochiGroundDrawings.Advance(TamagochiGroundDrawings.Config.FadeSeconds*.6f);
                Check(left.Fading && s.Strength is >.05f and <.95f,$"then it fades smoothly (strength {s.Strength:0.00})");await ViewDrawing(s,"g5a-ground-fading");
                TamagochiGroundDrawings.Advance(TamagochiGroundDrawings.Config.FadeSeconds);
                Check(TamagochiGroundDrawings.All.All(d=>d.Id!=record.Id) && (!GodotObject.IsInstanceValid(s) || s.IsQueuedForDeletion()),"and is gone from the garden");
                Check(author.Drawings.Count==kept && JsonSerializer.Serialize(author.Drawings)==album,"the album keeps the drawing unchanged after it has faded from the ground");
                // Uneven ground: bumps and a slope (the resting place above is flat). The lines follow every bump.
                {
                    var at=new Vector3(3.5f,0,4.5f);at=TamagochiGroundNavigation.CheckPoint(friend,at,NavigationContext.Garden,0,.5f).Floor+Vector3.Up*.08f;
                    float Height(float x,float z)=>.018f*Mathf.Sin(x*11)*Mathf.Cos(z*9)+.10f*x;
                    var tool=new SurfaceTool();tool.Begin(Mesh.PrimitiveType.Triangles);
                    for(int x=-30;x<30;x++)for(int z=-30;z<30;z++)
                        foreach(var (i,j) in new[]{(0,0),(1,0),(1,1),(0,0),(1,1),(0,1)}){float px=(x+i)*.02f,pz=(z+j)*.02f;tool.AddVertex(new(px,Height(px,pz),pz));}
                    tool.GenerateNormals();var mesh=tool.Commit();
                    var hill=new StaticBody3D{Name="CheckRelief",CollisionLayer=1};hill.AddChild(new MeshInstance3D{Mesh=mesh,MaterialOverride=new StandardMaterial3D{AlbedoColor=new Color("8a6f4d"),Roughness=1}});
                    hill.AddChild(new CollisionShape3D{Shape=mesh.CreateTrimeshShape()});world.AddChild(hill);hill.GlobalPosition=at;
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    var bumpy=new DrawingSheet(TamagochiDrawingComposer.Compose(new TamagochiDrawingRecord{Id="relief",Theme="garden",Level=5,Seed=5,Version=TamagochiDrawingComposer.Version,AuthorTint="e6ce61",Tint="668ce2"}),.5f,384,ground:true);
                    world.AddChild(bumpy);bumpy.GlobalPosition=at;bumpy.LayOnGround();
                    float gap=Relief(bumpy),range=(bumpy.GroundRange.High-bumpy.GroundRange.Low)*1000;
                    Check(range>=40 && gap<=.003f,$"on uneven ground (relief {range:0} mm) the lines and the crayon stay on the surface: largest gap {gap*1000:0.0} mm");
                    bumpy.Complete();bumpy.PutDown();var from=at+new Vector3(-.25f,.42f,-.42f);View(from,at);await Shot("g5a-ground-relief");
                    foreach(var node in new Node3D[]{bumpy,hill}){node.GetParent().RemoveChild(node);node.QueueFree();}
                }
                // Never an endless pile.
                var piled=new List<DrawingSheet>();
                for(int i=0;i<TamagochiGroundDrawings.Config.Maximum+3;i++)
                {
                    var one=new DrawingSheet(TamagochiDrawingComposer.Compose(record),.2f,64,ground:true);world.AddChild(one);one.GlobalPosition=new(-4+i*.4f,0,3);one.LayOnGround();one.Complete();
                    piled.Add(one);TamagochiGroundDrawings.Leave(one,new TamagochiDrawingRecord{Id="pile-"+i,AuthorId="pile",Theme=record.Theme,Seed=i},true);
                }
                TamagochiGroundDrawings.Advance(.1f);TamagochiGroundDrawings.Advance(TamagochiGroundDrawings.Config.FadeSeconds+.1f);
                Check(TamagochiGroundDrawings.All.Count==TamagochiGroundDrawings.Config.Maximum && TamagochiGroundDrawings.All.All(d=>d.Id is not ("pile-0" or "pile-1" or "pile-2")),$"at most {TamagochiGroundDrawings.Config.Maximum} drawings lie in the garden: the oldest fade first");
                TamagochiGroundDrawings.Advance(TamagochiGroundDrawings.Config.LifetimeSeconds+.1f);TamagochiGroundDrawings.Advance(TamagochiGroundDrawings.Config.FadeSeconds+.1f);
                Check(TamagochiGroundDrawings.All.Count==0,"after their time the garden is clean again");
            }
            // The largest distance between the drawn layer and the real ground, between its own grid points too.
            float Relief(DrawingSheet s)
            {
                float worst=0;var space=GetWorld3D().DirectSpaceState;
                for(int i=0;i<=20;i++)for(int j=0;j<=15;j++)
                {
                    var p=s.World(new DrawPoint(i/20f,j/15f));
                    var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(p+Vector3.Up*.3f,p-Vector3.Up*.3f,1));
                    if(hit.Count>0 && (GodotObject)hit["collider"] is not (CharacterBody3D or RigidBody3D))worst=Math.Max(worst,Math.Abs(((Vector3)hit["position"]).Y-p.Y));
                }
                return worst;
            }
            async System.Threading.Tasks.Task ViewDrawing(DrawingSheet s,string name)
            {
                // Seen as the drawer saw it, with the Tamagochi out of the picture for the shot.
                var hide=GardenTamagochi().Select(l=>l.Body).Where(n=>n.Visible).ToArray();foreach(var n in hide)n.Visible=false;
                var at=s.GlobalPosition;View(at-s.GlobalBasis.Z.Normalized()*.25f+Vector3.Up*.5f,at);await Shot(name);
                foreach(var n in hide)n.Visible=true;
            }
            void Nothing(string what,TamagochiDrawing draw,CharacterBody3D body,PetState state,int album,int level)
            {
                Check(!draw.Active && Sheets()==0 && TamagochiDrawingStage.Active.All(d=>d.Body!=body) && SpotReservations()==0 && draw.Reservation==null,
                    $"{what}: the drawing ends at once; no sheet, crayon, place or reservation is left ({draw.LastReason})");
                Check(state.Drawings.Count==album && TamagochiAcademy.Level(state,TamagochiLessonCatalog.Drawing)==level && IndividualActionFor(body)?.Lifecycle.Current?.Type!="Drawing",
                    $"{what}: the unfinished drawing is not kept, the level is unchanged and the action is over");
            }

            // The check runs whole, or one independent part per process (each on its own save copy), so
            // the parts can run side by side: --drawing-garden, -watchers, -bodies, -interrupt, -free, -lesson, -models.
            var partNames=new[]{"garden","watchers","bodies","interrupt","free","lesson","models"};
            var asked=partNames.Where(n=>OS.GetCmdlineUserArgs().Contains("--drawing-"+n)).ToArray();
            bool Part(string name)=>asked.Length==0 || asked.Contains(name);
            report["parts"]=asked.Length==0 ? partNames : asked;
            bool Frames2(Func<bool> until,float seconds){for(float t=0;t<seconds && !until();t+=.1f)GardenFrame(.1f);return until();}
            var nodeA=Node(a);var A=a.Tamagochi!;var drawA=DrawOf(a);var nodeB=Node(b);
            var eyeM=EyeOf(MainLayer);var eyeB=EyeOf(nodeB.Layer);
            // A part that needs a kept drawing makes one first.
            void KeepOne()
            {
                for(int i=0;i<4 && A.Drawings.Count==0;i++)
                {
                    SetLevel(A,2);Fresh();Node(a).Position=new(-2,0,4);Node(a).ResetPhysicsInterpolation();
                    if(Drawing(DrawOf(a),()=>Node(a),()=>Node(a).Layer.Art,()=>A))for(float t=0;DrawOf(a).Active && t<60;t+=.05f)GardenFrame(.05f);
                }
                Check(A.Drawings.Count>0,"the Tamagochi has a finished drawing in its album");
            }

            if(Part("garden"))
            {
            // ---- 1. Old save: drawing reads as 0, the album is empty, nobody draws ----
            Check(raw["Skills"]?.AsObject().ContainsKey(TamagochiLessonCatalog.Drawing)!=true && raw["Drawings"]==null &&
                  residents.All(r=>raw["GardenEggs"]!.AsArray().First(e=>e!["Id"]!.GetValue<string>()==r.Id)!["Tamagochi"]?["Drawings"]==null),
                "the copied profile is an old save without drawing skill or album");
            Check(residents.Select(r=>r.Tamagochi!).Append(pet).All(s=>TamagochiAcademy.Level(s,TamagochiLessonCatalog.Drawing)==0 && s.Drawings.Count==0),"an old save reads drawing level 0 and an empty album for every Tamagochi");
            Frames(60,.1f);
            Check(residents.All(r=>DrawOf(r).Started==0) && moriAutonomy.Leisure.Drawing.Started==0 && Sheets()==0,"without the skill nobody draws in 60 s of garden time");
            Fresh();

            // ---- 2. One drawing in the garden: one whole action, gradual lines, the paw on the crayon ----
            SetLevel(A,3);
            int seenM=eyeM.Watched+eyeM.Glanced+eyeM.Ignored,seenB=eyeB.Watched+eyeB.Glanced+eyeB.Ignored;
            var phases=new List<string>();var ink=new List<float>();var pawsA=new List<(float,float,float,float,Vector2,Vector2)>();
            bool gardenShot=false,closeShot=false,watchShot=false,performing=false,editorSees=false;float maxWatchers=0,minWatchDistance=99;
            TamagochiDrawingRecord startRecord=null!;int attemptsA=0;
            // A greeting or another higher-priority shared action may take the Tamagochi over before it has
            // finished (a correct interruption: nothing is kept); then it is tried again a little later.
            while(attemptsA<4 && drawA.Completed==0)
            {
            attemptsA++;
            nodeA.Position=new(-2,0,4);nodeA.ResetPhysicsInterpolation();
            friend.Position=nodeA.Position+new Vector3(2.6f,0,1.4f);friend.ResetPhysicsInterpolation();
            nodeB.Position=nodeA.Position+new Vector3(-2.8f,0,1.6f);nodeB.ResetPhysicsInterpolation();
            Frames(attemptsA==1 ? 1 : 8,.05f);
            seenM=eyeM.Watched+eyeM.Glanced+eyeM.Ignored;seenB=eyeB.Watched+eyeB.Glanced+eyeB.Ignored;
            Check(Begin(drawA,()=>Node(a),()=>Node(a).Layer.Art,A),"a Tamagochi that knows how to draw starts a drawing");
            startRecord=drawA.Current!;
            Check(startRecord.Level==3 && startRecord.AuthorId==a.Id && TamagochiDrawingThemes.Known(startRecord.Theme) && startRecord.Version==TamagochiDrawingComposer.Version,
                $"the drawing is planned once: theme {startRecord.Theme}, level 3, its seed and algorithm version");
            Check(SpotReservations()==1,"its drawing place is reserved through the shared reservations");
            phases.Clear();phases.Add(drawA.Phase);ink.Clear();pawsA.Clear();performing=editorSees=false;maxWatchers=0;minWatchDistance=99;
            int reveals=0;
            for(float t=0;drawA.Active && t<90;)
            {
                t+=await Tick(drawA.Phase is "Draw" or "Prepare",GardenFrame);
                if(phases[^1]!=drawA.Phase)phases.Add(drawA.Phase);
                if(drawA.Phase=="Draw" && drawA.Sheet is {} sheet)
                {
                    ink.Add(sheet.Shown);performing|=TamagochiCreativeSkills.Performing(a.Id,TamagochiCreativeSkills.Drawing);
                    if(sheet.Composition.Acted.PenAt(drawA.DrawTime).Down)pawsA.Add(Sample(Node(a).Layer.Art,sheet));
                    var d=TamagochiDrawingStage.OfId(a.Id);editorSees|=d!=null && d.Progress>0 && d.Title==startRecord.Title;
                    foreach(var eye in new[]{eyeM,eyeB})
                        if(eye.Place is {} at){var who=eye==eyeM ? (Node3D)friend : nodeB;minWatchDistance=Math.Min(minWatchDistance,new Vector2(who.GlobalPosition.X-sheet.GlobalPosition.X,who.GlobalPosition.Z-sheet.GlobalPosition.Z).Length());}
                    maxWatchers=Math.Max(maxWatchers,TamagochiDrawingStage.OfId(a.Id)?.Watchers ?? 0);
                    float k=drawA.DrawTime/sheet.Composition.Seconds;
                    if(reveals<4 && k>new[]{.10f,.38f,.66f,.96f}[reveals])
                    {
                        // The same view from above four times: how the picture comes out.
                        var away=(sheet.GlobalPosition-nodeA.Position) with{Y=0};away=away.Normalized();
                        View(sheet.GlobalPosition+Vector3.Up*.75f+away*.45f,sheet.GlobalPosition-away*.05f);await Shot("drawing-11-reveal-"+ ++reveals);
                    }
                    if(!gardenShot && k>.45f)
                    {
                        gardenShot=true;Notify("",0);
                        var fwd=sheet.GlobalPosition-nodeA.Position;fwd.Y=0;fwd=fwd.Normalized();var side=fwd.Cross(Vector3.Up);
                        // From the side of the drawing paw (PaddleR is on the body's +X side: Up × forward).
                        var pawSide=Vector3.Up.Cross(fwd).Normalized();
                        View(nodeA.Position+pawSide*1.05f+fwd*.55f+Vector3.Up*.55f,nodeA.Position+fwd*.1f+Vector3.Up*.1f);await Shot("drawing-01-garden");
                        View(sheet.GlobalPosition+pawSide*.3f+fwd*.22f+Vector3.Up*.2f,sheet.GlobalPosition+Vector3.Up*.04f-fwd*.02f);await Shot("drawing-02-close");closeShot=true;
                    }
                    if(!watchShot && (eyeM.Watching || eyeB.Watching) && k>.6f)
                    {
                        var watcher=eyeM.Watching ? (Node3D)friend : nodeB;
                        if(eyeM.Watching ? eyeM.Place!.Value.DistanceTo(friend.Position)<.3f : eyeB.Place!.Value.DistanceTo(nodeB.Position)<.3f)
                        {
                            watchShot=true;var mid=(nodeA.Position+watcher.Position)*.5f;var across=(watcher.Position-nodeA.Position).Cross(Vector3.Up).Normalized();
                            if(across.Dot(sheet.GlobalPosition-nodeA.Position)<0)across=-across;
                            View(mid+across*2.1f+Vector3.Up*1.1f,mid+Vector3.Up*.15f);await Shot("drawing-03-watchers");
                        }
                    }
                }
            }
            if(phases[^1]!=drawA.Phase)phases.Add(drawA.Phase);
            Info($"attempt {attemptsA}: {string.Join(">",phases)} ({drawA.LastReason})");
            if(drawA.Completed==0)
            {
                Check(drawA.LastReason=="Shared activity took over","a drawing stops only for a higher-priority action here");
                Check(A.Drawings.Count==0 && Sheets()==0 && SpotReservations()==0,"the interrupted drawing is not kept and leaves nothing behind");
            }
            }
            string flow=string.Join(">",phases);
            Info($"garden drawing {flow} ({drawA.LastReason}); watchers M {eyeM.LastChoice} B {eyeB.LastChoice}; max watchers {maxWatchers}");
            report["gardenDrawing"]=new{flow,reason=drawA.LastReason,theme=startRecord.Theme,title=startRecord.Title,level=startRecord.Level,inkSamples=ink.Count,finalInk=ink.LastOrDefault(),
                watchers=new{mori=eyeM.LastChoice,b=eyeB.LastChoice,maxWatchers,minWatchDistance=Math.Round(minWatchDistance,2)}};
            Check(flow.EndsWith("Settle>Prepare>Draw>Look>React>Finish>Inactive") && (flow.StartsWith("Approach>") || flow.StartsWith("Settle>")),$"the drawing runs as one action: spot, sit, paper, draw, look, react, finish ({flow})");
            Check(drawA.Completed==1 && drawA.Cancelled==attemptsA-1 && drawA.LastReason=="Succeeded" && A.Drawings.Count==1 && A.Drawings[0].Id==startRecord.Id,"the finished drawing goes into its own album");
            bool gradual=ink.Count>40 && ink.Zip(ink.Skip(1)).All(p=>p.Second>=p.First-1e-6f) && ink[ink.Count/4]>0 && ink[ink.Count/4]<ink[^1]*.75f && ink[ink.Count/2]<ink[^1];
            Check(gradual,$"the picture appears gradually on the paper ({ink.FirstOrDefault():0.000} → {ink[ink.Count/4]:0.000} → {ink[ink.Count/2]:0.000} → {ink.LastOrDefault():0.000})");
            Check(performing && editorSees,"the stage and the editor see the drawing in progress (title and progress)");
            float scaleA=Mathf.Max(.4f,Node(a).Layer.Art.GlobalBasis.Scale.Y);
            CheckPaws($"{A.Name} ({A.LifeStage})",pawsA.Select(p=>(p.Item1,p.Item2,p.Item3,p.Item4,p.Item5,p.Item6)).ToList(),scaleA);
            Check(Sheets()==0 && SpotReservations()==0 && TamagochiDrawingStage.Active.Count==0,"after the drawing: no sheet, no reservation, nobody on the stage");
            await GroundChecks(A,drawA,startRecord);
            int decidedM=eyeM.Watched+eyeM.Glanced+eyeM.Ignored-seenM,decidedB=eyeB.Watched+eyeB.Glanced+eyeB.Ignored-seenB;
            Check(decidedM<=2 && decidedB<=2,$"Tamagochi nearby take a drawing in at most once while busy and once when free (Mori {decidedM}: {eyeM.LastChoice}, {b.Tamagochi!.Name} {decidedB}: {eyeB.LastChoice})");
            Check(maxWatchers<=TamagochiDrawingStage.MaximumWatchers && minWatchDistance>=.6f,$"watchers stay beside the drawer, never on the paper (closest {minWatchDistance:0.00} m)");
            Check(!eyeM.Watching && !eyeB.Watching || Frames2(()=>!eyeM.Watching && !eyeB.Watching,15),"watchers go back to their own business afterwards");

            // Watchers differ by character, relationship and mood; a busy Tamagochi never comes over.
            var choices=new Dictionary<string,int>();
            var stageDrawer=new TamagochiDrawingStage.Drawer(nodeA,nodeA.Layer.Art,a.Id,1,3,null!);
            for(int i=0;i<60;i++)
            {
                var watcher=new PetState{Name="W"+i,Personality=new TamagochiPersonality{Curious=(i*37)%200-100,Kindness=(i*53)%200-100,Solitude=(i*71)%200-100}};
                string c=TamagochiDrawingWatcher.Choose(watcher,"watcher-"+i,stageDrawer with{Drawing=i},true,(i*29)%160-60);
                choices[c]=choices.GetValueOrDefault(c)+1;
            }
            report["watcherChoices"]=choices;
            Check(choices.Count==3 && choices.Values.All(n=>n>=5),$"watchers differ: watch {choices.GetValueOrDefault("watch")}, glance {choices.GetValueOrDefault("glance")}, ignore {choices.GetValueOrDefault("ignore")}");
            var busy=Enumerable.Range(0,40).Select(i=>TamagochiDrawingWatcher.Choose(new PetState{Name="B",Personality=new TamagochiPersonality{Curious=100}},"busy-"+i,stageDrawer with{Drawing=i},false,80)).ToArray();
            Check(busy.All(c=>c!="watch"),"a busy Tamagochi never leaves its action to watch (it may glance)");

            }
            if(Part("watchers"))
            {
            // ---- 2b. Curious friends come over to watch (beside the drawer, never on the paper) ----
            {
                var others=residents.Where(r=>r!=a).Select(r=>r.Tamagochi!).Append(pet).ToArray();
                var saved=others.ToDictionary(o=>o,o=>(o.Personality.Curious,o.Personality.Kindness,o.Personality.Solitude));
                foreach(var o in others){o.Personality.Curious=100;o.Personality.Kindness=80;o.Personality.Solitude=-100;}
                Fresh();SetLevel(A,4);
                var eyes=new List<(TamagochiDrawingWatcher Eye,Func<CharacterBody3D> Body)>{(eyeM,()=>friend)};
                eyes.AddRange(residents.Where(r=>r!=a).Select(r=>(EyeOf(Node(r).Layer),(Func<CharacterBody3D>)(()=>Node(r)))));
                int watchedBefore=eyes.Sum(e=>e.Eye.Watched),admiredBefore=eyes.Sum(e=>e.Eye.Admired);
                float closest=99;int mostWatchers=0;bool shot=false;int tries=0;
                while(tries<5 && !shot)
                {
                    tries++;
                    var at=new Vector3(-2,0,4);Node(a).Position=at;Node(a).ResetPhysicsInterpolation();
                    var around=new[]{new Vector3(2.2f,0,1.2f),new Vector3(-2.3f,0,1.4f),new Vector3(.4f,0,2.6f)};
                    // The friends come by, with nothing else to do, while the drawing is already going on
                    // (set down together beforehand they would greet the drawer first).
                    if(!Drawing(drawA,()=>Node(a),()=>Node(a).Layer.Art,()=>A))continue;
                    at=Node(a).Position;
                    for(int i=0;i<eyes.Count;i++)
                    {
                        var who=eyes[i].Body();if(GardenSocialUses(who))CancelSharedFor(who,"Drawing check");
                        LayerOf(who).Autonomy.Interests.Cancel(who,who==friend ? friendArt : GardenResidents.First(e=>e==who).Layer.Art);
                        AdapterFor(who).CancelAction("Drawing check: a free moment");
                        who.Position=at+around[i%around.Length];who.ResetPhysicsInterpolation();
                        var toDrawer=at-who.Position;who.Rotation=new(0,Mathf.Atan2(toDrawer.X,toDrawer.Z),0);
                    }
                    // A busy Tamagochi never leaves its action for a drawing, so the friends are kept free until
                    // each has made its own decision (watch, glance or ignore), for at most a few seconds.
                    var decidedBefore=eyes.Select(e=>e.Eye.FreeDecisions).ToArray();
                    for(float t=0;drawA.Active && t<70;t+=.05f)
                    {
                        if(t<6)
                            for(int i=0;i<eyes.Count;i++)
                            {
                                var who=eyes[i].Body();
                                if(eyes[i].Eye.FreeDecisions!=decidedBefore[i])continue;
                                if(GardenSocialUses(who))CancelSharedFor(who,"Drawing check");
                                AdapterFor(who).CancelAction("Drawing check: a free moment");
                            }
                        GardenFrame(.05f);
                        if(drawA.Sheet is not {} sheet)continue;
                        mostWatchers=Math.Max(mostWatchers,TamagochiDrawingStage.OfId(a.Id)?.Watchers ?? 0);
                        foreach(var (eye,body) in eyes)
                        {
                            if(!eye.Watching)continue;
                            var who=body();closest=Math.Min(closest,new Vector2(who.GlobalPosition.X-sheet.GlobalPosition.X,who.GlobalPosition.Z-sheet.GlobalPosition.Z).Length());
                            if(!shot && eye.Place is {} place && place.DistanceTo(who.Position)<.3f)
                            {
                                shot=true;Notify("",0);
                                var drawer=Node(a).Position;var mid=(drawer+who.Position)*.5f;
                                var across=(who.Position-drawer).Cross(Vector3.Up).Normalized();
                                if(across.Dot(sheet.GlobalPosition-drawer)<0)across=-across;
                                View(mid+across*1.9f+Vector3.Up*.9f,mid+Vector3.Up*.12f);await Shot("drawing-03-watchers");
                            }
                        }
                    }
                    Frames(2);
                }
                foreach(var (o,(c,k,so)) in saved){o.Personality.Curious=c;o.Personality.Kindness=k;o.Personality.Solitude=so;}
                int came=eyes.Sum(e=>e.Eye.Watched)-watchedBefore,admired=eyes.Sum(e=>e.Eye.Admired)-admiredBefore;
                report["watchers"]=new{tries,came,admired,mostWatchers,closest=Math.Round(closest,2),eyes=eyes.Select(e=>new{e.Eye.FreeDecisions,e.Eye.Watched,e.Eye.Glanced,e.Eye.Ignored,e.Eye.LastChoice,e.Eye.Looks}).ToArray()};
                Info("watchers "+JsonSerializer.Serialize(report["watchers"]));
                Check(came>=1 && shot,$"curious Tamagochi come over and watch a drawing ({came} came over in {tries} drawing(s))");
                Check(mostWatchers<=TamagochiDrawingStage.MaximumWatchers && closest>=.6f,$"at most two watch at once, from beside the drawer, never on the paper (closest {closest:0.00} m)");
                Check(Frames2(()=>eyes.All(e=>!e.Eye.Watching),15) && Sheets()==0,"the watchers go back to their own business when it is over");
            }

            }
            if(Part("bodies"))
            {
            // ---- 3. Young and adult: the same pose fits both bodies ----
            Fresh();
            var young=residents.FirstOrDefault(r=>r.Tamagochi!.LifeStage=="Child");
            var adult=residents.FirstOrDefault(r=>r.Tamagochi!.LifeStage!="Child");
            var bodies=new List<(string Name,Func<CharacterBody3D> Body,Func<Node3D> Art,PetState State,TamagochiDrawing Draw)>();
            if(pet.LifeStage=="Child" || young==null)bodies.Add(("Mori",()=>friend,()=>friendArt,pet,moriAutonomy.Leisure.Drawing));
            if(young!=null && young!=a)bodies.Add((young.Tamagochi!.Name,()=>Node(young),()=>Node(young).Layer.Art,young.Tamagochi!,DrawOf(young)));
            if(adult!=null && adult!=a)bodies.Add((adult.Tamagochi!.Name,()=>Node(adult),()=>Node(adult).Layer.Art,adult.Tamagochi!,DrawOf(adult)));
            if(pet.LifeStage!="Child" && bodies.All(x=>x.Name!="Mori"))bodies.Add(("Mori",()=>friend,()=>friendArt,pet,moriAutonomy.Leisure.Drawing));
            var stages=new HashSet<string>{A.LifeStage};
            foreach(var (name,body,art,state,draw) in bodies.Take(2))
            {
                SetLevel(state,state==pet ? 5 : 1);
                body().Position=new(1.5f,0,6);body().ResetPhysicsInterpolation();Frames(.5f);
                Check(Drawing(draw,body,art,()=>state),$"{name} ({state.LifeStage}) starts drawing");
                var run=await Follow(draw,art);
                stages.Add(state.LifeStage);
                CheckPaws($"{name} ({state.LifeStage}{(ImportedTamagochi.CrawlsByNature(art()) ? ", crawler" : "")})",run.Paws.Select(p=>(p.Item1,p.Item2,p.Item3,p.Item4,p.Item5,p.Item6)).ToList(),Mathf.Max(.4f,art().GlobalBasis.Scale.Y));
                Check(draw.Completed>=1 && state.Drawings.Count>=1 && Sheets()==0,$"{name} finishes and keeps the drawing; the paper is put away");
                Fresh();
            }
            report["lifeStages"]=stages.ToArray();
            Check(stages.Contains("Child") && stages.Any(s=>s!="Child"),$"young and adult Tamagochi both draw ({string.Join(", ",stages)})");

            // ---- 4. Several drawers at once: apart, each with its own place ----
            Fresh();
            foreach(var r in residents)SetLevel(r.Tamagochi!,2);SetLevel(pet,4);
            var drawers=new List<(Func<CharacterBody3D> Body,Func<Node3D> Art,PetState State,TamagochiDrawing Draw)>{(()=>friend,()=>friendArt,pet,moriAutonomy.Leisure.Drawing)};
            drawers.AddRange(residents.Take(3).Select(r=>((Func<CharacterBody3D>)(()=>Node(r)),(Func<Node3D>)(()=>Node(r).Layer.Art),r.Tamagochi!,DrawOf(r))));
            var spots=new[]{new Vector3(-3,0,3),new Vector3(0,0,7),new Vector3(3.5f,0,3.5f),new Vector3(-1,0,9)};
            for(int i=0;i<drawers.Count;i++){drawers[i].Body().Position=spots[i];drawers[i].Body().ResetPhysicsInterpolation();}
            Frames(.5f);
            var completedBefore=drawers.Select(d=>d.Draw.Completed).ToArray();
            int albumsBefore=drawers.Sum(d=>d.State.Drawings.Count);
            foreach(var d in drawers){AdapterFor(d.Body()).CancelAction("Drawing check: a free moment");}
            int begun=drawers.Count(d=>d.Draw.TryBegin(d.Body(),d.Art(),d.State,null,LayerOf(d.Body()).Motion));
            int maxLive=0,maxSheetsTogether=0,startsTotal=drawers.Sum(d=>d.Draw.Started);float apart=99;bool reservedOk=true,oneAction=true,capRefused=drawers.Any(d=>d.Draw.LastAdmission=="Enough drawers nearby");
            // Everyone keeps drawing (a Tamagochi taken over by a greeting starts again a moment later) until
            // each has finished one drawing; the stage is watched the whole time.
            for(float t=0,retry=0;t<120 && drawers.Select((d,i)=>d.Draw.Completed>completedBefore[i]).Any(done=>!done);t+=.05f)
            {
                GardenFrame(.05f);retry+=.05f;
                if(retry>=1)
                {
                    retry=0;
                    for(int i=0;i<drawers.Count;i++)
                    {
                        var d=drawers[i];
                        if(d.Draw.Active || d.Draw.Completed>completedBefore[i] || GardenSocialUses(d.Body()))continue;
                        d.State.Energy=Math.Max(d.State.Energy,60);d.State.Fullness=Math.Max(d.State.Fullness,60);
                        d.Draw.TryBegin(d.Body(),d.Art(),d.State,null,LayerOf(d.Body()).Motion);
                        capRefused|=d.Draw.LastAdmission=="Enough drawers nearby";
                    }
                }
                var live=TamagochiDrawingStage.Active;
                maxLive=Math.Max(maxLive,live.Count);maxSheetsTogether=Math.Max(maxSheetsTogether,Sheets());
                for(int i=0;i<live.Count;i++)for(int j=i+1;j<live.Count;j++)
                    apart=Math.Min(apart,new Vector2(live[i].Sheet.GlobalPosition.X-live[j].Sheet.GlobalPosition.X,live[i].Sheet.GlobalPosition.Z-live[j].Sheet.GlobalPosition.Z).Length());
                int active=drawers.Count(d=>d.Draw.Active);
                bool consistent=SpotReservations()==active && Sheets()<=active && live.Count==Sheets();
                if(!consistent && reservedOk)
                    Info($"stage mismatch at {t:0.00}s: reservations {SpotReservations()}, active {active}, sheets {Sheets()}, stage {live.Count} "+
                        string.Join("; ",live.Select(d=>$"{d.Id} sheet {d.Sheet.Name} in {d.Sheet.GetParent()?.Name} tree {d.Sheet.IsInsideTree()}"))+" | "+
                        string.Join("; ",drawers.Select(d=>$"{d.Draw.Phase}/{d.Draw.Reservation!=null}")));
                reservedOk&=consistent;
                oneAction&=live.All(d=>TamagochiSongStage.Active.All(x=>x.Body!=d.Body));
            }
            int finished=drawers.Select((d,i)=>d.Draw.Completed-completedBefore[i]).Sum();
            int albumsAfter=drawers.Sum(d=>d.State.Drawings.Count);
            report["severalDrawers"]=new{begun,maxLive,maxSheetsTogether,apart=Math.Round(apart,2),finished,starts=drawers.Sum(d=>d.Draw.Started)-startsTotal,kept=albumsAfter-albumsBefore};
            Info("several drawers "+JsonSerializer.Serialize(report["severalDrawers"]));
            Check(maxLive>=3 && maxLive<=TamagochiDrawingStage.MaximumDrawers && maxSheetsTogether<=TamagochiDrawingStage.MaximumDrawers,
                $"several Tamagochi draw at once, never more than three (at most {maxLive} together of {drawers.Count} who wanted to)");
            Check(capRefused,"a fourth Tamagochi who wants to draw waits: \"Enough drawers nearby\"");
            Check(apart>=1.6f && reservedOk,$"each drawer has its own reserved place and sheet, apart from the others (closest {apart:0.00} m)");
            Check(oneAction,"one action per Tamagochi: nobody draws and sings at once");
            Check(albumsAfter-albumsBefore==finished && drawers.All(d=>d.State.Drawings.Select(r=>r.Id).Distinct().Count()==d.State.Drawings.Count),
                $"every finished drawing is kept exactly once (no duplicates; {finished} finished)");
            foreach(var d in drawers)d.Draw.Cancel("check");Frames(.4f);
            Check(Sheets()==0 && SpotReservations()==0,"all sheets and places are released");

            }
            if(Part("interrupt"))
            {
            // ---- 5. Interruptions ----
            Fresh();SetLevel(A,3);nodeA=Node(a);drawA=DrawOf(a);
            KeepOne();SetLevel(A,3);Fresh();nodeA=Node(a);drawA=DrawOf(a);
            int albumA=A.Drawings.Count;
            void Reset(Vector3 at){var n=Node(a);n.Position=at;n.ResetPhysicsInterpolation();}
            // A pick-up (also how a Tamagochi is brought to the doctor or to school: always from the player's arms).
            Reset(new(-2,0,4));Check(Drawing(drawA,()=>Node(a),()=>Node(a).Layer.Art,()=>A),"a drawing starts (pick-up)");
            heldEgg=nodeA;nodeA.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;
            GardenFrame(.05f);
            Nothing("a pick-up",drawA,nodeA,A,albumA,3);
            Check(drawA.LastReason is "Picked up by player" or "Urgent physical state",$"a pick-up ends the drawing as a physical interruption ({drawA.LastReason})");
            heldEgg=null;nodeA.Layer.LeaveHands("check");Reset(new(-2,0,4));nodeA.Layer.SetDownHere(); // on dry ground (the player stands by the pond)
            // The model lets go of a pose in its own update, which runs on real physics frames only.
            for(float t=0;t<1.5f;)t+=await Tick(true,GardenFrame);
            var tipAfter=ImportedTamagochi.PawTip(nodeA.Layer.Art);
            Info($"after the pick-up: right paw {tipAfter} left paw {ImportedTamagochi.PawTip(nodeA.Layer.Art,false)} body {nodeA.Position} art {nodeA.Layer.Art.GlobalPosition}");
            Check(tipAfter is {} tip && tip.Y>nodeA.Position.Y-.01f,"nothing floats or stays bent after the pick-up");
            // Sleep.
            Fresh();Reset(new(-2,0,4));Frames(.5f);
            Check(Drawing(drawA,()=>Node(a),()=>Node(a).Layer.Art,()=>A),"a drawing starts (sleep)");
            nodeA.Layer.Autonomy.FallAsleep(A);GardenFrame(.05f);
            Nothing("falling asleep",drawA,nodeA,A,albumA,3);
            Check(drawA.LastReason=="Fell asleep",$"sleep ends the drawing in the same frame ({drawA.LastReason})");
            nodeA.Layer.Autonomy.SetAsleep(A,false);Frames(3,.1f);
            // Critical fatigue.
            Fresh();Reset(new(-2,0,4));Frames(1);
            Check(Drawing(drawA,()=>Node(a),()=>Node(a).Layer.Art,()=>A),"a drawing starts (fatigue)");
            A.Energy=10;GardenFrame(.05f);
            Nothing("critical fatigue",drawA,nodeA,A,albumA,3);
            Check(drawA.LastReason=="Urgent physical state","critical fatigue is an urgent physical state");
            // A higher-priority action takes the body (the player calls the Tamagochi away).
            Fresh();Reset(new(-2,0,4));Frames(1);
            Check(Drawing(drawA,()=>Node(a),()=>Node(a).Layer.Art,()=>A),"a drawing starts (higher priority)");
            AdapterFor(nodeA).CancelAction("A higher-priority action");GardenFrame(.05f);
            Nothing("a higher-priority action",drawA,nodeA,A,albumA,3);
            Check(TamagochiGroundDrawings.All.Any(d=>!d.Finished && d.Fading),"what was drawn of an interrupted picture fades from the ground");
            Frames(TamagochiGroundDrawings.Config.UnfinishedSeconds+.3f);
            Check(TamagochiGroundDrawings.All.All(d=>d.Finished),"a moment later nothing of it is left");
            // A lost surface: the ground under the paper is no longer drawable.
            Fresh();Reset(new(-2,0,4));Frames(1);
            Check(Drawing(drawA,()=>Node(a),()=>Node(a).Layer.Art,()=>A),"a drawing starts (surface)");
            Vector3? lost=null;
            for(int i=0;i<400 && lost==null;i++)
            {
                var p=new Vector3(-16+(i%20)*1.6f,0,-14+(i/20)*1.6f);
                if(!TamagochiGroundNavigation.CheckPoint(nodeA,p,NavigationContext.Garden,nodeA.Position.Y,.35f,false).Ok)lost=p;
            }
            Check(lost!=null,"the garden has ground where no paper can lie (water, rocks)");
            drawA.Sheet!.GlobalPosition=lost!.Value;
            for(float t=0;drawA.Active && t<1.2f;t+=.05f)GardenFrame(.05f);
            Nothing("a lost surface",drawA,nodeA,A,albumA,3);
            Check(drawA.LastReason=="The drawing surface is gone","the surface check ends it");
            // The editor's level 0 (through the real editor bridge), the cap and the next drawing's level.
            Fresh();Reset(new(-2,0,4));Frames(1);
            editor=new TamagochiEditorBridge(directory);
            void Poll(){editorClock=1;PollTamagochiEditor(0);}
            JsonNode Snapshot()=>JsonNode.Parse(File.ReadAllText(Path.Combine(directory,"tamagochi-editor-state.json")))!;
            JsonNode Row(string id)=>Snapshot()["tamagochi"]!.AsArray().First(x=>x!["id"]!.GetValue<string>()==id)!;
            JsonNode DrawingRow(string id)=>Row(id)["lessons"]!["skills"]!.AsArray().First(x=>x!["id"]!.GetValue<string>()==TamagochiLessonCatalog.Drawing)!;
            int sent=0;
            void Send(string target,JsonObject skills)
            {var request=new JsonObject{["session"]=Snapshot()["session"]!.DeepClone(),["id"]="drawing-check-"+(++sent),["target"]=target,["skills"]=skills};
             File.WriteAllText(Path.Combine(directory,"tamagochi-editor-request.json"),request.ToJsonString());Poll();
             A=TamagochiAcademy.Resolve(pet,a.Id)!;}
            Poll();
            var row=DrawingRow(a.Id);
            Check(row["implemented"]!.GetValue<bool>() && row["level"]!.GetValue<int>()==3 && row["maxLevel"]!.GetValue<int>()==5 &&
                  row["creative"]!["drawing"]!["description"]!.GetValue<string>()==TamagochiDrawingThemes.LevelText(3),
                "the editor publishes Drawing as an editable skill with its level, the maximum 5 and what the level means");
            var albumRow=row["creative"]!["drawing"]!["album"]!.AsArray();
            Check(albumRow.Count==A.Drawings.Count && row["creative"]!["drawing"]!["count"]!.GetValue<int>()==A.Drawings.Count &&
                  albumRow.All(x=>File.Exists(x!["preview"]!.GetValue<string>())),$"the editor lists the album ({albumRow.Count}) with a picture of each drawing");
            Check(Drawing(drawA,()=>Node(a),()=>Node(a).Layer.Art,()=>A),"a drawing starts (editor)");Poll();
            var activeRow=DrawingRow(a.Id)["creative"]!["drawing"]!["active"];
            Check(DrawingRow(a.Id)["creative"]!["performing"]!.GetValue<bool>() && activeRow!=null && activeRow["title"]!.GetValue<string>()==drawA.Current!.Title,
                "the editor sees the drawing in progress (its title)");
            Send(a.Id,new JsonObject{[TamagochiLessonCatalog.Drawing]=0});
            Check(Snapshot()["status"]!.GetValue<string>()=="Applied" && TamagochiAcademy.Level(A,TamagochiLessonCatalog.Drawing)==0,"the editor sets drawing to 0");
            nodeA=Node(a);drawA=DrawOf(a);GardenFrame(.05f);
            Nothing("the editor's level 0",drawA,nodeA,A,albumA,0);
            Check(drawA.LastReason=="Drawing level set to 0","level 0 from the editor ends the drawing in progress");
            Send(a.Id,new JsonObject{[TamagochiLessonCatalog.Drawing]=6});
            Check(TamagochiAcademy.Level(A,TamagochiLessonCatalog.Drawing)==0 && Snapshot()["status"]!.GetValue<string>().Contains("between 0 and 5"),"the editor refuses a level above 5");
            var albumBefore=A.Drawings.Select(r=>(r.Id,Hash:PictureHash(r))).ToArray();
            Send(a.Id,new JsonObject{[TamagochiLessonCatalog.Drawing]=5});
            Check(A.Drawings.Select(r=>(r.Id,Hash:PictureHash(r))).SequenceEqual(albumBefore),"changing the level never changes the drawings already kept");
            Frames(.4f);Fresh();
            Check(Drawing(drawA,()=>Node(a),()=>Node(a).Layer.Art,()=>A) && drawA.Level==5,"the next drawing uses the level set in the editor (5)");
            // A zone change ends it; nothing is left on the plaza or back in the garden.
            SwitchZone(GardenZone.Lobby);
            Check(!drawA.Active && TamagochiDrawingStage.Active.Count==0 && Sheets()==0,"leaving the garden ends the drawing; no sheet goes along");
            SwitchZone(GardenZone.Garden);Frames(1);
            nodeA=Node(a);drawA=DrawOf(a);
            Check(Sheets()==0 && !drawA.Active && SpotReservations()==0 && A.Drawings.Count==albumA,"back in the garden no old sheet or place is left and nothing unfinished was kept");

            // ---- 6. Album: save and load; old drawings unchanged ----
            Save();var reload=SaveStore.Load(savePath,out _);
            string Json(IEnumerable<TamagochiDrawingRecord> rs)=>JsonSerializer.Serialize(rs);
            var reloadA=reload.GardenEggs.Single(e=>e.Id==a.Id).Tamagochi!;
            Check(Json(reloadA.Drawings)==Json(A.Drawings) && reload.Drawings.Count==pet.Drawings.Count,"the album is saved and loaded exactly (author, theme, level, time, seed, version, memory)");
            Check(reloadA.Drawings.Select(r=>(r.Id,Hash:PictureHash(r))).SequenceEqual(albumBefore),"a loaded drawing renders exactly the same picture");
            Check(TamagochiAcademy.Level(reloadA,TamagochiLessonCatalog.Drawing)==5,"the drawing level is saved");

            }
            if(Part("free"))
            {
            // ---- 7. Free garden time: Tamagochi draw on their own, never all the time, at most three ----
            Fresh();SetLevel(pet,4);SetLevel(A,5);SetLevel(b.Tamagochi!,1);
            foreach(var r in residents.Skip(2))SetLevel(r.Tamagochi!,3);
            var all=new List<(string Id,TamagochiDrawing Draw)>{("main",moriAutonomy.Leisure.Drawing)};
            all.AddRange(residents.Select(r=>(r.Id,DrawOf(r))));
            var startedBefore=all.ToDictionary(s=>s.Id,s=>s.Draw.Started);
            var drawingSeconds=all.ToDictionary(s=>s.Id,_=>0f);int maxTogether=0,both=0,maxSheets=0;
            const float freeSeconds=900;
            for(float t=0;t<freeSeconds;t+=.1f)
            {
                GardenFrame(.1f);
                foreach(var (id,draw) in all)if(draw.Active)drawingSeconds[id]+=.1f;
                maxTogether=Math.Max(maxTogether,TamagochiDrawingStage.Active.Count);maxSheets=Math.Max(maxSheets,Sheets());
                if(TamagochiDrawingStage.Active.Any(d=>TamagochiSongStage.Active.Any(s=>s.Body==d.Body)))both++;
                if((int)(t*10)%600==0)foreach(var s in residents.Select(r=>r.Tamagochi!).Append(pet)){s.Fullness=Math.Max(s.Fullness,70);s.Energy=Math.Max(s.Energy,70);}
            }
            var made=all.ToDictionary(s=>s.Id,s=>s.Draw.Started-startedBefore[s.Id]);
            report["freeTime"]=new{seconds=freeSeconds,drawings=made,drawingSeconds=drawingSeconds.ToDictionary(p=>p.Key,p=>Math.Round(p.Value,1)),maxTogether,maxSheets,
                admissions=all.ToDictionary(s=>s.Id,s=>s.Draw.LastAdmission),considered=all.ToDictionary(s=>s.Id,s=>s.Draw.Considered),wished=all.ToDictionary(s=>s.Id,s=>s.Draw.Wished),
                themes=residents.Select(r=>r.Tamagochi!).Append(pet).SelectMany(s=>s.Drawings).GroupBy(r=>r.Theme).ToDictionary(g=>g.Key,g=>g.Count())};
            Info("free time looks at drawers "+JsonSerializer.Serialize(residents.Select(r=>EyeOf(Node(r).Layer)).Append(EyeOf(MainLayer)).Select(e=>new{e.FreeDecisions,e.Watched,e.Glanced,e.Ignored,e.Admired,e.Looks})));
            Info("free time "+JsonSerializer.Serialize(report["freeTime"]));
            Check(made.Values.Sum()>=1,$"in {freeSeconds/60:0} minutes of free garden time Tamagochi draw on their own ({made.Values.Sum()} drawings)");
            Check(drawingSeconds.Values.All(s=>s<freeSeconds*.25f),"drawing never takes over a Tamagochi's time (under 25 %)");
            Check(maxTogether<=TamagochiDrawingStage.MaximumDrawers && maxSheets<=TamagochiDrawingStage.MaximumDrawers && both==0,"never more than three drawers; never drawing and singing at once");
            foreach(var (_,draw) in all)draw.Cancel("check");Frames(.4f);
            Check(Sheets()==0 && SpotReservations()==0,"no sheet or place is left over after free time");

            // ---- 8. Screenshots: one theme at five levels, several themes at level 5, the album ----
            {
                Notify("",0);
                var centre=new Vector3(0,0,5);player.Position=centre+new Vector3(0,0,-6);
                var made5=new List<DrawingSheet>();
                void Lay(IEnumerable<TamagochiDrawingRecord> records)
                {
                    int i=0;var list=records.ToList();
                    foreach(var r in list)
                    {
                        var s=new DrawingSheet(TamagochiDrawingComposer.Compose(r),.68f,384,ground:true);world.AddChild(s);
                        // On the ground itself, as in the garden: the camera looks along +Z, +X is its left.
                        var floor=TamagochiGroundNavigation.CheckPoint(friend,centre+new Vector3(((list.Count-1)/2f-i)*.78f,0,0),NavigationContext.Garden,0,.35f).Floor;
                        s.GlobalTransform=new Transform3D(Basis.LookingAt(Vector3.Forward,Vector3.Up),floor);s.LayOnGround();s.Complete();s.PutDown();made5.Add(s);i++;
                    }
                }
                async System.Threading.Tasks.Task Each(string name){for(int i=0;i<made5.Count;i++){var at=made5[i].GlobalPosition;View(at+new Vector3(0,.50f,-.16f),at);await Shot($"{name}-{i+1}");}}
                void Clear(){foreach(var s in made5){s.GetParent()?.RemoveChild(s);s.QueueFree();}made5.Clear();}
                var hideTamagochi=GardenTamagochi().Select(l=>l.Body).Where(n=>n.Visible).ToArray();foreach(var n in hideTamagochi)n.Visible=false;
                Lay(Enumerable.Range(1,5).Select(l=>new TamagochiDrawingRecord{Id="shot-flower-"+l,AuthorName=A.Name,Theme="flower",Level=l,Seed=4242,Version=TamagochiDrawingComposer.Version,AuthorTint="e6ce61"}));
                View(centre+new Vector3(0,2.05f,-.75f),centre+new Vector3(0,0,.05f));await Shot("drawing-04-levels-flower");
                Clear();
                Lay(Enumerable.Range(1,5).Select(l=>new TamagochiDrawingRecord{Id="shot-tamagochi-"+l,AuthorName=A.Name,Theme="tamagochi",Level=l,Seed=777,Tint="7fb2e6",Version=TamagochiDrawingComposer.Version,AuthorTint="e6ce61"}));
                await Shot("drawing-05-levels-tamagochi");await Each("g5a-level");
                Clear();
                Lay(new[]{("tree","",""),("pond","",""),("friends","b","Pip"),("imagination","rainbow",""),("player","","")}.Select((x,i)=>
                    new TamagochiDrawingRecord{Id="shot-theme-"+i,AuthorName=A.Name,Theme=x.Item1,Subject=x.Item2,SubjectName=x.Item3,Level=5,Seed=31+i*17,Tint="dd605b",Version=TamagochiDrawingComposer.Version,AuthorTint="e6ce61"}));
                await Shot("drawing-06-themes-level5");await Each("g5a-story");
                Clear();
                foreach(var n in hideTamagochi)n.Visible=true;
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                Check(Sheets()==0,"the display sheets are put away again");
            }
            // The album in the Tamagochi info panel: lazy thumbnails, freed on close.
            KeepOne();
            OpenAlbum(a.Id);
            Check(AlbumOpen && AlbumCachedThumbnails==Math.Min(9,A.Drawings.Count) && AlbumSelectedId==A.Drawings.OrderByDescending(r=>r.CreatedAt).ThenByDescending(r=>r.Id,StringComparer.Ordinal).First().Id,
                $"the album opens on the Tamagochi's drawings, newest first, with only this page's thumbnails made ({AlbumCachedThumbnails})");
            await Shot("drawing-07-album");
            CloseAlbum();
            Check(!AlbumOpen && AlbumCachedThumbnails==0,"closing the album frees its pictures");

            }
            if(Part("models"))
            {
            // ---- G.5B: the drawings show the pets and the hero as they look now ----
            foreach(var egg in residents.Take(6))
            {
                var look=DrawingLook(egg.Id)!;var art=Node(egg).Layer.Art;
                Check(look.Body==GardenEgg.Pigment(egg.Color).ToHtml(false) && look.Paws==look.Body && look.Iris==ImportedTamagochi.IrisFor(egg.Color).ToHtml(false),$"a pet from a {egg.Color} egg is one colour all over with its own eyes ({look.Body}, eyes {look.Iris})");
                Check(look.Mouth==(int)ImportedTamagochi.MouthOf(egg.Id,egg.Tamagochi!) && look.Child==(egg.Tamagochi!.Form=="seed") && Mathf.Abs(look.Size-art.Scale.Y)<.001f,$"its born mouth, age and size are read from the model (mouth {look.Mouth}, {(look.Child ? "young" : "grown")}, size {look.Size:0.00})");
            }
            var mine=DrawingLook("main")!;
            if(pet.Grown)
            {
                // A grown default pet has the colours of its design; as a child it is pink with cream paws.
                var (skin,paws,_)=TamagochiLook.Of(pet).Colours(TamagochiCoat.Default);Check(mine.Body==skin.ToHtml(false) && mine.Paws==paws.ToHtml(false),$"the grown default pet is drawn in the colours of its design ({pet.Specialization} {pet.FormAlignment})");
                string form=pet.Form;pet.Form="seed";ImportedTamagochi.ApplyDevelopment(friendArt,pet);mine=DrawingLook("main")!;pet.Form=form;ImportedTamagochi.ApplyDevelopment(friendArt,pet);
            }
            Check(mine.Body==ImportedTamagochi.DefaultSkin.ToHtml(false) && mine.Paws==ImportedTamagochi.DefaultPaws.ToHtml(false) && mine.Iris==ImportedTamagochi.DefaultIris.ToHtml(false),"the default pet is pink with cream paws and dark eyes");
            var ideas=new DrawingIdeaContext(A,a.Id,"garden",DrawingPeers(a.Id),DrawingTint(a.Id),DrawingLook);
            TamagochiDrawingRecord Of(string theme,string subject,int level,int seed,string tint="")=>TamagochiDrawingIdeas.Record(ideas,new(new(theme,subject,"",tint,1,""),Array.Empty<DrawingIdeaOption>()),level,pet.GardenSeconds,seed,"models-"+theme+level+"-"+seed+subject);
            var other=Of(TamagochiDrawingThemes.Friends,b.Id,5,41);
            Check(other.Version==4 && other.SubjectLook!.Body==DrawingLook(b.Id)!.Body && other.AuthorLook!.Body==DrawingLook(a.Id)!.Body && Of(TamagochiDrawingThemes.Player,"player",5,30).Person==GameContext.ActiveCharacter,"a new drawing keeps the looks of its author and its subject and the hero it shows");
            // A drawing with the gardener made by a pet, from the first line to the album, then saved and loaded.
            SetLevel(A,5);nodeA.Position=new(-2,0,4);nodeA.ResetPhysicsInterpolation();Frames(1);
            bool shown=false;var ui=FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>().ToArray();foreach(var layer in ui)layer.Visible=false;
            for(int tries=0;tries<4 && !A.Drawings.Any(d=>d.Theme==TamagochiDrawingThemes.Player && d.Version==4);tries++)
            {
                Check(Begin(drawA,()=>Node(a),()=>Node(a).Layer.Art,A,TamagochiDrawingThemes.Player),"a pet starts a drawing of the gardener");
                for(float t=0;drawA.Active && t<90;t+=.05f)
                {
                    GardenFrame(.05f);
                    if(!shown && drawA.Phase=="Draw" && drawA.Sheet is {} page && drawA.DrawTime/page.Composition.Seconds>.80f)
                    {
                        shown=true;var away=(page.GlobalPosition-Node(a).Position) with{Y=0};away=away.Normalized();var side=Vector3.Up.Cross(away);
                        player.Position=Node(a).Position+away*.55f+side*1.35f;Face(page.GlobalPosition);MovePlayer(.016f,Vector3.Zero);UpdatePickupPose(.016f);
                        HideNameTags();
                        View(page.GlobalPosition+Vector3.Up*.50f+side*.42f+away*.42f,page.GlobalPosition+Vector3.Up*.06f);await Shot("g5b-draws-hero");
                        View(page.GlobalPosition+Vector3.Up*.95f+away*1.5f-side*.9f,page.GlobalPosition+Vector3.Up*.38f+side*.3f);await Shot("g5b-draws-hero-wide");
                    }
                }
                Frames(3);
            }
            foreach(var layer in ui)layer.Visible=true;
            var heroDrawing=A.Drawings.LastOrDefault(d=>d.Theme==TamagochiDrawingThemes.Player && d.Version==4);
            Check(heroDrawing is {PersonEdition:1} && heroDrawing.Person==gardener,"the finished drawing of the gardener is in the album with the person it shows");
            string beforeSave=TamagochiDrawingComposer.Compose(heroDrawing!).Strokes.Aggregate("",(h,s)=>h+s.Color.R+s.Points.Length+s.Points[0]);
            string file=Path.Combine(directory,"models-save.json");SaveStore.Save(file,pet);var back=SaveStore.Load(file,out _);
            var loadedDrawing=back.GardenEggs.Single(e=>e.Id==a.Id).Tamagochi!.Drawings.Single(d=>d.Id==heroDrawing!.Id);
            Check(beforeSave==TamagochiDrawingComposer.Compose(loadedDrawing).Strokes.Aggregate("",(h,s)=>h+s.Color.R+s.Points.Length+s.Points[0]) && loadedDrawing.Person==gardener && loadedDrawing.AuthorLook!.Iris==heroDrawing!.AuthorLook!.Iris,"after saving and loading it is the same drawing");
            // Pictures lying on the ground, and the album.
            if(DisplayServer.GetName()!="headless")
            {
                foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;
                var spot=new Vector3(0,0,5);var sheets=new List<DrawingSheet>();var hidden=GardenTamagochi().Select(l=>l.Body).Where(n=>n.Visible).ToArray();foreach(var n in hidden)n.Visible=false;player.Position=new(12,0,12);
                async System.Threading.Tasks.Task Row(string name,params TamagochiDrawingRecord[] records)
                {
                    for(int i=0;i<records.Length;i++)
                    {
                        var s=new DrawingSheet(TamagochiDrawingComposer.Compose(records[i]),.78f,384,ground:true);world.AddChild(s);
                        var floor=TamagochiGroundNavigation.CheckPoint(friend,spot+new Vector3(((records.Length-1)/2f-i)*.86f,0,0),NavigationContext.Garden,0,.35f).Floor;
                        s.GlobalTransform=new Transform3D(Basis.LookingAt(Vector3.Forward,Vector3.Up),floor);s.LayOnGround();s.Complete();s.PutDown();sheets.Add(s);
                    }
                    float up=records.Length>3 ? 1.95f : 1.30f;View(spot+new Vector3(0,up,-.42f*up),spot);await Shot(name);
                    foreach(var s in sheets){s.GetParent()?.RemoveChild(s);s.QueueFree();}sheets.Clear();
                }
                await Row("g5b-ground-hero",Of("player","player",5,30),Of("player","player",5,31),Of("player","player",5,32));
                await Row("g5b-ground-levels",Enumerable.Range(1,5).Select(l=>Of("tamagochi","main",l,21,DrawingTint("main"))).ToArray());
                await Row("g5b-ground-friends",Of("friends",b.Id,5,41,DrawingTint(b.Id)),Of("walk","player",5,42),Of("tamagochi","main",5,60,DrawingTint("main")));
                foreach(var n in hidden)n.Visible=true;
                foreach(var (theme,subject,seed) in new[]{("player","player",31),("player","player",32),("walk","player",42),("tamagochi",b.Id,21),("friends",b.Id,41),("flower","",7)}){var kept=Of(theme,subject,5,seed,DrawingTint(b.Id));kept.CreatedAt=pet.GardenSeconds+seed;A.Drawings.Add(kept);}
                foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=true;
                OpenAlbum(a.Id);SelectAlbumDrawing("models-player5-31player");await Shot("g5b-album");
                Check(AlbumOpen && AlbumSelectedId=="models-player5-31player","the album shows the new drawings");CloseAlbum();
            }
            }
            if(Part("lesson"))
            {
            // ---- 9. The drawing lesson at the academy ----
            EmptyHandsOfTamagochi();
            pet.Academy.ActiveSeconds=2*AcademyConfig.Default.ScheduleSeconds+1;
            Check(TamagochiAcademy.Scheduled(pet).Id==TamagochiLessonCatalog.Drawing,"drawing is on the academy schedule after flute and singing");
            SetLevel(b.Tamagochi!,2);SetLevel(A,5);
            heldEgg=Node(b);heldEgg.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;
            SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Academy);
            var B=TamagochiAcademy.Resolve(pet,b.Id)!;
            player.Position=AcademyArt.ClassDesk+new Vector3(.9f,0,-.6f);
            heldEgg=CarriedResidentNode(b.Id)!;heldEgg.Layer.PickUp();pickingItem=false;
            AcademyFrames(.3f);
            OpenAcademyDesk();
            CheckLessonForHeld();Check(academyMessage.Text.Contains("level 3"),"Check Lesson tells which drawing level the Tamagochi would learn (3)");
            LeaveTamagochiAtSchool();LeaveTamagochiAtSchool();
            academyPanel.Hide();
            AcademyFrames(1.8f);
            var enrol=TamagochiAcademy.Enrollment(pet,b.Id);
            Check(enrol is {LessonId:TamagochiLessonCatalog.Drawing,Level:3,Status:AcademyStudentStatus.Learning} && GardenResidents.All(e=>e.Data.Id!=b.Id),
                "the Tamagochi is enrolled in drawing (booked level 3) and goes to its seat");
            CloseAcademyDesk();Notify("",0);
            for(int i=0;i<480 && pupilArrivals.ContainsKey(b.Id);i++)AcademyFrames(.05f); // from the desk at the entrance it is a longer way
            Check(!pupilArrivals.ContainsKey(b.Id),"the pupil reached its seat");
            int levelBefore=TamagochiAcademy.Level(B,TamagochiLessonCatalog.Drawing);
            StopDrawingClass(); // the class began while the pupil sat down: measure one whole round from its start
            var classPhases=new List<string>();var teacherInk=new List<float>();var pupilInk=new List<float>();
            var pupilPaws=new List<(float,float,float,float,Vector2,Vector2)>();var teacherPaws=new List<(float,float,float,float,Vector2,Vector2)>();float headDeep=0,teacherDeep=0;bool lessonShot=false,demoShot=false;int attemptLevel=0;
            for(float t=0;t<60;)
            {
                t+=await Tick(DrawingClassPhase is "Try" or "Demo",dt=>AcademyFrames(dt,dt));
                if(classPhases.Count==0 || classPhases[^1]!=DrawingClassPhase)classPhases.Add(DrawingClassPhase);
                if(DrawingClassPhase=="Demo" && DrawingClassTeacherSheet is {} ts && DrawingClassCounts.Demos==1)
                {
                    if(teacherInk.Count%60==30)teacherDeep=Math.Max(teacherDeep,HeadInPaper(world.GetNode<Node3D>("AcademyClass/Teacher/TeacherArt"),ts));
                    teacherInk.Add(ts.Canvas.Inked);
                    if(DrawingClassTime<ts.Composition.Seconds && ts.Composition.PenAt(DrawingClassTime).Down)teacherPaws.Add(Sample(world.GetNode<Node3D>("AcademyClass/Teacher/TeacherArt"),ts));
                    if(!demoShot && teacherInk.Count==480){demoShot=true;View(AcademyArt.TeacherSpot+new Vector3(-.62f,.55f,-.72f),AcademyArt.TeacherSpot+new Vector3(0,.10f,-.15f));await Shot("drawing-08-lesson-demo");}
                }
                if(DrawingClassPhase=="Try" && DrawingClassCounts.Attempts==1 && DrawingClassSheets.TryGetValue(b.Id,out var ps))
                {
                    if(pupilInk.Count%60==30)headDeep=Math.Max(headDeep,HeadInPaper(world.GetNode<Node3D>($"AcademyClass/Pupils/Pupil_{b.Id}/Art"),ps));
                    pupilInk.Add(ps.Canvas.Inked);attemptLevel=DrawingClassLevels.GetValueOrDefault(b.Id);
                    var art=world.GetNodeOrNull<Node3D>($"AcademyClass/Pupils/Pupil_{b.Id}/Art");
                    if(art!=null && DrawingClassTime<ps.Composition.Seconds && ps.Composition.PenAt(DrawingClassTime).Down)pupilPaws.Add(Sample(art,ps));
                    if(!lessonShot && pupilInk.Count==420)
                    {
                        lessonShot=true;var seat=ps.GlobalPosition;
                        View(seat+new Vector3(.62f,.38f,.50f),seat+new Vector3(0,.06f,-.10f));await Shot("drawing-09-lesson-pupil");
                    }
                }
            }
            var (demos,attempts,reactions)=DrawingClassCounts;
            report["lesson"]=new{classPhases=classPhases.Take(12),demos,attempts,reactions,attemptLevel,teacherFinal=teacherInk.LastOrDefault(),pupilFinal=pupilInk.LastOrDefault()};
            Check(demos>=1 && attempts>=1 && reactions>=1 && classPhases.Contains("Demo") && classPhases.Contains("Try") && classPhases.Contains("React"),
                $"the teacher shows a drawing, the pupils try their own, then look at it (demos {demos}, tries {attempts})");
            Info($"class ink: teacher {teacherInk.Count} samples, first {teacherInk.FirstOrDefault():0.000} third {(teacherInk.Count>0 ? teacherInk[teacherInk.Count/3] : 0):0.000} last {teacherInk.LastOrDefault():0.000}; pupil {pupilInk.Count}, quarter {(pupilInk.Count>0 ? pupilInk[pupilInk.Count/4] : 0):0.000} last {pupilInk.LastOrDefault():0.000}");
            Check(teacherInk.Count>40 && teacherInk[teacherInk.Count/3]<teacherInk[^1]*.8f && pupilInk.Count>40 && pupilInk[pupilInk.Count/4]<pupilInk[^1],"the lines appear gradually on the teacher's and the pupil's paper");
            Check(attemptLevel>=2 && attemptLevel<=3,$"the pupil draws at its own level, a little better as the lesson goes on (attempt level {attemptLevel})");
            Check(headDeep<=.005f && teacherDeep<=.005f,$"no face goes into the paper (pupil {headDeep*100:0.0} cm, teacher {teacherDeep*100:0.0} cm)");
            CheckPaws("the teacher",teacherPaws.Select(p=>(p.Item1,p.Item2,p.Item3,p.Item4,p.Item5,p.Item6)).ToList(),Mathf.Max(.4f,world.GetNode<Node3D>("AcademyClass/Teacher/TeacherArt").GlobalBasis.Scale.Y));
            CheckPaws($"pupil {B.Name} at the desk",pupilPaws.Select(p=>(p.Item1,p.Item2,p.Item3,p.Item4,p.Item5,p.Item6)).ToList(),Mathf.Max(.4f,world.GetNode<Node3D>($"AcademyClass/Pupils/Pupil_{b.Id}/Art").GlobalBasis.Scale.Y));
            Check(TamagochiAcademy.Level(B,TamagochiLessonCatalog.Drawing)==levelBefore && B.Drawings.Count==0,"drawing in class never changes the skill, and class tries are not kept in the album");
            pet.Academy.ActiveSeconds+=AcademyConfig.Default.ScheduleSeconds;
            Check(TamagochiAcademy.Enrollment(pet,b.Id)!.LessonId==TamagochiLessonCatalog.Drawing,"a schedule change does not alter the started lesson");
            for(int i=0;i<1300;i++)AdvanceAcademyFrame(.5f);
            Check(TamagochiAcademy.Level(B,TamagochiLessonCatalog.Drawing)==3 && TamagochiAcademy.Enrollment(pet,b.Id)?.Status==AcademyStudentStatus.Completed,"the finished lesson gives exactly +1 level (2 → 3)");
            Save();var reload=SaveStore.Load(savePath,out _);
            Check(TamagochiAcademy.Level(reload.GardenEggs.Single(e=>e.Id==b.Id).Tamagochi!,TamagochiLessonCatalog.Drawing)==3,"the level is saved");
            for(int i=0;i<200;i++)AdvanceAcademyFrame(.5f);
            Check(TamagochiAcademy.Level(B,TamagochiLessonCatalog.Drawing)==3,"no second grant after more school time");
            StopDrawingClass();
            Check(Sheets()==0,"the class sheets are put away when the lesson is over");
            var fluteNow=new AcademyConfig(600,1800,4,new[]{TamagochiLessonCatalog.Flute});var drawingNow=new AcademyConfig(600,1800,4,new[]{TamagochiLessonCatalog.Drawing});
            Check(TamagochiAcademy.EnrollProblem(pet,a.Id,drawingNow) is {} capped && capped.Contains("5") && TamagochiAcademy.EnrollProblem(pet,a.Id,fluteNow)==null,
                "a Tamagochi at drawing level 5 is refused with a notice; other lessons stay open");

            }
            report["paws"]=pawSamples;
            Check(pawFailures.Count==0,"paws: "+(pawFailures.Count==0 ? "every drawing body holds the crayon and rests on the sheet" : string.Join("; ",pawFailures)));
            report["checks"]=checks;
            File.WriteAllText(Path.Combine(directory,"drawing-check.json"),JsonSerializer.Serialize(new{passed=true,checks,log,report},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"DRAWING_CHECK_OK checks={checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("DRAWING_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
    private static string PictureHash(TamagochiDrawingRecord r)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(DrawingCanvas.Render(TamagochiDrawingComposer.Compose(r),96,72).Pixels))[..16];
}

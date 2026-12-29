using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// G.5: who is drawing right now (the garden's easels, in a way). Drawers register for the length of
// their drawing; watchers, the audience count and the editor read it. Presentation registry only.
internal static class TamagochiDrawingStage
{
    internal sealed record Drawer(CharacterBody3D Body,Node3D Art,string Id,int Drawing,int Level,DrawingSheet Sheet)
    {
        internal int Watchers;
        internal bool Finished;
        // For the editor: what is being drawn and how far along (0..1) it is.
        internal string Title="";
        internal string Theme="";
        internal string Area="";
        internal string Phase="";
        internal float Progress;
    }
    private static readonly List<Drawer> drawers=new();
    private static int drawings;
    // At most this many Tamagochi draw at once in one area; at most this many come over to watch one drawer.
    internal const int MaximumDrawers=3, MaximumWatchers=2;
    internal static int Next()=>++drawings;
    private static bool Live(Drawer d)=>GodotObject.IsInstanceValid(d.Body) && d.Body.IsInsideTree() && GodotObject.IsInstanceValid(d.Art) && GodotObject.IsInstanceValid(d.Sheet) && d.Sheet.IsInsideTree();
    private static void Clean(){drawers.RemoveAll(d=>!Live(d));Publish();}
    private static void Publish()=>TamagochiCreativeSkills.SetPerformers(TamagochiCreativeSkills.Drawing,drawers.Select(d=>d.Id));
    internal static IReadOnlyList<Drawer> Active{get{Clean();return drawers.ToArray();}}
    internal static int ActiveIn(World3D? world){Clean();return drawers.Count(d=>d.Body.GetWorld3D()==world);}
    internal static Drawer Begin(Drawer drawer){Clean();drawers.RemoveAll(d=>d.Body==drawer.Body);drawers.Add(drawer);Publish();return drawer;}
    internal static void End(CharacterBody3D body){drawers.RemoveAll(d=>d.Body==body || !Live(d));Publish();}
    internal static Drawer? Of(CharacterBody3D body)=>Active.FirstOrDefault(d=>d.Body==body);
    internal static Drawer? OfId(string id)=>Active.FirstOrDefault(d=>d.Id==id);
    // Every sheet somebody is working on (diagnostics and checks: none may stay after a drawing ends).
    // Drawings that lie on the ground for their time belong to TamagochiGroundDrawings.
    // (A second sheet in the same parent gets an engine name such as "@Node3D@n": match the type, not the name.)
    internal static int SheetsIn(Node root)=>root.FindChildren("*","",true,false).Count(n=>n is DrawingSheet {Lying:false} && !n.IsQueuedForDeletion());
}

// G.5: a Tamagochi draws on its own: a branch of TamagochiLeisure next to singing and observation, one lifecycle
// action "Drawing" of the Leisure category. The coordinator chose Leisure; in a free leisure moment the
// shared creative policy decides whether this Tamagochi feels like drawing (TamagochiCreativePolicy). It then
// picks a flat, dry spot with room for a sheet (reserved through the shared reservations), walks there
// with the shared navigation, sits down, smooths the ground and takes a crayon, draws one whole picture
// straight on the ground
// (TamagochiDrawingComposer: the idea from its own preferences and memories, the quality from its level),
// looks at it, reacts and keeps it in its album. No new thought per line, colour or detail. A pick-up,
// sleep, a critical need, a zone change, a higher-priority action, an examination, a level set to 0 or a
// lost surface ends it at once: the pose, the crayon and the reservation are released, an unfinished
// drawing fades from the ground and never reaches the album. A finished one stays on the ground for a while
// (TamagochiGroundDrawings) as well as in the album. A Tamagochi without the skill never draws a random number here.
internal sealed class TamagochiDrawing
{
    // The garden supplies what only it knows: the Tamagochi an author knows (with the owner's relationships),
    // the author's own colour and the garden's clock. Unset (tests), drawings still work without them.
    internal static Func<string,IReadOnlyList<DrawingPeer>>? PeersOf;
    internal static Func<string,string>? TintOf;
    internal static Func<string,PetLook?>? LookOf;
    // Whose look the gardener has now (PersonLooks).
    internal static string Gardener=PersonLooks.Boy;
    internal static Func<double>? GardenClock;
    internal static Action<PetState,TamagochiDrawingRecord,bool>? Finished;

    private TamagochiIndividualAction? individual;
    private TamagochiAction? action;
    private CharacterBody3D? body;
    private Node3D? art;
    private PetState? state;
    private string id="";
    private string area="";
    private Random random=new(5519);
    private bool bound;
    private double now,readyAt,lastCompletedAt=double.NegativeInfinity;
    private readonly TamagochiWander route=new();
    private TamagochiDrawingStage.Drawer? drawer;
    private DrawingSheet? sheet;
    private TamagochiDrawingRecord? record;
    private Vector3 spot,facing;
    private float phaseTime,drawTime,gait,verify,stuck;
    private float lean=.42f;
    private int drawings;
    private readonly object poseOwner=new();
    internal void BindLifecycle(TamagochiIndividualAction binding)=>individual=binding;
    internal void Bind(string stableId,string areaId,double seconds)
    {
        if(!bound)
        {
            int seed=5519;foreach(char c in stableId)seed=unchecked(seed*31+c);random=new(seed);bound=true;id=stableId;
            readyAt=seconds+30+random.NextDouble()*40; // not straight after loading
        }
        if(seconds<now)readyAt=Math.Min(readyAt,seconds+30);
        now=seconds;area=areaId;
        route.GardenLandmarks=LeisureAreas.Landmarks(areaId);route.ContextOverride=LeisureAreas.Context(areaId);
    }
    internal bool Active=>Phase!="Inactive";
    private bool stepped;
    private float unstepped;
    internal const float UnsteppedLimit=.6f;
    internal void BeginFrame(float dt,PetState? tamagochi=null)
    {
        unstepped=stepped || !Active ? 0 : unstepped+dt;
        stepped=false;
        // Asleep or in the player's arms: the frame never reaches the leisure step, so it ends here at once.
        if(Active && tamagochi!=null && (tamagochi.RestCycle.IsSleeping() || tamagochi.Carry.Held)){Cancel(tamagochi.Carry.Held ? "Picked up by player" : "Fell asleep",TamagochiActionOutcome.Interrupted);return;}
        if(Active && unstepped>UnsteppedLimit)Cancel("Another action took the body",TamagochiActionOutcome.Interrupted);
    }
    internal string Phase { get; private set; }="Inactive";
    internal int Completed { get; private set; }
    internal int Cancelled { get; private set; }
    internal int Started { get; private set; }
    internal int Considered { get; private set; }
    internal int Wished { get; private set; }
    internal string LastReason { get; private set; }="None";
    internal string LastAdmission { get; private set; }="Not evaluated";
    internal CreativeDesire? LastDesire { get; private set; }
    internal DrawingIdea? LastIdea { get; private set; }
    internal TamagochiDrawingRecord? Current=>record;
    internal TamagochiDrawingRecord? LastFinished { get; private set; }
    internal DrawingSheet? Sheet=>sheet;
    internal Vector3 Spot=>spot;
    internal float DrawTime=>drawTime;
    internal int Level=>record?.Level ?? 0;
    internal double ReadyIn=>Math.Max(0,readyAt-now);
    internal ResourceReservation? Reservation { get; private set; }
    internal ActivityInterruptibility Interruptibility=>Phase is "Draw" or "Look" ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional;
    private static bool Valid(Node? node)=>node!=null && GodotObject.IsInstanceValid(node) && node.IsInsideTree();
    private static float Flat(Vector3 v)=>new Vector2(v.X,v.Z).Length();

    internal int Targets(PetState tamagochi)=>TamagochiCreativeSkills.Level(tamagochi,TamagochiCreativeSkills.Drawing)>0 && now>=readyAt ? 1 : 0;

    // ---- Where to draw ------------------------------------------------------------------------
    // A spot is good for drawing when the Tamagochi and its sheet both sit on ordinary dry ground, level
    // (no slope or step between them), away from water, other Tamagochi and other drawers, and the spot can
    // be reached on foot. The sheet lies in front of the Tamagochi, sized for its arms.
    private static float BodyScale(Node3D visual)=>Mathf.Max(.4f,visual.GlobalBasis.Scale.Y);
    // Sized for a Tamagochi's short arms and set a little toward the drawing paw (PaddleR, on the body's
    // +X side: Vector3.Up.Cross(facing)); the seated body leans over the rest (ImportedTamagochi.DrawPose).
    internal static (float Width,float Forward,float Side) GroundLayout(Node3D visual)
    {
        float s=BodyScale(visual);
        return (.30f*s,.250f*s,.03f*s);
    }
    // The sheet of paper on a school desk (unchanged since G.5).
    internal static (float Width,float Forward,float Side) Layout(Node3D visual)
    {
        float s=BodyScale(visual);
        return (.16f*s,.19f*s,.03f*s);
    }
    // On the ground the picture is larger than a sheet was: the seated body shifts further after the crayon.
    internal const float GroundFollow=.155f;
    private static Vector3 PawSide(Vector3 forward)=>Vector3.Up.Cross(forward).Normalized();
    private bool Suitable(CharacterBody3D actor,Vector3 at,Vector3 forward,Node3D visual,out Vector3 floor)
    {
        floor=at;
        var context=LeisureAreas.Context(area);
        if(!LeisureAreas.OnGround(area,at))return false;
        var (width,ahead,sideways)=GroundLayout(visual);
        var right=forward.Cross(Vector3.Up).Normalized();
        var centre=at+forward*ahead+PawSide(forward)*sideways;
        var probes=new[]{at,centre,centre+forward*width*.4f+right*width*.55f,centre+forward*width*.4f-right*width*.55f,centre-forward*width*.4f};
        float? y0=null;
        foreach(var p in probes)
        {
            if(!LeisureAreas.Coastal(area) && GardenArt.IsPondWater(p+Vector3.Up*.1f))return false;
            var probe=TamagochiGroundNavigation.CheckPoint(actor,p,context,actor.Position.Y,.35f,p==at);
            if(!probe.Ok)return false;
            if(y0==null){y0=probe.Floor.Y;floor=probe.Floor;}
            else if(Mathf.Abs(probe.Floor.Y-y0.Value)>.045f)return false; // a slope or a step under the sheet
        }
        foreach(var node in actor.GetTree().GetNodesInGroup("GardenTamagochi"))
            if(node is CharacterBody3D other && other!=actor && other.Visible && other.IsInsideTree() && other.GetWorld3D()==actor.GetWorld3D() && Flat(other.Position-(at+forward*ahead*.5f))<.75f)return false;
        foreach(var d in TamagochiDrawingStage.Active)
            if(d.Body!=actor && Flat(d.Sheet.GlobalPosition-at)<1.6f)return false;
        if(!TamagochiGroundDrawings.Free(actor.GetWorld3D(),centre))return false; // never over a drawing that still lies there
        if(!TamagochiDanceStage.Clear(actor.GetWorld3D(),centre,.75f))return false; // nor on somebody's dance floor (G.6)
        return true;
    }
    private static ResourceRequest SpotRequest(TamagochiReservations registry,string areaId,Vector3 at,Node actor)=>new(
        registry.Key(areaId,"DrawingSpot",$"{Mathf.RoundToInt(at.X*4)}:{Mathf.RoundToInt(at.Z*4)}"),at,
        Valid:()=>GodotObject.IsInstanceValid(actor) && actor.IsInsideTree() && !actor.IsQueuedForDeletion(),
        Conflicts:other=>other.Request.Key.Kind=="DrawingSpot" && other.Request.Data is Vector3 p && Flat(p-at)<1.6f);
    private (Vector3 At,Vector3 Forward)? FindSpot(CharacterBody3D actor,Node3D visual)
    {
        var registry=TamagochiPerchChoice.Registry(actor);
        var own=actor.GlobalBasis.Z;own.Y=0;own=own.LengthSquared()>.01f ? own.Normalized() : Vector3.Forward;
        var candidates=new List<(Vector3,Vector3)>{(actor.Position,own)};
        float start=(float)(random.NextDouble()*Mathf.Tau);
        foreach(float radius in new[]{1.3f,2.4f})
            for(int i=0;i<8;i++)
            {
                float a=start+Mathf.Tau*i/8;var dir=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                candidates.Add((actor.Position+dir*radius,dir));
            }
        foreach(var (at,forward) in candidates)
        {
            if(!Suitable(actor,at,forward,visual,out var floor))continue;
            if(!registry.IsAvailable(SpotRequest(registry,area,floor,actor)))continue;
            if(Flat(floor-actor.Position)>.2f && TamagochiGroundNavigation.CheckSegment(actor,actor.Position,floor,LeisureAreas.Context(area))!=GroundRejection.None &&
               TamagochiGroundNavigation.FindDetour(actor,actor.Position,floor,LeisureAreas.Context(area))==null)continue;
            return (floor,forward);
        }
        return null;
    }

    // ---- Admission ------------------------------------------------------------------------------
    // Everyone drawing here, also those still walking to their spot (each holds its spot's reservation).
    private static int Drawers(CharacterBody3D actor)=>Math.Max(TamagochiDrawingStage.ActiveIn(actor.GetWorld3D()),
        TamagochiPerchChoice.Registry(actor).Entries.Count(e=>e.Request.Key.Kind=="DrawingSpot"));
    internal CreativeDesire Desire(CharacterBody3D actor,PetState tamagochi,TamagochiMotion motion)=>
        TamagochiCreativePolicy.Evaluate(tamagochi,id,TamagochiCreativeSkills.Drawing,new CreativeContext(now,readyAt,
            TamagochiSongStage.Audience(actor,TamagochiCreativeSkills.AudienceRadius),!motion.IsSwimmingAt(actor) && !motion.Airborne && LeisureAreas.OnGround(area,actor.Position),
            now-lastCompletedAt<2*TamagochiCreativeSkills.Drawing.CooldownSeconds));

    internal bool MaybeBegin(CharacterBody3D actor,Node3D visual,PetState tamagochi,TamagochiMotion motion)
    {
        if(Active || TamagochiCreativeSkills.Level(tamagochi,TamagochiCreativeSkills.Drawing)<=0){LastAdmission="Drawing not learned";return false;}
        if(now<readyAt){LastAdmission="Re-use period";return false;}
        if(Drawers(actor)>=TamagochiDrawingStage.MaximumDrawers){LastAdmission="Enough drawers nearby";return false;}
        var desire=Desire(actor,tamagochi,motion);LastDesire=desire;Considered++;
        if(!desire.Wants){LastAdmission=desire.Reason;return false;}
        Wished++;
        if(!TamagochiDecisionEngine.PassesProbability(random.NextDouble(),desire.Probability)){LastAdmission="Chose something else";readyAt=now+10;return false;}
        return TryBegin(actor,visual,tamagochi,desire,motion);
    }

    internal bool TryBegin(CharacterBody3D actor,Node3D visual,PetState tamagochi,CreativeDesire? desire,TamagochiMotion motion,string? theme=null)
    {
        int level=TamagochiCreativeSkills.Level(tamagochi,TamagochiCreativeSkills.Drawing);
        if(Active || level<=0){LastAdmission=Active ? "Already drawing" : "Drawing not learned";return false;}
        if(motion.IsSwimmingAt(actor) || motion.Airborne || motion.LeavingPond || !LeisureAreas.OnGround(area,actor.Position)){LastAdmission="No suitable place";return false;}
        if(tamagochi.Health?.ShowingSymptom!=null){LastAdmission="Showing a symptom";return false;}
        if(tamagochi.Carry.Held){LastAdmission="Held";return false;}
        if(Drawers(actor)>=TamagochiDrawingStage.MaximumDrawers){LastAdmission="Enough drawers nearby";return false;}
        var found=FindSpot(actor,visual);
        if(found==null){LastAdmission="No suitable place";readyAt=Math.Max(readyAt,now+20);return false;}
        // The idea: from its own preferences and memories (one weighted draw, never certain).
        var context=new DrawingIdeaContext(tamagochi,id,area,PeersOf?.Invoke(id) ?? Array.Empty<DrawingPeer>(),TintOf?.Invoke(id) ?? "",LookOf,Gardener);
        var idea=TamagochiDrawingIdeas.Choose(context,level,random.NextDouble());
        if(theme!=null)idea=new(idea.Options.FirstOrDefault(o=>o.Theme==theme) ?? new DrawingIdeaOption(theme,"","","",1,"Asked"),idea.Options);
        var option=new TamagochiOption("Drawing",idea.Choice.Theme,TamagochiFeasibility.Routine,"Knows how to draw (level "+level+")",0,
            NeedSatisfaction:tamagochi.Needs.Evaluate().Priorities.First(n=>n.Need==TamagochiNeed.Boredom).Weight);
        var decision=new TamagochiDecision(option,desire?.Reason ?? "Feels like drawing");
        if(individual!=null)
        {
            action=individual.Plan(nameof(TamagochiDrawing),"Drawing",TamagochiDrawingThemes.Title(new TamagochiDrawingRecord{Theme=idea.Choice.Theme,Subject=idea.Choice.Subject,SubjectName=idea.Choice.SubjectName}),
                TamagochiActivity.Leisure,ActivityInterruptibility.LongOptional,"Feels like drawing",(result,reason)=>Cancel(reason,result),decision,replaceWander:true);
            if(action==null){LastAdmission="Action slot unavailable";return false;}
            if(!individual.Confirm(action,TamagochiActionPhase.Approaching))
            {individual.End(action,TamagochiActionOutcome.StartFailed,"Drawing confirmation refused");action=null;LastAdmission="Confirmation refused";return false;}
            // The spot is reserved for the action and released by the action's own cleanup.
            Reservation=TamagochiPerchChoice.Registry(actor).AcquireForAction(SpotRequest(TamagochiPerchChoice.Registry(actor),area,found.Value.At,actor),individual.Lifecycle,action);
            if(Reservation==null){individual.End(action,TamagochiActionOutcome.StartFailed,"Drawing spot taken");action=null;LastAdmission="Spot taken";return false;}
            action.ExecutionPhase="Going to a quiet spot";
        }
        body=actor;art=visual;state=tamagochi;LastIdea=idea;
        spot=found.Value.At;facing=found.Value.Forward;
        int seed=unchecked((int)(random.NextDouble()*int.MaxValue)^(drawings*7919));
        record=TamagochiDrawingIdeas.Record(context,idea,level,GardenClock?.Invoke() ?? now,seed);
        drawings++;Started++;
        phaseTime=drawTime=gait=stuck=0;verify=.8f;
        Phase=Flat(spot-actor.Position)<.2f ? "Settle" : "Approach";LastAdmission="Accepted";LastReason="None";
        route.ClearRoute("new drawing spot");
        stepped=true;
        return true;
    }

    // ---- One frame --------------------------------------------------------------------------------
    internal bool Step(CharacterBody3D actor,Node3D visual,PetState tamagochi,TamagochiMotion motion,float dt)
    {
        if(!Active)return false;
        stepped=true;
        if(!ReferenceEquals(actor,body) || !Valid(actor) || !GodotObject.IsInstanceValid(visual)){Cancel("Body changed",TamagochiActionOutcome.Interrupted);return false;}
        art=visual;state=tamagochi;
        if(TamagochiCreativeSkills.Level(tamagochi,TamagochiCreativeSkills.Drawing)<=0){Cancel("Drawing level set to 0",TamagochiActionOutcome.Cancelled);return false;}
        if(tamagochi.RestCycle.IsSleeping() || TamagochiDecisionEngine.CriticalNeed(tamagochi) || tamagochi.Energy<=TamagochiCreativeSkills.Drawing.MinimumEnergy-8 ||
           motion.Airborne || motion.IsSwimmingAt(actor) || tamagochi.Carry.Held)
        {Cancel("Urgent physical state",TamagochiActionOutcome.Interrupted);return false;}
        if(tamagochi.Health?.ShowingSymptom!=null && Phase!="Approach"){Cancel("Showing a symptom",TamagochiActionOutcome.Interrupted);return false;}
        phaseTime+=dt;
        verify-=dt;
        if(verify<=0 && sheet!=null)
        {
            verify=.8f;
            // The surface must still be there: the sheet's ground, still level and dry.
            if(!Valid(sheet) || !StillFlat(actor))
            {Cancel("The drawing surface is gone",TamagochiActionOutcome.ExecutionFailed);return false;}
        }
        switch(Phase)
        {
            case "Approach":
            {
                var aim=route.Next(actor,spot);var toward=aim-actor.Position;toward.Y=0;toward=TamagochiMotion.AvoidNeighbors(actor,route.Steer(actor,toward,dt));
                bool moved=motion.Step(actor,toward,tamagochi,false,false,dt,false,out _);gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
                ImportedTamagochi.MovePose(visual,gait,moved,false,false,false,false,false);
                stuck=motion.GroundSpeed<.05f ? stuck+dt : 0;
                if(route.Track(actor,aim,true,dt,TamagochiWalkingPace.Evaluate(tamagochi.Run,tamagochi.RunAbility,false))==WanderStatus.Failed || stuck>3 || phaseTime>14)
                {Cancel("Could not reach the drawing spot",TamagochiActionOutcome.ExecutionFailed);return false;}
                if(Flat(spot-actor.Position)<.18f){Phase="Settle";phaseTime=0;route.ClearRoute("arrived");}
                return true;
            }
            case "Settle":
            {
                // Turn to face the open ground and sit down.
                motion.Step(actor,Vector3.Zero,tamagochi,false,false,dt,false,out _);
                float yaw=Mathf.Atan2(facing.X,facing.Z);
                actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,yaw,1-Mathf.Exp(-7*dt)),0);
                float k=Mathf.Clamp(phaseTime/.6f,0,1);
                ImportedTamagochi.DrawPose(visual,poseOwner,new(Rest(visual),Rest(visual),actor.Position+facing*.4f,lean*k,k,record!.Level,phaseTime,false,GroundFollow));
                if(phaseTime>=.6f && Mathf.Abs(Mathf.AngleDifference(actor.Rotation.Y,yaw))<.08f)
                {
                    actor.Rotation=new(0,yaw,0);
                    Phase="Prepare";phaseTime=0;
                    individual?.Progress(action,TamagochiActionPhase.Executing,"Smoothing the ground",ActivityInterruptibility.LongOptional);
                }
                else if(phaseTime>2.5f){Cancel("Could not settle",TamagochiActionOutcome.ExecutionFailed);return false;}
                return true;
            }
            case "Prepare":
            {
                motion.Step(actor,Vector3.Zero,tamagochi,false,false,dt,false,out _);
                if(sheet==null)
                {
                    var (width,ahead,sideways)=GroundLayout(visual);
                    var composition=TamagochiDrawingComposer.Compose(record!);
                    sheet=new DrawingSheet(composition,width,384,ground:true);
                    var root=actor.GetParent<Node3D>();
                    root.AddChild(sheet);
                    var centre=actor.Position+facing*ahead+PawSide(facing)*sideways;centre.Y=spot.Y;
                    sheet.GlobalTransform=new Transform3D(Basis.LookingAt(-facing,Vector3.Up),centre);
                    sheet.LayOnGround();
                    drawer=TamagochiDrawingStage.Begin(new(actor,visual,id,TamagochiDrawingStage.Next(),record!.Level,sheet){Title=record.Title,Theme=record.Theme,Area=area,Phase="Prepare"});
                }
                float k=Mathf.Clamp(phaseTime/1f,0,1);
                // The paws smooth the ground, then the right paw takes the crayon.
                var middle=sheet.World(new(.5f,.65f))+Vector3.Up*.02f;
                bool posed=ImportedTamagochi.DrawPose(visual,poseOwner,new(middle.Lerp(Grip(new(.5f,.5f),.6f),k),Rest(visual),middle,lean,1,record!.Level,phaseTime,false,GroundFollow));
                // The crayon is only shown in a paw that really holds it (never stretched to a paw elsewhere).
                if(!posed)sheet.HideCrayon();
                else if(k>.6f)sheet.PlaceCrayon(Tip(new(.5f,.5f),1),ImportedTamagochi.PawTip(visual) ?? Grip(new(.5f,.5f),1),sheet.Composition.Acted.Strokes.FirstOrDefault()?.Color ?? DrawingCanvas.Paper,true);
                if(phaseTime>=1.1f)
                {
                    Phase="Draw";phaseTime=0;drawTime=0;
                    individual?.Progress(action,TamagochiActionPhase.Executing,"Drawing "+record.Title+" (level "+record.Level+")",ActivityInterruptibility.ShortSafe);
                }
                return true;
            }
            case "Draw":
            {
                motion.Step(actor,Vector3.Zero,tamagochi,false,false,dt,false,out _);
                drawTime+=dt;
                var c=sheet!.Composition;
                sheet.Advance(drawTime);
                if(drawer!=null){drawer.Phase="Draw";drawer.Progress=Math.Clamp(drawTime/Math.Max(.01f,c.Seconds),0,1);}
                var hand=c.Acted;var pen=hand.PenAt(drawTime);
                var color=pen.Stroke>=0 && pen.Stroke<hand.Strokes.Count ? hand.Strokes[pen.Stroke].Color : DrawingCanvas.Paper;
                var tip=Tip(pen.At,pen.Lift);var grip=Grip(pen.At,pen.Lift);
                bool posed=ImportedTamagochi.DrawPose(visual,poseOwner,new(grip,Rest(visual),tip,lean+.05f*Mathf.Sin(drawTime*.7f),1,record!.Level,drawTime,pen.Down,GroundFollow));
                sheet.PlaceCrayon(tip,ImportedTamagochi.PawTip(visual) ?? grip,color,posed);
                Face(visual);
                if(drawTime>=c.Seconds)
                {
                    sheet.Complete();
                    if(drawer!=null){drawer.Phase="Look";drawer.Progress=1;}
                    Phase="Look";phaseTime=0;
                    individual?.Progress(action,TamagochiActionPhase.Evaluating,"Looking at the drawing",ActivityInterruptibility.ShortSafe);
                }
                return true;
            }
            case "Look":
            {
                // Sits back, crayon down, looks the picture over from side to side.
                motion.Step(actor,Vector3.Zero,tamagochi,false,false,dt,false,out _);
                sheet!.HideCrayon();
                var look=sheet.World(new(.5f+.3f*Mathf.Sin(phaseTime*1.6f),.45f));
                ImportedTamagochi.DrawPose(visual,poseOwner,new(Rest(visual,true),Rest(visual),look,lean*.45f,1,record!.Level,phaseTime,false,GroundFollow));
                if(phaseTime>=1.6f){Phase="React";phaseTime=0;}
                return true;
            }
            case "React":
            {
                motion.Step(actor,Vector3.Zero,tamagochi,false,false,dt,false,out _);
                var reaction=Reaction(tamagochi,record!,id);
                ImportedTamagochi.DrawPose(visual,poseOwner,new(Rest(visual,true),Rest(visual),sheet!.World(new(.5f,.5f)),lean*.3f,1-Mathf.Clamp(phaseTime/1.4f,0,1)*.5f,record.Level,phaseTime,false,GroundFollow));
                ImportedTamagochi.Express(visual,poseOwner,reaction.Face,.3f,reaction.Intensity);
                if(reaction.Proud)ImportedTamagochi.IdeaPose(visual,Mathf.Sin(Mathf.Clamp(phaseTime/1.2f,0,1)*Mathf.Pi)*.8f);
                if(phaseTime>=1.4f){Phase="Finish";phaseTime=0;}
                return true;
            }
            default:
            {
                // The drawing goes into the album and stays on the ground; the Tamagochi gets up.
                motion.Step(actor,Vector3.Zero,tamagochi,false,false,dt,false,out _);
                float k=Mathf.Clamp(phaseTime/.6f,0,1);
                ImportedTamagochi.DrawPose(visual,poseOwner,new(Rest(visual,true),Rest(visual),actor.Position+facing,lean*(1-k)*.3f,1-k,record!.Level,phaseTime,false,GroundFollow));
                if(phaseTime<.6f)return true;
                var done=record;
                bool kept=TamagochiAlbum.Add(tamagochi,done);
                var reaction=Reaction(tamagochi,done,id);
                tamagochi.Mood.React(reaction.Emotion,reaction.Mood,6,"drawing",15);
                Completed++;lastCompletedAt=now;LastFinished=done;
                readyAt=now+TamagochiCreativeSkills.Cooldown(TamagochiCreativeSkills.Drawing,id);
                if(drawer!=null)drawer.Finished=true;
                Finished?.Invoke(tamagochi,done,kept);
                End(TamagochiActionOutcome.Success,kept ? "Finished the drawing" : "Finished the drawing (album full)");LastReason=kept ? "Succeeded" : "Succeeded, album full";
                return false;
            }
        }
    }
    private bool StillFlat(CharacterBody3D actor)=>sheet!=null && TamagochiGroundNavigation.CheckPoint(actor,sheet.GlobalPosition,LeisureAreas.Context(area),actor.Position.Y,.35f,false).Ok;

    // The crayon's tip on the paper (lifted between strokes) and where the paw holds it: the crayon
    // leans back toward the Tamagochi, as a child holds it.
    private Vector3 Tip(DrawPoint at,float lift)=>sheet!.World(at)+Vector3.Up*(.002f+.022f*lift*sheet.SheetWidth*4);
    private Vector3 Grip(DrawPoint at,float lift)
    {
        var tip=Tip(at,lift);
        float length=sheet!.CrayonLength;
        return tip+Vector3.Up*length*.82f-facing*length*.5f;
    }
    // The free paw (PaddleL, on the side away from the drawing paw) rests on the near corner of the
    // sheet on its own side (paper x .88 lies on that side), or on the ground before there is a sheet.
    internal static readonly DrawPoint RestCorner=new(.86f,.86f);
    internal static readonly DrawPoint GroundRest=new(.76f,.97f);
    private Vector3 Rest(Node3D visual,bool lap=false)
    {
        if(sheet==null || lap)
        {
            var at=body!.Position+facing*GroundLayout(visual).Forward*.42f-PawSide(facing)*.05f*BodyScale(visual);
            return at+Vector3.Up*.03f*BodyScale(visual);
        }
        return sheet.World(GroundRest)+Vector3.Up*.012f;
    }
    // Concentration while drawing (a beginner's tongue-out focus, a master's calm smile).
    private void Face(Node3D visual)
    {
        var face=record!.Level<=2 ? TamagochiExpression.Focused : record.Level==3 ? (drawTime%6<3 ? TamagochiExpression.Focused : TamagochiExpression.Neutral) : TamagochiExpression.Happy;
        ImportedTamagochi.Express(visual,poseOwner,face,.3f,.4f+.1f*record.Level);
    }
    // How a Tamagochi takes its own finished drawing: by its character and mood and how the picture turned
    // out for it. A simple drawing can make it perfectly happy; a perfectionist may be a little let down.
    internal readonly record struct DrawingReaction(string Kind,TamagochiExpression Face,TamagochiEmotion Emotion,float Intensity,float Mood,bool Proud);
    internal static DrawingReaction Reaction(PetState tamagochi,TamagochiDrawingRecord drawing,string id)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(tamagochi.Personality);
        float valence=tamagochi.Mood.Snapshot.Valence;
        float own=TamagochiCreativeSkills.Individual(id+"/"+drawing.Id,"drawing-reaction");
        // Perceived result: carefree, naive Tamagochi love anything they made; skilful ones expect more.
        float expectation=.3f+.35f*Math.Max(0,t.Skillful)+.15f*Math.Max(0,t.Curious)-.3f*Math.Max(0,t.Carefree)-.2f*Math.Max(0,t.Naive);
        float result=drawing.Level/5f+.25f*(own-.5f);
        float joy=result-expectation+.25f*valence+.15f;
        if(joy>.45f)return new("proud",TamagochiExpression.Delighted,TamagochiEmotion.Happy,.9f,.22f,true);
        if(joy>.2f)return new("happy",TamagochiExpression.Happy,TamagochiEmotion.Happy,.75f,.16f,false);
        if(joy>.02f)return new("interested",TamagochiExpression.Curious,TamagochiEmotion.Curious,.6f,.08f,false);
        if(joy>-.18f)return new("neutral",TamagochiExpression.Neutral,TamagochiEmotion.Curious,.4f,.03f,false);
        return new("a little disappointed",TamagochiExpression.Sad,TamagochiEmotion.Sad,.35f,.06f,false);
    }

    internal void Cancel(string reason="Interrupted",TamagochiActionOutcome result=TamagochiActionOutcome.Cancelled)
    {
        if(!Active)return;
        Cancelled++;LastReason=reason;readyAt=Math.Max(readyAt,now+60);
        End(result,reason);
    }
    private void End(TamagochiActionOutcome result,string reason)
    {
        var visual=art;var actor=body;var picture=sheet;var drawn=record;
        Phase="Inactive";phaseTime=drawTime=0;record=null;sheet=null;drawer=null;
        route.ClearRoute("drawing ended");
        if(visual!=null && GodotObject.IsInstanceValid(visual))ImportedTamagochi.EndDrawPose(visual,poseOwner);
        if(actor!=null)TamagochiDrawingStage.End(actor);
        if(picture!=null && GodotObject.IsInstanceValid(picture))
        {
            // Finished: it stays for its time. Broken off: what there is fades. Its ground is gone: it goes too.
            if(drawn!=null && picture.IsInsideTree() && result!=TamagochiActionOutcome.ExecutionFailed)TamagochiGroundDrawings.Leave(picture,drawn,result==TamagochiActionOutcome.Success);
            else {picture.GetParent()?.RemoveChild(picture);picture.QueueFree();}
        }
        body=null;art=null;
        var ended=action;action=null;Reservation=null;
        individual?.End(ended,result,reason);
    }
    internal object Snapshot()=>new{active=Active,phase=Phase,level=Level,theme=record?.Theme,title=record?.Title,drawTime=MathF.Round(drawTime,2),
        seconds=sheet==null ? 0 : MathF.Round(sheet.Composition.Seconds,2),started=Started,completed=Completed,cancelled=Cancelled,lastReason=LastReason,
        lastAdmission=LastAdmission,readyIn=Math.Round(ReadyIn,1),probability=LastDesire?.Probability ?? 0,considered=Considered,wished=Wished};
}

// G.5: how a Tamagochi takes another Tamagochi drawing nearby (phase 8d of its own autonomy frame). Seen with the
// existing sight system: once per drawing it decides, by its own character, relationship, mood and what
// it is doing, to come over and watch for a while from beside the drawer (free time only; never more
// than two watchers per drawer, never on the paper), to glance over, or to carry on. When the picture
// is finished, a Tamagochi watching (or close by and free) may show how it likes it. No action is cancelled.
internal sealed class TamagochiDrawingWatcher
{
    internal const float SightRadius=6f;
    private float scan;
    private int reacted=-1,glancedAt=-1;
    private TamagochiDrawingStage.Drawer? watching;
    private Vector3 place;
    private float left,gait,glanceLeft,walked;
    private const float ApproachLimit=14;
    private readonly TamagochiWander route=new();
    private bool arrived,admired;
    private TamagochiAction? host;
    private string hostPhase="";
    private TamagochiDrawingStage.Drawer? glancing;
    // Finished drawings on the ground this Tamagochi has already looked at (each once; the last few are remembered).
    private readonly List<string> seenDrawings=new();
    private TamagochiGroundDrawings.Lying? looking;
    private float lookLeft;
    internal int LookedAtFinished { get; private set; }
    internal const float FinishedRadius=2.4f;
    private bool steppedThisFrame,steppedLastFrame;
    private readonly object glanceOwner=new();
    internal int Watched { get; private set; }
    internal int FreeDecisions { get; private set; }
    internal int Glanced { get; private set; }
    internal int Ignored { get; private set; }
    internal int Admired { get; private set; }
    internal string LastChoice { get; private set; }="None";
    // Diagnostics: how often each look at a drawer ended in what (one look every .6 s).
    internal readonly Dictionary<string,int> Looks=new();
    private void Note(string what)=>Looks[what]=Looks.GetValueOrDefault(what)+1;
    internal bool Watching=>watching!=null;
    internal Vector3? Place=>watching!=null ? place : null;

    internal void BeginFrame(Node3D? art)
    {
        steppedLastFrame=steppedThisFrame;steppedThisFrame=false;
        if(watching!=null && !steppedLastFrame)Stop(art,"interrupted");
    }

    internal bool Step(in TamagochiAutonomyContext c,ITamagochiFrameEnvironment env,float dt,bool bodyFree)
    {
        var self=c.Owner;
        if(watching!=null)
        {
            if(!bodyFree || !GodotObject.IsInstanceValid(watching.Body) || !GodotObject.IsInstanceValid(watching.Sheet) || !TamagochiDrawingStage.Active.Contains(watching) && !watching.Finished)
            {Stop(c.Visual,"drawing over");return false;}
            steppedThisFrame=true;
            if(!arrived)
            {
                // The walk over has its own time (the shared ground route); watching starts on arrival.
                walked+=dt;
                var toward=place-self.Position;toward.Y=0;
                if(toward.Length()<.18f){arrived=true;route.ClearRoute("beside the drawer");}
                else
                {
                    var aim=route.Next(self,place);var steer=aim-self.Position;steer.Y=0;
                    bool moved=c.Motion.Step(self,TamagochiMotion.AvoidNeighbors(self,route.Steer(self,steer,dt)),c.State,false,false,dt,false,out _);
                    gait+=dt*Mathf.Clamp(c.Motion.GroundSpeed*9,4,19);
                    ImportedTamagochi.MovePose(c.Visual,gait,moved,false,false,false,false,false);
                    if(route.Track(self,aim,true,dt,TamagochiWalkingPace.Evaluate(c.State.Run,c.State.RunAbility,false))==WanderStatus.Failed || walked>ApproachLimit)
                    {Stop(c.Visual,"could not come over");return false;}
                    return true;
                }
            }
            left-=dt;
            c.Motion.Step(self,Vector3.Zero,c.State,false,false,dt,false,out _);
            var look=watching.Sheet.GlobalPosition-self.Position;look.Y=0;
            if(look.LengthSquared()>.01f)self.Rotation=new(0,Mathf.LerpAngle(self.Rotation.Y,Mathf.Atan2(look.X,look.Z),1-Mathf.Exp(-3*dt)),0);
            ImportedTamagochi.MovePose(c.Visual,0,false,false,false,false,false,false);
            ImportedTamagochi.Attend(c.Visual,this,watching.Sheet.GlobalPosition,40,.3f);
            if(watching.Finished && !admired){admired=true;Admire(c);left=Math.Min(left,1.6f);}
            ImportedTamagochi.Express(c.Visual,this,admired ? TamagochiExpression.Happy : TamagochiExpression.Curious,.3f,.6f);
            if(left<=0){Stop(c.Visual,"watched");return false;}
            return true;
        }
        if(glancing!=null)
        {
            glanceLeft-=dt;
            if(glanceLeft<=0 || !GodotObject.IsInstanceValid(glancing.Body))glancing=null;
            else ImportedTamagochi.Attend(c.Visual,glanceOwner,glancing.Sheet.GlobalPosition,25,.3f);
        }
        if(looking!=null)
        {
            lookLeft-=dt;
            if(lookLeft<=0 || !GodotObject.IsInstanceValid(looking.Sheet))looking=null;
            else
            {
                ImportedTamagochi.Attend(c.Visual,glanceOwner,looking.Sheet.GlobalPosition,24,.3f);
                if(bodyFree)ImportedTamagochi.Express(c.Visual,glanceOwner,TamagochiExpression.Curious,.3f,.6f);
            }
        }
        scan-=dt;
        if(scan>0)return false;
        scan=.6f;
        // Passing a finished drawing on the ground: a look at it, once (only the eyes; nothing it does is stopped).
        if(looking==null && glancing==null && !c.State.RestCycle.IsSleeping() && TamagochiGroundDrawings.Before(self,FinishedRadius,seenDrawings) is {} lying)
        {
            seenDrawings.Add(lying.Id);if(seenDrawings.Count>12)seenDrawings.RemoveAt(0);
            looking=lying;lookLeft=1.8f+1.8f*TamagochiCreativeSkills.Individual(c.Id+"/"+lying.Id,"look/length");LookedAtFinished++;
        }
        if(c.State.RestCycle.IsSleeping() || TamagochiDrawingStage.Of(self)!=null)return false;
        var drawer=TamagochiDrawingStage.Active.Where(d=>d.Body!=self && d.Body.GetWorld3D()==self.GetWorld3D() && d.Body.Position.DistanceTo(self.Position)<=SightRadius)
            .OrderBy(d=>d.Body.Position.DistanceSquaredTo(self.Position)).FirstOrDefault();
        if(drawer==null || drawer.Drawing==reacted)return false;
        if(!TamagochiPerception.SeesPeer(self,drawer.Body)){Note("not seen");return false;}
        bool free=bodyFree && env.SymptomAllowed && drawer.Watchers<TamagochiDrawingStage.MaximumWatchers;
        float affection=Affection?.Invoke(c.Id,drawer.Id) ?? 0;
        // Busy with something else: at most a glance (once); whether to come over is decided once it is
        // free again, while the drawing is still going on. One such decision per drawing.
        if(!free && glancedAt!=drawer.Drawing)
        {
            glancedAt=drawer.Drawing;
            var busyChoice=Choose(c.State,c.Id,drawer,false,affection);LastChoice=busyChoice;
            if(busyChoice=="glance"){Glanced++;glancing=drawer;glanceLeft=1.2f+1.2f*TamagochiCreativeSkills.Individual(c.Id+"/"+drawer.Drawing,"glance/length");}
            else Ignored++;
            return false;
        }
        if(!free){Note(!bodyFree ? "body busy" : drawer.Watchers>=TamagochiDrawingStage.MaximumWatchers ? "enough watchers" : "in an action");return false;}
        reacted=drawer.Drawing;FreeDecisions++;
        var choice=Choose(c.State,c.Id,drawer,true,affection);
        Note("free: "+choice);
        if(choice=="watch")
        {
            if(WatchPlace(self,drawer) is {} spotAt)place=spotAt;
            else {choice="glance";Note("no place");}
        }
        if(choice=="glance" && glancedAt==drawer.Drawing){LastChoice="glance";return false;} // already looked once
        LastChoice=choice;
        switch(choice)
        {
            case "watch":
                Watched++;watching=drawer;drawer.Watchers++;arrived=false;admired=false;walked=0;
                route.GardenLandmarks=LeisureAreas.Landmarks(drawer.Area);route.ContextOverride=LeisureAreas.Context(drawer.Area);route.ClearRoute("to a drawer");
                left=6f+5f*TamagochiCreativeSkills.Individual(c.Id+"/"+drawer.Drawing,"watch/length");
                host=env.SymptomHost;
                if(host!=null){hostPhase=host.ExecutionPhase;host.ExecutionPhase="Watching a drawing";host.Navigation="Paused";}
                c.State.Mood.React(TamagochiEmotion.Curious,.08f,6,"saw-drawing",12);
                steppedThisFrame=true;
                return true;
            case "glance":
                Glanced++;glancing=drawer;glanceLeft=1.2f+1.2f*TamagochiCreativeSkills.Individual(c.Id+"/"+drawer.Drawing,"glance/length");
                return false;
            default:
                Ignored++;return false;
        }
    }
    // The owner's relationships (watcher → drawer, -100..100); unset: neutral.
    internal static Func<string,string,float>? Affection;

    // Beside and a little behind the drawer, never on the paper or in its way, on free level ground.
    private static Vector3? WatchPlace(CharacterBody3D self,TamagochiDrawingStage.Drawer d)
    {
        var forward=d.Sheet.GlobalPosition-d.Body.Position;forward.Y=0;if(forward.LengthSquared()<1e-4f)return null;forward=forward.Normalized();
        var side=forward.Cross(Vector3.Up);
        // The nearer side first; beside the drawer, then a little further back or further out.
        float near=(self.Position-d.Body.Position).Dot(side)>=0 ? 1 : -1;
        foreach(var (across,back) in new[]{(1.05f,.25f),(.95f,.7f),(1.35f,0f),(1.3f,.6f)})
        foreach(float s in new[]{near,-near})
        {
            var at=d.Body.Position+side*s*across-forward*back;
            if(new Vector2(at.X-d.Sheet.GlobalPosition.X,at.Z-d.Sheet.GlobalPosition.Z).Length()<.7f)continue;
            if(self.Position.DistanceTo(at)>4)continue;
            var probe=TamagochiGroundNavigation.CheckPoint(self,at,LeisureAreas.Context(d.Area),self.Position.Y,.35f);
            if(!probe.Ok || !LeisureAreas.OnGround(d.Area,probe.Floor) || !LeisureAreas.Coastal(d.Area) && GardenArt.IsPondWater(at+Vector3.Up*.1f))continue;
            bool taken=false;
            foreach(var node in self.GetTree().GetNodesInGroup("GardenTamagochi"))
                if(node is CharacterBody3D other && other!=self && other.Visible && new Vector2(other.Position.X-at.X,other.Position.Z-at.Z).Length()<.55f)taken=true;
            if(!taken)return probe.Floor;
        }
        return null;
    }
    internal static string Choose(PetState state,string watcherId,TamagochiDrawingStage.Drawer drawer,bool free,float affection)
    {
        var mood=state.Mood.Snapshot;
        if(mood.DominantEmotion is TamagochiEmotion.Afraid or TamagochiEmotion.Frustrated or TamagochiEmotion.Sleepy && mood.EmotionIntensity>.4f)return "ignore";
        var t=TamagochiPersonalityActivityWeights.Normalize(state.Personality);
        float fond=Math.Clamp(affection/100f,-1,1);
        float watch=free ? Math.Max(0,.16f+.22f*t.Curious+.10f*t.Kindness-.12f*t.Solitude+.18f*fond+.08f*Math.Max(0,mood.Valence)) : 0;
        float glance=Math.Max(.05f,.38f+.15f*t.Curious-.08f*t.Solitude+.08f*fond);
        float ignore=Math.Max(.08f,.34f+.25f*t.Solitude-.10f*t.Curious-.15f*fond+(free ? 0 : .2f));
        float u=TamagochiCreativeSkills.Individual(watcherId+"/"+drawer.Id+"/"+drawer.Drawing,"drawing-watcher")*(watch+glance+ignore);
        return u<watch ? "watch" : u<watch+glance ? "glance" : "ignore";
    }
    private void Admire(in TamagochiAutonomyContext c)
    {
        Admired++;
        c.State.Mood.React(TamagochiEmotion.Happy,.08f,6,"liked-drawing",15);
        ImportedTamagochi.IdeaPose(c.Visual,.6f);
    }
    private void Stop(Node3D? art,string reason)
    {
        if(watching!=null)watching.Watchers=Math.Max(0,watching.Watchers-1);
        if(host is {Outcome:null} walk && walk.ExecutionPhase=="Watching a drawing")walk.ExecutionPhase=hostPhase;
        if(watching!=null)route.ClearRoute(reason);
        host=null;hostPhase="";watching=null;left=0;arrived=false;
        if(art!=null && GodotObject.IsInstanceValid(art)){ImportedTamagochi.ReleaseAttention(art,this);ImportedTamagochi.ClearExpression(art,this);}
    }
    internal void Cancel(Node3D? art){Stop(art,"cancelled");glancing=null;}
    internal object Snapshot()=>new{watching=Watching,watched=Watched,glanced=Glanced,ignored=Ignored,admired=Admired,lastChoice=LastChoice};
}

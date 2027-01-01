using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The short scenes of the game: the first arrival at a place, a Pet that hatches or opens its cocoon,
// the bamboo that parts, and the look round a course before the start.
public partial class GardenGame
{
    private Cinema cinema=null!;
    private bool? cinemaAsked;      // checks and pictures switch the scenes on themselves
    private float cinemaQuiet;      // no two scenes of a Pet right after each other
    private bool CinemaRuns=>cinemaAsked ?? !testMode;
    private bool ShowingScene=>titleOpen || cinema.Active;

    private void BuildCinema(){cinema=new Cinema { Name="Cinema" };AddChild(cinema);}
    private void AdvanceCinema(float dt)
    {
        cinemaQuiet=Math.Max(0,cinemaQuiet-dt);if(!cinema.Active)return;
        cinema.Advance(dt);if(!cinema.Active)UpdateUi();
    }
    private void PlayScene(IEnumerable<CinemaShot> shots,string title,string line,Action? after=null,bool goBack=true){cinema.Play(camera,shots,title,line,after,goBack);UpdateUi();}

    // ---- Arriving somewhere for the first time ----
    private static CinemaShot Take(float fx,float fy,float fz,float lx,float ly,float lz,float tx,float ty,float tz,float mx,float my,float mz,float seconds,float fov=52)=>new(new(fx,fy,fz),new(lx,ly,lz),new(tx,ty,tz),new(mx,my,mz),seconds,fov);
    internal static readonly Dictionary<string,(string Title,string Line,CinemaShot[] Shots)> Arrivals=new(StringComparer.Ordinal)
    {
        ["plaza"]=("Garden Plaza","Six gates, and a road behind every one of them.",new[]{Take(5.5f,2.7f,-7,-4,1.2f,3,1.5f,2.5f,-7.4f,-3,1.3f,4,3.4f,60),Take(-3.4f,1.5f,2.5f,6,1.6f,-4,-1,1.7f,-.5f,6,1.7f,-4,2.6f)}),
        ["stadium"]=("Star Stadium","Race, spar, and come home with a medal.",new[]{Take(7,5.5f,-8,0,1,2,3.5f,3.6f,-7,0,1.2f,3,3.2f),Take(-3,1.4f,-4.5f,0,1.5f,4,0,1.8f,-3,0,1.6f,5,2.6f)}),
        ["coastal-cove"]=("Coastal Cove","The tide leaves something new every day.",new[]{Take(-16,8.5f,-18,0,0,4,-10,5.4f,-14,2,0,6,3.4f),Take(-6,1.1f,2,4,.5f,14,0,1.3f,4,6,.5f,16,2.8f)}),
        [WorldCatalog.Academy]=("Tamagochi Academy","Songs, dances, drawings, and a doctor who listens.",new[]{Take(3.6f,2.6f,-7.4f,-1,1,3,1.4f,2.2f,-5,0,1,5,3.2f),Take(2.6f,1.7f,.6f,-1,.9f,5,.6f,1.6f,1.4f,-.6f,.95f,6,2.6f)}),
        [WorldCatalog.Isle]=("Marble Isle","Old stone, clear water, dolphins at dusk.",new[]{Take(-17,14,-21,0,0,1,-10,8,-19,0,1,1,3.6f),Take(4.6f,2.2f,-7.4f,0,2.1f,0,7.4f,2.4f,-3.4f,0,1.9f,1,2.8f,50)}),
        [WorldCatalog.Village]=("Tamagochi Village","Small footprints lead in under the old walls.",new[]{Take(4,15,31,0,0,-4,1.5f,7.5f,22,0,.5f,-8,3.8f),Take(-8.4f,1.5f,5.4f,-17,.7f,9,-9.8f,1.3f,7.0f,-18,.6f,9.6f,2.8f)}),
        [WorldCatalog.Meadow]=("Windfall Meadow","The wind decides what you find here.",new[]{Take(14,16,44,-10,4,-8,4,11,36,-14,5,-14,3.8f),Take(-6,2.2f,18,-3,1.5f,-6,0,1.9f,15,3,2,-16,2.8f)}),
        [WorldCatalog.Greenhouse]=("Forgotten Greenhouse","Somebody left in a hurry. The plants did not.",new[]{Take(3.4f,3.4f,14,0,1.4f,0,1.6f,2.4f,10,0,1.6f,-4,3.4f),Take(-3,1.2f,3,0,1.6f,-5,-1.4f,1.5f,1,.6f,1.8f,-7,2.6f)}),
        [WorldCatalog.Birches]=("Whisper Birches","Walk softly. Somebody small lives here.",new[]{Take(1.6f,2.3f,20.5f,0,1.6f,8,.6f,1.9f,15.5f,-.6f,1.5f,2,3.4f),Take(-1.6f,1.5f,7.5f,2,1.4f,-4,-.4f,1.6f,3.8f,2.6f,1.6f,-8,2.8f)}),
        [WorldCatalog.SnowPass]=("First Snow Pass","It is always the first snow up here.",new[]{Take(-9,7,20,0,1.5f,0,-5,4,15,1,1.8f,-5,3.4f),Take(-3.4f,3.0f,12.6f,-3.5f,2.2f,3,-5.2f,3.0f,9.2f,-1.5f,2.4f,0,2.8f)}),
        [WorldCatalog.Shrine]=("Hidden Shrine","Nobody has swept these steps for a hundred years.",new[]{Take(0,2.0f,20.5f,0,2.3f,8,0,1.9f,14.6f,0,2.8f,0,3.8f),Take(-5,2.2f,1,0,3,-9,-1.5f,2.8f,-2,0,3.2f,-12,3.0f)})
    };
    internal static string PlaceName(string area)=>area=="garden" ? "Mori Garden" : Arrivals.TryGetValue(area,out var known) ? known.Title : WorldCatalog.Default.Areas.TryGetValue(area,out var place) ? place.Title : area;
    private void ShowArrival(string area)
    {
        if(!CinemaRuns || HidePlaying || !Arrivals.TryGetValue(area,out var scene) || !pet.Expedition.SeenPlaces.Add(area))return;
        PlayScene(scene.Shots,scene.Title,scene.Line);
    }

    // ---- A Pet at one of the great moments of its life ----
    internal void ShowLifeMoment(PetState state,Node3D body,bool hatched)
    {
        if(OutdoorGarden || zone==GardenZone.Garden)Cinema.Burst(world,body.GlobalPosition+Vector3.Up*.24f,LifeGlow(state,hatched));
        if(!CinemaRuns || CampBusy || cinema.Active || cinemaQuiet>0 || ShowingScene || paused || transition>=0 || StadiumBlocking || racing || PhotoActive || HidePlaying || teamUi.Choosing || JournalOpen || albumOpen || memoriesOpen || shopOpen || machineOpen || machineOpening || relationshipSubject!=null
            || body.GlobalPosition.DistanceTo(player.GlobalPosition)>13)return;
        cinemaQuiet=25;var view=camera.GlobalPosition-body.GlobalPosition;float yaw=Mathf.Atan2(view.X,view.Z);
        Vector3 At(float turn,float far,float up)=>new(Mathf.Sin(yaw+turn)*far,up,Mathf.Cos(yaw+turn)*far);var head=Vector3.Up*(hatched ? .20f : .27f);
        var shots=new[]{new CinemaShot(At(-.55f,2.4f,1.05f),head,At(.10f,1.35f,.52f),head,2.5f,44,body),new CinemaShot(At(.55f,1.15f,.30f),head,At(1.0f,1.5f,.62f),head+Vector3.Up*.03f,2.3f,42,body)};
        // Its name stands below in large letters, so the sign over its head is taken away meanwhile.
        var sign=body.GetChildren().OfType<ProximitySign>().FirstOrDefault();if(sign!=null){sign.Suppressed=true;sign.Visible=false;}
        PlayScene(shots,LifeTitle(state,hatched),LifeLine(state,hatched),()=>{if(sign!=null && IsInstanceValid(sign))sign.Suppressed=false;});
    }
    internal static Color LifeGlow(PetState state,bool hatched)=>hatched ? new("ffe9a6") : state.InCocoon ? new("f4f1e2") : state.Alignment=="Light" ? new("a9dcff") : state.Alignment=="Dark" ? new("c08be0") : new("b6e59a");
    internal static string LifeTitle(PetState state,bool hatched)=>hatched ? $"Hello, {state.Name}!" : state.InChaosForm ? $"{state.Name}, Chaos form" : $"{state.Name} has grown up";
    internal static string LifeLine(PetState state,bool hatched)=>hatched ? "The first thing it sees is you." : $"{(state.Specialization==PetState.Normal ? "Good at a little of everything" : state.Specialization+" type")}  ·  {state.Alignment}";

    // ---- The bamboo bows back ----
    private bool bambooShown;
    private void WatchBamboo()
    {
        if(Place is not FoxfireMission { Opening:true } fire){bambooShown=false;return;}
        if(bambooShown)return;bambooShown=true;if(!CinemaRuns)return;
        var gate=FoxfireMission.GatePlace;var way=(player.GlobalPosition-gate) with { Y=0 };way=way.LengthSquared()<.5f ? Vector3.Back : way.Normalized();var side=way.Cross(Vector3.Up);
        PlaySceneTogether(new[]{new CinemaShot(gate+way*6.4f+side*2.3f+Vector3.Up*1.5f,gate+way*3+Vector3.Up*1.0f,gate+way*5.6f+side*1.4f+Vector3.Up*1.4f,gate+way*2+Vector3.Up*1.3f,3.0f,50),
            new CinemaShot(gate+way*5.2f-side*.4f+Vector3.Up*1.7f,gate+Vector3.Up*2.2f,gate+way*2.6f+Vector3.Up*1.9f,gate-way*4+Vector3.Up*1.9f,4.4f,54)},"The way behind the gate","The fox lights are home.");
    }

    // ---- Before a competition ----
    private void ShowCourse(StadiumSession session)
    {
        if(!CinemaRuns || session.View is not {} view)return;
        session.Step(0,camera);session.Ui.HideAll();
        if(session.Race is {} race)
        {
            var course=race.Course;var root=view.Root;Vector3 On(float share,float side,float up,float back)
            {
                float d=course.Length*share;var t=course.Tangent(d);var turn=new Basis(Vector3.Up,Mathf.Atan2(t.X,t.Z));return root.ToGlobal(StadiumRaceArt.V(course.Position(d,0,null))+turn*new Vector3(side,up,back));
            }
            string id=session.Event!.Course;var (a,b)=CourseViews.TryGetValue(id,out var known) ? known : (new(.12f,5,4f,-7,.12f),new(.6f,-4,3f,-5,.1f));
            CinemaShot Of(CourseView v,float seconds)=>new(On(v.Share,v.Side,v.Up,v.Back),On(Mathf.Min(1,v.Share+v.Ahead),0,.3f,0),On(Mathf.Min(1,v.Share+v.Ahead*.35f),v.Side,v.Up,v.Back),On(Mathf.Min(1,v.Share+v.Ahead*1.35f),0,.3f,0),seconds,56);
            // Along the noses of the eight at the start; the race begins from where this ends.
            var start=StadiumRaceArt.V(course.Anchors[0]);var begin=course.Tangent(0);var facing=new Basis(Vector3.Up,Mathf.Atan2(begin.X,begin.Z));Vector3 Line(float x,float y,float z)=>root.ToGlobal(start+facing*new Vector3(x,y,z));
            PlayScene(new[]{Of(a,2.7f),Of(b,2.4f),new CinemaShot(Line(-2.3f,.55f,1.7f),Line(-1.6f,.25f,0),Line(2.0f,.75f,2.3f),Line(.9f,.25f,0),2.9f,46)},session.Event.Title,$"{course.Length:0} metres  ·  {race.Entrants.Count} racers",goBack:false);
        }
        else if(session.Fight!=null)
        {
            var root=view.Root;Vector3 At(float x,float y,float z)=>root.ToGlobal(new(x,y,z));
            PlayScene(new[]{new CinemaShot(At(4.6f,3.2f,5.2f),At(0,.3f,0),At(2.4f,1.7f,3.9f),At(0,.35f,0),2.6f,50),new CinemaShot(At(-.25f,.50f,-1.5f),At(-.65f,.27f,0),At(.35f,.50f,-1.5f),At(.65f,.27f,0),2.9f,44)},session.Event!.Title,$"{session.Entrant!.State.Name} against {session.Fight.B.Pet.Name}",goBack:false);
        }
    }
    // Where a course is worth a look: share of the way, metres to the side, up and back, and how far ahead the camera looks (as a share).
    private readonly record struct CourseView(float Share,float Side,float Up,float Back,float Ahead);
    private static readonly Dictionary<string,(CourseView,CourseView)> CourseViews=new(StringComparer.Ordinal)
    {
        ["stump-valley"]=(new(.24f,4.5f,4.4f,-6,.14f),new(.55f,-3,4,-5,.12f)),["block-canyon"]=(new(.12f,2,3.4f,-5,.14f),new(.44f,0,3.3f,-5,.12f)),
        ["aquamarine"]=(new(.02f,5.5f,4.2f,-6,.08f),new(.40f,5.5f,4.2f,-7,.07f)),["topaz"]=(new(.02f,6.5f,4.6f,-5,.16f),new(.50f,6.5f,4.4f,-6,.12f)),["peridot"]=(new(.10f,1.5f,3.4f,-6,.05f),new(.40f,-1.5f,3.4f,-6,.05f)),
        ["garnet"]=(new(.05f,1.6f,3.6f,-4.2f,.11f),new(.55f,1.2f,3.2f,-4,.10f)),["onyx"]=(new(.15f,-1.2f,2.2f,-3.4f,.09f),new(.60f,.8f,2.1f,-3.4f,.08f)),["diamond"]=(new(.10f,3,4,-6,.06f),new(.74f,8,6.5f,-9,.07f))
    };
}

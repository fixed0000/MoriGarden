using System;
using System.Linq;
using Godot;

namespace Mori;

// The camera of the winding courses and the ceremony after every race.
internal sealed partial class StadiumView
{
    private JewelArt? jewel;
    private float heading;private bool headed;
    private Node3D? party;
    internal JewelArt? Jewel=>jewel;
    internal float CeremonyAge=>endAge;
    // Behind the racer, turning with the road; further off in the air, from the side at a wall and in the water.
    private void Follow(TamagochiRace race,RaceEntrant racer,Vector3 at,Camera3D camera,float dt)
    {
        var course=race.Course;var surface=course.TravelSurface(racer.Distance,racer.Pet,racer.Lane);var phase=racer.Traversal.Phase;
        var from=course.Position(Mathf.Max(0,racer.Distance-1.2f),0,racer.Pet);var to=course.Position(Mathf.Min(course.Length,racer.Distance+2.6f),0,racer.Pet);var way=StadiumRaceArt.V(to-from);
        float turn=new Vector2(way.X,way.Z).LengthSquared()>.01f ? Mathf.Atan2(way.X,way.Z) : heading;heading=headed ? Mathf.LerpAngle(heading,turn,1-Mathf.Exp(-2.2f*dt)) : turn;headed=true;
        bool wall=surface==RaceSurface.Power || phase is RaceObstaclePhase.Climb or RaceObstaclePhase.Mount;
        var offset=surface==RaceSurface.Fly ? new Vector3(3.0f,1.9f,-3.9f) : wall ? new Vector3(1.7f,1.3f,-3.2f) : surface==RaceSurface.Swim ? new Vector3(2.0f,1.7f,-3.0f) : racer.Traversal.TaskIndex>=0 ? new Vector3(1.2f,2.15f,-2.9f) : new Vector3(1.7f,1.75f,-3.3f);
        if(race.Time<5){float orbit=Mathf.Clamp((race.Time-3)/2,0,1)*Mathf.Pi;offset=new(3.2f*Mathf.Sin(orbit),1.75f,3.4f*Mathf.Cos(orbit));}
        // Somebody in a pit is looked at from above, not from below the floor.
        if(phase is RaceObstaclePhase.PitFall or RaceObstaclePhase.PitWait or RaceObstaclePhase.PitClimb){at.Y=course.Position(racer.Distance,0,racer.Pet).Y;offset=new(.7f,2.5f,-2.0f);}
        var basis=new Basis(Vector3.Up,heading);var look=at+(wall ? new Vector3(0,.35f,0) : basis*new Vector3(0,surface==RaceSurface.Fly ? .22f : .32f,.75f));
        Camera(camera,Root.ToGlobal(at+basis*offset),Root.ToGlobal(look),dt,Root.ToGlobal(at+Vector3.Up*.42f-basis.Z*(wall ? .25f : 0)));
    }
    // Three on the podium, five in front of it, everybody in their own way.
    private void Honour(CharacterBody3D body,ImportedTamagochi art,RaceEntrant racer,Vector3 podium,float dt)
    {
        int place=racer.Place;float t=endAge,beat=t*4.2f+place*1.7f;
        float x=place==1 ? 0 : place==2 ? -.85f : place==3 ? .85f : (place-6)*.62f,height=place==1 ? .8f : place==2 ? .48f : place==3 ? .28f : .065f;
        body.Position=podium+new Vector3(x,height,place<=3 ? 0 : -1.35f-.12f*((place+1)%2));body.Rotation=new(0,place<=3 ? Mathf.Pi : place>=7 ? .5f : 0,0);
        ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);art.GetNode<EmotionOrb>(NodeNames.MoodOrb).SetThinking(false);
        void Paw(string side,float lift,float spread){if(art.FindChild("Paddle"+side,true,false) is Node3D paw)paw.Rotation=new(lift,0,side=="L" ? -spread : spread);}
        void Head(float nod,float turn,float tilt=0){if(art.FindChild("HeadPivot",true,false) is Node3D head)head.Rotation=new(nod,turn,tilt);}
        if(place==1)
        {
            // Jumps for joy, both paws in the air.
            float jump=Mathf.Abs(Mathf.Sin(beat));ImportedTamagochi.Express(art,this,TamagochiExpression.Delighted);Paw("L",-2.2f-.3f*jump,.5f+.2f*jump);Paw("R",-2.2f-.3f*jump,.5f+.2f*jump);Head(-.18f,0);art.Position+=Vector3.Up*jump*.11f;
        }
        else if(place==2){ImportedTamagochi.Express(art,this,TamagochiExpression.Delighted);Paw("R",-2.35f,.35f+.35f*Mathf.Sin(beat*1.6f));Head(-.06f,.15f*Mathf.Sin(beat*.5f),.10f);art.Position+=Vector3.Up*Mathf.Max(0,Mathf.Sin(beat))*.025f;}
        else if(place==3){float bow=Mathf.Pow(Mathf.Max(0,Mathf.Sin(beat*.42f)),2);ImportedTamagochi.Express(art,this,TamagochiExpression.Delighted);art.Rotation=new(.42f*bow,0,0);Paw("L",.35f*bow,.12f);Paw("R",.35f*bow,.12f);Head(.16f*bow,0);}
        else if(racer.Pet.Aggressiveness>=30){ImportedTamagochi.Express(art,this,TamagochiExpression.Angry);Paw("L",.1f,.75f);Paw("R",.1f,.75f);Head(.12f,.5f+.06f*Mathf.Sin(beat*2),0);}
        else if(place>=7 && racer.Pet.Aggressiveness>-15){ImportedTamagochi.Express(art,this,TamagochiExpression.Sad);art.Rotation=new(.10f,0,0);Head(.34f,.08f*Mathf.Sin(beat*.4f));}
        else
        {
            // Claps for the others.
            float clap=.5f+.5f*Mathf.Sin(beat*2.6f);ImportedTamagochi.Express(art,this,TamagochiExpression.Delighted);Paw("L",-1.25f,.10f-.42f*clap);Paw("R",-1.25f,.10f-.42f*clap);Head(-.12f,0);art.Position+=Vector3.Up*.018f*clap;
        }
        ImportedTamagochi.KeepLimbsAttached(art);
    }
    internal string PrizeMedal {get;set;}="";
    // The end of a championship: the cup turns above the winner of the whole table.
    internal bool PrizeCup {get;set;}
    // Confetti over the podium, and the medal that has been won, turning above the winner.
    private void Festivity(Vector3 podium,float age)
    {
        if(party==null)
        {
            party=new Node3D{Position=podium};Root.AddChild(party);
            foreach(var (color,k) in new[]{"f2c94c","e87a7a","7fc8a9","82a9e8","c79be8"}.Select((c,i)=>(c,i)))
                party.AddChild(new CpuParticles3D{Position=new((k-2)*.85f,3.0f,-.2f),Amount=26,Lifetime=3.6f,Preprocess=.4f,EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(.6f,.1f,1.1f),Direction=Vector3.Down,Spread=35,Gravity=new(0,-.55f,0),InitialVelocityMin=.2f,InitialVelocityMax=.6f,
                    AngularVelocityMin=-220,AngularVelocityMax=220,ScaleAmountMin=.6f,ScaleAmountMax=1.2f,Mesh=new BoxMesh{Size=new(.055f,.006f,.035f)},MaterialOverride=new StandardMaterial3D{AlbedoColor=new(color),Roughness=.6f},CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
            if(PrizeCup)party.AddChild(CupArt.Build(1));
            if(PrizeMedal.Length>0){var medal=JewelMedalArt.Build(PrizeMedal,2.6f);medal.Name="WonMedal";party.AddChild(medal);}
        }
        if(party.GetNodeOrNull<Node3D>("WonCup") is {} cup){float up=Mathf.SmoothStep(.6f,1.8f,age);cup.Position=new(0,1.42f+.26f*up+.02f*Mathf.Sin(age*2),0);cup.Scale=Vector3.One*Mathf.Max(.01f,up);cup.Rotation=new(0,age*.9f,0);}
        if(party.GetNodeOrNull<Node3D>("WonMedal") is {} won){float rise=Mathf.SmoothStep(.6f,1.8f,age);won.Position=new(0,1.38f+.34f*rise+.02f*Mathf.Sin(age*2),0);won.Scale=Vector3.One*Mathf.Max(.01f,rise);won.Rotation=new(0,Mathf.Pi+Mathf.Sin(age*1.3f)*.6f,0);}
    }
}

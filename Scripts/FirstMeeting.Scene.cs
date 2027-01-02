using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// The scene in the court. Everything hangs on one clock T: the tracks of the hero and of the Pet, the seventeen takes of
// the camera, the words and the sounds. Places are counted from the emblem; the hero comes from +X and the camera stays on
// the +Z side of the line between both, so the hero is always right and the Pet left until the Pet breaks out.
internal sealed partial class FirstMeeting
{
    internal sealed class Stage : ICinemaStage
    {
        internal const float Length=49.5f,Dash=43.0f,Onward=48.55f,Leave=46.9f;
        internal static readonly Vector3 HeroAtEnd=new(-20.4f,0,-52);
        private const float First=3.3f,Second=1.25f;
        // Where the Pet is on its way out when the scene ends, and how fast: the same after Esc.
        internal const float PetPace=4.6f;
        private static float Flown(float t){float u=Mathf.Max(0,t-Dash);return u<.5f ? 4.6f*u*u : 1.15f+Mathf.Min(u-.5f,1.1f)*4.6f+Mathf.Max(0,u-1.6f)*6.2f;}
        // It has looked back once and is on its way again when the player gets the hero back.
        private static float Gone(float t){float u=Mathf.Max(0,t-Onward);return u<.5f ? 4.6f*u*u : 1.15f+(u-.5f)*4.6f;}
        internal static float PetAtEnd=>Gone(Length);
        internal static readonly (float From,float To,string Words)[] Lines=
        {
            (21.6f,23.4f,"What are you…?"),(26.5f,28.5f,"An alien…?"),(35.5f,37.7f,"This place isn't safe…"),(39.3f,41.1f,"Come with me.")
        };
        private readonly FirstMeeting show;private float clock,shownBefore;private bool closed;private Vector3 lookNow;private bool looking;
        internal float T=>clock;
        internal int Take { get; private set; }
        internal HeroPose Posed { get; private set; }=new();
        internal float Weight { get; private set; }
        internal Stage(FirstMeeting show){this.show=show;from=show.host.Eye.View.GlobalTransform;fromFov=show.host.Eye.View.Fov;}
        public bool Over=>clock>=Length;
        public void Finish(bool skipped){if(closed)return;closed=true;show.AfterScene(skipped);}
        public (string Words,float Clear) Spoken{get{foreach(var (a,b,words) in Lines)if(clock>=a && clock<=b)return (words,Mathf.Clamp(Mathf.Min(clock-a,b-clock)/.2f,0,1));return ("",0);}}
        internal void GoTo(float t)=>clock=t;

        // ---- The hero ----
        private static readonly HeroPose Stand=new();
        private static readonly HeroPose Wonder=new(){Hips=new(0,-.012f,-.02f),HipsTurn=new(-2,0,0),Chest=new(-4,3,0),Lids=-.09f,CurlL=.05f,CurlR=.05f,ShoulderL=7,ShoulderR=7};
        private static readonly HeroPose Peer=new(){Hips=new(0,-.03f,.02f),HipsTurn=new(6,0,0),Chest=new(13,-3,0),HeadTilt=7,Lids=-.03f,CurlL=.2f,CurlR=.2f};
        // On the left knee, the right foot in front; the right hand rests on the knee.
        private static readonly HeroPose Kneel=new()
        {
            Hips=new(0,-.42f,-.03f),HipsTurn=new(5,0,0),Chest=new(13,0,0),FootL=new(-.01f,0,-.37f),HeelL=62,KneeL=new(.10f,-1,.25f),FootR=new(-.03f,0,.19f),KneeR=new(-.18f,.6f,1),
            HandR=1,WristR=new(-.145f,.54f,.17f),PalmR=.9f,FingersR=new(.1f,-.35f,1),FaceR=new(0,-1,-.3f),ElbowR=new(-1,-.4f,-.5f),CurlR=.18f,HandL=.55f,WristL=new(.235f,.34f,.05f),ElbowL=new(.7f,-.2f,-.8f),CurlL=.22f
        };
        private static readonly HeroPose Halfway=Kneel with{Hips=new(0,-.20f,-.05f),HipsTurn=new(12,0,0),Chest=new(20,0,0),FootL=new(0,.02f,-.20f),HeelL=40,KneeL=new(.12f,-.3f,1),FootR=new(-.02f,0,.14f),HandR=.6f,HandL=.4f,WristR=new(-.20f,.66f,.20f),WristL=new(.26f,.52f,.08f)};
        private static readonly HeroPose Offer=Kneel with{Hips=new(0,-.455f,.03f),HipsTurn=new(22,0,0),Chest=new(46,4,0),WristR=new(-.085f,.185f,.37f),PalmR=1,FingersR=new(.10f,-.10f,1),FaceR=new(.05f,1,.18f),ElbowR=new(-.7f,-1,-.3f),CurlR=.10f,ThumbR=-.05f,ShoulderR=5};
        // The arm comes out in an arc, the fingers open last.
        private static readonly HeroPose Begun=Kneel with{HipsTurn=new(9,0,0),Chest=new(21,2,0),WristR=new(-.14f,.50f,.30f),PalmR=1,FingersR=new(.15f,-.1f,1),FaceR=new(.8f,.45f,.1f),ElbowR=new(-.9f,-.8f,-.4f),CurlR=.45f,ThumbR=.2f};
        private static readonly HeroPose Withdrawn=Kneel with{Chest=new(6,0,0),HipsTurn=new(1,0,0),WristR=new(-.13f,.53f,.20f),CurlR=.3f,Lids=-.05f};
        private static readonly HeroPose Both=Kneel with
        {
            HipsTurn=new(13,0,0),Chest=new(33,0,0),HandL=1,HandR=1,PalmL=1,PalmR=1,WristR=new(-.135f,.36f,.385f),WristL=new(.135f,.36f,.385f),FingersR=new(.10f,-.25f,1),FingersL=new(-.10f,-.25f,1),FaceR=new(.75f,.7f,.1f),FaceL=new(-.75f,.7f,.1f),
            ElbowR=new(-1,-.8f,-.2f),ElbowL=new(1,-.8f,-.2f),CurlL=.12f,CurlR=.12f,ThumbL=-.05f,ThumbR=-.05f,ShoulderL=5,ShoulderR=5,Smile=.28f
        };
        private static readonly HeroPose Grab=Both with{Hips=new(0,-.40f,.05f),HipsTurn=new(20,0,0),Chest=new(43,0,0),WristR=new(-.07f,.30f,.43f),WristL=new(.07f,.30f,.43f),FaceR=new(1,.1f,0),FaceL=new(-1,.1f,0),CurlL=.38f,CurlR=.38f,Lids=-.11f,Smile=0,ShoulderL=10,ShoulderR=10};
        // It is past: the chest follows it round, the left hand comes off.
        private static readonly HeroPose Missed=Kneel with{Hips=new(.01f,-.41f,0),HipsTurn=new(6,16,0),Chest=new(12,42,-4),HandL=.9f,WristL=new(.33f,.50f,.16f),PalmL=.6f,FingersL=new(.7f,.1f,.8f),FaceL=new(-.3f,-.2f,-1),CurlL=.02f,HandR=.9f,WristR=new(-.13f,.46f,.26f),PalmR=.4f,CurlR=.25f,Lids=-.12f,ShoulderL=9,ShoulderR=6};
        private static readonly HeroPose PushUp=Halfway with{Hips=new(0,-.24f,.05f),HipsTurn=new(17,20,0),Chest=new(28,46,0),HandR=1,WristR=new(-.15f,.60f,.20f),PalmR=.9f,Lids=-.08f};
        private static readonly HeroPose Up=new(){Hips=new(0,-.03f,.01f),HipsTurn=new(8,18,0),Chest=new(12,36,0),FootL=new(0,0,-.05f),HeelL=18,Lids=-.07f};
        private static readonly StageTrack HeroTrack=Poses((3.4f,Stand),(5.9f,Stand),(6.5f,Stand),(7.0f,Wonder),(7.7f,Wonder),(8.6f,Peer),(9.2f,Stand),(11.7f,Stand),(12.0f,Stand),(12.75f,Halfway),(13.7f,Kneel),(14.3f,Kneel),(15.1f,Begun),(16.1f,Offer),(20.9f,Offer with{CurlR=.07f}),
            (22.2f,Offer with{Chest=new(47,5,0),HeadTilt=6}),(24.2f,Offer),(25.9f,Offer with{HeadTilt=-4}),(26.6f,Offer with{Chest=new(42,2,0),HeadTilt=-11,Lids=-.08f}),(28.4f,Offer with{Chest=new(42,2,0),HeadTilt=-11,Lids=-.08f}),
            (29.3f,Begun with{HeadTilt=0}),(30.4f,Withdrawn),(32.0f,Withdrawn with{Chest=new(3,-12,0)}),(34.4f,Withdrawn with{Chest=new(3,16,0)}),(35.6f,Withdrawn with{Chest=new(9,4,0),ShoulderL=9,ShoulderR=9,Lids=.05f}),(37.6f,Withdrawn with{Chest=new(11,0,0),Lids=.03f}),
            (38.4f,Kneel with{Chest=new(16,0,0),Smile=.2f}),(39.2f,Both with{HandL=.8f,WristL=new(.20f,.44f,.26f),WristR=new(-.20f,.46f,.26f),Chest=new(23,0,0),CurlL=.3f,CurlR=.3f}),(40.5f,Both),(42.2f,Both with{Chest=new(35,0,0),WristR=new(-.13f,.35f,.395f),WristL=new(.13f,.35f,.395f)}),
            (42.55f,Both with{Lids=-.08f,Smile=.05f}),(43.0f,Both with{Lids=-.11f,Smile=0,ShoulderL=10,ShoulderR=10}),(43.38f,Grab),(43.6f,Grab),(44.15f,Missed),(45.9f,Missed with{Chest=new(7,45,0)}),(46.55f,PushUp),(47.05f,Up with{Chest=new(16,0,0),Hips=new(0,-.03f,.03f)}),(47.5f,Up));
        private static StageTrack Poses(params (float T,HeroPose Pose)[] keys){var track=new StageTrack();foreach(var (t,pose) in keys)track.Key(t,pose.Row());return track;}
        private static readonly StageTrack HeroWeight=new StageTrack().Key(0,0).Key(3.5f,0).Key(4.0f,1).Key(8.85f,1).Key(9.3f,0).Key(11.75f,0).Key(12.1f,1).Key(46.85f,1).Key(47.3f,0);
        private static readonly StageTrack HeadWeight=new StageTrack().Key(0,0).Key(.9f,1).Key(47.9f,1).Key(48.9f,0);

        private Vector3 Ahead=>Emblem+new Vector3(-4,1.1f,0);
        // What the hero looks at.
        private Vector3 HeroGaze()
        {
            var pet=show.Art is ImportedTamagochi model ? model.HeadPoint : show.Body.Position+Vector3.Up*.35f;
            if(clock>=17 && clock<20.6f)return pet.Lerp(show.host.Walk!.PalmPoint(true),Mathf.SmoothStep(18.9f,19.5f,clock)*.7f);
            // In the close takes the eyes meet the face, not the floor under the fringe.
            if(clock is >21.3f and <29.3f or >34.9f and <38.2f)pet.Y+=.17f;
            foreach(var (a,b,at) in Ruins)if(clock>=a && clock<b)return Emblem+at;
            return pet;
        }
        // The broken top of the wall, the half fallen roof with its columns, the ivy, the crack over the door.
        private static readonly (float From,float To,Vector3 At)[] Ruins={(29.5f,31.2f,new(-5.5f,4.3f,-4.5f)),(31.2f,32.7f,new(-7.6f,3.9f,-1.2f)),(32.7f,35.1f,new(-6.2f,3.6f,4.6f))};
        internal void Advance(float dt)
        {
            float was=clock;clock=Mathf.Min(Length,clock+dt);show.Cues(was,clock);MoveHero(dt);PoseHero(dt); // before the Pet: it looks at the hands and touches them
        }
        private const float Run=5.5f; // the hero's own run
        private void MoveHero(float dt)
        {
            var hero=show.host.Hero;var local=hero.Position-Emblem;var go=Vector3.Zero;
            void To(float x,float top)
            {
                var d=new Vector3(x,0,0)-(local with{Y=0});float left=d.Length();if(left>.012f)go=d/left*Mathf.Min(top,Mathf.Min(left/dt*.5f,Mathf.Sqrt(2*1.5f*left)))/3.7f;
            }
            if(clock<3.45f)To(First,Mathf.Lerp(3.2f,1.15f,Mathf.SmoothStep(0,.9f,clock)));
            else if(clock is >9.15f and <11.8f)To(Second,.98f*Mathf.SmoothStep(9.15f,9.6f,clock));
            else if(clock>=Leave)
            {
                // Up and round over the left shoulder, a few steps that grow into a run.
                float u=clock-Leave,round=Mathf.SmoothStep(0,.62f,u);var d=HeroAtEnd-hero.Position;d.Y=0;var out_=d.Length()>.02f ? d.Normalized() : Vector3.Zero;
                var turn=new Vector3(-Mathf.Cos(round*Mathf.Pi),0,Mathf.Sin(round*Mathf.Pi)*.9f);var way=u<.62f ? turn.Normalized() : out_;go=way*Mathf.Min(Run/3.7f,.16f+u*1.12f);if(d.Length()<.05f)go=Vector3.Zero;
            }
            show.host.MoveHero(dt,go);
            if(clock<Leave && go.LengthSquared()<.0001f)hero.Rotation=new(0,Mathf.RotateToward(hero.Rotation.Y,Facing,dt*2.4f),0);
        }
        private void PoseHero(float dt)
        {
            if(show.host.Walk is not {} walk)return;
            var pose=HeroPose.Of(HeroTrack.At(clock));float w=HeroWeight.One(clock),breath=Mathf.Sin(clock*(clock>42.5f ? 4.6f : 1.9f)),sway=Mathf.Sin(clock*.83f);
            // Breath, a weight that is never quite still, and a hand in the air that trembles a little.
            pose=pose with{Chest=pose.Chest+new Vector3(-.9f*breath,.7f*sway,.5f*sway),Hips=pose.Hips+new Vector3(.006f*sway,.0025f*breath,.003f*Mathf.Sin(clock*1.27f)),ShoulderL=pose.ShoulderL+1.6f*breath,ShoulderR=pose.ShoulderR+1.6f*breath,
                WristR=pose.WristR+new Vector3(.0022f*Mathf.Sin(clock*5.3f),.0026f*Mathf.Sin(clock*4.1f)+.003f*breath,.0015f*Mathf.Sin(clock*3.7f)),WristL=pose.WristL+new Vector3(.002f*Mathf.Sin(clock*4.7f),.0024f*Mathf.Sin(clock*3.9f)+.003f*breath,0)};
            var gaze=HeroGaze();if(!looking){lookNow=gaze;looking=true;}lookNow=lookNow.Lerp(gaze,1-Mathf.Exp(-20*dt));
            walk.Arms(false,0,0);walk.UpperBody(0,0);walk.Act(pose,w,HeadWeight.One(clock),lookNow,dt,clock>42.3f ? 2.0f : clock is >29.4f and <35.2f ? .55f : 1);
            walk.UpdateEyes(dt,HeadWeight.One(clock)>.3f ? lookNow : null);walk.ActFace(pose.Lids*w,pose.Smile*w);Posed=pose;Weight=w;
        }

        // ---- The Pet ----
        private static readonly StageTrack PetPlace=new StageTrack().Key(0,.28f,0,.04f).Key(16.9f,.28f,0,.04f).Key(17.8f,.41f,0,.02f).Key(18.45f,.41f,0,.02f).Key(19.15f,.575f,0,.03f).Key(41.0f,.575f,0,.03f).Key(41.95f,.30f,0,.02f).Key(42.42f,.30f,0,.02f).Key(42.80f,.12f,0,.02f).Key(43.1f,.12f,0,.02f);
        private static readonly StageTrack PetTurn=new StageTrack().Key(0,-90).Key(5.25f,-90).Key(6.25f,90).Key(42.9f,90);
        private static readonly PetPose Rest=new(){PawL=new(-6,0,-13),PawR=new(-6,0,13)};
        private static readonly PetPose Start=Rest with{Squash=.10f,Wings=24,PawL=new(-25,0,-38),PawR=new(-25,0,38),Shift=new(0,.012f,0)};
        private static readonly StageTrack PetTrack=PetPoses((4.35f,Rest with{Turn=new(12,0,0),Head=new(8,0,0)}),(4.55f,Rest with{Squash=.07f,Wings=13}),(4.95f,Rest with{Squash=.02f,Wings=8}),(5.25f,Rest),(6.3f,Rest),(7.2f,Rest with{Head=new(0,0,9),Turn=new(3,0,3)}),(9.2f,Rest with{Head=new(0,0,-8),Turn=new(-2,0,-3)}),
            (11.2f,Rest with{Head=new(0,0,4),Turn=new(-5,0,0),Wings=7}),(13.0f,Rest with{Turn=new(-6,0,0),Wings=10,Squash=-.03f}),(14.2f,Rest),(15.4f,Rest with{Head=new(0,0,13),Turn=new(6,0,5)}),(16.5f,Rest with{Head=new(0,0,-14),Turn=new(7,0,-5)}),(17.0f,Rest),(17.8f,Rest with{Turn=new(5,0,0)}),(18.15f,Rest with{Turn=new(11,0,0),Head=new(3,0,4)}),(18.5f,Rest with{Turn=new(5,0,0)}),
            (19.15f,Rest with{Turn=new(4,0,0)}),(19.7f,Rest with{Turn=new(7,0,0),Head=new(-4,0,5)}),(21.0f,Rest with{Turn=new(7,0,0),Head=new(0,0,-4),Wings=5}),(22.4f,Rest with{Turn=new(4,0,0)}),(23.9f,Rest),(24.5f,Rest with{Head=new(0,0,16),Turn=new(2,0,5)}),(25.7f,Rest with{Head=new(0,0,16),Turn=new(2,0,5)}),
            (26.6f,Rest),(27.2f,Rest with{Head=new(0,0,-17),Turn=new(0,0,-6)}),(28.6f,Rest with{Head=new(0,0,-15),Turn=new(0,0,-5)}),(29.6f,Rest),(32,Rest with{Head=new(0,0,8)}),(36,Rest with{Head=new(0,0,-7),Turn=new(2,0,-2)}),(38.4f,Rest),(39.6f,Rest with{Head=new(0,0,7),Turn=new(5,0,0)}),(40.9f,Rest with{Turn=new(-3,0,0),Wings=9}),(42.0f,Rest with{Turn=new(-8,0,0),Wings=15,Squash=-.03f}),
            (42.38f,Rest with{Turn=new(-6,0,0),Wings=12,Squash=-.13f}),(42.56f,Start with{Shift=new(0,.115f,0),Wings=42,PawL=new(-45,0,-95),PawR=new(-45,0,95),Turn=new(-12,0,0),FootL=.02f,FootR=.02f}),(42.80f,Start with{Squash=-.12f,Shift=Vector3.Zero}),(42.98f,Rest with{Squash=-.10f,Turn=new(14,0,0),Wings=10}),(43.1f,Rest with{Turn=new(18,0,0)}));
        private static StageTrack PetPoses(params (float T,PetPose Pose)[] keys){var track=new StageTrack();foreach(var (t,pose) in keys)track.Key(t,pose.Row());return track;}
        private static readonly StageTrack PawOut=new StageTrack().Key(19.25f,0).Key(19.75f,.82f).Key(19.95f,.74f).Key(20.25f,1).Key(20.7f,1).Key(20.9f,.86f).Key(21.15f,1).Key(23.1f,1).Key(23.8f,0);
        private static readonly (float From,TamagochiExpression Face)[] Faces={(0,TamagochiExpression.Curious),(4.45f,TamagochiExpression.Surprised),(7.0f,TamagochiExpression.Curious),(12.6f,TamagochiExpression.Surprised),(14.2f,TamagochiExpression.Curious),(20.3f,TamagochiExpression.Happy),(23.8f,TamagochiExpression.Curious),(28.7f,TamagochiExpression.Happy),(31,TamagochiExpression.Curious),(40.6f,TamagochiExpression.Afraid),(42.4f,TamagochiExpression.Surprised)};
        // Of the face, the hands and the broken walls: what it follows with the head. A second look at the hands before it goes.
        private Vector3 PetGaze()
        {
            var face=show.HeroFace;var walk=show.host.Walk;if(walk==null)return face;Vector3 right=walk.PalmPoint(true),left=walk.PalmPoint(false);
            if(clock<4.9f)return Emblem+new Vector3(-1.2f,.3f,0);
            return clock switch{>=14.9f and <20.9f=>clock is >16.2f and <16.8f ? face : clock>19.6f ? right.Lerp(face,.42f) : right.Lerp(face,.2f),>=32.2f and <34.3f=>Emblem+new Vector3(-1,1.5f,2.2f),>=38.9f and <39.9f=>right,>=39.9f and <40.7f=>left,>=40.7f and <41.3f=>right,_=>face};
        }
        internal void ActPet(float dt)
        {
            var body=show.Body;var face=TamagochiExpression.Curious;foreach(var (at,f) in Faces)if(clock>=at)face=f;ImportedTamagochi.Express(show.Art,show,face,.3f);
            if(clock>=Dash+.02f)
            {
                if(show.along==0 && shownBefore<Dash+.02f){show.leg=0;show.Flying=false;show.squash=-.08f;}
                shownBefore=clock;if(clock>=Onward){if(show.leg==0){show.leg=1;show.along=0;show.squash=-.14f;show.Call("voice");}show.speed=Mathf.Max(.01f,(Gone(clock)-show.along)/dt);show.Drive(dt,1);return;}
                if(show.along<Legs[0].Way.Length-.01f){show.speed=Mathf.Max(.01f,(Flown(clock)-show.along)/dt);show.Drive(dt,1);show.waited=0;return;}
                show.waited+=dt;show.Idle(dt,show.Body.Position.DistanceTo(show.host.Hero.Position));return;
            }
            shownBefore=clock;var old=body.Position;float yaw=PetTurn.One(clock);body.Position=Emblem+PetPlace.Point(clock);body.Rotation=new(0,Mathf.DegToRad(yaw),0);show.along=0;
            float pace=old.DistanceTo(body.Position)/dt;bool walks=pace is >.03f and <2 && clock<42.4f,turns=clock is >5.25f and <6.25f;
            var aim=show.Toward(PetGaze(),dt,clock is >42.3f ? 16 : 7.5f);if(clock<5.25f)aim*=Mathf.SmoothStep(4.5f,4.9f,clock);
            var pose=PetPose.Of(PetTrack.At(clock));
            if(walks || turns)
            {
                ImportedTamagochi.MovePose(show.Art,show.phase*7,walks,false,false,false,false,false,backwards:clock>40.9f);ImportedTamagochi.ActSquash(show.Art,0);
                if(show.Art.FindChild("HeadPivot",true,false) is Node3D head)head.RotationDegrees=aim+pose.Head;
                ImportedTamagochi.ActWings(show.Art,pose.Wings);return;
            }
            if(clock<4.35f){var busy=Busy(show.age);ImportedTamagochi.ActPose(show.Art,busy,GemTip,Tap(show.age)*(1-Mathf.SmoothStep(4.1f,4.35f,clock)));return;}
            float breath=Mathf.Sin(clock*3.3f);pose=pose with{Head=pose.Head+aim,Squash=pose.Squash+.014f*breath,Wings=pose.Wings+2.2f*Mathf.Sin(clock*1.9f)};
            float paw=PawOut.One(clock);var walk=show.host.Walk;ImportedTamagochi.ActPose(show.Art,pose,paw>0 && walk!=null ? walk.FingerPoint(true)+Vector3.Up*.014f : null,paw,true);
        }

        // ---- The camera ----
        private readonly Transform3D from;private readonly float fromFov;
        private readonly record struct Shot(float Until,Vector3 Eye,Vector3 Look,Vector3 Eye2,Vector3 Look2,float Fov,float Fov2,float Shake=.5f);
        private static Shot S(float until,(float X,float Y,float Z) e,(float X,float Y,float Z) l,(float X,float Y,float Z) e2,(float X,float Y,float Z) l2,float fov,float fov2=0,float shake=.5f)=>new(until,new(e.X,e.Y,e.Z),new(l.X,l.Y,l.Z),new(e2.X,e2.Y,e2.Z),new(l2.X,l2.Y,l2.Z),fov,fov2==0 ? fov : fov2,shake);
        private static readonly Shot[] Shots=
        {
            S(3.3f,(3.5f,1.34f,.34f),(.25f,.22f,0),(3.1f,1.32f,.30f),(.25f,.22f,0),30),
            S(6.55f,(-.95f,.25f,1.05f),(.65f,.38f,-.05f),(-.78f,.27f,.98f),(.62f,.36f,-.05f),40),
            S(9.0f,(1.95f,1.16f,.62f),(3.3f,1.24f,-.02f),(2.12f,1.18f,.56f),(3.3f,1.24f,-.02f),30),
            S(12.3f,(-3.3f,.95f,2.1f),(2.2f,1.15f,-.35f),(-2.7f,.75f,1.95f),(1.9f,.95f,-.30f),42),
            S(15.55f,(1.45f,.66f,2.25f),(.80f,.54f,0),(1.35f,.58f,1.98f),(.77f,.47f,0),37),
            S(21.2f,(1.12f,.44f,1.02f),(.60f,.32f,0),(1.13f,.37f,.74f),(.66f,.29f,0),38),
            S(23.7f,(.14f,.46f,.58f),(1.04f,.77f,-.02f),(.18f,.47f,.55f),(1.04f,.77f,-.02f),38),
            S(26.1f,(1.28f,.50f,.50f),(.52f,.37f,0),(1.20f,.49f,.46f),(.52f,.37f,0),29),
            S(29.0f,(-.32f,.62f,.80f),(.90f,.60f,0),(-.28f,.60f,.74f),(.92f,.61f,0),40),
            S(30.9f,(-.15f,.42f,1.55f),(1.05f,.78f,0),(-.25f,.38f,1.60f),(1.02f,.84f,0),38),
            S(34.9f,(.9f,.95f,.1f),(-4.6f,3.4f,-4.9f),(.9f,1.0f,.1f),(-5.2f,3.0f,3.6f),58,54,.8f),
            S(38.1f,(.06f,.48f,.62f),(1.08f,.80f,0),(.12f,.48f,.58f),(1.06f,.78f,0),38),
            S(42.3f,(1.55f,.80f,1.85f),(.76f,.50f,0),(1.45f,.68f,1.68f),(.70f,.46f,0),40),
            S(43.95f,(.95f,.36f,2.05f),(.66f,.46f,.05f),(.95f,.36f,2.05f),(1.15f,.50f,.15f),42,46,1.2f),
            S(44.95f,(5.3f,.42f,1.25f),(1.5f,.5f,.2f),(5.3f,.45f,1.25f),(1.7f,.7f,0),44,48,1.1f),
            S(46.15f,(4.2f,1.25f,.55f),(7.4f,1.3f,0),(8.6f,1.45f,.25f),(12.5f,1.0f,0),54,50,1.2f),
            S(47.9f,(4.6f,.52f,-.75f),(1.3f,.72f,.05f),(4.9f,.50f,-.75f),(1.8f,.85f,.1f),36,46,.8f),
            S(99,(-1.9f,1.55f,.75f),(3.2f,1.0f,0),(3.5f,1.95f,.35f),(8.6f,1.25f,0),58,63,.9f)
        };
        public (Transform3D Eye,float Fov) Lens
        {
            get
            {
                float t=Mathf.Clamp(clock-(1-(float)Engine.GetPhysicsInterpolationFraction())/60,0,Length);int i=0;float start=0;while(t>=Shots[i].Until && i<Shots.Length-1)start=Shots[i++].Until;Take=i;
                var s=Shots[i];float end=Mathf.Min(s.Until,Length),u=Mathf.Clamp((t-start)/(end-start),0,1),k=u*u*(3-2*u)*.5f+u*.5f;Vector3 eye=Emblem+s.Eye.Lerp(s.Eye2,k),look=Emblem+s.Look.Lerp(s.Look2,k);float fov=Mathf.Lerp(s.Fov,s.Fov2,k);
                var pet=show.Body.Position+Vector3.Up*.3f;
                if(i==10){float a=Mathf.SmoothStep(.02f,.52f,u),b=Mathf.SmoothStep(.5f,1,u);look=Emblem+new Vector3(-4.6f,4.3f,-4.9f).Lerp(new(-7.5f,4.3f,-.9f),a).Lerp(new(-5.2f,3.9f,4.2f),b);}
                // The flight: the lens stays with it, a little late.
                if(i==13)look=look.Lerp(pet,Mathf.SmoothStep(43.05f,43.45f,t)*.75f);
                if(i==14)look=look.Lerp(pet,Mathf.SmoothStep(43.9f,44.2f,t)*(1-Mathf.SmoothStep(44.45f,44.85f,t))*.6f);
                if(i==15)look=look.Lerp(pet,.55f);
                if(i==16){var hero=show.host.Hero.GetGlobalTransformInterpolated().Origin;look=look.Lerp(hero+Vector3.Up*.85f,Mathf.SmoothStep(46.9f,47.5f,t)*.9f);}
                if(i==17){var hero=show.host.Hero.GetGlobalTransformInterpolated().Origin;float close=Mathf.SmoothStep(0,1,u);eye=hero+new Vector3(-3.0f,1.35f,.95f).Lerp(new(-5.3f,2.05f,.10f),close);look=hero+new Vector3(3.4f,1.05f,0).Lerp(new(1.2f,1.08f,0),close);}
                float h=.0035f*s.Shake;eye+=new Vector3(Mathf.Sin(t*1.31f)+.5f*Mathf.Sin(t*2.9f),Mathf.Sin(t*1.73f+1)+.5f*Mathf.Sin(t*3.7f),Mathf.Sin(t*1.13f+2))*h;
                var view=new Transform3D(Basis.LookingAt(look-eye,Vector3.Up),eye);
                if(i==0)
                {
                    // From the player's own camera over the shoulder to what the hero sees.
                    float into=Mathf.SmoothStep(0,2.5f,t);view=new(new Basis(from.Basis.GetRotationQuaternion().Slerp(view.Basis.GetRotationQuaternion(),into)),from.Origin.Lerp(view.Origin,into));fov=Mathf.Lerp(fromFov,fov,Mathf.SmoothStep(.3f,3.1f,t));
                }
                return (view,fov);
            }
        }
    }
    internal Stage? Scene=>stage;
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// `--meeting-check`: every way of meeting between two real Pets of the garden; with `--meeting-pictures` a strip of each.
public partial class GardenGame
{
    private bool meetingCheckStarted;
    private void RunMeetingCheck(){if(meetingCheckStarted)return;meetingCheckStarted=true;CheckMeetings();}
    private async void CheckMeetings()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool pictures=OS.GetCmdlineUserArgs().Contains("--meeting-pictures");
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("MEETING: "+text);}
            SetupStadiumDemo();stadium?.Leave();petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);double clock=30000;
            async Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            await Frames(3);var pair=BallParticipants().Where(c=>c.Pet.Stage!=PetState.Egg).Take(2).ToArray();Check(pair.Length==2,"two Pets are there");
            foreach(var other in BallParticipants().Skip(2))other.Actor.Position=new(31+3*other.Actor.GetIndex()%7,0,22);
            player.Position=new(40,0,30);string folder=ProjectSettings.GlobalizePath("res://artifacts/meetings/");Directory.CreateDirectory(folder);
            foreach(var kind in Enum.GetValues<MeetingKind>())
            {
                pet.GardenSeconds=clock+=400;casualSocial.Asked=kind;
                pair[0].Actor.Position=new(20,0,14);pair[1].Actor.Position=new(21.0f,0,14);
                foreach(var c in pair)
                {
                    c.Pet.Energy=80;c.Pet.Fullness=80;c.Pet.Fun=80;c.Pet.SocialNeed=90;c.Pet.Joy=70;ImportedTamagochi.StandForAction(c.Art);ImportedTamagochi.MovePose(c.Art,0,false,false,false,false,false,false);
                    AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");
                }
                var link=pet.SocialLink(pair[0].Id,pair[1].Id,true)!;link.Met=link.Introduced=true;link.SetScoreFrom(pair[0].Id,60);link.SetScoreFrom(pair[1].Id,60);await Frames(2);
                bool began=casualSocial.TryStart(pet,pair[0],pair[1],true,true);Check(began && casualSocial.Kind==kind,kind+": they meet ("+casualSocial.LastAvailability+")");
                int done=casualSocial.Runtime.Successful;var home=pair[1].Actor.Position;float worst=0,near=9,jump=0,turned=0;int shot=0;float touch=9;string where="";Vector3[] was=pair.Select(c=>c.Art.Position).ToArray();float[] spun=pair.Select(c=>c.Art.Rotation.Y).ToArray();
                for(int f=0;f<1200 && casualSocial.Active;f++)
                {
                    pet.GardenSeconds+=1/60.0;casualSocial.Advance(1/60f,pet,_=>true);if(f%2==0)await Frames(1);if(!casualSocial.Active)break;
                    for(int i=0;i<2;i++){jump=Mathf.Max(jump,was[i].DistanceTo(pair[i].Art.Position));was[i]=pair[i].Art.Position;turned=Mathf.Max(turned,Mathf.Abs(Mathf.AngleDifference(spun[i],pair[i].Art.Rotation.Y)));spun[i]=pair[i].Art.Rotation.Y;}
                    near=Mathf.Min(near,pair[0].Art.GlobalPosition.DistanceTo(pair[1].Art.GlobalPosition));
                    foreach(var c in pair)foreach(var paw in new[]{"PaddleL","PaddleR"})if(c.Art.FindChild(paw,true,false) is Node3D limb)worst=Mathf.Max(worst,((ImportedTamagochi)c.Art).PaddleShift(limb));
                    if(kind is MeetingKind.HighFive or MeetingKind.PatACake or MeetingKind.Comfort)foreach(var c in pair)foreach(var reach in ((ImportedTamagochi)c.Art).LastReach.Values)if(reach.Weight>.9f && reach.Gap<touch){touch=reach.Gap;var arm=ImportedTamagochi.ArmReach(c.Art,true)!.Value;var mid=(pair[0].Actor.Position+pair[1].Actor.Position)*.5f;where=$"arm {arm.Reach:0.000}, shoulder {arm.Shoulder-mid}, goal {reach.Target-mid}";}
                    float t=casualSocial.Runtime.PhaseSeconds,whole=TamagochiMeetings.Seconds(kind);
                    if(pictures && casualSocial.Runtime.Phase==CasualSocialPhase.Exchange && shot<6 && t>=whole*(.12f+.15f*shot))
                    {
                        var middle=(pair[0].Actor.Position+pair[1].Actor.Position)*.5f;camera.Fov=40;camera.GlobalPosition=middle+new Vector3(-.35f,.55f,-1.55f);camera.LookAt(middle+Vector3.Up*.22f);gardenHudRoot.Visible=false;
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var image=GetViewport().GetTexture().GetImage();image.SavePng(folder+$"{(int)kind}-{kind}-{shot++}.png");
                    }
                }
                float wish=TamagochiMeetingPose.Spacing(kind);
                Check(casualSocial.Runtime.Successful==done+1,kind+": finished ("+casualSocial.Runtime.LastCancellationReason+$", {casualSocial.Runtime.Elapsed:0.0} s)");
                Check(pair[1].Actor.Position==home && (wish==0 || Mathf.Abs(near-wish)<.05f),$"{kind}: who touches comes close ({near:0.00} m), and nobody is pushed");
                if(touch<9)Check(touch<.03f,$"{kind}: the paws meet ({touch:0.000} m apart; {where})");
                foreach(var c in pair)((ImportedTamagochi)c.Art).LastReach.Clear();
                Check(jump<.06f && worst<=ImportedTamagochi.ArmGive+.01f,$"{kind}: nothing jumps ({jump:0.000} m a frame), every arm stays in its shoulder ({worst:0.00})");
                foreach(var c in pair)Check(Mathf.Abs(Mathf.AngleDifference(c.Art.Rotation.Y,0))<.02f && new Vector2(c.Art.Position.X,c.Art.Position.Z).Length()<.02f,$"{kind}: {c.Id} stands in its place again");
            }
            casualSocial.Asked=null;GD.Print($"MEETING_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("MEETING_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}

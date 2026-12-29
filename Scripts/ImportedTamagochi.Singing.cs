using Godot;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.4: the body, face, mouth and voice of a singing Tamagochi. One pose function for every singer (the
// garden's own singing, a pupil's attempt in class, the teacher's demonstration): the level shapes
// how sure and how expressive the movement is; a Tamagochi that cannot stand yet sings sitting. The song
// plays on the Tamagochi's own voice player (TamagochiVoice), so a song and a call of the same Tamagochi can never
// sound together; the mouth follows the voice's loudness. Everything is a lease of its owner and is
// released with it (pose, face, mouth, sound).
public partial class ImportedTamagochi
{
    // One frame of a song for the pose: k = 0..1 through the song, the mouth opening from the audio,
    // the contour of the melody (0 low … 1 high), weight = 0 at rest … 1 fully singing (eases in/out).
    internal readonly record struct SingFrame(float Time,float Mouth,float Contour,int Level,bool Sitting,float Weight,bool Breath);

    private object? songOwner;
    private Tween? songFade;
    private MeshInstance3D? mouthMesh;
    private float mouthOpen;
    private object? mouthOwner;

    internal static bool Sings(Node3D art)=>art is ImportedTamagochi model && model.songOwner!=null;

    internal static void SingPose(Node3D art,object owner,in SingFrame f)
    {
        if(!Pose(art,TamagochiPoseKind.Interaction))return;
        ApplyGait(art,0,false,false);
        CloseEyes(art,false);
        StandForAction(art);
        if(art is ImportedTamagochi m)m.alignSoles=false;
        var mastery=TamagochiCreativeSkills.Mastery(f.Level);
        float w=Mathf.Clamp(f.Weight,0,1);
        float conf=mastery.Confidence, expr=mastery.Expressiveness;
        // Beat-like sway: wide and smooth at high levels, small and uneven at low ones.
        float beat=f.Time*Mathf.Tau*.9f;
        float wobble=(1-conf)*(.6f*Mathf.Sin(f.Time*7.3f)+.4f*Mathf.Sin(f.Time*11.1f));
        float sway=(Mathf.Sin(beat)*(.025f+.045f*expr)+wobble*.018f)*w;
        float lift=(f.Contour-.5f)*(.10f+.16f*expr)*w;
        float breath=f.Breath ? .04f*w : 0;
        var head=art.FindChild("HeadPivot",true,false) as Node3D;
        var left=art.FindChild("PaddleL",true,false) as Node3D;
        var right=art.FindChild("PaddleR",true,false) as Node3D;
        if(f.Sitting)
        {
            // A Tamagochi that cannot stand yet sings sitting (the seated legs of meditation, eyes open).
            art.Position=new(0,-.025f,0);
            art.Rotation=new(-.05f-lift*.3f,0,sway*.8f);
            foreach(string side in new[]{"L","R"})
                if(art.FindChild("Foot"+side,true,false) is Node3D foot)foot.Rotation=new(-.9f,0,side=="L" ? -.12f : .12f);
        }
        else
        {
            art.Position=new(0,breath*.15f+Mathf.Max(0,Mathf.Sin(beat*2))*.006f*expr*w,0);
            art.Rotation=new(-lift*.35f-breath,0,sway);
        }
        if(head!=null)
            // Head up with the high notes, a little bow on low ones; beginners look down, unsure.
            head.Rotation=new((-lift-.05f*expr*w+(1-conf)*.12f*w)-breath*.6f,Mathf.Sin(beat*.5f)*.10f*expr*w,-sway*.8f);
        // Paws: beginners hold them close to the chest and fidget; masters open them on high notes.
        float open=Mathf.Clamp((f.Contour-.35f)*1.6f,0,1)*expr*w;
        float fidget=(1-conf)*Mathf.Sin(f.Time*9f)*.12f*w;
        if(left!=null)left.Rotation=new((-1.05f+.55f*open+fidget)*w,(.45f-.45f*open)*w,(-.30f-.75f*open)*w);
        if(right!=null)right.Rotation=new((-1.05f+.55f*open-fidget)*w,(-.45f+.45f*open)*w,(.30f+.75f*open)*w);
        SetMouth(art,owner,f.Mouth*w);
    }

    // The singer's mouth: a small dark opening on the face (it covers the mouth the Tamagochi was born with), placed under the eyes on the head (it follows every head movement) and opened
    // by the voice's loudness. One owner at a time; hidden when closed or released.
    internal static void SetMouth(Node3D art,object owner,float open)
    {
        if(art is not ImportedTamagochi model)return;
        if(model.mouthOwner!=null && !ReferenceEquals(model.mouthOwner,owner))return;
        if(model.mouthMesh==null || !GodotObject.IsInstanceValid(model.mouthMesh))
        {
            model.mouthMesh=BuildSingingMouth(art);
            if(model.mouthMesh==null)return;
        }
        model.mouthOwner=owner;
        open=Mathf.Clamp(open,0,1);
        model.mouthOpen=open;
        model.mouthMesh.Visible=open>.04f;
        if(model.bornMouth!=null)model.bornMouth.Visible=!model.mouthMesh.Visible;
        var rest=(Vector3)model.mouthMesh.GetMeta("rest");
        model.mouthMesh.Scale=new Vector3(rest.X*(.75f+.25f*open),rest.Y*(.18f+.82f*open),rest.Z);
    }
    // Under the eyes, at the front of the face: measured from the eyes and the head of this very model.
    private static MeshInstance3D? BuildSingingMouth(Node3D art)
    {
        if(art.FindChild("HeadPivot",true,false) is not Node3D head)return null;
        Aabb? eyes=null,skull=null;
        foreach(var mesh in head.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
        {
            var box=head.GlobalTransform.AffineInverse()*mesh.GlobalTransform*mesh.GetAabb();
            if(mesh.Name.ToString().Contains("Eye"))eyes=eyes?.Merge(box) ?? box;
            else if(mesh.Name.ToString().StartsWith("Head_"))skull=skull?.Merge(box) ?? box;
        }
        if(eyes is not {} e || skull is not {} h)return null;
        var eyeCentre=e.GetCenter();float front=Mathf.Sign(eyeCentre.Z-h.GetCenter().Z);if(front==0)front=1;
        float width=e.Size.X*.22f,height=e.Size.Y*.30f;
        var at=new Vector3(eyeCentre.X,e.Position.Y-height*.55f,eyeCentre.Z+front*e.Size.Z*.12f);
        var mouth=new MeshInstance3D{Name="SingingMouth",Mesh=new SphereMesh{Radius=1,Height=2,RadialSegments=16,Rings=8},Position=at,Visible=false,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride=new StandardMaterial3D{AlbedoColor=new Color("4a1f22"),Roughness=.8f,ShadingMode=BaseMaterial3D.ShadingModeEnum.PerPixel}};
        var rest=new Vector3(width,height*.5f,Mathf.Max(.006f,e.Size.Z*.08f));
        mouth.SetMeta("rest",rest);mouth.Scale=rest;
        head.AddChild(mouth);
        return mouth;
    }
    internal static void ReleaseMouth(Node3D art,object owner)
    {
        if(art is not ImportedTamagochi model || !ReferenceEquals(model.mouthOwner,owner))return;
        if(model.mouthMesh!=null && GodotObject.IsInstanceValid(model.mouthMesh))model.mouthMesh.Visible=false;
        if(model.bornMouth!=null)model.bornMouth.Visible=true;
        model.mouthOpen=0;model.mouthOwner=null;
    }
    internal static float MouthOpening(Node3D art)=>art is ImportedTamagochi {mouthMesh:{Visible:true}} model ? model.mouthOpen : 0;

    // The singing ends: back to an ordinary stand (or the seated Tamagochi keeps still), face and mouth free.
    internal static void EndSingPose(Node3D art,object owner)
    {
        ReleaseMouth(art,owner);
        ClearExpression(art,owner);
        if(art is ImportedTamagochi model && model.PoseKind!=TamagochiPoseKind.Interaction)return;
        MovePose(art,0,false,false,false,false,false,false);
    }

    // A Tamagochi that cannot stand yet, sitting still on a surface (the doctor's table, a class seat).
    internal static void SitStill(Node3D art,float time)
    {
        if(!Pose(art,TamagochiPoseKind.Interaction))return;
        ApplyGait(art,0,false,false);StandForAction(art);
        if(art is ImportedTamagochi m)m.alignSoles=false;
        art.Position=new(0,-.025f+Mathf.Sin(time*2)*.002f,0);art.Rotation=new(-.04f,0,0);
        foreach(string side in new[]{"L","R"})
        {
            if(art.FindChild("Foot"+side,true,false) is Node3D foot)foot.Rotation=new(-.9f,0,side=="L" ? -.12f : .12f);
            if(art.FindChild("Paddle"+side,true,false) is Node3D paw)paw.Rotation=new(-.25f,0,side=="L" ? -.35f : .35f);
        }
    }

    // ---- The song on the Tamagochi's own voice player ----
    private static readonly Dictionary<SongAudio,AudioStreamWav> streams=new();
    internal static AudioStreamWav StreamOf(SongAudio audio)
    {
        if(streams.TryGetValue(audio,out var stream))return stream;
        if(streams.Count>24)streams.Clear();
        stream=new AudioStreamWav{MixRate=SongAudio.Rate,Format=AudioStreamWav.FormatEnum.Format16Bits,Data=audio.Pcm16()};
        streams[audio]=stream;return stream;
    }
    internal const float SongVolumeDb=-15;
    internal static bool PlaySong(Node3D art,object owner,SongAudio audio,float volumeDb=SongVolumeDb)
    {
        if(art is not ImportedTamagochi model)return false;
        if(model.voiceAudio==null){model.voiceAudio=new(){Name="TamagochiVoice",MaxDistance=15,VolumeDb=-11};model.AddChild(model.voiceAudio);}
        model.voiceFade?.Kill();model.voiceFade=null;model.songFade?.Kill();model.songFade=null;
        model.songOwner=owner;
        var player=model.voiceAudio;
        player.Stop();
        player.Stream=StreamOf(audio);player.PitchScale=1;player.VolumeDb=volumeDb;player.UnitSize=10;
        player.Play();
        return true;
    }
    internal static bool SongPlaying(Node3D art,object owner)=>art is ImportedTamagochi model && ReferenceEquals(model.songOwner,owner) && model.voiceAudio?.Playing==true;
    // Where the song is now (seconds). The song's clock is the game's active time (the caller's
    // fallback): a pause or a slow frame cannot stretch it. While the voice is audible and close to that
    // clock, the mouth follows what is actually heard (the player's own position, mix latency included).
    internal static float SongPosition(Node3D art,object owner,float gameTime)
    {
        if(art is not ImportedTamagochi model || !ReferenceEquals(model.songOwner,owner) || model.voiceAudio is not {Playing:true} player)return gameTime;
        float heard=(float)(player.GetPlaybackPosition()+AudioServer.GetTimeSinceLastMix());
        return System.Math.Abs(heard-gameTime)<.25f ? heard : gameTime;
    }
    // Stop with a short fade (never a hard cut) and give the voice back to the calls.
    internal static void StopSong(Node3D art,object owner,float fade=.16f)
    {
        if(art is not ImportedTamagochi model || !ReferenceEquals(model.songOwner,owner))return;
        model.songOwner=null;
        if(model.voiceAudio is not {} player || !GodotObject.IsInstanceValid(player))return;
        model.songFade?.Kill();
        if(!player.Playing || !model.IsInsideTree()){player.Stop();model.songFade=null;return;}
        model.songFade=model.CreateTween();
        model.songFade.TweenProperty(player,"volume_db",-60f,fade);
        model.songFade.TweenCallback(Callable.From(()=>{if(GodotObject.IsInstanceValid(player) && model.songOwner==null){player.Stop();player.VolumeDb=-11;}}));
    }
    internal static bool VoiceBusyWithSong(Node3D art)=>art is ImportedTamagochi model && model.songOwner!=null;
}

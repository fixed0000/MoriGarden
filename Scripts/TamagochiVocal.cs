using Godot;

namespace Mori;

// Existing per-actor game caller remains the only periodic executor. Model owns the channel across editor rebinds.
internal sealed class TamagochiVocal
{
    public void Step(Node3D art,PetState state,bool sleeping,float dt,bool actionBlocked=false)
    {if(art is ImportedTamagochi model)model.StepVocal(state,sleeping,dt,actionBlocked);}
}

public partial class ImportedTamagochi
{
    private TamagochiVoicePolicy? vocal;
    private AudioStreamPlayer3D? voiceAudio;
    private Tween? voiceFade;
    private bool vocalWasSleeping;
    internal TamagochiVoicePolicy? VoiceAcrossScenes
    {
        get=>vocal;
        set { if(value!=null)vocal=value; }
    }
    internal TamagochiVocalDiagnostic? VocalDiagnostics=>vocal==null ? null : vocal.Diagnostic(personality?.VocalSignals.Count ?? 0) with { WhetherVocalIsPlaying=voiceAudio?.Playing==true };
    internal void BindVocal(string id)
    {
        vocal ??=new(id);
        if(voiceAudio==null){voiceAudio=new(){Name="TamagochiVoice",MaxDistance=15,VolumeDb=-11};AddChild(voiceAudio);}
    }
    private bool VocalAllowed(bool sleeping,out string reason)
    {
        reason="";
        if(heldExternally || sportMotionDriven){reason="Held or sport animation";return false;}
        if(sleeping)return true;
        if(PoseKind is not (TamagochiPoseKind.Idle or TamagochiPoseKind.Walk)) {reason="Protected "+PoseKind;return false;}
        if(personality?.GardenActivity?.SelectedActivity is TamagochiActivity.Play or TamagochiActivity.Socialize or TamagochiActivity.Eat or TamagochiActivity.Sleep)
        {reason="Active gameplay interaction";return false;}
        return true;
    }
    internal void StepVocal(PetState state,bool sleeping,float dt,bool actionBlocked=false)
    {
        if(vocal==null || !state.CanAct)return;
        // G.4: a song owns the voice: no call of the same Tamagochi sounds over it.
        if(songOwner!=null)actionBlocked=true;
        if(vocalWasSleeping!=sleeping){voiceFade?.Kill();voiceFade=null;voiceAudio?.Stop();vocalWasSleeping=sleeping;}
        bool allowed=VocalAllowed(sleeping,out string why);
        if(actionBlocked && !sleeping){allowed=false;why="Active social/music interaction";}
        bool important=!actionBlocked && !heldExternally && !sportMotionDriven && PoseKind is TamagochiPoseKind.Idle or TamagochiPoseKind.Walk or TamagochiPoseKind.Distress;
        var decision=vocal.Step(dt,state.Personality,state.Mood.Snapshot,sleeping,state.Glutton || state.Aggressiveness>=25,allowed,why,state.VocalSignals,state.Mood.Now,important);
        if(decision!=null)PlayVocal(decision);
    }
    internal bool PlayAnimationVoice(string cue,float start)
    {
        if(vocal==null)return false;
        if(songOwner!=null)return true; // G.4: the song keeps the voice; the cue is not voiced
        bool sleeping=personality?.Mood.Sleeping==true || PoseKind==TamagochiPoseKind.Sleep;
        var kind=cue switch {"angry"=>TamagochiVocalKind.Frustrated,"sniff"=>TamagochiVocalKind.Sad,"breath"=>TamagochiVocalKind.SleepBreath,"snore"=>TamagochiVocalKind.Snore,
            "grumble"=>TamagochiVocalKind.Grumble,"scold"=>TamagochiVocalKind.Scold,"huff"=>TamagochiVocalKind.Huff,"yelp"=>TamagochiVocalKind.Yelp,
            "coo"=>TamagochiVocalKind.Coo,"cheer"=>TamagochiVocalKind.Cheer,"sigh"=>TamagochiVocalKind.Sigh,_=>TamagochiVocalKind.Neutral};
        if(sleeping && kind is not (TamagochiVocalKind.SleepBreath or TamagochiVocalKind.Snore))return true;
        // Explicit animation calls retain their choreography, including deliberately close replies.
        var d=vocal.Request(kind,TamagochiVocalPriority.Animation,"animation:"+cue,personality?.Personality);
        if(d!=null)PlayVocal(d,start,cue=="sniff");return true;
    }
    private void PlayVocal(TamagochiVoiceDecision d,float start=0,bool sniff=false)
    {
        if(voiceAudio==null){voiceAudio=new(){Name="TamagochiVoice",MaxDistance=15,VolumeDb=-11};AddChild(voiceAudio);}
        if(songOwner!=null)return; // G.4: never over the Tamagochi's own song
        voiceFade?.Kill();voiceFade=null;songFade?.Kill();songFade=null;
        void Start()
        {
            voiceAudio.Stream=TamagochiSounds.VocalStream(d.Kind,sniff);voiceAudio.PitchScale=d.Pitch;
            voiceAudio.VolumeDb=d.Kind is TamagochiVocalKind.SleepBreath or TamagochiVocalKind.Snore ? -19 : d.Kind==TamagochiVocalKind.Sad ? -14 : -11;
            voiceAudio.Play(start);
        }
        // Explicit choreography may replace a lower voice. A bounded 8ms release avoids a hard PCM cut;
        // never add a second player or synthesize a replacement buffer.
        if(voiceAudio.Playing){voiceFade=CreateTween();voiceFade.TweenProperty(voiceAudio,"volume_db",-60f,.008);voiceFade.TweenCallback(Callable.From(Start));}
        else Start();
    }
}

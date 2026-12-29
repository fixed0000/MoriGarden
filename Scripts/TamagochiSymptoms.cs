using Godot;

namespace Mori;

// G.3B: the symptom of an illness inside the one autonomy frame of every Tamagochi (garden, expedition).
// The health record says *when* a symptom is due (TamagochiHealth.SymptomDue); this player shows it as a
// short gesture in place when the body is free: on the ground, not swimming, flying, climbing,
// answering a call, asleep, held or recovering, and with no other action than free roaming (the
// environment answers SymptomAllowed). A symptom inside the roaming action is a phase of that same
// lifecycle action (its ExecutionPhase, its navigation paused): no new action, no thought, no route.
// It holds no item and no reservation. A cure, a pick-up or any frame that does not reach it ends it
// at once, and its face and pose are released.
internal sealed class TamagochiSymptomPlayer
{
    internal string? Playing { get; private set; }
    internal float Elapsed { get; private set; }
    internal float Length { get; private set; }
    internal int Shown { get; private set; }
    internal int Cancelled { get; private set; }
    internal string LastEnd { get; private set; }="";
    internal bool Active=>Playing!=null;
    private bool steppedThisFrame,steppedLastFrame;
    private TamagochiAction? host;
    private TamagochiHealthState? shownOn;
    private string hostPhase="";

    // Start of every frame of the executor: a gesture the previous frame did not reach was interrupted
    // (picked up, petted, a fall, a reaction): it ends there, never resumes mid-way.
    internal void BeginFrame(Node3D? art)
    {
        steppedLastFrame=steppedThisFrame;steppedThisFrame=false;
        if(Active && !steppedLastFrame)Cancel(art,"interrupted");
    }

    internal void Cancel(Node3D? art,string reason)
    {
        if(!Active)return;
        Cancelled++;LastEnd=reason;Finish(art);
    }

    // True: the gesture owns this frame (the frame ends here).
    internal bool Step(in TamagochiAutonomyContext c,ITamagochiFrameEnvironment env,float dt,bool bodyFree)
    {
        var state=c.State;
        if(Active)
        {
            // A cure (doctor, editor) or a natural recovery ends the gesture on the next frame.
            if(state.Health?.Illness!=Playing || !bodyFree){Cancel(c.Visual,state.Health?.Illness!=Playing ? "illness ended" : "body busy");return false;}
            steppedThisFrame=true;
            state.Health!.ShowingSymptom=Playing;if(!ReferenceEquals(shownOn,state.Health)){if(shownOn!=null)shownOn.ShowingSymptom=null;shownOn=state.Health;}
            Elapsed+=dt;
            if(Elapsed>=Length){LastEnd="finished";Finish(c.Visual);return false;}
            ImportedTamagochi.SymptomPose(c.Visual,state.Health!.Definition!.Gesture,Elapsed/Length,this);
            return true;
        }
        if(!bodyFree || !TamagochiHealth.SymptomDue(state) || !env.SymptomAllowed)return false;
        var kind=state.Health!.Definition!;
        Playing=kind.Id;Elapsed=0;Length=kind.SymptomSeconds;Shown++;
        state.Health!.ShowingSymptom=kind.Id;shownOn=state.Health;
        TamagochiHealth.MarkSymptom(state);
        // The roaming action (if any) shows the symptom as its own phase; its route waits.
        host=env.SymptomHost;
        if(host!=null){hostPhase=host.ExecutionPhase;host.ExecutionPhase="Symptom: "+kind.Title;host.Navigation="Paused";}
        steppedThisFrame=true;
        ImportedTamagochi.SymptomPose(c.Visual,kind.Gesture,0,this);
        return true;
    }

    private void Finish(Node3D? art)
    {
        if(host is {Outcome:null} action && action.ExecutionPhase.StartsWith("Symptom: "))action.ExecutionPhase=hostPhase;
        host=null;hostPhase="";
        if(shownOn!=null)shownOn.ShowingSymptom=null;
        shownOn=null;
        Playing=null;Elapsed=Length=0;
        if(art!=null && GodotObject.IsInstanceValid(art))ImportedTamagochi.EndSymptomPose(art,this);
    }

    internal object Snapshot()=>new{playing=Playing,elapsed=Elapsed,length=Length,shown=Shown,cancelled=Cancelled,lastEnd=LastEnd};
}

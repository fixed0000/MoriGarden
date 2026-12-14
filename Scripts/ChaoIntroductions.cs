using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

internal sealed class ChaoIntroductions
{
    internal sealed record Candidate(string Id,CharacterBody3D Actor,Node3D Art,PetState Pet);
    private enum Phase { Look, Recognition, Alert, Approach, Talk, Raise, Shake, Lower, Wait }
    private sealed class Meeting(Candidate a,Candidate b)
    {
        public Candidate A=a, B=b;
        public Phase Stage;
        public float Time;
        public int Sounds;
        // Each Chao's right paw is held by the handshake from raising it until it is lowered again.
        public ChaoGripHolder? GripA, GripB;
    }
    private void Handshake(Meeting pair,bool first,Vector3 point,float weight)
    {
        var member=first ? pair.A : pair.B;
        var holder=first ? pair.GripA??=new(pair,ChaoGrip.Hands.Right) : pair.GripB??=new(pair,ChaoGrip.Hands.Right);
        if(session?.MemberFor(member.Id)?.Action is not {} action || holder.Hold(member.Art,action) is not {} grip)return;
        ImportedChao.HandshakePose(member.Art,point,weight,grip);
    }
    private static void LetGo(Meeting pair){pair.GripA?.Release();pair.GripB?.Release();}

    private Meeting? meeting;
    private ChaoSharedAction? session;
    private float scan;

    // Distance between the two Chao when they shake paws: close enough for both paws to meet
    // at HandPoint with their natural arm length (ImportedChao.ReachPaw never stretches an arm).
    internal const float ShakeDistance=.36f;
    internal static Vector3 HandPoint(Vector3 a,Vector3 b,float shakeTime=float.NaN)=>
        (a+b)*.5f+Vector3.Up*(.145f+(float.IsNaN(shakeTime) ? 0 : Mathf.Sin(shakeTime*23)*.026f));

    public bool Active => meeting!=null;

    public bool Uses(CharacterBody3D actor) => meeting!=null && (meeting.A.Actor==actor || meeting.B.Actor==actor);

    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {
        if(meeting==null)return;
        if(meeting.A.Actor==actor)meeting.A=meeting.A with { Pet=state,Art=art };
        if(meeting.B.Actor==actor)meeting.B=meeting.B with { Pet=state,Art=art };
    }

    public void Cancel(CharacterBody3D? actor=null,string reason="Introduction interrupted")=>
        End(actor,ChaoActionOutcome.Cancelled,reason);

    private void End(CharacterBody3D? actor,ChaoActionOutcome outcome,string reason,string? requester=null)
    {
        if (meeting==null || actor!=null && !Uses(actor)) return;
        if (requester==null && actor!=null) requester=meeting.A.Actor==actor ? meeting.A.Id : meeting.B.Id;
        ChaoDecisionEngine.CancelThought(meeting.A.Pet,this,reason);
        ChaoDecisionEngine.CancelThought(meeting.B.Pet,this,reason);
        LetGo(meeting);
        ResetPose(meeting.A);
        ResetPose(meeting.B);
        meeting=null;
        var ending=session;session=null;ending?.FinishFor(requester,outcome,reason);
        scan=2.5f;
    }

    internal bool CanStart(PetState owner,Candidate a,Candidate b)=>meeting==null && a.Pet.CanAct && b.Pet.CanAct && a.Actor!=b.Actor && owner.SocialLink(a.Id,b.Id)?.Introduced!=true && CanSee(a.Actor,b.Actor);
    internal bool TryStart(PetState owner,Candidate a,Candidate b)
    {
        if(!CanStart(owner,a,b))return false;
        session=ChaoSharedGarden.StartPair(a,b,"Introduction",nameof(ChaoIntroductions),(member,outcome,reason)=>End(null,outcome,reason,member.ChaoId));
        if(session==null)return false;
        // A refused confirmation already rolled the session back; nothing physical started yet.
        if(!session.Confirm(ChaoActionPhase.Approaching,Phase.Look.ToString())){session=null;return false;}
        meeting=new(a,b);return true;
    }
    public void Advance(float dt,PetState owner,Func<IReadOnlyList<Candidate>> available,Action save,bool allowStart=true)
    {
        if (meeting==null)
        {
            if(!allowStart)return;
            scan-=dt;
            if (scan>0) return;
            scan=.45f;
            var candidates=available();
            for (int i=0;i<candidates.Count && meeting==null;i++)
                for (int j=i+1;j<candidates.Count;j++)
                {
                    var a=candidates[i]; var b=candidates[j];
                    if(TryStart(owner,a,b))break;
                }
        }
        if (meeting is not { } pair) return;
        if (!GodotObject.IsInstanceValid(pair.A.Art) || !GodotObject.IsInstanceValid(pair.B.Art) ||
            (!pair.A.Pet.CanAct || !pair.B.Pet.CanAct))
        {
            Cancel(null,"Participant disappeared or cannot act");
            return;
        }
        var aBody=pair.A.Actor;
        var bBody=pair.B.Actor;
        var between=bBody.Position-aBody.Position;
        between.Y=0;
        float distance=between.Length();
        if (distance>2.8f || Mathf.Abs(aBody.Position.Y-bBody.Position.Y)>.26f) { End(null,ChaoActionOutcome.ExecutionFailed,"Partner moved out of reach"); return; }
        var toward=distance>.001f ? between/distance : Vector3.Back;
        Face(aBody,toward,dt);
        Face(bBody,-toward,dt);
        ImportedChao.AttendPeer(pair.A,pair.B,session,.27f,70);
        ImportedChao.AttendPeer(pair.B,pair.A,session,.27f,70);
        pair.Time+=dt;
        session?.Progress(pair.Stage<=Phase.Approach ? ChaoActionPhase.Approaching : ChaoActionPhase.Executing,
            pair.Stage.ToString());
        switch (pair.Stage)
        {
            case Phase.Look:
                Normal(pair.A); Normal(pair.B);
                if (pair.Time>=3)
                {
                    void Consider(Candidate candidate,Candidate peer)
                    {
                        ChaoDecisionEngine.BeginThought(candidate.Pet,this,ChaoDecisionEngine.Deliberate(candidate.Pet,
                            new("introduction","Recognize nearby Chao",.85f,.15f,
                                candidate.Pet.History.PartnerBias(peer.Id),.45f,.22f,2)));
                    }
                    Consider(pair.A,pair.B);Consider(pair.B,pair.A);
                    Next(pair,Phase.Recognition);
                }
                break;
            case Phase.Recognition:
                bool readyA=ChaoDecisionEngine.AdvanceThought(pair.A.Pet,this,dt);
                bool readyB=ChaoDecisionEngine.AdvanceThought(pair.B.Pet,this,dt);
                if(readyA)ChaoThought.Clear(pair.A.Art,pair.A.Pet,this);else ChaoThought.Present(pair.A.Art,pair.A.Pet,this);
                if(readyB)ChaoThought.Clear(pair.B.Art,pair.B.Pet,this);else ChaoThought.Present(pair.B.Art,pair.B.Pet,this);
                if(readyA && readyB)Next(pair,Phase.Alert);
                break;
            case Phase.Alert:
                ImportedChao.IdeaPose(pair.A.Art); ImportedChao.IdeaPose(pair.B.Art);
                Mood(pair.A,"!"); Mood(pair.B,"!");
                if (pair.Time>=1.4f)
                {
                    Mood(pair.A,""); Mood(pair.B,"");
                    Normal(pair.A); Normal(pair.B);
                    Next(pair,Phase.Approach);
                }
                break;
            case Phase.Approach:
                if (distance<=ShakeDistance+.005f)
                {
                    Normal(pair.A); Normal(pair.B);
                    Next(pair,Phase.Talk);
                    break;
                }
                var step=toward*Mathf.Min(dt*.68f,(distance-ShakeDistance)*.5f);
                aBody.MoveAndCollide(step);
                bBody.MoveAndCollide(-step);
                ImportedChao.MovePose(pair.A.Art,pair.Time*12,true,false,false,false,false,false);
                ImportedChao.MovePose(pair.B.Art,pair.Time*12,true,false,false,false,false,false);
                if (pair.Time>2.6f) End(null,ChaoActionOutcome.ExecutionFailed,"Approach timed out");
                break;
            case Phase.Talk:
                int voice=Mathf.Min(2,(int)(pair.Time/.35f));
                if (voice>=pair.Sounds)
                {
                    ChaoSounds.Play(voice%2==0 ? pair.A.Art : pair.B.Art,"voice");
                    pair.Sounds++;
                }
                if (pair.Time>=1.05f) Next(pair,Phase.Raise);
                break;
            case Phase.Raise:
            case Phase.Lower:
                float weight=Mathf.SmoothStep(0,1,Mathf.Clamp(pair.Time/.5f,0,1));
                if (pair.Stage==Phase.Lower) weight=1-weight;
                var handPoint=HandPoint(aBody.GlobalPosition,bBody.GlobalPosition);
                Handshake(pair,true,handPoint,weight);
                Handshake(pair,false,handPoint,weight);
                if (pair.Time>=.5f)
                {
                    if (pair.Stage==Phase.Raise) Next(pair,Phase.Shake);
                    else { LetGo(pair); Mood(pair.A,"",true); Mood(pair.B,"",true); Next(pair,Phase.Wait); }
                }
                break;
            case Phase.Shake:
                var grip=HandPoint(aBody.GlobalPosition,bBody.GlobalPosition,pair.Time);
                Handshake(pair,true,grip,1);
                Handshake(pair,false,grip,1);
                if (pair.Time>=2.6f)
                {
                    var link=owner.SocialLink(pair.A.Id,pair.B.Id,create:true)!;
                    if (!link.Introduced)
                    {
                        link.Met=link.Introduced=true;
                        link.Score=Math.Clamp(link.Score+4+(pair.A.Pet.Sociability+pair.B.Pet.Sociability)/38,-100,100);
                        ChaoExperience.Together(owner,pair.A.Id,pair.A.Pet,pair.B.Id,pair.B.Pet,ChaoMemoryKind.Introduction,"introduction","garden",false);
                        pair.A.Pet.SocialSelection.LastCompletedPartner=pair.B.Id;
                        pair.B.Pet.SocialSelection.LastCompletedPartner=pair.A.Id;
                        save();
                    }
                    Mood(pair.A,"",true);
                    Mood(pair.B,"",true);
                    Next(pair,Phase.Lower);
                }
                break;
            case Phase.Wait:
                if (pair.Time>=2) End(null,ChaoActionOutcome.Success,"Handshake completed");
                break;
        }
    }

    private static bool CanSee(CharacterBody3D a,CharacterBody3D b)
    {
        if (a.Position.DistanceTo(b.Position)>1.95f || Mathf.Abs(a.Position.Y-b.Position.Y)>.16f) return false;
        return ChaoPerception.SeesPeer(a,b);
    }

    private static void Face(CharacterBody3D actor,Vector3 toward,float dt)
    {
        float target=Mathf.Atan2(toward.X,toward.Z);
        actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,target,1-Mathf.Exp(-11*dt)),0);
    }

    private static void Next(Meeting pair,Phase stage) { pair.Stage=stage; pair.Time=0; }
    private void Mood(Candidate member,string? glyph,bool happy=false)
    {
        if(session?.MemberFor(member.Id)?.Action is {} action)
            member.Art.GetNodeOrNull<EmotionOrb>("MoodOrb")?.SetIdea(this,glyph,happy,action);
    }
    private static void Normal(Candidate member) =>
        ImportedChao.MovePose(member.Art,0,false,false,false,false,false,false);

    private void ResetPose(Candidate member)
    {
        if (!GodotObject.IsInstanceValid(member.Art)) return;
        Mood(member,null);
        Normal(member);
    }
}

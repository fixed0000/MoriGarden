using Godot;

namespace Mori;

internal sealed class TamagochiDistress
{
    private bool bounced, wokeWhileHeld, thrown;
    // The side of a thing a thrown one has struck (a wall, a tree, a stone; not the ground), until it is asked for.
    private Vector3? struck;
    internal Vector3? TakeStrike(){var side=struck;struck=null;return side;}
    private float lying, reacting, wakeUpset, sulking, waterUpset;

    public bool Upset => bounced || lying>0 || reacting>0 || wakeUpset>0 || sulking>0 || waterUpset>0;
    // Why, for the face diagnostics: every upset here has a concrete cause and an end.
    internal string Why=>bounced || lying>0 || reacting>0 ? "Thrown and fell" : sulking>0 ? "Sulking after being woken" : waterUpset>0 ? "Thrown into the water" : wakeUpset>0 ? "Woken by being picked up" : "";
    internal float Remaining=>bounced ? 0 : Mathf.Max(Mathf.Max(lying+(lying>0 ? 2.4f : 0),reacting),Mathf.Max(wakeUpset,Mathf.Max(sulking,waterUpset)));
    public bool Busy => lying>0 || reacting>0 || sulking>0;

    internal TamagochiDistress BetweenScenes()
    {
        var copy=(TamagochiDistress)MemberwiseClone();
        copy.bounced=copy.thrown=false;
        return copy;
    }

    public void Reset()
    {
        bounced=wokeWhileHeld=thrown=false;
        lying=reacting=wakeUpset=sulking=waterUpset=0;
    }

    public void Tick(float dt)
    {
        wakeUpset=Mathf.Max(0,wakeUpset-dt);
        waterUpset=Mathf.Max(0,waterUpset-dt);
    }

    // The reaction of the garden executors to a pickup. WakeDisturbed itself is raised once by the
    // shared rest contract (TamagochiCarryState.PickUp → TamagochiRestCycle.Interrupt), not here.
    public void PickUp(Node3D art,bool wasSleeping)
    {
        lying=reacting=0;
        ImportedTamagochi.StopCrying(art);
        if (wasSleeping) wakeUpset=60;
        wokeWhileHeld |= wasSleeping || sulking>0;
        sulking=0;
    }

    public void PutDown()
    {
        if (!wokeWhileHeld) return;
        wokeWhileHeld=false;
        sulking=Mathf.Lerp(30,60,GD.Randf());
    }

    public void BeginThrow()
    {
        thrown=true;
        bounced=wokeWhileHeld=false;
        lying=reacting=sulking=0;
    }

    public bool ThrowStep(CharacterBody3D body,Node3D art,ref Vector3 velocity,float dt,bool hasPond,PetState? state=null)
    {
        velocity+=Vector3.Down*18*dt;
        // In the air after a throw: the throw owns the body until the Tamagochi lands.
        using(var pose=ImportedTamagochi.Authorize(art,this,TamagochiPoseKind.Air,()=>thrown,"Thrown"))
            if(pose.Granted && ImportedTamagochi.Pose(art,TamagochiPoseKind.Air))art.Rotation=new(.45f,0,Mathf.Sin(velocity.Y)*.22f);
        Vector3 travel=velocity*dt;
        float pondEntry=TamagochiBody.PondEntryRootY(body);
        if (hasPond && travel.Y<0 && body.Position.Y+travel.Y<=pondEntry)
        {
            float fraction=Mathf.Clamp((pondEntry-body.Position.Y)/travel.Y,0,1);
            Vector3 entry=travel*fraction;
            if (TamagochiBody.InPond(body,body.Position+entry) &&
                body.MoveAndCollide(entry,testOnly:true)==null)
            {
                body.MoveAndCollide(entry);
                velocity=Vector3.Zero;
                bounced=thrown=false;
                waterUpset=5;
                return true;
            }
        }
        var hit=body.MoveAndCollide(travel);
        if (hit==null) return false;
        var normal=hit.GetNormal();
        if(normal.Y<.6f && -velocity.Dot(normal)>1.2f)struck=normal;
        if (!bounced)
        {
            bounced=true;
            state?.ObserveEvent(TamagochiStateEvent.Frightened,"throw-impact");
            (art.FindChild("MoodOrb",true,false) as EmotionOrb)?.SetDistressed(true,"Thrown and fell");
            velocity=velocity.Bounce(normal)*.31f;
            velocity.Y=Mathf.Clamp(velocity.Y,2.15f,3.5f);
            return false;
        }
        if (normal.Y<.55f)
        {
            velocity=velocity.Slide(normal);
            return false;
        }
        velocity=Vector3.Zero;
        bounced=thrown=false;
        lying=3;
        using(var pose=ImportedTamagochi.Authorize(art,this,TamagochiPoseKind.Distress,()=>lying>0 || reacting>0,"Landing after a throw"))
            if(pose.Granted)FaceDown(art);
        return true;
    }

    private static void FaceDown(Node3D art)
    {
        if(!ImportedTamagochi.Pose(art,TamagochiPoseKind.Distress))return;
        ImportedTamagochi.Gait(art,0,false,false);
        art.RotationDegrees=new(90,0,0);
        art.Position=Vector3.Up*.16f;
    }

    public bool HoldPose(Node3D art,PetState tamagochi,float dt)
    {
        if (lying>0 || reacting>0)
        {
            // Lying after the landing, getting up and the reaction belong to this distress until it ends.
            using var pose=ImportedTamagochi.Authorize(art,this,reacting>2 ? TamagochiPoseKind.Rise : TamagochiPoseKind.Distress,
                ()=>lying>0 || reacting>0,"Landing after a throw");
            return pose.Granted ? Reaction(art,tamagochi,dt) : Advance(dt);
        }
        if (sulking<=0) return false;
        sulking=Mathf.Max(0,sulking-dt);
        ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        return true;
    }

    // A higher authority (the player's carry) holds the body: the distress only keeps its time.
    private bool Advance(float dt)
    {
        if (lying>0) { lying=Mathf.Max(0,lying-dt); if (lying==0) reacting=2.4f; }
        else reacting=Mathf.Max(0,reacting-dt);
        return true;
    }

    private bool Reaction(Node3D art,PetState tamagochi,float dt)
    {
        if (lying>0)
        {
            FaceDown(art);
            lying=Mathf.Max(0,lying-dt);
            if (lying==0) reacting=2.4f;
            return true;
        }
        if (reacting>0)
        {
            if (reacting>2)
            {
                float flat=Mathf.SmoothStep(0,1,(reacting-2)/.4f);
                ImportedTamagochi.StandUpPose(art,Quaternion.FromEuler(new(Mathf.Pi/2,0,0)),Vector3.Up*.16f,1-flat);
                reacting=Mathf.Max(2,reacting-dt);
                return true;
            }
            art.Position=Vector3.Up*.034f;
            if (tamagochi.Aggressiveness>=25)
            {
                ImportedTamagochi.ReceivePose(art,.64f);
                art.Rotation=new(.24f,Mathf.Sin(reacting*19)*.15f,0);
            }
            else ImportedTamagochi.CryPose(art,reacting);
            reacting=Mathf.Max(0,reacting-dt);
            if (reacting==0) ImportedTamagochi.StopCrying(art);
            return true;
        }
        return false;
    }
}

using Godot;

namespace Mori;

internal sealed class FruitReaction
{
    private enum Stage { Idle, Confused, Alert, Chase, Beg, Waiting, Upset }
    private Stage stage;
    private float remaining, cooldown, gait;
    private Vector3 lastCarrier;
    public bool Busy => stage!=Stage.Idle;
    public bool IsConfused => stage==Stage.Confused;
    public bool AnticipatesFruit => stage is Stage.Alert or Stage.Chase or Stage.Beg or Stage.Waiting;
    public bool CanAcceptFruit(PetState chao) =>
        stage!=Stage.Alert && (stage!=Stage.Idle || cooldown>0 || !WantsFruit(chao));

    private static bool WantsFruit(PetState chao) =>
        chao.Fullness<=32 || (chao.Glutton && chao.Fullness<97);

    public void Confuse()
    {
        bool eager=AnticipatesFruit;
        stage=eager ? Stage.Waiting : Stage.Confused;
        remaining=eager ? 5 : ChaoThought.Minimum;
    }

    public void Interrupt(Node3D art)
    {
        if (stage!=Stage.Idle) ImportedChao.EndThink(art);
        if (stage==Stage.Upset && art.FindChild("MoodOrb",true,false) is EmotionOrb orb) orb.SetUpset(false);
        ImportedChao.StopCrying(art);
        stage=Stage.Idle;
        cooldown=0;
    }

    public bool Step(CharacterBody3D actor,Node3D art,PetState chao,ChaoMotion motion,
        Vector3? fruitCarrier,float dt)
    {
        var orb=art.FindChild("MoodOrb",true,false) as EmotionOrb;
        if (motion.Airborne || (stage!=Stage.Chase && GardenArt.IsPondWater(actor.Position))) return false;
        if (fruitCarrier==null) cooldown=0;
        else cooldown=Mathf.Max(0,cooldown-dt);
        if (stage==Stage.Idle)
        {
            if (cooldown>0 || fruitCarrier is not Vector3 carrier || actor.Position.DistanceTo(carrier)>6 ||
                !WantsFruit(chao)) return false;
            // (U.5) The same physical sight as every other Chao: from this model's eyes to the fruit held up.
            if (!ChaoPerception.Check(actor,carrier+Vector3.Up*.8f).Visible) return false;
            stage=Stage.Alert;
            remaining=.65f;
            lastCarrier=carrier;
        }
        remaining-=dt;
        if (stage==Stage.Confused)
        {
            ImportedChao.MovePose(art,0,false,false,false,false,false,false);
            if (remaining<=0) Interrupt(art);
            return true;
        }
        if (stage==Stage.Waiting)
        {
            ImportedChao.MovePose(art,0,false,false,false,false,false,false);
            if (remaining<=0) Disappoint(chao,art);
            return true;
        }
        if (stage==Stage.Upset)
        {
            orb?.SetUpset(true);
            if (chao.Crybaby)
            {
                using var pose=ImportedChao.Authorize(art,this,ChaoPoseKind.Distress,()=>stage==Stage.Upset,"Fruit disappointment");
                if(pose.Granted)ImportedChao.CryPose(art,remaining);
            }
            if (remaining<=0) { stage=Stage.Idle; cooldown=20; ImportedChao.StopCrying(art); }
            return true;
        }
        if (fruitCarrier is not Vector3 target)
        {
            Confuse();
            return true;
        }
        Vector3 direction=target-actor.Position; direction.Y=0;
        var previous=lastCarrier-actor.Position; previous.Y=0;
        lastCarrier=target;
        if ((stage is Stage.Alert or Stage.Chase) && direction.Length()>1.5f &&
            direction.Length()-previous.Length()>1.6f*dt)
        {
            Confuse();
            return true;
        }
        if (stage==Stage.Alert)
        {
            if (direction.LengthSquared()>.01f) actor.Rotation=new(0,Mathf.Atan2(direction.X,direction.Z),0);
            orb?.SetAlert(true);
            ImportedChao.ReceivePose(art,.45f);
            if (remaining<=0) { orb?.SetAlert(false); stage=Stage.Chase; remaining=8; }
        }
        else if (stage==Stage.Chase)
        {
            if (direction.Length()<1.27f) { stage=Stage.Beg; remaining=10; }
            else if (remaining<=0 || direction.Length()>6) Confuse();
            else
            {
                bool water=motion.IsSwimmingAt(actor.Position);
                var route=motion.RouteOffUpperPlatform(actor.Position,target)-actor.Position;
                route.Y=0;
                bool moving=motion.Step(actor,route,chao,true,water,dt,true,out _);
                water=motion.IsSwimmingAt(actor.Position);
                gait+=dt*(water ? 7 : 15);
                ImportedChao.MovePose(art,gait,moving,water,ChaoTraversalProfile.CanSwim(chao),motion.Sprinting,motion.Airborne,motion.GuidedFlight);
            }
        }
        else if (stage==Stage.Beg)
        {
            if (direction.LengthSquared()>.01f) actor.Rotation=new(0,Mathf.Atan2(direction.X,direction.Z),0);
            ImportedChao.ReceivePose(art,.68f+.24f*Mathf.Sin(remaining*11));
            if (direction.Length()>2.2f) Confuse();
            else if (remaining<=0) Disappoint(chao,art);
        }
        return true;
    }

    private void Disappoint(PetState chao,Node3D art)
    {
        ImportedChao.EndThink(art);
        stage=Stage.Upset; remaining=4.5f;
        chao.Joy=Mathf.Max(0,chao.Joy-4);
        chao.ChangeRelationship(-.35f);
        chao.Bond=Mathf.Max(0,chao.Bond-1);
    }
}

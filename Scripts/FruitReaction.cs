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
    public bool CanAcceptFruit(PetState tamagochi) =>
        stage!=Stage.Alert && (stage!=Stage.Idle || cooldown>0 || !WantsFruit(tamagochi));

    private static bool WantsFruit(PetState tamagochi) =>
        tamagochi.Fullness<=32 || (tamagochi.Glutton && tamagochi.Fullness<97);

    public void Confuse()
    {
        bool eager=AnticipatesFruit;
        stage=eager ? Stage.Waiting : Stage.Confused;
        remaining=eager ? 5 : TamagochiThought.Minimum;
    }

    public void Interrupt(Node3D art)
    {
        if (stage!=Stage.Idle) ImportedTamagochi.EndThink(art);
        if (stage==Stage.Upset && art.FindChild("MoodOrb",true,false) is EmotionOrb orb) orb.SetUpset(false);
        ImportedTamagochi.StopCrying(art);
        stage=Stage.Idle;
        cooldown=0;
    }

    public bool Step(CharacterBody3D actor,Node3D art,PetState tamagochi,TamagochiMotion motion,
        Vector3? fruitCarrier,float dt)
    {
        var orb=art.FindChild("MoodOrb",true,false) as EmotionOrb;
        if (motion.Airborne || (stage!=Stage.Chase && GardenArt.IsPondWater(actor.Position))) return false;
        if (fruitCarrier==null) cooldown=0;
        else cooldown=Mathf.Max(0,cooldown-dt);
        if (stage==Stage.Idle)
        {
            if (cooldown>0 || fruitCarrier is not Vector3 carrier || actor.Position.DistanceTo(carrier)>6 ||
                !WantsFruit(tamagochi)) return false;
            // (U.5) The same physical sight as every other Tamagochi: from this model's eyes to the fruit held up.
            if (!TamagochiPerception.Check(actor,carrier+Vector3.Up*.8f).Visible) return false;
            stage=Stage.Alert;
            remaining=.65f;
            lastCarrier=carrier;
        }
        remaining-=dt;
        if (stage==Stage.Confused)
        {
            ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
            if (remaining<=0) Interrupt(art);
            return true;
        }
        if (stage==Stage.Waiting)
        {
            ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
            if (remaining<=0) Disappoint(tamagochi,art);
            return true;
        }
        if (stage==Stage.Upset)
        {
            orb?.SetUpset(true);
            if (tamagochi.Crybaby)
            {
                using var pose=ImportedTamagochi.Authorize(art,this,TamagochiPoseKind.Distress,()=>stage==Stage.Upset,"Fruit disappointment");
                if(pose.Granted)ImportedTamagochi.CryPose(art,remaining);
            }
            if (remaining<=0) { stage=Stage.Idle; cooldown=20; ImportedTamagochi.StopCrying(art); }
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
            ImportedTamagochi.ReceivePose(art,.45f);
            if (remaining<=0) { orb?.SetAlert(false); stage=Stage.Chase; remaining=8; }
        }
        else if (stage==Stage.Chase)
        {
            if (direction.Length()<1.27f) { stage=Stage.Beg; remaining=10; }
            else if (remaining<=0 || direction.Length()>6) Confuse();
            else
            {
                bool water=motion.IsSwimmingAt(actor);
                var route=motion.RouteOffUpperPlatform(actor.Position,target)-actor.Position;
                route.Y=0;
                bool moving=motion.Step(actor,route,tamagochi,true,water,dt,true,out _);
                water=motion.IsSwimmingAt(actor);
                gait+=dt*(water ? 7 : 15);
                ImportedTamagochi.MovePose(art,gait,moving,water,TamagochiTraversalProfile.CanSwim(tamagochi),motion.Sprinting,motion.Airborne,motion.GuidedFlight);
            }
        }
        else if (stage==Stage.Beg)
        {
            if (direction.LengthSquared()>.01f) actor.Rotation=new(0,Mathf.Atan2(direction.X,direction.Z),0);
            ImportedTamagochi.ReceivePose(art,.68f+.24f*Mathf.Sin(remaining*11));
            if (direction.Length()>2.2f) Confuse();
            else if (remaining<=0) Disappoint(tamagochi,art);
        }
        return true;
    }

    private void Disappoint(PetState tamagochi,Node3D art)
    {
        ImportedTamagochi.EndThink(art);
        stage=Stage.Upset; remaining=4.5f;
        tamagochi.Upset(TamagochiUpset.FruitDisappointment);
    }
}

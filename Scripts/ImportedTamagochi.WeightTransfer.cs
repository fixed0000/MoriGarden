using Godot;

namespace Mori;

public partial class ImportedTamagochi
{
    private float sampleAt=-1, lastElevation, liftSpeed, landingAge=1, landingLoad;
    private bool jumping;

    // Called only inside the accepted MovePose. Sample elevation once per presentation
    // frame so repeated visual requests cannot advance the arc or landing.
    private void WeightTransfer(float phase,bool stepping,bool sprint,bool air,bool specialised)
    {
        if(GetParent() is not Node3D actor)return;
        float elapsed=presentationClock-sampleAt;
        if(elapsed>0)
        {
            float y=actor.GlobalPosition.Y;
            bool continuous=sampleAt>=0 && elapsed<.12f && Mathf.Abs(y-lastElevation)<.6f;
            if(!continuous || specialised){landingAge=1;liftSpeed=0;}
            else if(air)liftSpeed=Mathf.Lerp(liftSpeed,(y-lastElevation)/elapsed,1-Mathf.Exp(-32*elapsed));
            else if(jumping){landingAge=0;landingLoad=Mathf.Clamp(-liftSpeed/5,0,1);liftSpeed=0;}
            else landingAge=Mathf.Min(1,landingAge+elapsed/.32f);
            jumping=air && !specialised;
            sampleAt=presentationClock;
            lastElevation=y;
        }
        if(specialised || TamagochiGrip.Owned(this))return;
        var chin=FindChild("HeadPivot",true,false) as Node3D;
        if(air)
        {
            float up=Mathf.SmoothStep(0,4,liftSpeed),down=Mathf.SmoothStep(0,4,-liftSpeed);
            RotationDegrees=new(9+12*up-14*down,0,3*(up-down));
            if(chin!=null)chin.RotationDegrees=new(-15*up+18*down,0,0);
            for(int side=-1;side<=1;side+=2)
            {
                string id=side<0 ? "L" : "R";
                if(FindChild("Foot"+id,true,false) is Node3D foot && feet.TryGetValue(foot,out var rest))
                {
                    foot.Position=rest+new Vector3(0,.021f*(1-down),side*.019f*(1-down));
                    foot.Rotation=new(.21f*up-side*.38f*(1-down)-.08f*down,0,0);
                }
                if(FindChild("Paddle"+id,true,false) is Node3D paw)
                    paw.Rotation=new(-.52f*up+.28f*down,0,side*(1.12f-.6f*up+.22f*down));
            }
            return;
        }
        float absorb=landingLoad*Mathf.Sin(Mathf.Pi*Mathf.Sqrt(landingAge));
        if(!stepping && absorb<.001f)return;
        float sway=stepping ? Mathf.Sin(phase) : 0;
        float yaw=stepping ? Mathf.Cos(phase) : 0;
        // Keep the contact patch flat. At walk speed the head leads the shift,
        // and the outside arm counterbalances it without rolling the planted sole.
        if(absorb>0 || sprint)
            RotationDegrees+=new Vector3(13*absorb+(stepping ? 3*Mathf.Sin(2*phase) : 0),3*yaw,-3*sway);
        if(chin!=null)chin.RotationDegrees+=new Vector3(-8*absorb-(stepping && sprint ? 14 : 0)
            +(stepping ? 2*Mathf.Sin(phase*2-.6f) : 0),-3*yaw,3*sway);
        if(!sprint && stepping)
        {
            foreach(int side in new[]{-1,1})
                if(FindChild(side<0 ? "PaddleL" : "PaddleR",true,false) is Node3D arm)
                    arm.Rotation+=new Vector3(side*.12f*sway,0,side*.08f+.065f*sway);
        }
    }
}

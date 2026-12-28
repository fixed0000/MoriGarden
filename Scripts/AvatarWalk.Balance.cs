using Godot;

namespace Mori;

// Visual state only. The motor supplies displacement and support, gameplay owns all contacts.
internal sealed partial class AvatarWalk
{
    private sealed class Sole
    {
        internal Vector3? Plant;
        internal Vector3 Normal=Vector3.Up;
        internal float Height, Roll;
        internal Vector3 Target;
    }
    private readonly Sole[] feet={new(),new()};
    private MeshInstance3D? face;
    private int blink;
    private float supportDrop, clock, nextBlink=2.8f, pivot, turnTravel, lean, twist, bank, look;
    private float impact,lastYaw, turn, fall, land, impulse;
    private Vector3? lastPosition;
    private float restTime, scan, stretch, stopAge=1, brake, lead=1, ascent, descent;
    private bool moving, secondIdle;
    internal float ScanWeight=>scan;
    internal float StretchWeight=>stretch;

    // Secondary motion is driven by the motor. It never delays input or consumes gameplay RNG.
    private void Phrasing(float dt,float speed,bool grounded,float vertical,bool busy)
    {
        bool travel=speed>.16f || turnTravel>.002f;
        if(moving && !travel && grounded)
        {
            brake=Mathf.Clamp(stepSpeed/4,0,1);
            stopAge=0;
        }
        moving=travel;
        stopAge=travel || !grounded ? 1 : Mathf.Min(1,stopAge+dt/.57f);
        if(grounded)lead=Mathf.Cos(phase-Contact*Mathf.Pi)>0 ? -1 : 1;
        ascent=Mathf.SmoothStep(0,5,vertical);
        descent=Mathf.SmoothStep(0,5,-vertical);
        bool quiet=!travel && grounded && !busy;
        if(!quiet && restTime>(secondIdle ? 10.4f : 8.6f))secondIdle=!secondIdle;
        restTime=quiet ? restTime+dt : 0;
        if(restTime>13.8f){secondIdle=!secondIdle;restTime=0;}
        float t=restTime-(secondIdle ? 9.4f : 7.6f);
        float envelope=Mathf.SmoothStep(0,.92f,t)*(1-Mathf.SmoothStep(2.15f,3.42f,t));
        scan=Mathf.MoveToward(scan,secondIdle ? 0 : envelope,dt*5);
        stretch=Mathf.MoveToward(stretch,secondIdle ? envelope : 0,dt*5);
    }

    internal void ClearSupport()=>lastPosition=null;

    internal void BindFace(MeshInstance3D mesh)
    {
        int index=mesh.FindBlendShapeByName("blink");
        if(index>=0){face=mesh;blink=index;}
    }

    private void TrackMotion(CharacterBody3D? body,float dt,float speed,bool grounded,float vertical)
    {
        clock+=dt;
        if(clock>nextBlink+.11f)nextBlink=clock+4.1f+1.6f*Mathf.Sin(clock*1.22f);
        face?.SetBlendShapeValue(blink,1-Mathf.SmoothStep(.008f,.10f,Mathf.Abs(clock-nextBlink)));
        float yaw=body?.GlobalRotation.Y ?? 0;
        Vector3 at=body?.GlobalPosition ?? Vector3.Zero;
        bool reset=lastPosition is not Vector3 previous || previous.DistanceTo(at)>.65f;
        float delta=reset ? 0 : Mathf.AngleDifference(lastYaw,yaw);
        if(reset)
        {
            foreach(var foot in feet){foot.Plant=null;foot.Normal=Vector3.Up;foot.Height=0;}
            restTime=scan=stretch=brake=0;moving=secondIdle=false;
            supportDrop=land=fall=turn=pivot=jumpArms=amplitude=stepSpeed=impact=runBlend=impulse=0;
        }
        lastPosition=at;
        lastYaw=yaw;
        turnTravel=Mathf.Abs(delta)*.21f;
        turn=Mathf.Lerp(turn,Mathf.Clamp(delta/Mathf.Max(.001f,dt)*.13f,-1,1),1-Mathf.Exp(-13*dt));
        pivot=Mathf.MoveToward(pivot,Mathf.Min(1,turnTravel*32),dt*6);
        impulse=Mathf.Lerp(impulse,Mathf.Clamp((speed-stepSpeed)*.043f,-.12f,.12f),1-Mathf.Exp(-18*dt));
        if(grounded){if(fall>0)land=1;impact=Mathf.Max(impact,Mathf.Clamp(fall/9,0,1));fall=0;}
        else fall=Mathf.Max(fall,-vertical);
    }

    private void Balance(float dt,bool carrying)
    {
        float beat=phase-Contact*Mathf.Pi;
        float sway=Mathf.Cos(beat)*amplitude;
        float calm=(1-amplitude)*(1-jumpArms);
        float breath=Mathf.Sin(clock*1.65f+.34f*Mathf.Sin(clock*.39f));
        float settle=land*(1-land)*4*impact;
        if(land<=0)impact=0;
        land=Mathf.MoveToward(land,0,dt*4);
        float load=carrying ? .6f : 1;
        float recoil=brake*Mathf.Sin(stopAge*Mathf.Tau)*Mathf.Pow(1-stopAge,2);
        float yaw=.105f*Mathf.Sin(beat)*amplitude+.10f*scan+.07f*recoil*lead;
        float shift=.032f*scan-.014f*stretch+.024f*recoil*lead+.022f*sway+.012f*calm*Mathf.Sin(clock*.96f);
        float sink=.009f+.036f*amplitude+.014f*Mathf.Cos(2*phase-.9f)*amplitude+.066f*settle
            +.034f*recoil+.009f*scan-.006f*stretch+.025f*Mathf.Abs(impulse)*6-.003f*breath*calm;
        if(joints.TryGetValue("spine",out int root))
        {
            skeleton.SetBonePosePosition(root,skeleton.GetBoneRest(root).Origin+new Vector3(shift,-sink,0)*LegScale);
            AimRotation("spine",Quaternion.FromEuler(new(0,yaw,-shift)));
        }
        lean=load*(amplitude*(.055f+.19f*runBlend)+impulse)+.14f*recoil-.075f*stretch+.11f*jumpArms*(1-descent)+.17f*settle+.012f*breath;
        twist=(-yaw+turn*.15f)*load+.31f*scan;
        bank=-.025f*sway-turn*.12f;
        look=.62f*scan+turn*.28f+calm*.16f*Mathf.Sin(clock*.86f)*Mathf.SmoothStep(.62f,1,Mathf.Sin(clock*.49f));
    }

    private Vector3 Support(Sole foot,CharacterBody3D? body,string side,Vector3 offset,bool stance,float dt)
    {
        if(body==null)return offset;
        var rest=skeleton.GetBoneGlobalRest(joints["Foot"+side]).Origin;
        var point=skeleton.ToGlobal(rest+offset);
        if(!stance || foot.Plant is Vector3 old && old.DistanceTo(point)>.16f)foot.Plant=null;
        if(stance)
        {
            foot.Plant??=point;
            offset+=skeleton.GlobalBasis.Inverse()*((foot.Plant.Value-point) with {Y=0});
            point=foot.Plant.Value;
        }
        point.Y=body.GlobalPosition.Y;
        var ray=PhysicsRayQueryParameters3D.Create(point+Vector3.Up*.32f,point-Vector3.Up*.34f,1,new(){body.GetRid()});
        var hit=body.GetWorld3D().DirectSpaceState.IntersectRay(ray);
        Vector3 normal=Vector3.Up;
        float height=0;
        if(hit.Count>0 && ((Vector3)hit["normal"]).Y>.58f)
        {
            normal=(Vector3)hit["normal"];
            height=Mathf.Clamp(((Vector3)hit["position"]).Y-point.Y,-.18f,.24f);
        }
        foot.Normal=foot.Normal.Lerp(Vector3.Up.Lerp(skeleton.GlobalBasis.Inverse()*normal,1-jumpArms),1-Mathf.Exp(-22*dt)).Normalized();
        // Limit downhill extension during running, when contact is brief.
        float descent=Mathf.Lerp(.17f,.045f,runBlend);
        foot.Height=Mathf.Max(-descent,stance ? height : Mathf.MoveToward(foot.Height,height,dt*2));
        return offset+Vector3.Up*foot.Height;
    }
}

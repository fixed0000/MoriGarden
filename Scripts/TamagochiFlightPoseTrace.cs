using Godot;

namespace Mori;

// Used by the scene audits after both the executor and presentation updates.
internal sealed class TamagochiFlightPoseTrace
{
    private Transform3D? left, right;
    internal int Samples { get; private set; }
    internal float LegDrift { get; private set; }
    internal float BodyError { get; private set; }
    internal float HeadError { get; private set; }
    internal float WingPeak { get; private set; }
    internal float WingAsymmetry { get; private set; }

    internal void Sample(ImportedTamagochi model,bool guided)
    {
        if(!guided || model.FlightWeight<1){left=right=null;return;}
        var l=(Node3D)model.FindChild("FootL",true,false);
        var r=(Node3D)model.FindChild("FootR",true,false);
        var head=(Node3D)model.FindChild("HeadPivot",true,false);
        left??=l.Transform;
        right??=r.Transform;
        Samples++;
        LegDrift=Mathf.Max(LegDrift,Mathf.Max(Error(left.Value,l.Transform),Error(right.Value,r.Transform)));
        BodyError=Mathf.Max(BodyError,Mathf.Abs(model.RotationDegrees.X-ImportedTamagochi.FlightBodyPitchDegrees));
        HeadError=Mathf.Max(HeadError,Mathf.Abs(head.RotationDegrees.X+ImportedTamagochi.FlightBodyPitchDegrees+ImportedTamagochi.FlightHeadLiftDegrees));
        if(model.WingRestTransform("WingL") is {} leftRest && model.WingRestTransform("WingR") is {} rightRest)
        {
            var wingL=(Node3D)model.FindChild("WingL",true,false);
            var wingR=(Node3D)model.FindChild("WingR",true,false);
            float a=(leftRest.Basis.Inverse()*wingL.Basis).GetEuler().Z;
            float b=(rightRest.Basis.Inverse()*wingR.Basis).GetEuler().Z;
            WingPeak=Mathf.Max(WingPeak,Mathf.Abs(a));
            WingAsymmetry=Mathf.Max(WingAsymmetry,Mathf.Abs(a+b));
        }
    }

    private static float Error(Transform3D a,Transform3D b)=>a.Origin.DistanceTo(b.Origin)+
        (a.Basis.X-b.Basis.X).Length()+(a.Basis.Y-b.Basis.Y).Length()+(a.Basis.Z-b.Basis.Z).Length();

    internal bool Steady=>Samples>0 && LegDrift<1e-4f && BodyError<1 && HeadError<1 &&
        WingPeak>ImportedTamagochi.WingBeatRadians*.8f && WingPeak<ImportedTamagochi.WingBeatRadians+.0001f && WingAsymmetry<1e-4f;
    public override string ToString()=>$"samples={Samples}, legDrift={LegDrift:F6}, bodyError={BodyError:F4}, headError={HeadError:F4}, wingPeak={WingPeak:F4}, wingAsymmetry={WingAsymmetry:F6}";
}

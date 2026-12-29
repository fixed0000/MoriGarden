using System.Collections.Generic;
using Godot;

namespace Mori;

public partial class ImportedTamagochi
{
    private sealed class CrawlContact
    {
        internal int Cycle=int.MinValue;
        internal bool Planted;
        internal Vector3 Point,From;
    }
    private readonly Dictionary<Node3D,CrawlContact> crawlContacts=new();
    private float crawlLiftWeight=1;
    internal readonly record struct CrawlLimb(string Name,bool Planted,Vector3 Target,Vector3 Actual,Vector3 HipShift);
    private static Vector3 CrawlTip(Node3D limb)
    {
        if(limb.Name.ToString().StartsWith("Paddle"))return PaddleTipLocal(limb);
        var mesh=LimbMesh(limb)!;var box=mesh.GetAabb();
        return mesh.Transform*new Vector3(box.GetCenter().X,box.Position.Y,box.End.Z);
    }
    internal IEnumerable<CrawlLimb> CrawlContactDiagnostics()
    {
        foreach(var (limb,contact) in crawlContacts)
            yield return new(limb.Name,contact.Planted,contact.Point,limb.ToGlobal(CrawlTip(limb)),
                limb.Position-(limb.Name.ToString().StartsWith("Foot") ? feet[limb] : PaddleRest(this,limb).Position));
    }
    private void ApplyCrawlFeet()
    {
        if(GetParent() is not Node3D actor || !IsInsideTree())return;
        using var ray=PhysicsRayQueryParameters3D.Create(actor.GlobalPosition+Vector3.Up*.3f,actor.GlobalPosition-Vector3.Up*.6f,1);
        var ground=GetWorld3D().DirectSpaceState.IntersectRay(ray);
        if(ground.Count==0)return;
        float floor=((Vector3)ground["position"]).Y+.003f;
        float halfStep=Mathf.Pi*individualPace/CrawlPhasePerMetre*.5f;
        Vector3 forward=actor.GlobalBasis.Z.Normalized();
        // While the body is still easing down onto all fours, every limb's floor contact follows
        // the same progress, so a paw never stretches the joint toward a floor it cannot reach yet.
        float settle=Mathf.SmoothStep(0,1,1-crawlShift/CrawlShiftTime);
        foreach(string kind in new[]{"Foot","Paddle"})foreach(int side in new[]{-1,1})
        {
            string suffix=side<0 ? "L" : "R";
            if(FindChild(kind+suffix,true,false) is not Node3D limb || limb.GetParent() is not Node3D parent)continue;
            bool foot=kind=="Foot";
            Vector3 home=foot ? feet[limb] : PaddleRest(this,limb).Position;
            limb.Position=home;
            float phase=crawlLegPhase+((side<0)==foot ? Mathf.Pi : 0);
            float local=Mathf.PosMod(phase,Mathf.Tau);int cycle=Mathf.FloorToInt(phase/Mathf.Tau);
            bool planted=local<Mathf.Pi;
            var lead=parent.ToGlobal(home)+forward*halfStep;lead.Y=floor;
            if(!crawlContacts.TryGetValue(limb,out var contact))
                crawlContacts[limb]=contact=new(){Point=lead,From=lead};
            if(planted && (!contact.Planted || contact.Cycle!=cycle))contact.Point=lead;
            if(!planted && contact.Planted)contact.From=contact.Point;
            contact.Cycle=cycle;contact.Planted=planted;
            float swing=Mathf.Clamp((local-Mathf.Pi)/Mathf.Pi,0,1);
            var target=planted ? contact.Point : contact.From.Lerp(lead,Mathf.SmoothStep(0,1,swing));
            target.Y=floor+(!planted ? Mathf.Sin(swing*Mathf.Pi)*(foot ? .025f : .035f)*crawlLiftWeight : 0);
            if(foot)
            {
                var mesh=LimbMesh(limb);if(mesh==null)continue;
                var tip=CrawlTip(limb);
                var toward=target-parent.ToGlobal(home);
                if(toward.LengthSquared()<.000001f)continue;
                // Feet turn about their real hip joint. Solve a folded, rearward-facing foot in
                // character space, then convert through the final trunk and soft-body transforms.
                var fold=Quaternion.FromEuler(new(Mathf.Clamp(CrawlFootTuck-Mathf.DegToRad(CrawlPitch),.25f,.45f),Mathf.Pi,side*.10f));
                var basis=actor.GlobalBasis.Orthonormalized()*new Basis(Quaternion.Identity.Slerp(fold,settle));
                basis=new Basis(new Quaternion((basis*tip).Normalized(),toward.Normalized()))*basis;
                limb.Quaternion=(parent.GlobalBasis.Orthonormalized().Inverse()*basis).GetRotationQuaternion().Normalized();
                // A few millimetres of joint give within the pelvis, using the existing attachment limits.
                var shift=parent.GlobalBasis.Inverse()*(target-limb.ToGlobal(tip));
                limb.Position=home+new Vector3(Mathf.Clamp(shift.X,-FootSide,FootSide),Mathf.Clamp(shift.Y,-FootDrop,FootLift),Mathf.Clamp(shift.Z,-.025f,.025f));
            }
            // On all fours the arm turns about the shoulder (and may fold) but is never pulled out of
            // the body toward the floor; the body's own height gives the contact.
            else ReachPaw(this,limb,target,settle,0);
        }
    }
}

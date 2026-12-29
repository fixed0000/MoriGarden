using System.Collections.Generic;
using Godot;

namespace Mori;

public partial class ImportedTamagochi
{
    private readonly Dictionary<MeshInstance3D,Vector3[]> stadiumVertices=new();
    // Fallen athletes use the actual deformed mesh rather than a fixed sleeping
    // height. This also preserves floor contact through the getting-up pose.
    // (Up to .3 m: a knocked-down Tamagochi lying on its side needs its origin well above the floor.)
    internal static void SupportStadiumFloor(ImportedTamagochi art)=>RestOnFloor(art,1,.3f);

    // Moves the whole model up or down so its lowest visible point (body, paws or feet, in the
    // pose it has now) rests on the floor under the Tamagochi. Ground contact is reached by placing
    // the body, never by pulling a limb away from it. `weight` eases the correction.
    internal static void RestOnFloor(Node3D node,float weight=1,float maxShift=.12f,bool liftOnly=false)
    {
        if(node is not ImportedTamagochi art || art.GetParent() is not Node3D actor || !art.IsInsideTree() || weight<=0)return;
        using var query=PhysicsRayQueryParameters3D.Create(actor.GlobalPosition+Vector3.Up*.3f,actor.GlobalPosition-Vector3.Up*.6f,1);
        var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if(hit.Count==0 || ((Vector3)hit["normal"]).Y<.7f)return;
        float bottom=art.LowestPoint();
        if(bottom==float.MaxValue)return;
        float correction=Mathf.Clamp(((Vector3)hit["position"]).Y+.003f-bottom,liftOnly ? 0 : -maxShift,maxShift);
        art.GlobalPosition+=Vector3.Up*correction*Mathf.Clamp(weight,0,1);
    }

    // Lowest world height of the model's visible meshes in the current pose.
    internal float LowestPoint()
    {
        float bottom=float.MaxValue;
        if(GetChildCount()==0)return bottom;
        foreach(var node in GetChild(0).FindChildren("*","MeshInstance3D",true,false))
        {
            if(node is not MeshInstance3D mesh || mesh.Mesh==null || !mesh.IsVisibleInTree() || mesh.Name==CrestedHead)continue;
            if(!stadiumVertices.TryGetValue(mesh,out var vertices))
            {
                var points=new List<Vector3>();for(int i=0;i<mesh.Mesh.GetSurfaceCount();i++)points.AddRange(mesh.Mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array());
                stadiumVertices[mesh]=vertices=points.ToArray();
            }
            var transform=mesh.GlobalTransform;
            foreach(var vertex in vertices)bottom=Mathf.Min(bottom,(transform*vertex).Y);
        }
        return bottom;
    }

    // ---- Keeping every limb attached to the body ----
    // A paddle hangs from its shoulder joint: whatever a pose writes, the joint stays within
    // ArmGive of the arm's own length of where the model has it, and the paddle keeps its rest
    // scale. A foot is the base of the body (Tamagochi have no legs): it may step, lift and slide
    // under the body as the walk cycle does, but never further out than that.
    internal const float FootSide=.02f, FootReach=.09f, FootDrop=.015f, FootLift=.055f;
    internal static void KeepLimbsAttached(Node3D art)
    {
        if(art is not ImportedTamagochi model)return;
        foreach(string side in new[]{"L","R"})
        {
            if(art.FindChild("Paddle"+side,true,false) is Node3D paw)
            {
                var rest=PaddleRest(art,paw);var (_,_,length)=ArmAtRest(art,paw);
                var shift=paw.Position-rest.Position;
                if(!shift.IsFinite())shift=Vector3.Zero;
                paw.Position=rest.Position+shift.LimitLength(ArmGive*length);
                if(!paw.Basis.IsFinite())paw.Basis=Basis.Identity;
                paw.Scale=rest.Scale;
            }
            if(art.FindChild("Foot"+side,true,false) is Node3D foot)
            {
                if(!model.feet.TryGetValue(foot,out var home))model.feet[foot]=home=foot.Position;
                var shift=foot.Position-home;
                if(!shift.IsFinite())shift=Vector3.Zero;
                foot.Position=home+new Vector3(Mathf.Clamp(shift.X,-FootSide,FootSide),Mathf.Clamp(shift.Y,-FootDrop,FootLift),Mathf.Clamp(shift.Z,-FootReach,FootReach));
                if(!foot.Basis.IsFinite())foot.Basis=Basis.Identity;
            }
        }
    }
}

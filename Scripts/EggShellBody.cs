using System;
using System.Linq;
using Godot;

namespace Mori;

internal partial class EggShellBody : RigidBody3D
{
    internal const uint ShellLayer=16,TamagochiContactLayer=32;
    internal GardenEggShell Pair=null!;
    internal bool Top;
    internal bool Held {get;private set;}
    internal EggShellHalfState State=>Pair.Data.Half(Top);
    internal bool Available=>!Held && State.OwnerId==null && Visible;
    internal string ItemName=>Top ? "upper eggshell" : "lower eggshell";
    private Vector3 homeScale;
    private MeshInstance3D mesh=null!;
    private Vector3 safePosition;
    internal void SetArea(string area)
    {
        bool free=State.OwnerId==null && State.Area==area;
        Visible=free;SetFree(free);
    }
    internal void Pause(bool paused)
    {if(!Held && State.OwnerId==null && Visible)Freeze=paused;}
    internal void Restore(bool animate)
    {
        homeScale=Pair.Data.Large ? new(.42f,.55f,.42f) : new(.31f,.43f,.31f);
        Mass=.12f;LinearDamp=.7f;AngularDamp=1.25f;ContinuousCd=true;MaxContactsReported=4;
        PhysicsMaterialOverride=new PhysicsMaterial{Friction=.72f,Bounce=.06f};
        CenterOfMassMode=CenterOfMassModeEnum.Custom;CenterOfMass=new(0,(Top ? 1 : -1)*homeScale.Y*.22f,0);
        mesh=new MeshInstance3D{Name="ShellMesh",Mesh=GardenEggShell.Mesh(Top),Scale=homeScale,
            MaterialOverride=GardenEgg.ShellMaterial(GardenEgg.Pigment(Pair.Data.Color))};AddChild(mesh);
        var points=new System.Collections.Generic.List<Vector3>();
        // Small convex hemisphere hull; no concave dynamic trimesh or sharp rim collider.
        for(int r=0;r<=4;r++)for(int s=0;s<16;s++)
        {
            float a=s*Mathf.Tau/16,t=(Top ? r : r+4)*Mathf.Pi/8;
            points.Add(new Vector3(Mathf.Sin(t)*Mathf.Sin(a),Mathf.Cos(t),Mathf.Sin(t)*Mathf.Cos(a))*.5f*homeScale);
        }
        AddChild(new CollisionShape3D{Shape=new ConvexPolygonShape3D{Points=points.ToArray(),Margin=.003f}});
        var state=State;Position=GardenEggShell.ToVector(state.Position);Rotation=GardenEggShell.ToVector(state.Rotation);safePosition=Position;
        SetFree(state.OwnerId==null);Visible=state.OwnerId==null;
        if(animate && Top && state.OwnerId==null){Position+=Vector3.Up*.35f;LinearVelocity=Vector3.Up*.8f;AngularVelocity=new(1.8f,0,1.2f);}
    }
    private void SetFree(bool free)
    {
        Freeze=!free;CollisionLayer=free ? ShellLayer : 0;CollisionMask=free ? 1u|2u|ShellLayer|TamagochiContactLayer : 0;
        LinearVelocity=AngularVelocity=Vector3.Zero;Sleeping=false;
    }
    internal void Hold(Vector3 point)
    {
        if(!Held){Held=true;SetFree(false);}Visible=true;
        GlobalPosition=point;GlobalRotation=new(Top ? Mathf.Pi : 0,0,0);ResetPhysicsInterpolation();
    }
    internal bool Release(Vector3 point,Vector3 impulse,string area)
    {
        var shape=GetChildren().OfType<CollisionShape3D>().Single().Shape;
        var query=new PhysicsShapeQueryParameters3D{Shape=shape,CollisionMask=1|ShellLayer,Exclude=new(){GetRid()},Margin=.003f};
        bool clear=false;
        foreach(var offset in new[]{Vector3.Zero,Vector3.Up*.12f,Vector3.Up*.30f,Vector3.Right*.32f,Vector3.Left*.32f,Vector3.Back*.32f,Vector3.Forward*.32f,Vector3.Up*.6f})
        {
            query.Transform=new(GlobalBasis.Orthonormalized(),point+offset);
            if(GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count!=0)continue;
            point+=offset;clear=true;break;
        }
        if(!clear)return false; // Keep the held object; never release inside a wall.
        Held=false;GlobalPosition=point;Visible=true;mesh.Scale=homeScale;mesh.Mesh=GardenEggShell.Mesh(Top);
        SetFree(true);LinearVelocity=impulse.LimitLength(7);AngularVelocity=new(.7f,0,.5f);
        safePosition=GlobalPosition;Capture(area);ResetPhysicsInterpolation();return true;
    }
    internal void ResetHeldMesh(){mesh.Mesh=GardenEggShell.Mesh(Top);mesh.Scale=homeScale;}
    internal void DressPose(Transform3D from,Transform3D to,float blend)
    {
        mesh.Mesh=GardenEggShell.Mesh(Top,true);
        mesh.Scale=homeScale.Lerp(TamagochiShellAttachment.Size(Top)*to.Basis.Scale,blend);
        GlobalTransform=new(new Basis(from.Basis.Orthonormalized().GetRotationQuaternion().Slerp(to.Basis.Orthonormalized().GetRotationQuaternion(),blend)),from.Origin.Lerp(to.Origin,blend));
    }
    internal void Worn(string owner,double now,string area,string? stage=null)
    {
        var state=State;state.WornAs=stage;state.OwnerId=owner;state.WornAtSeconds=now;Pair.Data.SetHalf(Top,state);
        Held=false;SetFree(false);Visible=false;
    }
    internal void Rebind(GardenEggShellState data){Pair.Data=data;}
    internal void Capture(string area)
    {
        if(State.OwnerId!=null)return;
        var state=State;state.Area=area;state.Position=GardenEggShell.ToPoint(GlobalPosition);state.Rotation=GardenEggShell.ToPoint(GlobalRotation);Pair.Data.SetHalf(Top,state);
    }
    internal void Push(Vector3 at,Vector3 movement,float radius,float dt)
    {
        if(!Available || Math.Abs(GlobalPosition.Y-at.Y)>.65f)return;
        var delta=GlobalPosition-at;delta.Y=0;float distance=delta.Length();
        if(distance>radius+.5f*homeScale.X || distance<.001f)return;
        var normal=delta/distance;float toward=Mathf.Max(0,movement.Dot(normal)/Mathf.Max(.001f,dt));
        if(toward<=.01f)return;
        Sleeping=false;ApplyImpulse(normal*Mathf.Min(.06f,toward*.025f),Vector3.Up*.025f);
    }
    public override void _IntegrateForces(PhysicsDirectBodyState3D state)
    {
        state.LinearVelocity=state.LinearVelocity.LimitLength(7);state.AngularVelocity=state.AngularVelocity.LimitLength(12);
        // Recover only a numerical escape below the world, never teleport normal contacts.
        if(state.Transform.Origin.Y< -20){var t=state.Transform;t.Origin=safePosition+Vector3.Up*.15f;state.Transform=t;state.LinearVelocity=Vector3.Zero;}
        else if(state.GetContactCount()>0 && state.LinearVelocity.LengthSquared()<1)safePosition=state.Transform.Origin;
    }
}

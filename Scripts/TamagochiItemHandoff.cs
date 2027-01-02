using Godot;

namespace Mori;

internal interface ITamagochiTransferable
{
    Node3D View {get;}
    bool OnGround {get;}
    Vector3 Contact {get;}
    float GripRadius {get;}
    void HoldAt(Vector3 point);
    void LeaveAt(Vector3 point);
    void Drop();
}

// A reserved real item can be brought to a supported transfer point. The recipient can then
// acquire it through its normal item executor; this helper creates no replacement items.
internal sealed class TamagochiItemHandoff
{
    private TamagochiGrip.Lease? grip;
    private bool carrying;
    internal float LastGap {get;private set;}=float.PositiveInfinity;
    private readonly ITamagochiTransferable item;

    internal TamagochiItemHandoff(ITamagochiTransferable item)=>this.item=item;
    internal bool Live=>GodotObject.IsInstanceValid(item.View) && item.View.IsInsideTree() && !item.View.IsQueuedForDeletion();

    private float Contact(Node3D art,Vector3 item,float blend)
    {
        var side=((Node3D)art.GetParent()).GlobalBasis.X.Normalized()*this.item.GripRadius;
        return LastGap=TamagochiGrip.TwoPaws(art,item-side,item+side,blend,grip);
    }
    internal bool Lift(Node3D art,TamagochiAction action,float blend)
    {
        if(!Live || !item.OnGround)return false;
        grip??=TamagochiGrip.For(art).Claim(this,action:action);
        if(grip==null)return false;
        TamagochiGrip.Bend(art,.60f*blend,item.Contact,grip);
        if(!(Contact(art,item.Contact,blend)<=.055f) || blend<.99f)return false;
        item.HoldAt(item.Contact);carrying=true;return true;
    }
    internal bool Carry(Node3D art,Vector3 point,float lean=0)
    {
        if(!carrying || !Live || grip==null || !grip.Grip.Owns(grip))return false;
        if(lean>0)TamagochiGrip.Bend(art,lean,point,grip);
        if(!(Contact(art,point,1)<=.078f))return false;
        item.HoldAt(point);return true;
    }
    internal bool PutDown(Node3D art,Vector3 point)
    {
        if(!Carry(art,point,.61f))return false;
        item.LeaveAt(point);
        carrying=false;
        ReleaseGrip();
        return true;
    }
    internal void End()
    {
        // Let the existing item physics settle it when a moving carrier is interrupted.
        if(carrying && Live)item.Drop();
        carrying=false;ReleaseGrip();
    }
    private void ReleaseGrip()
    {
        if(grip!=null)grip.Grip.Release(grip,null,resetPose:false);
        grip=null;
    }
}

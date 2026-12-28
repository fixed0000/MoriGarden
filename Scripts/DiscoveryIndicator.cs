using System.Collections.Generic;
using System;
using Godot;

namespace Mori;

// Bounded presentation only. Never creates a session or records a discovery.
internal sealed class DiscoveryIndicator
{
    private const float Radius=5.5f;
    private readonly Label3D marker;
    private float nextScan;
    private DiscoveryInterest? current;
    private bool interested;
    private bool canInviteCurrent;
    private DiscoveryInterest? invitationFocus;
    private float nextInvitationCheck;
    internal DiscoveryInterest? Current=>canInviteCurrent ? current : null;

    internal DiscoveryIndicator(Node3D world)
    {
        marker=new Label3D
        {
            Name="DiscoveryIndicator",Text="◇",FontSize=28,OutlineSize=3,PixelSize=.006f,
            Modulate=new("d6e6c7dd"),OutlineModulate=new("303d35ba"),
            Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,Visible=false
        };
        world.AddChild(marker);
    }

    internal void Update(float dt,Vector3 player,Camera3D camera,bool enabled,PetState state,
        DiscoveryPerception perception,IEnumerable<DiscoverySession> sessions,
        bool invitations,Func<DiscoveryInterest,string?> invitationLabel,Func<DiscoveryInterest,Vector3,bool> canInvite)
    {
        if(!enabled)
        {
            current=invitationFocus=null;
            canInviteCurrent=false;
            marker.Hide();
            nextScan=nextInvitationCheck=0;
            return;
        }
        nextScan-=dt;
        nextInvitationCheck-=dt;
        if(nextScan<=0)
        {
            nextScan=.13f;
            current=null;
            float best=float.MaxValue;
            bool activeTarget=false;
            foreach(var item in perception.Nearby(player,Radius))
            {
                if(!item.HasImplementedInteraction || !item.Usable(state))continue;
                var at=Anchor(item,camera);
                if(!camera.IsPositionInFrustum(at))continue;
                float distance=item.GlobalPosition.DistanceSquaredTo(player);
                bool active=false;
                foreach(var session in sessions)
                    if(session.Item==item){active=true;break;}
                if((activeTarget && !active || activeTarget==active && distance>=best) || !ClearView(camera,at,item))continue;
                current=item;
                best=distance;
                activeTarget=active;
            }
            interested=false;
            foreach(var session in sessions)
                if(session.Item==current && !session.Completed) { interested=true;break; }
            var focus=invitations && current!=null &&
                (-camera.GlobalBasis.Z).Dot((Anchor(current,camera)-camera.GlobalPosition).Normalized())>.94f
                ? current : null;
            if(focus!=invitationFocus || nextInvitationCheck<=0)
            {
                invitationFocus=focus;
                nextInvitationCheck=.65f;
                canInviteCurrent=focus!=null && canInvite(focus,player);
            }
        }
        if(current==null || !GodotObject.IsInstanceValid(current) || !current.Usable(state) ||
            current.GlobalPosition.DistanceSquaredTo(player)>Radius*Radius)
        {
            marker.Hide();
            return;
        }
        marker.GlobalPosition=Anchor(current,camera);
        marker.Text=invitationLabel(current) ?? (canInviteCurrent ? "◆" : "◇");
        marker.Modulate=interested ? new Color("ebecd4f2") : new Color("d6e6c7dd");
        marker.Show();
    }

    private static Vector3 Anchor(DiscoveryInterest item,Camera3D camera)=>
        item.GlobalPosition+Vector3.Up*(item.LabelHeight ?? Mathf.Max(.95f,item.Definition.LookHeight+.36f))+camera.GlobalBasis.X*.28f;
    private static bool ClearView(Camera3D camera,Vector3 at,DiscoveryInterest item)
    {
        using var query=PhysicsRayQueryParameters3D.Create(camera.GlobalPosition,at,1);
        var hit=camera.GetWorld3D().DirectSpaceState.IntersectRay(query);
        var scenery=item.VisibilityRoot ?? item;
        return hit.Count==0 || hit["collider"].AsGodotObject() is Node node && (node==scenery || scenery.IsAncestorOf(node));
    }
}

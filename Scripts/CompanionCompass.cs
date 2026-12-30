using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// Where the far companions are: a small round sign at the edge of the picture (or over the Pet, when it is in view)
// with an arrow, its name and how many metres away it is. It is there only when somebody is far or cannot come.
internal sealed partial class CompanionCompass : Control
{
    internal sealed class Sign
    {
        internal string Id="",Name="",Words="";internal Color Coat;internal FollowStage Stage;internal float Metres,Shown,Beat;internal Vector2 At,Way;internal bool Seen,Wanted;
    }
    private readonly Dictionary<string,Sign> signs=new(StringComparer.Ordinal);
    internal IReadOnlyCollection<Sign> Signs=>signs.Values;
    internal static bool Wants(ExpeditionCompanion m,bool gathering)=>!m.Held && m.Follow.Stage switch
    {
        FollowStage.Calling or FollowStage.Cut=>true,FollowStage.Waiting=>m.Follow.Distance>ExpeditionFollowing.WaitingFar,FollowStage.Apart=>false,_=>gathering && m.Follow.Distance>ExpeditionTeam.Gathered
    };
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);}
    internal void Refresh(ExpeditionTeam? team,Camera3D camera,bool visible,float dt)
    {
        Visible=visible && team!=null;
        if(!Visible){signs.Clear();return;}
        foreach(var s in signs.Values)s.Wanted=false;
        var size=GetViewportRect().Size;var middle=size/2;
        foreach(var m in team!.Members)
        {
            if(!Wants(m,team.Gathering))continue;
            if(!signs.TryGetValue(m.Pet.Id,out var s))signs[m.Pet.Id]=s=new(){Id=m.Pet.Id};
            s.Wanted=true;s.Name=m.Pet.State.Name;s.Coat=GardenEgg.Pigment(m.Pet.Color);s.Stage=m.Follow.Stage;s.Metres=m.Follow.Distance;if(m.Follow.CallsNow || m.Crying)s.Beat=1;
            s.Words=$"{s.Name} · {s.Metres:0} m"+(m.Sleeping ? " · asleep" : s.Stage==FollowStage.Cut ? " · no way" : s.Stage==FollowStage.Waiting ? " · waiting" : "");
            var head=m.Body.GlobalPosition+Vector3.Up*.75f;var local=camera.GlobalTransform.AffineInverse()*head;
            var on=local.Z<-.2f ? camera.UnprojectPosition(head) : Vector2.Inf;
            bool inside=on.IsFinite() && on.X>70 && on.X<size.X-70 && on.Y>70 && on.Y<size.Y-90;Vector2 at;
            if(inside){at=on-new Vector2(0,26);s.Way=Vector2.Down;}
            else
            {
                // Behind the camera counts as below; the sign slides along a rounded frame, clear of the panels in the corners.
                var way=new Vector2(local.X,-local.Y);if(local.Z>-.2f)way=new(local.X,Mathf.Abs(local.Y)+Mathf.Abs(local.Z)*.6f);
                way=way.LengthSquared()<1e-4f ? Vector2.Down : way.Normalized();s.Way=way;
                var half=new Vector2(size.X/2-96,size.Y/2-104);float k=1/Mathf.Pow(Mathf.Pow(Mathf.Abs(way.X)/half.X,4)+Mathf.Pow(Mathf.Abs(way.Y)/half.Y,4),.25f);at=middle+way*k;
            }
            s.At=s.Shown<=0 || s.At.DistanceTo(at)>500 ? at : s.At.Lerp(at,1-Mathf.Exp(-12*dt));s.Seen=inside;
        }
        List<string>? gone=null;
        foreach(var (id,s) in signs)
        {
            s.Shown=Mathf.MoveToward(s.Shown,s.Wanted ? 1 : 0,dt*3);s.Beat=Mathf.MoveToward(s.Beat,0,dt*1.1f);
            if(!s.Wanted && s.Shown<=0)(gone??=new()).Add(id);
        }
        if(gone!=null)foreach(string id in gone)signs.Remove(id);
        // Two in the same direction do not cover each other.
        Sign? last=null;foreach(var s in signs.Values){if(last!=null && Mathf.Abs(s.At.X-last.At.X)<110 && Mathf.Abs(s.At.Y-last.At.Y)<46)s.At.Y=last.At.Y+(s.At.Y>size.Y/2 ? -46 : 46);last=s;}
        QueueRedraw();
    }
    public override void _Draw()
    {
        var font=ThemeDB.FallbackFont;
        foreach(var s in signs.Values)
        {
            float a=s.Shown*(s.Stage==FollowStage.Waiting ? .66f : .92f),r=13+2.5f*Mathf.Sin(s.Beat*Mathf.Pi*3)*s.Beat;
            if(s.Beat>0)DrawArc(s.At,r+4+(1-s.Beat)*13,0,Mathf.Tau,28,new Color(1,.96f,.82f,s.Beat*.6f*a),2,true);
            DrawCircle(s.At,r+2.5f,new Color(.06f,.11f,.13f,.72f*a),true,-1,true);DrawCircle(s.At,r-1,new Color(s.Coat,a),true,-1,true);
            var way=s.Way;var side=way.Orthogonal();var tip=s.At+way*(r+12);
            DrawColoredPolygon(new[]{tip,s.At+way*(r+4.5f)+side*6,s.At+way*(r+4.5f)-side*6},new Color(1,.97f,.86f,a));
            // What it is: calling, no way, waiting.
            var ink=new Color(.08f,.12f,.14f,a);
            if(s.Stage==FollowStage.Waiting){DrawRect(new Rect2(s.At+new Vector2(-4.5f,-5),new Vector2(3,10)),ink);DrawRect(new Rect2(s.At+new Vector2(1.5f,-5),new Vector2(3,10)),ink);}
            else if(s.Stage==FollowStage.Cut){DrawLine(s.At+new Vector2(-4,-4),s.At+new Vector2(4,4),ink,2.6f,true);DrawLine(s.At+new Vector2(4,-4),s.At+new Vector2(-4,4),ink,2.6f,true);}
            else{DrawLine(s.At+new Vector2(0,-6),s.At+new Vector2(0,1.5f),ink,3,true);DrawCircle(s.At+new Vector2(0,5.5f),1.9f,ink,true,-1,true);}
            float wide=font.GetStringSize(Mori.Words.In(s.Words),HorizontalAlignment.Left,-1,14).X;var view=GetViewportRect().Size;
            float x=Mathf.Clamp(s.At.X-wide/2,14,view.X-wide-14),y=s.At.Y+(s.Way.Y>.5f ? -r-10 : r+(s.Seen ? 30 : 20));
            DrawStringOutline(font,new(x,y),Mori.Words.In(s.Words),HorizontalAlignment.Left,-1,14,5,new Color(.04f,.08f,.10f,.75f*a));DrawString(font,new(x,y),Mori.Words.In(s.Words),HorizontalAlignment.Left,-1,14,new Color(1,.98f,.9f,a));
        }
    }
}

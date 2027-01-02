using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Loose sheets in the office of the research centre. A lively, careless Pet cannot walk past so much paper: it grabs an
// armful and throws it up. A careful one that finds the mess puts the sheets together again. Nothing of it is saved.
internal partial class VillagePapers : Node3D
{
    internal enum Deed { None,Scatter,Gather }
    private sealed class Sheet { internal MeshInstance3D Node=null!;internal Vector3 From,To;internal Basis Turn,Lie;internal float Age,Wait,Long,High;internal bool Loose,Flying; }
    private const int Most=44;
    internal const float Seconds=4.6f,Throw=1.15f,Again=150;
    internal static VillagePapers? Here { get;private set; }
    private readonly List<Sheet> sheets=new();
    private readonly Dictionary<string,double> last=new();
    private readonly RandomNumberGenerator chance=new();
    private static BoxMesh? paper;
    internal int Loose=>sheets.Count(s=>s.Loose);
    internal int Count=>sheets.Count;
    internal int Scattered { get;private set; }
    internal int Gathered { get;private set; }

    public override void _EnterTree()=>Here=this;
    public override void _ExitTree(){if(Here==this)Here=null;}

    // Who does such things: full of energy, without a care, curious or cross; a kind or quiet one does not.
    internal static float Mischief(PetState s)=>s.Personality is not {} p ? 0 : .45f*p.Energetic+.40f*p.Carefree+.25f*p.Curious+.15f*Mathf.Max(0,s.Aggressiveness)-.35f*Mathf.Max(0,p.Kindness)-.15f*Mathf.Max(0,p.Solitude);
    internal static float Care(PetState s)=>s.Personality is not {} p ? 0 : .6f*p.Kindness-.5f*p.Carefree-.2f*p.Energetic;
    internal Deed Wish(PetState s,string id)
    {
        if(s.Energy<25 || last.TryGetValue(id,out double then) && s.History.Seconds>=then && s.History.Seconds-then<Again)return Deed.None;
        return Mischief(s)>=32 ? Deed.Scatter : Care(s)>=28 && Loose>=4 ? Deed.Gather : Deed.None;
    }
    internal static bool InOffice(Vector3 at){var l=VillagePlan.Centre.AffineInverse()*at;return l.Y<1 && new Vector2(l.X,l.Z).Length()<2.9f;}

    private Deed deed;private Node3D? who;private bool done;
    internal bool Begin(Node3D actor,PetState s,string id)
    {
        if(who!=null && IsInstanceValid(who) && who!=actor || !InOffice(actor.GlobalPosition))return false;
        deed=Wish(s,id);if(deed==Deed.None)return false;
        who=actor;done=false;last[id]=s.History.Seconds;return true;
    }
    internal bool Busy(Node3D actor)=>who==actor;
    internal void End(Node3D actor){if(who==actor){who=null;deed=Deed.None;}}

    // The body during the stop, over the standing pose; t runs from 0 to Seconds.
    internal void Act(Node3D actor,Node3D art,float t)
    {
        if(who!=actor)return;
        static float Ease(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.Clamp((x-a)/(b-a),0,1));
        float w=Ease(0,.25f,t)*(1-Ease(Seconds-.35f,Seconds,t));
        void Paw(string side,float lift,float spread,float k){if(art.FindChild("Paddle"+side,true,false) is Node3D paw)paw.Rotation=paw.Rotation.Lerp(new(lift,0,side=="L" ? -spread : spread),w*k);}
        void Head(float nod,float turn=0){if(art.FindChild("HeadPivot",true,false) is Node3D head)head.Rotation+=new Vector3(nod,turn,0)*w;}
        if(deed==Deed.Scatter)
        {
            float down=Ease(.15f,.60f,t)*(1-Ease(.85f,Throw,t)),up=Ease(.95f,Throw+.05f,t),joy=Ease(1.5f,1.8f,t);
            art.Rotation+=new Vector3(.50f*down-.10f*up*(1-joy),0,.07f*joy*Mathf.Sin(t*8))*w;Head(-.20f*up);
            Paw("L",-.90f,-.10f,down);Paw("R",-.90f,-.10f,down);Paw("L",-2.65f,.40f+.16f*joy*Mathf.Sin(t*10),up);Paw("R",-2.65f,.40f-.16f*joy*Mathf.Sin(t*10),up);
            art.Position+=Vector3.Up*Mathf.Abs(Mathf.Sin((t-1.5f)*6.5f))*.045f*joy*w;
            ImportedTamagochi.Express(art,this,t<Throw ? TamagochiExpression.Curious : TamagochiExpression.Delighted,.3f,w);
            if(!done && t>=Throw){done=true;Fling(actor);}
        }
        else
        {
            float bend=Mathf.Pow(Mathf.Abs(Mathf.Sin(t*2.7f)),.7f);art.Rotation+=new Vector3(.42f*bend*w,0,0);Head(.10f,.28f*Mathf.Sin(t*1.35f));
            Paw("L",-.95f,-.10f,1);Paw("R",-.95f,-.10f+.2f*(1-bend),1);ImportedTamagochi.Express(art,this,TamagochiExpression.Focused,.3f,w);
            if(!done && t>=.5f){done=true;Gather(actor);}
        }
    }

    private Sheet Fresh(Vector3 at)
    {
        if(sheets.Count>=Most){var old=sheets[0];sheets.RemoveAt(0);sheets.Add(old);return old;}
        paper??=new BoxMesh{Size=new(.21f,.0025f,.29f),Material=new StandardMaterial3D{AlbedoColor=new("f6eedb"),Roughness=.9f}};
        var s=new Sheet{Node=new MeshInstance3D{Mesh=paper,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Layers=1u|1u<<17}};
        AddChild(s.Node);s.Node.GlobalPosition=at;sheets.Add(s);return s;
    }
    private void Fly(Sheet s,Vector3 from,Vector3 to,Basis lie,float wait,float time,float high)
    {s.From=from;s.To=to;s.Lie=lie;s.Turn=s.Node.GlobalBasis.Orthonormalized();s.Wait=wait;s.Long=time;s.High=high;s.Age=0;s.Flying=true;}
    private void Fling(Node3D actor)
    {
        Scattered++;var hands=actor.GlobalPosition+Vector3.Up*.55f;int n=chance.RandiRange(9,13);var back=VillagePlan.Centre.AffineInverse();
        for(int i=0;i<n;i++)
        {
            for(int tries=0;tries<8;tries++)
            {
                float a=chance.RandfRange(0,Mathf.Tau),far=chance.RandfRange(.35f,1.9f);var at=actor.GlobalPosition+new Vector3(Mathf.Cos(a)*far,0,Mathf.Sin(a)*far);var l=back*at;
                if(new Vector2(l.X,l.Z).Length()>3.8f)continue;
                var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*2.2f,at-Vector3.Up*.3f,1));
                // Onto the floor, a table or a chair, never onto somebody's head.
                if(hit.Count==0 || hit["collider"].AsGodotObject() is not StaticBody3D || hit["normal"].AsVector3().Y<.85f)continue;
                var on=hit["position"].AsVector3();if(on.Y>actor.GlobalPosition.Y+1.1f)continue;
                var s=Fresh(hands);s.Loose=true;Fly(s,hands+new Vector3(chance.RandfRange(-.1f,.1f),0,chance.RandfRange(-.1f,.1f)),on+Vector3.Up*(.006f+.0016f*(i%8)),new Basis(Vector3.Up,chance.RandfRange(0,Mathf.Tau)),chance.RandfRange(0,.16f),chance.RandfRange(1.3f,2.6f),chance.RandfRange(.7f,1.5f));break;
            }
        }
    }
    private void Gather(Node3D actor)
    {
        Gathered++;var at=actor.GlobalPosition+actor.GlobalBasis.Z.Normalized()*.42f;at.Y=actor.GlobalPosition.Y;int i=0;
        foreach(var s in sheets.Where(s=>s.Loose).OrderBy(s=>s.Node.GlobalPosition.DistanceSquaredTo(at)).Take(16).ToArray())
        {s.Loose=false;Fly(s,s.Node.GlobalPosition,at+Vector3.Up*(.006f+.0032f*i),new Basis(Vector3.Up,actor.GlobalRotation.Y+chance.RandfRange(-.07f,.07f)),.20f*i,.55f,.30f);i++;}
    }
    public override void _Process(double delta)
    {
        foreach(var s in sheets)
        {
            if(!s.Flying)continue;s.Age+=(float)delta;float k=Mathf.Clamp((s.Age-s.Wait)/s.Long,0,1);if(k<=0){if(s.Loose)s.Node.GlobalPosition=s.From;continue;}
            // Up fast, down slowly, swaying from side to side as paper does.
            float side=1-Mathf.Pow(1-k,2),up=k<.28f ? Mathf.Sin(k/.28f*Mathf.Pi*.5f) : 1-Mathf.SmoothStep(.28f,1,k);
            float baseY=k<.28f ? s.From.Y : Mathf.Lerp(s.To.Y,s.From.Y,up);float sway=Mathf.Sin(s.Age*6+s.High*9)*(1-k)*Mathf.Min(1,k*4);
            s.Node.GlobalPosition=new(Mathf.Lerp(s.From.X,s.To.X,side)+sway*.10f,baseY+s.High*up,Mathf.Lerp(s.From.Z,s.To.Z,side)-sway*.07f);
            s.Node.GlobalBasis=new Basis(s.Turn.GetRotationQuaternion().Slerp(s.Lie.GetRotationQuaternion(),side))*Basis.FromEuler(new(sway*.9f,0,sway*.7f));
            if(k>=1){s.Flying=false;s.Node.GlobalPosition=s.To;s.Node.GlobalBasis=s.Lie;}
        }
    }
}

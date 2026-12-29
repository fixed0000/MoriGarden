using System.Linq;
using Godot;

namespace Mori;

// G.6: the body of a dancing Pet. One pose for every dancer (the garden's own dance, a pupil's try, the
// teacher's demonstration), fed by a moment of a dance (TamagochiDanceBook). The feet stand on fixed
// footprints on the ground: while the body moves over them a planted foot does not slide, and only a
// lifted foot travels to its next mark. The limits of the shared limb rules (KeepLimbsAttached) are the
// last word, as for every other pose. A Pet that cannot stand yet dances sitting: the same gestures,
// no steps and no getting up. The pose belongs to its owner and is released with it.
public partial class ImportedTamagochi
{
    // Origin and Heading: the first mark of the dance on the ground. Floor: a known floor height (the
    // classroom rug has no collision of its own); unset, the ground under the feet is measured. Weight eases
    // the gestures in and out; Seated does the same for sitting down (unset: together with them).
    internal readonly record struct DanceFrame(DanceSample Sample,Vector3 Origin,float Heading,bool Sitting,float Weight,float? Floor=null,float Seated=-1);
    private DanceFrame danceFrame;
    private object? danceOwner;
    private float danceAt=float.NegativeInfinity;
    internal static bool Dances(Node3D art)=>art is ImportedTamagochi {danceOwner:not null};
    // Diagnostics for the checks: how far a foot was from its footprint after the limb limits (metres).
    internal float DanceFootError { get; private set; }

    // The size of the whole Pet without the stretch of its body, and the length of a step: a body may be longer than
    // it is wide (TamagochiFigure), and its feet follow the ground by the narrower of its two widths.
    private float WholeSize=>softBody is {} soft ? soft.GlobalBasis.Scale.Y/Mathf.Max(.5f,soft.Scale.Y) : GlobalBasis.Scale.Y;
    private float DanceStep=>Mathf.Min(development.X,development.Z);
    internal static float DanceScale(Node3D art)=>art is ImportedTamagochi {softBody:not null} model ? model.WholeSize*model.DanceStep : Mathf.Max(.4f,art.GlobalBasis.Scale.Y);
    // Where the Pet itself stands at a moment of the dance.
    internal static (Vector3 At,float Yaw) DancePlace(Node3D art,in DanceSample s,Vector3 origin,float heading)=>
        (origin+new Basis(Vector3.Up,heading)*new Vector3(s.X,0,s.Z)*DanceScale(art),heading+s.Yaw);

    // How far a paw's joint is from its place on the shoulder, in lengths of the arm (checks).
    internal float PaddleShift(Node3D paw){var (_,_,length)=ArmAtRest(this,paw);return (paw.Position-PaddleRest(this,paw).Position).Length()/Mathf.Max(.001f,length);}

    internal static bool DancePose(Node3D art,object owner,in DanceFrame f)
    {
        if(!Pose(art,TamagochiPoseKind.Interaction))return false;
        ApplyGait(art,0,false,false);
        CloseEyes(art,false);
        StandForAction(art);
        float w=Mathf.Clamp(f.Weight,0,1);var g=f.Sample.Body;
        if(art is ImportedTamagochi m){m.alignSoles=false;m.danceFrame=f;m.danceOwner=owner;m.danceAt=m.presentationClock;}
        if(f.Sitting)
        {
            // Sitting: what the steps would do, the body does by leaning and turning on the spot.
            float side=Mathf.Clamp(f.Sample.X*1.3f,-.12f,.12f);
            float sat=f.Seated<0 ? w : Mathf.Clamp(f.Seated,0,1);
            art.Position=new(0,-.025f*sat,0);
            art.Rotation=new(g.Pitch*.8f*w-.04f*sat,g.Twist*1.5f*w,(-g.Roll*.8f-side)*w);
            foreach(string name in new[]{"L","R"})
                if(art.FindChild("Foot"+name,true,false) is Node3D foot)foot.Rotation=new Vector3(-1.05f,0,name=="L" ? -.12f : .12f)*sat;
        }
        else
        {
            // The body leans and turns over its hips, not over the ground: the hips stay above the feet.
            float twist=art is ImportedTamagochi dancer ? dancer.TwistInReach(f.Sample,w) : g.Twist*w;
            var lean=new Vector3(g.Pitch*w,twist,-g.Roll*w);
            art.Position=(art is ImportedTamagochi hipped ? hipped.HipShift(lean,hipped.WholeSize) : Vector3.Zero) with{Y=g.Bob*w};
            art.Rotation=lean;
        }
        if(art.FindChild("HeadPivot",true,false) is Node3D head)head.Rotation=new Vector3(g.HeadPitch,g.HeadYaw,-g.HeadRoll)*w;
        if(!TamagochiGrip.OwnsArm(art,false) && art.FindChild("PaddleL",true,false) is Node3D left)left.Rotation=new Vector3(-g.Left.Raise,g.Left.Cross,-g.Left.Open)*w;
        if(!TamagochiGrip.OwnsArm(art,true) && art.FindChild("PaddleR",true,false) is Node3D right)right.Rotation=new Vector3(-g.Right.Raise,-g.Right.Cross,g.Right.Open)*w;
        return true;
    }

    // The middle between the two foot joints, as the model has them.
    private Vector3 Hips { get { EnsureSoles();var sum=Vector3.Zero;foreach(var home in feet.Values)sum+=home;return feet.Count==0 ? Vector3.Zero : sum/feet.Count; } }
    private Vector3 HipShift(Vector3 lean,float scale){var h=Hips*development*scale;return h-Basis.FromEuler(lean)*h;}
    // The part of the wished turn of the body that both feet can follow on their marks (the limits of the
    // shared limb rules); a continuous function of the moment, so the turn never jumps.
    private float TwistInReach(DanceSample sample,float w)
    {
        EnsureSoles();
        float wished=sample.Body.Twist*w;
        if(Mathf.Abs(wished)<1e-4f)return wished;
        var homes=new[]{("FootL",sample.Left),("FootR",sample.Right)}.Where(x=>FindChild(x.Item1,true,false) is Node3D n && feet.ContainsKey(n))
            .Select(x=>(Home:feet[(Node3D)FindChild(x.Item1,true,false)],Mark:x.Item2)).ToArray();
        var middle=new Vector3(sample.X,0,sample.Z);var body=new Basis(Vector3.Up,-sample.Yaw);
        float pitch=sample.Body.Pitch*w,roll=-sample.Body.Roll*w;
        bool Fits(float twist)
        {
            var lean=new Vector3(pitch,twist,roll);var back=Basis.FromEuler(lean).Transposed();var shift=HipShift(lean,1) with{Y=sample.Body.Bob*w*DanceStep};
            foreach(var (home,mark) in homes)
            {
                if(!mark.Planted)continue;
                var foot=home*development;var at=body*(new Vector3(mark.X,0,mark.Z)-middle)*DanceStep+new Basis(Vector3.Up,mark.Yaw-sample.Yaw)*new Vector3(foot.X,0,foot.Z)+Vector3.Up*foot.Y;
                var off=back*(at-shift)/development-home;
                if(Mathf.Abs(off.X)>FootSide-.0010f || Mathf.Abs(off.Z)>FootReach-.0010f)return false;
            }
            return true;
        }
        if(Fits(wished))return wished;
        float low=0,high=1;
        for(int i=0;i<12;i++){float k=(low+high)/2;if(Fits(wished*k))low=k;else high=k;}
        return wished*low;
    }

    // The lowest point of the body itself: no feet, paws or head.
    private MeshInstance3D[]? trunk;
    private float LowestOfBody()
    {
        trunk??=softBody!.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Where(mesh=>
        {
            for(Node? n=mesh;n!=null && n!=this;n=n.GetParent()){string name=n.Name;if(name.StartsWith("Foot") || name.StartsWith("Paddle") || name=="HeadPivot")return false;}
            return mesh.Mesh!=null;
        }).ToArray();
        float bottom=float.MaxValue;
        foreach(var mesh in trunk)
        {
            if(!IsInstanceValid(mesh) || !mesh.IsVisibleInTree())continue;
            if(!stadiumVertices.TryGetValue(mesh,out var vertices))
            {
                var points=new System.Collections.Generic.List<Vector3>();
                for(int i=0;i<mesh.Mesh.GetSurfaceCount();i++)points.AddRange(mesh.Mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array());
                stadiumVertices[mesh]=vertices=points.ToArray();
            }
            var transform=mesh.GlobalTransform;
            foreach(var v in vertices)bottom=Mathf.Min(bottom,(transform*v).Y);
        }
        return bottom;
    }

    // After every other layer of the frame: the body at its height over the ground, each foot on its mark.
    private void PlantDanceFeet(Node3D actor)
    {
        if(danceOwner==null)return;
        if(PoseKind!=TamagochiPoseKind.Interaction || presentationClock-danceAt>.12f){danceOwner=null;return;}
        var f=danceFrame;float w=Mathf.Clamp(f.Weight,0,1);
        if(FloorUnder(actor.GlobalPosition,f.Floor) is not float floor)return;
        if(f.Sitting)
        {
            // It sits on its own round bottom; the feet lie in front of it on the ground.
            EnsureSoles();
            float sat=f.Seated<0 ? w : Mathf.Clamp(f.Seated,0,1),span=DanceScale(this);
            float bottom=LowestOfBody();
            if(bottom<float.MaxValue)GlobalPosition+=Vector3.Up*Mathf.Clamp((floor+.003f-bottom)*sat,-.09f*span,.02f*span);
            foreach(string name in new[]{"FootL","FootR"})
                if(FindChild(name,true,false) is Node3D foot && feet.TryGetValue(foot,out var home))
                {
                    foot.Position=home+new Vector3(name=="FootL" ? -.008f : .008f,0,.042f)*sat;
                    float sole=LowestSole(foot);
                    if(sole<float.MaxValue)foot.GlobalPosition+=Vector3.Up*(floor+.003f-sole);
                }
            KeepLimbsAttached(this);
            return;
        }
        EnsureSoles();
        float s=DanceScale(this);var size=development*WholeSize;
        GlobalPosition=GlobalPosition with{Y=floor+.003f+f.Sample.Body.Bob*w*s};
        if(softBody is {} soft)
        {
            // The jelly of a moving body leans with the dance but never turns or carries the hips off the feet.
            soft.Rotation=soft.Rotation with{Y=0};
            var hips=actor.GlobalPosition+new Basis(Vector3.Up,actor.GlobalRotation.Y)*new Vector3(Hips.X*size.X,0,Hips.Z*size.Z);
            var now=soft.GlobalTransform*Hips;
            GlobalPosition+=new Vector3(hips.X-now.X,0,hips.Z-now.Z);
        }
        DanceFootError=0;
        foreach(var (name,mark) in new[]{("FootL",f.Sample.Left),("FootR",f.Sample.Right)})
        {
            if(FindChild(name,true,false) is not Node3D foot || foot.GetParent() is not Node3D parent || !feet.TryGetValue(foot,out var home))continue;
            float yaw=f.Heading+mark.Yaw;
            var at=f.Origin+new Basis(Vector3.Up,f.Heading)*new Vector3(mark.X,0,mark.Z)*s+new Basis(Vector3.Up,yaw)*new Vector3(home.X*size.X,0,home.Z*size.Z);
            foot.Quaternion=(parent.GlobalBasis.GetRotationQuaternion().Inverse()*new Quaternion(Vector3.Up,yaw)*new Quaternion(Vector3.Right,mark.Lift*7f)).Normalized();
            float ground=FloorUnder(at with{Y=actor.GlobalPosition.Y},f.Floor) ?? floor;
            foot.GlobalPosition=new(at.X,ground+home.Y*size.Y,at.Z);
            float sole=LowestSole(foot);
            if(sole<float.MaxValue)foot.GlobalPosition+=Vector3.Up*(ground+.003f+mark.Lift*s-sole);
        }
        KeepLimbsAttached(this);
        foreach(var (name,mark) in new[]{("FootL",f.Sample.Left),("FootR",f.Sample.Right)})
            if(FindChild(name,true,false) is Node3D foot && feet.TryGetValue(foot,out var home))
            {
                float yaw=f.Heading+mark.Yaw;
                var at=f.Origin+new Basis(Vector3.Up,f.Heading)*new Vector3(mark.X,0,mark.Z)*s+new Basis(Vector3.Up,yaw)*new Vector3(home.X*size.X,0,home.Z*size.Z);
                DanceFootError=Mathf.Max(DanceFootError,new Vector2(foot.GlobalPosition.X-at.X,foot.GlobalPosition.Z-at.Z).Length());
                blendedLimbs[foot]=foot.Transform; // whatever comes next eases on from here
            }
    }
    private float? FloorUnder(Vector3 at,float? known)
    {
        if(known!=null)return known;
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.30f,at-Vector3.Up*.20f,1));
        return hit.Count>0 && ((Vector3)hit["normal"]).Y>.70f ? ((Vector3)hit["position"]).Y : null;
    }

    // The dance is over: only its own pose is undone (a pick-up or another owner has already taken over).
    internal static void EndDancePose(Node3D art,object owner)
    {
        ClearExpression(art,owner);ReleaseAttention(art,owner);
        if(art is not ImportedTamagochi model || !ReferenceEquals(model.danceOwner,owner))return;
        model.danceOwner=null;
        if(model.PoseKind!=TamagochiPoseKind.Interaction)return;
        MovePose(art,0,false,false,false,false,false,false);
    }
}

using System.Linq;
using Godot;

namespace Mori;

public partial class ImportedTamagochi : Node3D
{
    private readonly System.Collections.Generic.Dictionary<int,float> sleepOffsets=new();
    private Node3D? softBody;
    private Vector3 lastPosition, lastVelocity, softness, softnessVelocity;
    private float lastHeading,bodyTwist,twistVelocity,softPhase;
    private bool tracked, alignSoles;
    private float discardTime, afterAction;
    internal static bool Pausing(Node3D art) => art is ImportedTamagochi model && model.afterAction>0;
    public static void PauseAfterAction(Node3D art) { if (art is ImportedTamagochi model) model.afterAction=2; }
    public static void ClearActionPause(Node3D art) { if (art is ImportedTamagochi model) model.afterAction=0; }
    public static bool StepActionPause(Node3D art,float dt)
    {
        if (art is not ImportedTamagochi model || model.afterAction<=0) return false;
        model.afterAction=Mathf.Max(0,model.afterAction-dt);
        MovePose(art,0,false,false,false,false,false,false); return true;
    }
    internal float LowestSole(Node3D? limb=null)
    {
        float bottom=float.MaxValue;
        foreach(var (mesh,vertices) in soleVertices)
            if(limb==null || mesh==limb || limb.IsAncestorOf(mesh))
            {
                var transform=mesh.GlobalTransform;
                foreach(var vertex in vertices) bottom=Mathf.Min(bottom,(transform*vertex).Y);
            }
        return bottom;
    }
    private readonly System.Collections.Generic.Dictionary<MeshInstance3D,Vector3[]> soleVertices=new();
    public static void DiscardPose(Node3D art) { if (art is ImportedTamagochi model) model.discardTime=.55f; }
    private Vector3 development=Vector3.One;
    private float restEyeHeight=.30f;
    private Node3D? eyePivot;
    private Vector3 eyeInPivot;
    internal Vector3 VisualEyes=>GodotObject.IsInstanceValid(eyePivot) ? eyePivot!.ToGlobal(eyeInPivot) : ToGlobal(Vector3.Up*restEyeHeight);
    // Sampled from the authored eye meshes before animation. Decorative head offsets and
    // facial animation never change the sight ray used by simulation.
    internal float SimulationEyeHeight=>restEyeHeight*development.Y*Scale.Y;
    private Vector3 restEyeLocal=Vector3.Up*.30f;
    // (U.5) Eyes for simulation in the actor's frame. Upright poses keep the standing height; a
    // posture that moves the whole body (crawling, swimming, lying, getting up, distress) carries
    // the authored rest eye point with the body root. Head turns, gestures and blinks never move it.
    // On all fours the eyes follow the established crawl posture (body pitch and the raised chin
    // about the head pivot), not the live stroke rocking or the frame-paced easing onto all fours,
    // so sight on the ground never depends on presentation timing.
    internal Vector3 SimulationEyeOffset=>PoseKind==TamagochiPoseKind.Crawl ? CrawlEyeOffset() :
        PoseKind is TamagochiPoseKind.Water or TamagochiPoseKind.Sleep or
        TamagochiPoseKind.Rest or TamagochiPoseKind.Rise or TamagochiPoseKind.Distress ? Transform*(restEyeLocal*development) : Vector3.Up*SimulationEyeHeight;
    private Vector3 restHeadLocal=Vector3.Up*.235f;
    private Vector3 CrawlEyeOffset()
    {
        var eye=restEyeLocal*development;var pivot=restHeadLocal*development;
        var raised=pivot+Basis.FromEuler(new(Mathf.DegToRad(CrawlChin),0,0))*(eye-pivot);
        return new Transform3D(Basis.FromEuler(new(Mathf.DegToRad(CrawlPitch),0,0)),Vector3.Up*CrawlHeight)*raised;
    }
    private bool crawls, wasCrawling;
    internal static bool IsCrawling(Node3D art) => art is ImportedTamagochi model && model.wasCrawling;
    // The model crawls instead of walking (young Tamagochi); it cannot stand to hold a large item.
    internal static bool CrawlsByNature(Node3D art) => art is ImportedTamagochi model && model.crawls;
    private float poseHeading,turnGait;
    internal static void StandForAction(Node3D art) { if (art is ImportedTamagochi model) model.wasCrawling=false; }
    // Held in the player's arms (SADX/SA2B style): upright body, level head, legs hanging
    // and paws slightly out. Clears any crawl/lying choreography left on the head and limbs.
    private TamagochiExpression heldFace;
    internal TamagochiExpression HeldFace=>heldFace;
    private float heldIntensity;
    internal static Vector3 Lean(Node3D art)=>art is ImportedTamagochi { softBody:{} body } ? body.Rotation : Vector3.Zero;
    private (string Who,float Relation,float Trust,int Bond,int Joy,int Kindness,int Charm,int Solitude)? heldInputs;
    private float heldComfortAt;
    internal string HeldReason { get; private set; }="";
    internal static void HeldPose(Node3D art,float time)
    {
        if (art is not ImportedTamagochi model) return;
        // Carried by the player: the carry owns the whole base pose until the Tamagochi is put down.
        using var carry=Authorize(art,PlayerCarry,TamagochiPoseKind.Held,()=>model.heldExternally,"Player carry");
        if(model.heldExternally && !carry.Granted)return;
        // Cache comfort once per pickup; current accepted mood events still own the emotional channel.
        bool newHold=model.PoseKind!=TamagochiPoseKind.Held;
        if(newHold){HalfEyes(art,false);SmileEyes(art,false);}
        StandForAction(art);
        // Whoever carries it turns: that is not the turning of its own feet.
        if(art.GetParent() is Node3D carried)model.poseHeading=carried.Rotation.Y;
        MovePose(art,0,false,false,false,false,false,false);
        if(!Pose(art,TamagochiPoseKind.Held))return;
        var state=model.personality;var p=state?.Personality;
        var inputs=(GameContext.ActiveCharacter,state?.RelationshipWith() ?? 0,state?.TrustIn() ?? 0,state?.Bond ?? 0,(int)(state?.Joy ?? 50)/10,p?.Kindness ?? 0,p?.Charm ?? 0,p?.Solitude ?? 0);
        if(newHold || model.heldInputs!=inputs && model.presentationClock-model.heldComfortAt>=3)
        {
            (model.heldFace,model.heldIntensity,model.HeldReason)=TamagochiExpressiveness.HeldReaction(state);
            model.heldInputs=inputs;model.heldComfortAt=model.presentationClock;
        }
        model.alignSoles=false;
        art.Position=Vector3.Zero;
        // The feet hang and swing a little, both the same way: one after the other would look like walking.
        float sway=Mathf.Sin(time*1.5f);
        foreach (var (suffix,side) in new[]{("L",-1),("R",1)})
        {
            if (art.FindChild("Foot"+suffix,true,false) is Node3D foot)
                foot.Rotation=new(.32f+sway*.035f,0,side*.06f);
            if (art.FindChild("Paddle"+suffix,true,false) is Node3D paw)
                paw.Rotation=new(-.35f,0,side*(.38f+sway*.02f));
        }
    }
    public static void ApplyDevelopment(Node3D art,PetState state)
    {
        if (art is not ImportedTamagochi model) return;
        model.crawls=TamagochiWalkingPace.Crawls(state.Run);
        // Keep the current reach until the item executor releases its contact.
        if(TamagochiGrip.Owned(model))return;
        model.TakeFigure(TamagochiFigure.Of(state));
        model.development=TamagochiFigure.Of(state).Body;model.TakeLook(TamagochiLook.Of(state));model.TakeSprout(TamagochiSprout.Of(state));
        if(!model.tracked && model.softBody!=null)model.softBody.Scale=model.development; // right from the first picture
        TamagochiBody.Apply(model,state,TamagochiFigure.Common(state).Body); // the same room for every specialization of a stage
    }

    public override void _PhysicsProcess(double delta)
    {
        RestoreIdleGestureOffsets();
        if (softBody==null || GetParent() is not Node3D actor) return;
        float dt=(float)delta;
        if (dt<=0) return;
        if(sportMotionDriven){idleGestures?.Cancel(presentationClock,"Sports animation");idleOffsets=default;softBody.Rotation=Vector3.Zero;softBody.Scale=development;return;}
        Vector3 at=actor.GlobalPosition;
        Vector3 shift=at-lastPosition;
        Vector3 velocity=tracked && shift.Length()<.5f ? shift/dt : Vector3.Zero;
        if(!tracked || shift.Length()>.5f) { lastVelocity=velocity; softness=softnessVelocity=Vector3.Zero; lastHeading=actor.Rotation.Y; bodyTwist=twistVelocity=0; }
        // In the arms it is carried, it does not walk: no steps in its body, and the steps of the carrier only softly.
        bool carried=PoseKind==TamagochiPoseKind.Held;
        softnessVelocity+=actor.GlobalBasis.Inverse()*(lastVelocity-velocity).LimitLength(carried ? .6f : 3)*(carried ? .16f : .48f);
        softnessVelocity+=(-softness*58-softnessVelocity*12)*dt;
        softness=(softness+softnessVelocity*dt).LimitLength(.10f);
        float yawRate=tracked ? Mathf.Clamp(Mathf.AngleDifference(lastHeading,actor.Rotation.Y)/dt,-5,5) : 0;
        twistVelocity+=(-yawRate*.9f-bodyTwist*48-twistVelocity*11)*dt;
        bodyTwist=Mathf.Clamp(bodyTwist+twistVelocity*dt,-.075f,.075f);
        if(!carried)softPhase+=velocity.Length()*dt*13;
        float walkingSoftness=carried ? 0 : Mathf.Min(.007f,velocity.Length()*.003f)*Mathf.Sin(softPhase);
        softBody.Rotation=new(softness.Z,bodyTwist,-softness.X);
        float stretch=Mathf.Clamp(softness.Y*.65f+walkingSoftness,-.045f,.045f);
        softBody.Scale=new Vector3(1-stretch*.45f,1+stretch,1-stretch*.45f)*development*ActStretch;
        lastPosition=at; lastVelocity=velocity; lastHeading=actor.Rotation.Y; tracked=true;
        if (discardTime>0)
        {
            discardTime=Mathf.Max(0,discardTime-dt);
            if (FindChild("PaddleR",true,false) is Node3D paw)
                paw.Rotation=new(-2.9f+(.55f-discardTime)*6,0,.20f);
        }
        UpdatePresentation(dt,actor);
        if (alignSoles && Mathf.Abs(Rotation.X)<.6f)
        {
            EnsureSoles();
            var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.30f,at-Vector3.Up*.16f,1));
            if (hit.Count>0 && ((Vector3)hit["normal"]).Y>.70f)
            {
                float bottom=float.MaxValue;
                bottom=LowestSole();
                if (bottom<float.MaxValue)
                    GlobalPosition+=Vector3.Up*Mathf.Clamp(((Vector3)hit["position"]).Y+.003f-bottom,-.12f,.12f);
                ConformStanceFeet();
            }
        }
        PlantDanceFeet(actor); // G.6: a dancer's feet stand on their footprints
        ApplyIdleGestureVisuals();
        // Last word on the limbs for this frame: whatever the poses above wrote, arms stay on
        // their shoulders and feet under the body.
        KeepLimbsAttached(this);
        if(PoseKind==TamagochiPoseKind.Crawl)
        {
            crawlLiftWeight=Mathf.MoveToward(crawlLiftWeight,crawlLegMoving ? 1 : 0,dt*8);
            ApplyCrawlFeet();KeepLimbsAttached(this);
            RestOnFloor(this,1,.08f);
            ApplyCrawlFeet();KeepLimbsAttached(this);
            RestOnFloor(this,1,.08f,liftOnly:true);
        }
        else {crawlContacts.Clear();crawlLiftWeight=1;}
    }
    private void EnsureSoles()
    {
        if (soleVertices.Count>0) return;
        foreach (string name in new[]{"FootL","FootR"})
        {
            if (FindChild(name,true,false) is not Node3D foot) continue;
            var meshes=new System.Collections.Generic.List<MeshInstance3D>();
            if (foot is MeshInstance3D own) meshes.Add(own);
            foreach (var child in foot.FindChildren("*","MeshInstance3D",true,false)) meshes.Add((MeshInstance3D)child);
            foreach (var mesh in meshes)
            {
                var vertices=new System.Collections.Generic.List<Vector3>();
                for(int surface=0;surface<mesh.Mesh.GetSurfaceCount();surface++)
                    vertices.AddRange(mesh.Mesh.SurfaceGetArrays(surface)[(int)Mesh.ArrayType.Vertex].AsVector3Array());
                soleVertices[mesh]=vertices.ToArray();
            }
        }
    }
    private readonly System.Collections.Generic.Dictionary<Node3D,Vector3> feet=new();
    private readonly System.Collections.Generic.Dictionary<Node3D,(Vector3 Position,Vector3 Scale)> paddleRest=new();
    private readonly System.Collections.Generic.Dictionary<Node3D,(Node3D Sleep,Node3D Happy,Node3D Squint)> eyeShapes=new();
    private readonly System.Collections.Generic.Dictionary<MeshInstance3D,(Material? Original,ShaderMaterial Half)> lids=new();
    private static readonly Shader LidShader=new() { Code="""
        shader_type spatial;
        render_mode cull_disabled;
        uniform sampler2D eye_texture : source_color, hint_default_white;
        uniform vec4 eye_color : source_color = vec4(1.0);
        uniform float midpoint;
        uniform float slant=0.0;
        uniform float eye_mid_x=0.0;
        uniform float eye_height=0.1;
        uniform float openness=1.0;
        uniform float opacity=1.0;
        varying float eye_x;
        varying float eye_y;
        void vertex() { eye_y=VERTEX.y; eye_x=VERTEX.x; }
        void fragment() {
            if (eye_y>midpoint+(openness-.5)*eye_height+slant*(eye_x-eye_mid_x)) discard;
            ALBEDO=(texture(eye_texture,UV)*eye_color).rgb;
            ALPHA=opacity;
            ROUGHNESS=.82;
        }
        """ };
    private bool eyesClosed, eyesHappy, eyesHalf, eyesSquint;

    public static void CloseEyes(Node3D art,bool closed)
    {
        if (art is not ImportedTamagochi model) return;
        if (model.eyesClosed==closed) return;
        model.eyesClosed=closed;
        model.RefreshEyes();
    }

    public static void SmileEyes(Node3D art,bool happy)
    {
        if (art is not ImportedTamagochi model || model.eyesHappy==happy) return;
        model.eyesHappy=happy;
        model.RefreshEyes();
    }

    internal static void SquintEyes(Node3D art){if(art is ImportedTamagochi model){model.eyesSquint=true;model.RefreshEyes();}}

    // The displeased-eyes flag of a physical action or the mood orb: always with its concrete reason.
    private string halfReason="";
    private bool halfAngry;
    public static void HalfEyes(Node3D art,bool half,string reason="Upset",bool angry=false)
    {
        if (art is not ImportedTamagochi model) return;
        model.halfReason=half ? reason : "";model.halfAngry=half && angry;
        if (model.eyesHalf==half) return;
        model.eyesHalf=half;
        model.RefreshEyes();
    }

    private void RefreshEyes()
    {
        if (eyeShapes.Count==0)
        {
            foreach (var eye in FindChildren("*_Eye","MeshInstance3D",true,false))
            {
                if (eye is not MeshInstance3D mesh) continue;
                var bounds=mesh.GetAabb();
                var center=mesh.Transform*new Vector3(bounds.GetCenter().X,bounds.GetCenter().Y,bounds.End.Z+.006f);
                var parent=(Node3D)mesh.GetParent();
                AddLid(mesh,bounds.GetCenter().Y);
                foreach (var child in mesh.GetChildren())
                    if (child is MeshInstance3D rim)
                        AddLid(rim,(bounds.GetCenter().Y-rim.Position.Y)/rim.Scale.Y);
                eyeShapes[mesh]=(EyeLine(parent,center,false),EyeLine(parent,center,true),
                    EyeLine(parent,center,true,center.X<0 ? -1 : 1));
            }
        }
        ApplyEyeSurfaces();
        if(TamagochiFaceCensus.Enabled)TamagochiFaceCensus.Count(this);
    }

    private void AddLid(MeshInstance3D eye,float midpoint)
    {
        var lid=new ShaderMaterial { Shader=LidShader };
        if (eye.GetActiveMaterial(0) is StandardMaterial3D material)
        {
            if (material.AlbedoTexture!=null) lid.SetShaderParameter("eye_texture",material.AlbedoTexture);
            lid.SetShaderParameter("eye_color",material.AlbedoColor);
        }
        lid.SetShaderParameter("midpoint",midpoint);
        lid.SetShaderParameter("eye_mid_x",eye.GetAabb().GetCenter().X);
        lid.SetShaderParameter("eye_height",eye.GetAabb().Size.Y);
        lids.Add(eye,(eye.MaterialOverride,lid));
    }

    private Node3D EyeLine(Node3D parent,Vector3 center,bool happy,int squint=0)
    {
        var line=new Node3D { Position=center };
        parent.AddChild(line);
        if(!FirstModel){line.AddChild(InkLine(parent,center,happy,squint));return line;}
        var ink=new Color("655649");
        if (happy && squint==0)
        {
            var surface=FaceSurface(parent);
            Vector3 Surface(Vector2 point)
            {
                float front=surface(point);
                return new(point.X-center.X,point.Y-center.Y,(float.IsNegativeInfinity(front) ? center.Z-.005f : front+.0008f)-center.Z);
            }
            var ribbon=new SurfaceTool(); ribbon.Begin(Mesh.PrimitiveType.Triangles);
            var points=new[]{new Vector2(center.X-.026f,center.Y-.012f),new Vector2(center.X,center.Y+.014f),new Vector2(center.X+.026f,center.Y-.012f)};
            for(int segment=0;segment<2;segment++) for(int sample=0;sample<12;sample++)
            {
                var p0=points[segment].Lerp(points[segment+1],sample/12f);
                var p1=points[segment].Lerp(points[segment+1],(sample+1)/12f);
                var across=(p1-p0).Orthogonal().Normalized()*.0032f;
                foreach(var point in new[]{p0-across,p1-across,p1+across,p0-across,p1+across,p0+across}) ribbon.AddVertex(Surface(point));
            }
            ribbon.GenerateNormals();
            line.AddChild(new MeshInstance3D { Name="FlatSmile",Mesh=ribbon.Commit(),MaterialOverride=new StandardMaterial3D {
                AlbedoColor=ink,CullMode=BaseMaterial3D.CullModeEnum.Disabled,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded } });
            return line;
        }

        const float radius=.004f;
        int segments=happy ? 2 : 8;
        Vector3 previous=Vector3.Zero;
        for (int i=0;i<=segments;i++)
        {
            float x=-1+2f*i/segments;
            float y=happy ? .016f-.030f*Mathf.Abs(x) : .016f*x*x-.010f;
            var point=squint==0 ? new Vector3(x*.029f,y,0) :
                new Vector3(squint*(Mathf.Abs(x)-.5f)*.045f,x*.026f,0);
            GardenArt.Ball(line,point,Vector3.One*(2*radius),ink);
            if (i>0)
            {
                var bar=GardenArt.Cylinder(line,(previous+point)*.5f,radius,previous.DistanceTo(point),ink);
                bar.Quaternion=new Quaternion(Vector3.Up,(point-previous).Normalized());
            }
            previous=point;
        }
        return line;
    }

    public static void SleepPose(Node3D art,float elapsed=0,int manners=50)
    {
        if(!Pose(art,TamagochiPoseKind.Sleep))return;
        ApplySleepPose(art,elapsed,manners);
    }

    private static void ApplySleepPose(Node3D art,float elapsed,int manners)
    {
        StandForAction(art);
        if (art is ImportedTamagochi modelPose) modelPose.alignSoles=false;
        if (art.FindChild("HeadPivot",true,false) is Node3D head) head.Rotation=Vector3.Zero;
        float phase=Mathf.PosMod(elapsed,33);
        float back=Mathf.SmoothStep(0,1,Mathf.Clamp((phase-6)/1.4f,0,1));
        float otherSide=Mathf.SmoothStep(0,1,Mathf.Clamp((phase-18)/1.5f,0,1));
        float repeat=Mathf.SmoothStep(0,1,Mathf.Clamp((phase-30)/2.9f,0,1));
        float roll=Mathf.Lerp(Mathf.Lerp(88*back,-88,otherSide),0,repeat);
        ApplyGait(art,0,false,false);
        CloseEyes(art,true);
        var scale=art.Scale;
        Basis LyingBasis(float angle) => new Basis(Vector3.Back,Mathf.DegToRad(angle))*
            new Basis(Vector3.Right,-Mathf.Pi/2);
        // Rest on the back and heels, rather than balancing the entire body on the skull.
        const float backTilt=.19f;
        float recline=backTilt*(1-Mathf.Abs(roll)/88);
        art.Basis=(LyingBasis(roll)*new Basis(Vector3.Right,recline)).Scaled(scale);
        if(art.FindChild("HeadPivot",true,false) is Node3D pillow)
            pillow.Rotation=new(recline*.64f,0,0);
        foreach(int side in new[]{-1,1})
            if(art.FindChild(side<0 ? "FootL" : "FootR",true,false) is Node3D heel)
                heel.Rotation=new(-recline*.9f,side*recline*.6f,0);
        if (art is ImportedTamagochi model)
        {
            int key=(int)Mathf.Round(roll/5)*5;
            if (!model.sleepOffsets.TryGetValue(key,out float offset))
            {
                float bottom=0;
                var inverse=art.GlobalTransform.AffineInverse();
                var pose=(LyingBasis(key)*new Basis(Vector3.Right,backTilt*(1-Mathf.Abs(key)/88))).Scaled(scale);
                foreach (var node in art.GetChild(0).FindChildren("*","MeshInstance3D",true,false))
                {
                    if (node is not MeshInstance3D mesh || mesh.Mesh==null || !mesh.IsVisibleInTree() || mesh.Name==CrestedHead) continue; // it lies on its soft crest
                    var relative=inverse*mesh.GlobalTransform;
                    for (int surface=0;surface<mesh.Mesh.GetSurfaceCount();surface++)
                        foreach (var vertex in mesh.Mesh.SurfaceGetArrays(surface)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
                            bottom=Mathf.Min(bottom,(pose*(relative*vertex)).Y);
                }
                model.sleepOffsets[key]=offset=-bottom+.005f;
            }
            art.Position=Vector3.Up*offset;
        }
        float sideWeight=Mathf.Abs(roll)/88;
        foreach (var side in new[]{-1,1})
            if (art.FindChild(side<0 ? "PaddleL" : "PaddleR",true,false) is Node3D paw)
            {
                bool under=side*roll<0;
                var comfortable=under ? new Vector3(-1.75f,side*.35f,side*.70f) : new Vector3(-.85f,-side*.40f,side*.27f);
                paw.Rotation=new Vector3(-.23f,0,side*.10f).Lerp(comfortable,sideWeight);
            }
        if (manners>=50) return;
        float stretch=Mathf.SmoothStep(0,1,Mathf.Clamp((phase-9)/1.3f,0,1))*
            (1-Mathf.SmoothStep(0,1,Mathf.Clamp((phase-14)/1.2f,0,1)));
        float scratch=phase is >22 and <24.5f ? Mathf.Sin(Mathf.Pi*(phase-22)/2.5f) : 0;
        for (int side=-1;side<=1;side+=2)
        {
            string suffix=side<0 ? "L" : "R";
            if (art.FindChild("Foot"+suffix,true,false) is Node3D foot)
                foot.Rotation=new(-.28f*stretch,0,side*.57f*stretch);
            if (art.FindChild("Paddle"+suffix,true,false) is not Node3D paw) continue;
            var loose=paw.Rotation.Lerp(new Vector3(-.40f*stretch,0,side*(.06f+.88f*stretch)),stretch);
            var behindBack=new Vector3(1.35f+.25f*Mathf.Sin(phase*23),-.35f,-.82f);
            paw.Rotation=side==1 ? loose.Lerp(behindBack,scratch) : loose;
        }
    }

    // Small steps on two feet in a game of the circle, also for one who still crawls when it goes somewhere.
    internal static void StepPose(Node3D art,float phase,bool moving)
    {
        MovePose(art,phase,false,false,false,false,false,false);if(moving && CanWearStep(art))ApplyGait(art,phase,true,false);
    }
    private static bool CanWearStep(Node3D art)=>art is ImportedTamagochi {wasCrawling:false};
    public static void CloudPose(Node3D art,float elapsed,float weight=1)
    {
        if(!Pose(art,TamagochiPoseKind.Rest))return;
        StandForAction(art);
        if (art is ImportedTamagochi model) model.alignSoles=false;
        float blend=Mathf.SmoothStep(0,1,Mathf.Clamp(weight,0,1));
        ApplyGait(art,0,false,false); CloseEyes(art,false);
        art.Quaternion=Quaternion.Identity.Slerp(new Quaternion(Vector3.Right,-1.30f),blend);
        art.Position=Vector3.Up*Mathf.Lerp(.008f,.075f,blend);
        if (art.FindChild("HeadPivot",true,false) is Node3D head)
            head.Rotation=new(-.23f*blend,CloudLook(elapsed)*blend,0);
        // Lying back: the arms turn about the shoulders to rest on the grass beside the body and
        // the body itself settles onto the floor; no limb is moved away from the body.
        foreach (int side in new[]{-1,1})
        {
            if (art.FindChild(side<0 ? "PaddleL" : "PaddleR",true,false) is Node3D paw)
                paw.Quaternion=paw.Quaternion.Slerp(TowardFloor(paw,side,.45f),blend);
            if (art.FindChild(side<0 ? "FootL" : "FootR",true,false) is Node3D foot)
                foot.Rotation=new(-.35f*blend,0,side*.10f*blend);
        }
        KeepLimbsAttached(art);
        RestOnFloor(art,blend);
    }

    // Rotation (in the paddle's parent space) that points the arm at the floor, splayed a little
    // outward to its own side so the paws land beside the body rather than under it.
    private static Quaternion TowardFloor(Node3D paw,int side,float splay)
    {
        var parent=paw.GetParent<Node3D>();
        var down=(parent.GlobalBasis.Inverse()*Vector3.Down).Normalized();
        var aim=(down+new Vector3(side*splay,0,0)).Normalized(); // the body's own side
        return aim.IsFinite() ? new Quaternion(Vector3.Down,aim).Normalized() : Quaternion.Identity;
    }

    private static float CloudLook(float elapsed)
    {
        float phase=Mathf.PosMod(elapsed,18);
        if (phase<3.4f) return -.46f;
        if (phase<4.5f) return Mathf.Lerp(-.46f,.42f,Mathf.SmoothStep(0,1,(phase-3.4f)/1.1f));
        if (phase<9) return .42f;
        if (phase<9.85f) return Mathf.Lerp(.42f,0,Mathf.SmoothStep(0,1,(phase-9)/.85f));
        if (phase<14.8f) return 0;
        if (phase<16.1f) return Mathf.Lerp(0,-.46f,Mathf.SmoothStep(0,1,(phase-14.8f)/1.3f));
        return -.46f;
    }

    public static void StandUpPose(Node3D art,Quaternion from,Vector3 fromHeight,float progress,bool fromCrawl=false)
    {
        // Getting up: lying → paws planted → pushing up → standing. Every limb only turns about
        // its own joint (paws at the shoulders, feet under the body); the floor is reached by
        // placing the body (RestOnFloor), so arms and feet stay attached throughout. The limbs
        // start from exactly where the previous pose (sleep, crawl, fall) left them.
        bool starting=art is ImportedTamagochi before && before.PoseKind!=TamagochiPoseKind.Rise;
        if(!Pose(art,TamagochiPoseKind.Rise))return;
        if (art is not ImportedTamagochi model) return;
        model.alignSoles=false;
        float t=Mathf.Clamp(progress,0,1);
        if (starting || model.riseFrom.Count==0) model.CaptureRiseStart();
        ApplyGait(art,0,false,false); CloseEyes(art,false);
        float push=Mathf.SmoothStep(0,1,Mathf.Clamp((t-(fromCrawl ? 0 : .28f))/(fromCrawl ? .85f : .65f),0,1));
        // Gather weight over the paws, push, then settle over the feet.
        float gather=fromCrawl ? 0 : Mathf.Sin(Mathf.Pi*Mathf.SmoothStep(0,.54f,t));
        float settle=Mathf.Sin(Mathf.Pi*Mathf.SmoothStep(.66f,1,t));
        art.Quaternion=from.Slerp(Quaternion.Identity,push)*Quaternion.FromEuler(new(.13f*settle,.085f*gather,.095f*gather));
        art.Position=fromHeight.Lerp(Vector3.Up*.008f,push);
        if (art.FindChild("HeadPivot",true,false) is Node3D head) head.Rotation=new(.18f*(1-push)-.18f*gather-.08f*settle,-.09f*gather,0);
        // How much the start pose still shows, and how firmly the paws are planted. From a crawl
        // the paws come off the ground at once (turned up about the shoulders, so they do not
        // drag), and the body is carried up by the feet.
        float leave=Mathf.SmoothStep(0,1,Mathf.Clamp(t/(fromCrawl ? .035f : .22f),0,1));
        float brace=fromCrawl ? 1-push : 1-Mathf.SmoothStep(.70f,.97f,t);
        float crawlLift=CrawlRiseLift*Mathf.SmoothStep(0,1,Mathf.Clamp(t/.035f,0,1));
        foreach(int side in new[]{-1,1})
        {
            string suffix=side<0 ? "L" : "R";
            if (art.FindChild("Paddle"+suffix,true,false) is Node3D paw)
            {
                var planted=fromCrawl ? Quaternion.FromEuler(new(CrawlPawReach-crawlLift,side*.22f,side*.26f)) : TowardFloor(paw,side,.35f);
                var target=paw.Quaternion.Normalized().Slerp(planted,fromCrawl ? brace : Mathf.Clamp(brace+side*.13f*settle,0,1));
                paw.Quaternion=model.riseFrom.TryGetValue(paw,out var start) ? start.Slerp(target,leave) : target;
            }
            if (art.FindChild("Foot"+suffix,true,false) is Node3D foot && model.riseFrom.TryGetValue(foot,out var footStart))
                foot.Quaternion=footStart.Slerp(foot.Quaternion.Normalized(),Mathf.SmoothStep(0,1,Mathf.Clamp(t/.45f,0,1)));
        }
        KeepLimbsAttached(art);
        RestOnFloor(art,1,.12f);
    }
    internal const float CrawlRiseLift=.5f;
    // Limb rotations at the moment getting up began.
    private readonly System.Collections.Generic.Dictionary<Node3D,Quaternion> riseFrom=new();
    private void CaptureRiseStart()
    {
        riseFrom.Clear();
        foreach (string name in new[]{"PaddleL","PaddleR","FootL","FootR"})
            if (FindChild(name,true,false) is Node3D limb) riseFrom[limb]=limb.Quaternion.Normalized();
    }

    public static void BallHitPose(Node3D art,Vector3 ball,float progress)
    {
        if(!CanResetGripPose(art) || TamagochiGrip.Owned(art))return;
        float reach=Mathf.Sin(Mathf.Clamp(progress,0,1)*Mathf.Pi);
        HandshakePose(art,ball,reach);
        // The flick turns about the shoulder joint (the paddle node), so the arm stays attached.
        if (art.FindChild("PaddleR",true,false) is Node3D paw)
            paw.Basis=new Basis(paw.Basis.X.Normalized(),-.3f*reach)*paw.Basis;
    }

    public static void LieDown(Node3D art,float progress,int manners=50)
    {
        if(!Pose(art,TamagochiPoseKind.Sleep))return;
        float t=Mathf.SmoothStep(0,1,Mathf.Clamp(progress,0,1));
        ApplySleepPose(art,0,manners);
        var rotation=art.Quaternion;
        var height=art.Position;
        float fold=Mathf.Sin(Mathf.Pi*Mathf.SmoothStep(0,.58f,t));
        float lower=Mathf.SmoothStep(.10f,.94f,t);
        float brace=Mathf.Sin(Mathf.Pi*Mathf.SmoothStep(.06f,.91f,t));
        art.Quaternion=Quaternion.Identity.Slerp(rotation,lower)*Quaternion.FromEuler(new(.16f*fold,0,-.09f*brace));
        art.Position=(Vector3.Up*.008f).Lerp(height,lower);
        if(art.FindChild("HeadPivot",true,false) is Node3D head)
            head.Rotation=head.Rotation*lower+new Vector3(.19f*fold+.28f*brace,0,.05f*brace);
        foreach(int side in new[]{-1,1})
        {
            string suffix=side<0 ? "L" : "R";
            if(art.FindChild("Paddle"+suffix,true,false) is Node3D arm && !TamagochiGrip.OwnsArm(art,side>0))
            {
                float load=Mathf.Sin(Mathf.Pi*Mathf.SmoothStep(.06f+side*.035f,.91f,t));
                arm.Quaternion=Quaternion.Identity.Slerp(arm.Quaternion.Normalized(),lower)
                    .Slerp(TowardFloor(arm,side,.32f),load);
            }
            if(art.FindChild("Foot"+suffix,true,false) is Node3D foot)
                foot.Rotation=foot.Rotation*lower+new Vector3(-.46f*brace,side*.16f*brace,0);
        }
        KeepLimbsAttached(art);
        RestOnFloor(art,brace,.12f);
        CloseEyes(art,t>.7f);
    }

    // Ground steps follow the distance actually travelled. Each foot (or crawling limb)
    // spends half the cycle planted, moving back linearly by 2×stride while the body moves
    // forward the same distance, then lifts and swings forward: planted feet do not skate.
    internal const float WalkStride=.045f, SprintStride=.065f;
    // Crawling keeps its earlier calm rhythm (about 4 rad/s at a 0.4 m/s crawl) instead of a
    // planted cycle, which made the paws patter far faster than in SADX/SA2.
    internal const float CrawlPhasePerMetre=22;
    // Crawl posture (SA2 reference: on hands and knees, head low in front, eyes level).
    // Tuned against SA2 garden footage with TamagochiAnimationReview (MORI_CRAWL capture).
    // Foot tuck describes the desired folded pose; ApplyCrawlFeet resolves it through the actual parent basis.
    internal static float CrawlPitch=62, CrawlChin=-55, CrawlHeight=0, CrawlPawReach=-1.9f, CrawlFootTuck=1.7f, CrawlLegSwing=.30f, CrawlArmSwing=.9f;
    internal static float CrawlArmLift=1.0f;
    private float crawlLegPhase;
    private bool crawlLegMoving;
    // One limb's crawl cycle: sweep goes -1 (reached forward) → +1 (pushed back) evenly over the planted half,
    // then eases back to -1 over the swing half while lift rises and falls (0..1).
    private static (float Sweep,float Lift) CrawlCycle(float phase)
    {
        float local=Mathf.PosMod(phase,Mathf.Tau);
        if (local<Mathf.Pi) return (2*local/Mathf.Pi-1,0);
        float swing=(local-Mathf.Pi)/Mathf.Pi;
        return (Mathf.Cos(swing*Mathf.Pi),Mathf.Sin(swing*Mathf.Pi));
    }
    private float stridePhase,strideMovedAt=-10;
    private Vector3 strideLast;
    private bool strideKnown;
    private float Stride(bool sprinting) => (sprinting ? SprintStride : WalkStride)*individualPace;
    private float DistancePhase(Node3D actor,bool sprinting,bool crawling,bool backwards)
    {
        var at=actor.GlobalPosition;at.Y=0;
        float travelled=strideKnown ? at.DistanceTo(strideLast) : 0;
        strideLast=at;strideKnown=true;
        if (travelled>.5f){travelled=0;crawlContacts.Clear();} // placement or teleport, not a step
        if (travelled>1e-5f) strideMovedAt=presentationClock;
        stridePhase+=(backwards ? -travelled : travelled)*(crawling ? CrawlPhasePerMetre/individualPace : Mathf.Pi/(2*Stride(sprinting)));
        return stridePhase+individualPhase;
    }
    // Planted half: from +stride to −stride linearly; swing half: back to +stride with a lift.
    private static (float Forward,float Lift) StepCycle(float phase,float stride,float lift)
    {
        float local=Mathf.PosMod(phase,Mathf.Tau);
        if (local<Mathf.Pi) return (stride*(1-2*local/Mathf.Pi),0);
        float swing=(local-Mathf.Pi)/Mathf.Pi;
        // Continue backwards briefly through toe-off and match stance velocity at contact.
        float wave=Mathf.Sin(swing*Mathf.Pi);
        return (stride*(2*swing-1-2*Mathf.Sin(swing*Mathf.Tau)/Mathf.Pi),
            lift*wave*(1+.18f*Mathf.Sin(swing*Mathf.Tau)));
    }

    public static void Gait(Node3D art,float phase,bool moving,bool swimming,bool sprinting=false,bool struggling=false,bool distancePhase=false)
    {
        if(art is ImportedTamagochi model && model.BaseProtectedThisStep)return;
        ApplyGait(art,phase,moving,swimming,sprinting,struggling,distancePhase);
    }
    private static void ApplyGait(Node3D art,float phase,bool moving,bool swimming,bool sprinting=false,bool struggling=false,bool distancePhase=false)
    {
        if(!distancePhase && art is ImportedTamagochi tempo && tempo.personality!=null && !swimming && !tempo.crawls)phase=phase*1.65f*tempo.individualPace+tempo.individualPhase;
        // In the planted-step cycle the left foot is forward at phase 0, so the right arm leads then.
        float swing=moving ? (distancePhase && !swimming ? Mathf.Cos(phase) : Mathf.Sin(phase*(struggling ? 2.3f : 1))) : 0;
        for(int side=-1;side<=1;side+=2)
        {
            string suffix=side<0 ? "L" : "R";
            if (art is ImportedTamagochi model && art.FindChild("Foot"+suffix,true,false) is Node3D foot)
            {
                if (!model.feet.TryGetValue(foot,out var rest)) model.feet[foot]=rest=foot.Position;
                if (distancePhase && moving && !swimming)
                {
                    var (forward,lift)=StepCycle(phase+(side<0 ? 0 : Mathf.Pi),model.Stride(sprinting),sprinting ? .045f : .032f);
                    foot.Rotation=new(lift*(sprinting ? 7f : 9f),0,0); // toes drop a little while the foot is lifted
                    foot.Position=rest+new Vector3(0,lift,forward);
                    goto Paddle;
                }
                float stride=side*swing;
                float angle=stride*(swimming ? (struggling ? 1.05f : .55f) : sprinting ? .92f : .70f);
                float heelClearance=swimming || stride<=0 ? 0 : Mathf.Abs(Mathf.Sin(angle))*.077f;
                foot.Rotation=new(angle,0,0);
                foot.Position=rest+(swimming ? Vector3.Up*(struggling ? stride*.019f : 0) :
                    new Vector3(0,heelClearance+Mathf.Max(0,stride)*.025f,stride*(sprinting ? .043f : .032f)));
            }
            Paddle:
            if (!TamagochiGrip.OwnsArm(art,side>0) && art.FindChild("Paddle"+suffix,true,false) is Node3D paddle)
            {
                if (art is ImportedTamagochi imported)
                {
                    if (!imported.paddleRest.TryGetValue(paddle,out var restPaddle))
                        imported.paddleRest[paddle]=restPaddle=(paddle.Position,paddle.Scale);
                    paddle.Position=restPaddle.Position;
                    paddle.Scale=restPaddle.Scale;
                }
                paddle.Rotation=new(sprinting ? -.98f+side*swing*.10f : -side*swing*(swimming ? (struggling ? 1.52f : 1.02f) : .49f),
                    swimming ? side*.32f*Mathf.Cos(phase) : moving && !sprinting ? side*swing*.14f : 0,
                    side*(swimming ? .43f+.19f*side*swing : sprinting ? .18f : .04f+swing*.08f));
            }
        }
    }

    public static void MovePose(Node3D art,float phase,bool moving,bool water,bool swims,bool sprinting,bool airborne,bool flying,bool authoredPhase=false,bool forceCrawl=false,bool backwards=false)
    {
        if(art is ImportedTamagochi poseOwner && !poseOwner.CanApplyPose(water ? TamagochiPoseKind.Water :
            airborne ? TamagochiPoseKind.Air : moving ? TamagochiPoseKind.Walk : TamagochiPoseKind.Idle))return;
        var shownBody=art.Transform;
        var shownHead=(art.FindChild("HeadPivot",true,false) as Node3D)?.Quaternion;
        bool distanceGait=false;
        if (!water && !airborne && !authoredPhase && art is ImportedTamagochi strider && art.GetParent() is Node3D walker)
        {
            float travelledPhase=strider.DistancePhase(walker,sprinting,(strider.crawls || forceCrawl) && (moving || strider.wasCrawling),backwards);
            if (moving)
            {
                // Asked to walk but not travelling (blocked, waiting): stand rather than tread in place.
                moving=strider.presentationClock-strider.strideMovedAt<.2f;
                phase=travelledPhase;distanceGait=true;
            }
        }
        if(!Pose(art,water ? TamagochiPoseKind.Water : airborne ? TamagochiPoseKind.Air : moving ? TamagochiPoseKind.Walk : TamagochiPoseKind.Idle))return;
        bool turning=false;
        if (art is ImportedTamagochi turningModel && art.GetParent() is Node3D actor)
        {
            float change=Mathf.Abs(Mathf.AngleDifference(turningModel.poseHeading,actor.Rotation.Y));
            turningModel.poseHeading=actor.Rotation.Y;
            turning=change>.0004f && change<.5f && !moving && !water && !airborne;
            if (turning) { turningModel.turnGait+=change*8; phase=turningModel.turnGait; }
        }
        if (art is ImportedTamagochi feetModel) feetModel.alignSoles=!water && !airborne;
        CloseEyes(art,false);
        bool struggling=water && !swims;
        if (art is ImportedTamagochi model && model.eyesSquint!=struggling)
        {
            model.eyesSquint=struggling;
            model.RefreshEyes();
        }
        float pitch=water ? (swims ? 85 : 12+Mathf.Sin(phase*2.6f)*11) : sprinting ? 30 : airborne ? 20 : 0;
        if (art.FindChild("HeadPivot",true,false) is Node3D head)
            head.RotationDegrees=new(water ? -pitch+12 : 0,0,0);
        ApplyGait(art,phase,moving || water || turning,water,sprinting,struggling,distanceGait);
        art.RotationDegrees=new(pitch,0,struggling ? Mathf.Sin(phase*2.3f)*15 : 0);
        art.Position=Vector3.Up*(water ? (swims ? .19f : -.085f)+Mathf.Sin(phase*(struggling ? 2.1f : 1))*(struggling ? .032f : .012f) :
            airborne ? .025f : .008f);
        if (art is ImportedTamagochi crawler)
        {
            bool crawl=(crawler.crawls || forceCrawl) && (moving || crawler.wasCrawling) && !water && !airborne;
            // Standing up from a crawl has its own rising animation (TamagochiRising); getting down is eased here.
            if (crawl && !crawler.wasCrawling) crawler.crawlShift=CrawlShiftTime;
            if (!crawl) crawler.crawlShift=0;
            crawler.wasCrawling=crawl;
            if (crawl)
            {
                Pose(art,TamagochiPoseKind.Crawl);
                crawler.alignSoles=false;
                // The established crawl look (wide paw strokes, body rocking) at a calm cadence;
                // the phase follows the distance travelled so every executor crawls at one tempo.
                float stroke=moving ? Mathf.Sin(phase) : 0;
                art.RotationDegrees=new(CrawlPitch,stroke*3.5f,stroke*4);
                art.Position=new(stroke*.012f,CrawlHeight+(moving ? Mathf.Abs(stroke)*.005f : 0),0);
                if (art.FindChild("HeadPivot",true,false) is Node3D chin) chin.RotationDegrees=new(CrawlChin,stroke*4,0);
                foreach(int side in new[]{-1,1})
                    if (art.FindChild(side<0 ? "PaddleL" : "PaddleR",true,false) is Node3D paw)
                    {
                        // Turned about the shoulder only: at the crawl pitch the arm reaches the
                        // ground by itself, so the paw is never pulled away from the body.
                        // Planted half: the paw sweeps back evenly under the advancing body; swing half:
                        // it comes forward lifted outward, so the paw on the floor never skates forward.
                        var (sweep,lift)=moving ? CrawlCycle(phase+(side<0 ? 0 : Mathf.Pi)) : (0f,0f);
                        paw.Rotation=new(CrawlPawReach+sweep*CrawlArmSwing,side*.22f,side*(.26f+lift*CrawlArmLift));
                    }
                if(moving || turning)crawler.crawlLegPhase=phase;
                crawler.crawlLegMoving=moving || turning;
            }
            // Getting down on all fours eases the body and head
            // over CrawlShiftTime instead of snapping between 0° and 84°.
            if (crawler.crawlShift>0)
            {
                float step=crawler.presentationClock-crawler.crawlShiftClock;
                float dt=step>=0 && step<.1f ? step : 1f/60;
                crawler.crawlShiftClock=crawler.presentationClock;
                crawler.crawlShift=Mathf.Max(0,crawler.crawlShift-dt);
                float follow=1-Mathf.Exp(-12*dt);
                art.Transform=shownBody.InterpolateWith(art.Transform,follow);
                if (shownHead is Quaternion head0 && art.FindChild("HeadPivot",true,false) is Node3D headNode)
                    headNode.Quaternion=head0.Normalized().Slerp(headNode.Quaternion.Normalized(),follow).Normalized();
            }
            // On all fours, floor contact comes from the body's height (after the easing above),
            // never from pulling paws or feet away from the body.
            if (crawler.wasCrawling){crawler.ApplyCrawlFeet();RestOnFloor(art,1,.08f);}
            // Guided flight is the last layer: nothing above (gait, crawl) is left on the limbs.
            crawler.WeightTransfer(phase,distanceGait && !crawl && moving,sprinting,airborne && !flying,
                water || flying || crawl || authoredPhase);
            crawler.FlightLayer(airborne && flying && !water);
        }
        KeepLimbsAttached(art);
    }
    private const float CrawlShiftTime=.35f;
    private float crawlShift,crawlShiftClock=-1;

    public static void ClimbPose(Node3D art,float elapsed)
    {
        if(!Pose(art,TamagochiPoseKind.Air))return;
        CloseEyes(art,false);
        ApplyGait(art,elapsed*11,true,false);
        art.Position=Vector3.Up*.014f;
        art.Rotation=new(.19f,0,0);
        for (int side=-1;side<=1;side+=2)
            if (art.FindChild(side<0 ? "PaddleL" : "PaddleR",true,false) is Node3D paw)
                paw.Rotation=new(-1.62f+side*.58f*Mathf.Sin(elapsed*11),0,side*.22f);
    }

    public static void CourtshipPose(Node3D art,float rub,float jump)
    {
        if(TamagochiGrip.Owned(art) || !Pose(art,TamagochiPoseKind.Interaction))return;
        CloseEyes(art,false);
        ApplyGait(art,0,false,false);
        art.Position=Vector3.Up*(jump*.28f-.034f);
        art.Rotation=new(-.14f*(1-jump),0,0);
        if (art.FindChild("HeadPivot",true,false) is Node3D head) head.Rotation=new(.09f,rub,0);
        foreach (var (suffix,side) in new[]{("L",-1),("R",1)})
        {
            if (art.FindChild("Foot"+suffix,true,false) is Node3D foot)
                foot.Position+=new Vector3(side*.012f,0,.040f*(1-jump));
            if (art.FindChild("Paddle"+suffix,true,false) is Node3D paw)
                paw.Rotation=new(-2.75f*jump,0,side*(.12f+.28f*jump));
        }
    }

    public static void EatPose(Node3D art,float remaining)
        =>ApplyEatPose(art,remaining,null);

    internal static bool ApplyEatPose(Node3D art,float remaining,TamagochiGrip.Lease? grip)
    {
        if(grip==null ? TamagochiGrip.Owned(art) : !TamagochiGrip.Authorizes(art,grip,TamagochiGrip.Hands.Both))return false;
        if(!Pose(art,TamagochiPoseKind.Grip))return false;
        art.Rotation=new(.09f*Mathf.Sin(remaining*23),0,0);
        for(int side=-1;side<=1;side+=2)
        {
            string suffix=side<0 ? "L" : "R";
            if (art.FindChild("Paddle"+suffix,true,false) is Node3D paddle)
                paddle.Rotation=new(-.98f+.14f*Mathf.Sin(remaining*23),0,side*.29f);
        }
        return true;
    }

    public static void HandshakePose(Node3D art,Vector3 grip,float weight=1)=>HandshakePose(art,grip,weight,null);
    // With a token, the executor's own right-paw grip (held for the whole handshake) is used.
    internal static void HandshakePose(Node3D art,Vector3 grip,float weight,TamagochiGrip.Lease? token)
    {
        if(!CanResetGripPose(art) || (token==null ? TamagochiGrip.Owned(art) : !TamagochiGrip.Authorizes(art,token,TamagochiGrip.Hands.Right)))return;
        MovePose(art,0,false,false,false,false,false,false);
        if (art.FindChild("PaddleR",true,false) is not Node3D paw) return;
        if(token!=null)
        {
            weight=Mathf.Clamp(weight,0,1);
            if(!Pose(art,TamagochiPoseKind.Grip))return;
            art.Rotation=new(HandshakeLean*weight,-HandshakeTurn*weight,0);
            TamagochiGrip.OnePaw(art,grip,true,weight,token);
            return;
        }
        TransientGrips++;
        var contact=TamagochiGrip.For(art);
        if(contact.Claim(paw,TamagochiGrip.Hands.Right) is not {} lease)return;
        // Offering a paw: the body turns its right side a little toward the other Tamagochi and leans
        // in, so the paw meets the grip without stretching (the bodies cannot come closer than
        // their collision spheres allow). MovePose above has just reset the body rotation.
        weight=Mathf.Clamp(weight,0,1);
        try
        {
            if(!Pose(art,TamagochiPoseKind.Grip))return;
            art.Rotation=new(HandshakeLean*weight,-HandshakeTurn*weight,0);
            TamagochiGrip.OnePaw(art,grip,true,weight,lease);
        }
        finally{contact.Release(lease,art,resetPose:false);}
    }
    internal const float HandshakeTurn=.5f, HandshakeLean=.2f;

    public static void IdeaPose(Node3D art,float weight=1)
    {
        if(!Pose(art,TamagochiPoseKind.Thought))return;
        ApplyGait(art,0,false,false);
        CloseEyes(art,false);
        art.Rotation=Vector3.Zero;
        art.Position=Vector3.Zero;
        if (art.FindChild("HeadPivot",true,false) is Node3D head)
            head.Rotation=new Vector3(-.40f,-.43f,-.10f)*weight;
        if (art.FindChild("PaddleR",true,false) is Node3D paw)
            paw.Rotation=new Vector3(-1.38f,-.44f,.47f)*weight;
    }

    public static void ThinkPose(Node3D art,float remaining)
    {
        if(!Pose(art,TamagochiPoseKind.Thought))return;
        ApplyGait(art,0,false,false);
        art.Rotation=Vector3.Zero;
        art.Position=Vector3.Zero;
        if (art.FindChild("HeadPivot",true,false) is Node3D head)
            head.Rotation=new(-.28f,-.35f,.08f);
        if (art.FindChild("PaddleR",true,false) is Node3D hand)
            hand.Rotation=new(-1.42f,-.44f,.47f);
        if (art.FindChild("MoodOrb",true,false) is EmotionOrb orb) orb.SetThinking(true);
    }

    public static void ReceivePose(Node3D art,float reach)
        =>ApplyReceivePose(art,reach,null);

    internal static bool ApplyReceivePose(Node3D art,float reach,TamagochiGrip.Lease? grip)
    {
        if(grip==null ? TamagochiGrip.Owned(art) : !TamagochiGrip.Authorizes(art,grip,TamagochiGrip.Hands.Both))return false;
        if(!Pose(art,TamagochiPoseKind.Interaction))return false;
        art.Rotation=new(.14f*reach,0,0);
        for (int side=-1;side<=1;side+=2)
            if (art.FindChild(side<0 ? "PaddleL" : "PaddleR",true,false) is Node3D paw)
                paw.Rotation=new(-1.14f*reach,0,side*.30f*reach);
        return true;
    }

    // Two-paw hold of an item (instruments, shells, karate and racing grips). The same shared
    // reach as the beach-ball grip (TamagochiGrip). Arms owned by a grip session (a Tamagochi holding the
    // ball) are left to their owner, so no second writer moves them.
    // Grips claimed and released inside one call (review tools only; every game executor passes its token).
    internal static int TransientGrips { get; private set; }
    public static void InstrumentHands(Node3D art,Vector3 leftGrip,Vector3 rightGrip)=>InstrumentHands(art,leftGrip,rightGrip,null);
    internal static void InstrumentHands(Node3D art,Vector3 leftGrip,Vector3 rightGrip,TamagochiGrip.Lease? token)
    {
        if(token!=null)
        {
            if(!TamagochiGrip.Authorizes(art,token,TamagochiGrip.Hands.Both))return;
            Attend(art,TamagochiGrip.Current(token)!.Owner,(leftGrip+rightGrip)*.5f,65);TamagochiGrip.TwoPaws(art,leftGrip,rightGrip,1,token);
            return;
        }
        if (TamagochiGrip.Owned(art)) return;
        TransientGrips++;
        var contact=TamagochiGrip.For(art);
        if(contact.Claim(art) is not {} lease)return;
        try{Attend(art,lease.Owner,(leftGrip+rightGrip)*.5f,65);TamagochiGrip.TwoPaws(art,leftGrip,rightGrip,1,lease);}
        finally{contact.Release(lease,art,resetPose:false);}
    }

    // One paw holds an item (a rattle); the other keeps the pose it already has.
    internal static void OnePawGrip(Node3D art,Vector3 grip,bool right=true,TamagochiGrip.Lease? token=null)
    {
        if(token!=null)
        {
            if(!TamagochiGrip.Authorizes(art,token,right ? TamagochiGrip.Hands.Right : TamagochiGrip.Hands.Left))return;
            Attend(art,TamagochiGrip.Current(token)!.Owner,grip,65);TamagochiGrip.OnePaw(art,grip,right,1,token);
            return;
        }
        if (TamagochiGrip.Owned(art)) return;
        TransientGrips++;
        var contact=TamagochiGrip.For(art);
        if(contact.Claim(art,right ? TamagochiGrip.Hands.Right : TamagochiGrip.Hands.Left) is not {} lease)return;
        try{Attend(art,lease.Owner,grip,65);TamagochiGrip.OnePaw(art,grip,right,1,lease);}
        finally{contact.Release(lease,art,resetPose:false);}
    }

    // ---- Reaching with the model's own paw (no added geometry, no stretching) ----
    // The paddle mesh is the whole arm. It turns about its shoulder joint (the same joint the
    // sport rig uses) so its tip points at the target. The joint may give a little along the
    // reach — at most ArmGive of the arm's own length outward and ArmFold inward — and a target
    // beyond that is simply not reached: the paw stops at the nearest allowed point. The scale
    // always stays the rest scale. The arm length is measured from this model's paddle mesh, so
    // every form and size uses its own limit.
    internal const float ArmGive=.22f, ArmFold=.22f;
    // Shoulder joint height above the centre of the supplied paddle mesh, and the paddle tip
    // below the joint (the tip used by the sport clips and karate contact).
    internal const float ShoulderJoint=.062f, PaddleTipDepth=ShoulderJoint+.0541f, HipJoint=.040f;

    // Rest position and scale of a paddle in its parent; captured once, like the walk cycle does.
    internal static (Vector3 Position,Vector3 Scale) PaddleRest(Node3D art,Node3D paw)
    {
        if (art is not ImportedTamagochi model) return (paw.Position,Vector3.One);
        if (!model.paddleRest.TryGetValue(paw,out var rest)) model.paddleRest[paw]=rest=(paw.Position,paw.Scale);
        return rest;
    }
    // The tip of the arm in the paddle (joint) node's own space: the lowest point of its mesh.
    internal static Vector3 PaddleTipLocal(Node3D paw)
    {
        var mesh=paw as MeshInstance3D ?? paw.GetChildren().OfType<MeshInstance3D>().FirstOrDefault();
        if (mesh?.Mesh!=null)
        {
            var box=mesh.GetAabb();var centre=box.GetCenter();
            var offset=mesh==paw ? Transform3D.Identity : mesh.Transform;
            if (box.Size.Y>.005f) return offset*new Vector3(centre.X,box.Position.Y,centre.Z);
        }
        return Vector3.Down*PaddleTipDepth;
    }
    // The mesh that draws a limb (the limb node itself, or the mesh under a joint node).
    internal static MeshInstance3D? LimbMesh(Node3D limb)=>limb as MeshInstance3D ?? limb.GetChildren().OfType<MeshInstance3D>().FirstOrDefault();
    // Shoulder joint (parent space), arm tip at rest (parent space) and natural arm length.
    internal static (Vector3 Pivot,Vector3 Tip,float Length) ArmAtRest(Node3D art,Node3D paw)
    {
        var rest=PaddleRest(art,paw);
        var pivot=rest.Position; // the paddle node is the shoulder joint
        var tip=rest.Position+rest.Scale*PaddleTipLocal(paw);
        return (pivot,tip,pivot.DistanceTo(tip));
    }

    // Turns the paw toward a world-space target. Returns the distance left between the paw tip
    // and the target (0 when reached), or NaN when nothing could be done. The shoulder may give
    // outward by at most `stretch` of the arm's length (ArmGive unless the pose forbids it).
    internal static float ReachPaw(Node3D art,Node3D paw,Vector3 target,float weight=1,float stretch=ArmGive)
    {
        if (paw.GetParent() is not Node3D shoulder || !target.IsFinite()) return float.NaN;
        weight=Mathf.Clamp(float.IsFinite(weight) ? weight : 0,0,1);
        var rest=PaddleRest(art,paw);
        var (pivot,tipRest,length)=ArmAtRest(art,paw);
        // Whatever the previous pose was, start from the rest scale: nothing accumulates.
        var current=new Transform3D(new Basis(paw.Quaternion.Normalized()).Scaled(rest.Scale),paw.Position);
        if (!current.IsFinite()) current=new Transform3D(Basis.FromScale(rest.Scale),rest.Position);
        var local=shoulder.ToLocal(target);
        var toward=local-pivot;var natural=tipRest-pivot;
        if (length<1e-4f || toward.LengthSquared()<1e-8f || !local.IsFinite()) { paw.Transform=current; return float.NaN; }
        var direction=toward.Normalized();
        var turn=new Quaternion(natural.Normalized(),direction).Normalized();
        float give=Mathf.Clamp(toward.Length()-length,-ArmFold*length,Mathf.Clamp(stretch,0,ArmGive)*length);
        var reached=new Transform3D(new Basis(turn).Scaled(rest.Scale),pivot+turn*(rest.Position-pivot)+direction*give);
        paw.Transform=weight>=1 ? reached : current.InterpolateWith(reached,weight);
        paw.Scale=rest.Scale;
        float gap=paw.ToGlobal(PaddleTipLocal(paw)).DistanceTo(target);
        if (art is ImportedTamagochi model) model.LastReach[paw.Name]=(gap,length*shoulder.GlobalBasis.Scale.Y,weight,target);
        return gap;
    }
    // Diagnostics for checks: the last reach of each paddle (world metres; gap to the target,
    // natural arm length, blend weight, target).
    internal readonly System.Collections.Generic.Dictionary<string,(float Gap,float Length,float Weight,Vector3 Target)> LastReach=new();

    public static void InstrumentPose(Node3D art,float time,bool guitar)
        =>InstrumentPose(art,time,guitar,null);

    internal static void InstrumentPose(Node3D art,float time,bool guitar,TamagochiGrip.Lease? grip)
    {
        if(!CanResetGripPose(art) ||
            (grip==null ? TamagochiGrip.Owned(art) : !TamagochiGrip.Authorizes(art,grip,TamagochiGrip.Hands.Both)))return;
        MovePose(art,0,false,false,false,false,false,false);
        if(!ApplyReceivePose(art,.85f,grip))return;
        // An instrument is held against the body: the Tamagochi stands upright behind it rather than
        // leaning in, which would push its chin into the guitar or keyboard.
        art.Rotation=Vector3.Zero;
        if (art.FindChild("PaddleR",true,false) is Node3D paw)
            paw.Rotation=new(-1.02f+.22f*Mathf.Sin(time*(guitar ? 27 : 11)),0,.22f);
        if (art.FindChild("PaddleL",true,false) is Node3D left)
            left.Rotation=new(-1.10f+(guitar ? 0 : .17f*Mathf.Sin(time*13)),0,-.34f);
    }

    public static void BallReaction(Node3D art,float time,bool scold,bool polite,bool crying)
    {
        MovePose(art,0,false,false,false,false,false,false);
        Pose(art,TamagochiPoseKind.Distress);
        if (scold)
        {
            bool crossed=time>1;
            HalfEyes(art,!crossed,"Scolds the other Tamagochi after a ball conflict",angry:true);
            if (art is ImportedTamagochi model)
            {
                model.eyesSquint=crossed;
                foreach (var (eye,lid) in model.lids) lid.Half.SetShaderParameter("slant",
                    model.ToLocal(eye.ToGlobal(eye.GetAabb().GetCenter())).X>0 ? .35f : -.35f);
                model.RefreshEyes();
            }
            art.Rotation=new(.20f+Mathf.Sin(time*19)*.19f,0,0);
            foreach (var side in new[]{"L","R"})
                if (art.FindChild("Paddle"+side,true,false) is Node3D hand)
                    hand.Rotation=new(.5f+.6f*Mathf.Sin(time*19),0,side=="L" ? -.28f : .28f);
        }
        else if (polite)
        {
            CloseEyes(art,true);
            art.Rotation=new(Mathf.Sin(Mathf.Clamp(time/3,0,1)*Mathf.Pi)*.75f,0,0);
            ReceivePose(art,.62f);
            foreach (var side in new[]{"L","R"})
                if (art.FindChild("Paddle"+side,true,false) is Node3D hand)
                    hand.Rotation=new(-1.06f,side=="L" ? .65f : -.65f,side=="L" ? -.42f : .42f);
            art.Rotation=new(Mathf.Sin(Mathf.Clamp(time/3,0,1)*Mathf.Pi)*.75f,0,0);
        }
        else if (crying)
        {
            CryPose(art,time);
            CloseEyes(art,true);
            art.Position=Vector3.Up*-.025f;
            art.Rotation=new(.19f,0,0);
            if (art.FindChild("PaddleR",true,false) is Node3D hand)
                hand.Rotation=new(-1.85f,.25f,.20f+.25f*Mathf.Sin(time*4));
        }
        else HalfEyes(art,true,"Offended in the ball game");
    }

    public static void ClearBallReaction(Node3D art)
    {
        StopCrying(art); CloseEyes(art,false); HalfEyes(art,false);
        if (art is ImportedTamagochi model)
        {
            model.eyesSquint=false;
            foreach (var (_,lid) in model.lids) lid.Half.SetShaderParameter("slant",0f);
            model.RefreshEyes();
        }
        EndThink(art);
        MovePose(art,0,false,false,false,false,false,false);
    }

    // Crying is a face of the Distress pose itself; its pose authority decides who may show it.
    private static readonly object CryOwner=new();
    public static void CryPose(Node3D art,float remaining)
    {
        ReceivePose(art,.88f);
        Pose(art,TamagochiPoseKind.Distress);Express(art,CryOwner,TamagochiExpression.Sad,.3f);
        art.Rotation=new(.22f,0,.07f*Mathf.Sin(remaining*23));
        var tears=art.GetNodeOrNull<Node3D>(NodeNames.Tears);
        if (tears==null)
        {
            tears=new Node3D { Name="Tears" };
            art.AddChild(tears);
            foreach (int side in new[]{-1,1})
                GardenArt.Ball(tears,new(side*.052f,0,.131f),new(.019f,.038f,.019f),new("96dfff"));
        }
        tears.Visible=true;
        tears.Position=Vector3.Up*(.225f-Mathf.PosMod(remaining*-.27f,.13f));
    }

    public static void StopCrying(Node3D art) => art.GetNodeOrNull<Node3D>(NodeNames.Tears)?.Hide();

    public static void SetHappy(Node3D art,bool happy)
    {
        if (art.FindChild("MoodOrb",true,false) is EmotionOrb orb) orb.SetHappy(happy);
    }

    public static void PetAnimalPose(Node3D art,float remaining)
    {
        ReceivePose(art,.75f);
        if (art.FindChild("PaddleR",true,false) is Node3D paw)
            paw.Rotation=new(-1.18f+.38f*Mathf.Sin(remaining*17),-.25f,.21f);
        SetHappy(art,true);
    }

    public static void EndThink(Node3D art)
    {
        if (art is ImportedTamagochi {PoseKind:TamagochiPoseKind.Thought} &&
            art.FindChild("HeadPivot",true,false) is Node3D head) head.Rotation=Vector3.Zero;
        if (art.FindChild("MoodOrb",true,false) is EmotionOrb orb) orb.SetThinking(false);
    }

    public static ImportedTamagochi Build(Node3D parent,string form)
    {
        var model=new ImportedTamagochi();
        parent.AddChild(model);
        var document=new GltfDocument();
        var state=new GltfState();
        if (document.AppendFromFile(ProjectSettings.GlobalizePath(ModelFile),state)!=Error.Ok)
            throw new System.InvalidOperationException("Could not load the Tamagochi model "+ModelFile);
        var scene=document.GenerateScene(state);
        model.AddChild(scene);
        model.softBody=(Node3D)scene;
        // The supplied paddles turn about the middle of their mesh, so every arm pose used to swing
        // the shoulder end out of the body. Each paddle now hangs from a shoulder joint node that
        // keeps the "PaddleL/R" name (every pose writes to it unchanged); the mesh, renamed
        // "PaddleL/RMesh", sits under it exactly where it was, so the rest look is identical.
        // The feet likewise turn about the top of the foot, where it meets the body (Tamagochi have no
        // legs), instead of about the middle of the foot, which lifted that edge out of the body.
        foreach (var (limb,lift) in new[]{("Paddle",ShoulderJoint),("Foot",HipJoint)})
        foreach (string side in new[]{"L","R"})
            if (scene.FindChild(limb+side,false,false) is MeshInstance3D part)
            {
                var joint=new Node3D { Name=limb+side+"Joint" };
                scene.AddChild(joint);
                joint.Transform=new Transform3D(part.Basis,part.Transform*(Vector3.Up*lift));
                part.Name=limb+side+"Mesh";
                part.Reparent(joint,false);
                part.Transform=new Transform3D(Basis.Identity,Vector3.Down*lift);
                joint.Name=limb+side;
            }
        SplitWings(scene);
        var head=new Node3D { Name="HeadPivot", Position=new(0,.235f,0) };
        scene.AddChild(head);
        foreach (var child in scene.GetChildren())
        {
            string name=child.Name;
            if (child!=head && (name.StartsWith("Head_") || IsFacePart(name) || name.Contains("Mouth")))
                child.Reparent(head,true);
            if(IsMuzzle(name) && child is MeshInstance3D muzzle)muzzle.Visible=false;
        }
        Vector3 eyeCenter=Vector3.Zero;
        int eyes=0;
        foreach (var node in head.FindChildren("*_Eye","MeshInstance3D",true,false))
            if (node is MeshInstance3D eye)
            {
                eyeCenter+=head.ToLocal(eye.ToGlobal(eye.GetAabb().GetCenter()));
                eyes++;
            }
        DressDefault(scene);SetIris(model,DefaultIris);
        if (eyes>0)
        {
            model.eyePivot=head;
            model.eyeInPivot=eyeCenter/eyes;
            model.restEyeLocal=model.ToLocal(model.VisualEyes);
            model.restEyeHeight=model.restEyeLocal.Y;
            model.restHeadLocal=model.ToLocal(head.GlobalPosition);
        }
        model.authoredEyeLocal=model.restEyeLocal;
        var figure=TamagochiFigure.OfForm(form);model.TakeFigure(figure);model.development=model.softBody.Scale=figure.Body;
        var orb=new EmotionOrb { Name="MoodOrb", Position=new(0,.235f+EmotionOrb.OverHead,-.015f) };
        model.AddChild(orb);
        var orbColor=EmotionOrb.OrbColor;
        var light=GardenArt.Ball(orb,Vector3.Zero,new(.062f,.062f,.062f),orbColor);
        light.MaterialOverride=GardenArt.Material(orbColor,true);
        if(!FirstModel){light.Mesh=DropMesh();light.Scale=Vector3.One;orb.LightMesh=light;}
        return model;
    }
}

using Godot;
using System.Linq;

namespace Mori;

public partial class ToyCar : CharacterBody3D
{
    private static readonly Vector3 Home=new(10,0,5);
    // Shared with toy subclasses (BuildingBlocks) so they use the same play session, credit and cooldown.
    private protected CharacterBody3D? player;
    private TamagochiReservations? playRegistry;
    private TamagochiReservations? standaloneReservations;
    private ResourceReservation? playReservation,offeredReservation;
    private TamagochiIndividualAction? offeredBinding,playBinding;
    private TamagochiAction? offeredAction,playAction;
    private TamagochiActionOutcome playResult=TamagochiActionOutcome.Cancelled;
    private string playReason="Play interrupted";
    internal ResourceReservation? PlayReservation=>playReservation;
    internal bool BeginReservedPlay(CharacterBody3D actor,PetState state,ResourceReservation? reservation,
        TamagochiIndividualAction? binding=null,TamagochiAction? action=null)
    {
        offeredReservation=reservation;offeredBinding=binding;offeredAction=action;
        try{return BeginPlay(actor,state);}
        finally{offeredReservation=null;offeredBinding=null;offeredAction=null;}
    }
    private GardenGame? ReservationGame=>IsInsideTree() ? GetTree().CurrentScene as GardenGame : null;
    private TamagochiReservations Registry=>ReservationGame?.Reservations ?? (standaloneReservations??=new());
    private ResourceKey PlayKey(TamagochiReservations registry)=>GardenActivityClaims.Key(registry,ReservationGame?.ReservationArea ?? "fixture",this);
    private ResourceRequest PlayRequest(TamagochiReservations registry,CharacterBody3D actor)=>new(PlayKey(registry),
        Valid:()=>IsInstanceValid(this) && IsInsideTree() && !IsQueuedForDeletion() &&
            IsInstanceValid(actor) && actor.IsInsideTree() && !actor.IsQueuedForDeletion());
    internal bool ReservationFree()=>ReservationGame is {} game ?
        game.Reservations.Find(PlayKey(game.Reservations))==null :
        standaloneReservations==null || standaloneReservations.Find(PlayKey(standaloneReservations))==null;
    internal ResourceReservation? ReserveForEnsemble(CharacterBody3D actor)
    {
        var registry=Registry;
        return registry.Acquire(PlayRequest(registry,actor),registry.Begin(GardenActivityClaims.ActorId(actor),nameof(TamagochiMusicGroup)));
    }
    internal bool OwnsReservation(ResourceReservation lease)=>Registry.Owns(lease);
    internal void ReleaseReservation(ResourceReservation lease)=>Registry.Release(lease);
    private protected bool ReservePlayback(CharacterBody3D actor)
    {
        if(!IsInsideTree() || player!=null && player!=actor)return false;
        var registry=Registry;
        var owner=registry.Begin(GardenActivityClaims.ActorId(actor),GetType().Name);
        var key=PlayKey(registry);
        var previous=offeredReservation ?? playReservation;
        var action=offeredAction;
        var binding=IsBeachBall ? null : offeredBinding;
        bool direct=binding!=null && action==null;
        if(direct)
        {
            action=binding!.Plan(GetType().Name,"Individual toy",Name.ToString(),TamagochiActivity.Play,ActivityInterruptibility.Atomic,
                "Player offered this toy",(outcome,reason)=>CancelManagedPlay(actor,outcome,reason),replaceWander:true);
            if(action==null)return false;
        }
        var lease=binding!=null && action!=null
            ? previous==null ? registry.AcquireForAction(PlayRequest(registry,actor),binding.Lifecycle,action)
                : registry.TransferForAction(previous,binding.Lifecycle,action,GetType().Name)
            : previous!=null
            ? previous.Request.Key==key && previous.Owner.TamagochiId==owner.TamagochiId ? registry.Transfer(previous,owner) : null
            : registry.Acquire(PlayRequest(registry,actor),owner);
        if(lease==null)
        {if(direct)binding!.End(action,TamagochiActionOutcome.StartFailed,"Could not reserve the offered toy");return false;}
        playRegistry=registry;playReservation=lease;
        playBinding=binding;playAction=action;playResult=TamagochiActionOutcome.Cancelled;playReason="Play interrupted";
        if(direct)binding!.Confirm(action!,TamagochiActionPhase.Executing);
        return true;
    }
    internal void CancelManagedPlay(CharacterBody3D actor,TamagochiActionOutcome outcome,string reason)
    {
        if(!PlayedBy(actor))return;
        SetPlayResult(outcome,reason);CancelPlay(actor);
    }
    private protected void SetPlayResult(TamagochiActionOutcome result,string reason)
    {playResult=result;playReason=reason;}
    private void EndManagedPlay()
    {
        playBinding?.End(playAction,playResult,playReason);
        playBinding=null;playAction=null;
    }
    internal ResourceReservation? TransferPlayback(ResourceReservation prior,string executor,System.Guid? shared=null)
    {
        if(!ReferenceEquals(playReservation,prior) || playRegistry==null)return null;
        var owner=prior.Owner.Executor==executor ? prior.Owner with { SharedSessionId=shared } :
            playRegistry.Begin(prior.Owner.TamagochiId,executor,shared);
        var next=playRegistry.Transfer(prior,owner);
        if(next!=null)playReservation=next;
        return next;
    }
    // The play lease becomes the lease of a shared participant's action (new id, released by its cleanup).
    internal ResourceReservation? AdoptPlayback(ResourceReservation prior,TamagochiIndividualAction binding,TamagochiAction action,string executor)
    {
        if(!ReferenceEquals(playReservation,prior) || playRegistry==null)return null;
        var next=playRegistry.AdoptForAction(prior,binding.Lifecycle,action,executor);
        if(next!=null)playReservation=next;
        return next;
    }
    internal void ReleasePlaybackReservation()
    {
        if(playReservation!=null)playRegistry?.Release(playReservation);
        playReservation=null;
    }
    public override void _ExitTree(){ReleasePlayGrip();ReleasePlaybackReservation();EndManagedPlay();}
    private TamagochiGrip.Lease? playGrip;
    private Node3D? gripArt;

    private protected bool EnsurePlayGrip(Node3D art)
    {
        if(ReferenceEquals(gripArt,art) && TamagochiGrip.Current(playGrip) is {} current && current.Grip.Owns(current))return true;
        // The model was replaced while the item was held: the moved grip is resolved on the new model.
        if(TamagochiGrip.Current(playGrip) is {} moved && TamagochiGrip.Authorizes(art,moved,IsRattle ? TamagochiGrip.Hands.Right : TamagochiGrip.Hands.Both))
        {playGrip=moved;gripArt=art;return true;}
        ReleasePlayGrip();
        var hands=IsRattle ? TamagochiGrip.Hands.Right : TamagochiGrip.Hands.Both;
        var action=playAction?.Lifecycle?.Owns(playAction)==true ? playAction : null;
        playGrip=TamagochiGrip.For(art).Claim(this,hands,action);
        if(playGrip==null)return false;
        gripArt=art;
        playGrip.Grip.Enter(playGrip,TamagochiGrip.Phase.Hold);
        return true;
    }
    private protected void ReleasePlayGrip()
    {
        if(TamagochiGrip.Current(playGrip) is {} lease)
            lease.Grip.Release(lease,null,resetPose:false);
        playGrip=null;
        gripArt=null;
    }

    private protected void PlayHands(Node3D art,Vector3 left,Vector3 right)
    {
        ImportedTamagochi.Attend(art,this,(left+right)*.5f,65);
        TamagochiGrip.TwoPaws(art,left,right,1,playGrip);
    }

    private protected PetState? playTamagochi;
    private protected Node3D? playArt;
    private protected float playing, cooldown;
    private float phraseOffset;
    private protected string preferenceSession="";
    private protected string habitSession="";
    internal void CompleteSoloHabit()
    {
        if(ensemble!=null || playTamagochi is not {CanAct:true} || habitSession.Length==0 || !IsInstanceValid(player) ||
            !player!.IsInsideTree() || player.IsQueuedForDeletion() || !IsBeachBall && player.Position.DistanceTo(playOrigin)>1)return;
        playTamagochi.ActivityHabits.Credit(TamagochiActivity.Play,playTamagochi.History.Seconds,habitSession);habitSession="";
    }
    public virtual string PreferenceId=>LearnedPreferenceIds.Toy(IsRattle,IsFlute,IsElectricGuitar,IsSynthesizer,IsBeachBall,IsDrums);
    internal void CompleteLearnedPlay()
    {
        if(playTamagochi==null || preferenceSession.Length==0 || !IsInstanceValid(player) || !player!.IsInsideTree() || player.IsQueuedForDeletion() ||
            !IsBeachBall && player.Position.DistanceTo(playOrigin)>1)return;
        playTamagochi.LearnedPreferences.Credit(LearnedItemGroup.Toy,PreferenceId,playTamagochi.History.Seconds,preferenceSession);
        TamagochiToyAutonomy.For(playTamagochi).FinishedToy(playTamagochi,PreferenceId);
        preferenceSession="";
    }
    private System.Collections.Generic.HashSet<ToyCar>? ensemble;
    private string? socialActorId;
    private Vector3 placementFrom, placementTo, placementRotation;
    private protected Vector3 playOrigin, playForward;
    private Vector3 velocity;
    private bool held, inFlight;
    public bool IsRattle { get; init; }
    public bool IsFlute { get; init; }
    public bool IsElectricGuitar { get; init; }
    public bool IsSynthesizer { get; init; }
    public bool IsBeachBall { get; init; }
    public bool IsDrums { get; init; }
    public bool StadiumPrize { get; init; }
    public bool IsInstrument => IsFlute || IsElectricGuitar || IsSynthesizer || IsDrums;
    internal bool IsGroundToy => !IsInstrument && !IsRattle && !IsBeachBall;
    internal CharacterBody3D? PlayActor => player;
    internal bool PhysicallyHeldBy(CharacterBody3D actor)=>IsBeachBall ? ballHolder==actor :
        player==actor && playArt!=null && playing<PlayDuration && (IsRattle || IsInstrument);
    internal PetState? PlayState => playTamagochi;
    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {if(player==actor){playTamagochi=state;playArt=art;}}
    internal void FinishBall()
    {
        if (player==null) return;
        if (!IsBeachBall && IsInstanceValid(player) && Position.Y>player.Position.Y+.04f) Position=PlacementPoint(player);
        EndPlay();
    }
    public virtual string ItemName => IsDrums ? "drums" : IsBeachBall ? "beach ball" : IsElectricGuitar ? "electric guitar" : IsSynthesizer ? "synthesizer" : IsFlute ? "flute" : IsRattle ? "rattle" : "toy car";
    private int lastShake, bounces;
    internal int BounceCount=>bounces;
    private Node3D? strap;
    public float PlayDuration => IsInstrument ? 60 : 4;
    // Electric guitar held by a Tamagochi, relative to the Tamagochi (found with TamagochiArmReview --prop-search
    // against the real body, head and feet surfaces of the smallest and the widest Tamagochi): the
    // body sits in front of the Tamagochi's right side, the neck runs to its left, 10° forward and 20°
    // up, and the strings face away from the Tamagochi (rolled 25° up so the player sees them). The
    // right paw strums over the body, the left paw holds the neck; both within natural reach.
    private static readonly Vector3 GuitarNeck=new Vector3(-Mathf.Cos(Mathf.DegToRad(20))*Mathf.Cos(Mathf.DegToRad(10)),Mathf.Sin(Mathf.DegToRad(20)),Mathf.Sin(Mathf.DegToRad(10))*Mathf.Cos(Mathf.DegToRad(20))).Normalized();
    private static readonly Vector3 GuitarFace=(Vector3.Back-Vector3.Back.Dot(GuitarNeck)*GuitarNeck).Normalized().Rotated(GuitarNeck,Mathf.DegToRad(25));
    internal static readonly Basis GuitarHold=new(GuitarFace.Cross(GuitarNeck),GuitarFace,GuitarNeck);
    internal static readonly Vector3 GuitarHoldOffset=ImportedTamagochi.FirstModel ? new(.08f,.11f,.08f) : new(.11f,.08f,.06f);
    // The guitar model is drawn at this size (it used to be taller than a child Tamagochi).
    internal const float GuitarSize=.72f;
    // Under the mouth, clear of the chin (the round head of Pelmeshek comes lower and further forward).
    internal static readonly Vector3 FluteHoldOffset=ImportedTamagochi.FirstModel ? new(0,.148f,.145f) : new(0,.108f,.137f);
    internal static readonly Vector3 SynthHoldOffset=new(0,.065f,.21f);
    // Rattle held by its handle in the right paw (same search): handle end in front of the right
    // side at belly height, ball forward and 20° up, shaken ±0.25 rad about the grip, always away from the head.
    internal static readonly Vector3 RattleGripPoint=new(0,.038f,-.13f), RattleHoldOffset=new(.09f,.09f,.11f);
    internal const float RattleTilt=.35f, RattleShake=.25f;
    private Node3D? guitarArt;
    private Transform3D holdFrom;
    private Quaternion placementTurn;
    // Guitar coordinates (as authored, before GuitarSize) to the world.
    private Vector3 GuitarPoint(Vector3 local)=>guitarArt!=null ? guitarArt.ToGlobal(local) : ToGlobal(local);
    // Size of a Tamagochi's body (model scale times its growth), so props sit at the same place on
    // every form; offsets below are given for a body of size 1.
    internal static Vector3 BodySize(Node3D art)=>art is ImportedTamagochi && art.GetChildCount()>0 && art.GetChild(0) is Node3D body && art.GetParent() is Node3D actor ?
        body.GlobalBasis.Scale/actor.GlobalBasis.Scale : Vector3.One;
    private static Vector3 Held(CharacterBody3D actor,Node3D art,Vector3 offset)=>actor.Position+actor.Basis*(offset*BodySize(art));
    internal float PlayingSeconds => playing;
    // Checks only: jump to the last `seconds` of play to see the real ending without waiting a minute.
    internal void FastForward(float seconds){ if (player!=null) playing=Mathf.Max(playing,PlayDuration-seconds); }
    internal bool Performing => player!=null && playing<PlayDuration;
    internal bool CanJoin => IsInstrument && Performing && playing<50;
    internal void StartWith(ToyCar leader,string? visitorId=null,string? leaderId=null)
    {
        leader.HandOffToEnsemble();
        socialActorId=visitorId;leader.socialActorId=leaderId ?? leader.socialActorId;
        phraseOffset=leader.playing%1.20f; lastShake=-1;
        ensemble=leader.ensemble ?? new System.Collections.Generic.HashSet<ToyCar> { leader };
        leader.ensemble=ensemble; ensemble.Add(this);
        string contact=System.Guid.NewGuid().ToString("N");
        playTamagochi?.ObserveEvent(TamagochiStateEvent.PositiveSocial,"music-ensemble",contact);
        leader.playTamagochi?.ObserveEvent(TamagochiStateEvent.PositiveSocial,"music-ensemble",contact);
    }
    internal TamagochiAction? ManagedPlayAction=>playAction;
    internal TamagochiIndividualAction? ManagedPlayBinding=>playBinding;
    // A handover re-issued the lease under the shared session id; keep the current reference.
    internal void FollowReservation()
    {
        if(playRegistry!=null && playReservation is {} lease && !playRegistry.Owns(lease) &&
           playRegistry.Find(lease.Request.Key) is {} moved && moved.Owner.ActionId==lease.Owner.ActionId)playReservation=moved;
    }
    private void HandOffToEnsemble()
    {
        if(playAction==null || playReservation is not {} lease)return;
        // Already handed over to a shared session: the performer keeps its own action and lease.
        if(playAction.SharedSessionId!=null){FollowReservation();return;}
        if(TransferPlayback(lease,nameof(TamagochiMusicGroup),System.Guid.NewGuid())==null)return;
        SetPlayResult(TamagochiActionOutcome.Cancelled,"Transferred to musical ensemble");EndManagedPlay();
    }
    private void FinishEnsemble(bool successful=false)
    {
        var group=ensemble;
        if (group==null) return;
        if(successful && group.Count>1 && group.All(member=>
            IsInstanceValid(member) && IsInstanceValid(member.player) && member.player!.IsInsideTree() && !member.player.IsQueuedForDeletion() &&
            member.playTamagochi is {CanAct:true} && member.socialActorId!=null && member.player.Position.DistanceTo(member.playOrigin)<=1))
        {
            var members=group.Select(member=>(member.socialActorId!,member.playTamagochi!)).ToArray();
            // U.7: one completed ensemble is one semantic event of the shared social contract.
            if(ReservationGame?.SocialRoot is {} root)TamagochiSocial.SpentTimeTogether(root,TamagochiSocialActivity.Music,members,"music-ensemble","garden","music-"+habitSession,habitSession);
            else TamagochiSocialPartnerScorer.CompleteShared("music-ensemble",members,habitSession);
        }
        foreach(var member in group) member.ensemble=null;
        foreach(var member in group)
        {
            if (!IsInstanceValid(member) || member==this || member.player==null) continue;
            if(successful){member.CompleteLearnedPlay();member.SetPlayResult(TamagochiActionOutcome.Success,"Ensemble finished together");}
            member.placementFrom=member.Position; member.placementRotation=member.Rotation; member.placementTurn=member.Quaternion.Normalized();
            member.placementTo=member.PlacementPoint(member.player);
            member.playing=member.PlayDuration;
            member.GetNodeOrNull<AudioStreamPlayer3D>(NodeNames.TamagochiCue)?.Stop();
        }
    }
    public virtual bool CanPickUp => !held && !inFlight;
    // G.3A: a personal item (a learned instrument) is used only by its own Tamagochi and never by the player's hands.
    internal virtual bool UsableBy(PetState tamagochi) => true;
    internal virtual bool PlayerCanTake => CanPickUp;
    // How close a Tamagochi walks before it starts playing (TamagochiInterests).
    internal virtual float ApproachReach => IsInstrument ? .28f : .51f;
    internal bool PlayedBy(CharacterBody3D actor) => player==actor;
    internal virtual bool IsFavorite(PetState tamagochi) => IsInstrument ? tamagochi.FavoriteInstrument==(IsDrums ? "Drums" : IsFlute ? "Flute" : IsElectricGuitar ? "Electric Guitar" : "Synthesizer") : IsBeachBall ? tamagochi.PreferredToy=="Beach Ball" :
        tamagochi.PreferredToy==(IsRattle ? "Rattle" : "Toy Car");
    internal virtual void CancelPlay(CharacterBody3D actor)
    {
        if (!PlayedBy(actor)) return;
        if(!IsBeachBall)Position=PlacementPoint(actor);
        Rotation=new(0,actor.Rotation.Y,0);
        EndPlay();
    }

    public override void _Ready()
    {
        Position=IsFlute ? new Vector3(3.1f,0,1.7f) : IsRattle ? Home+new Vector3(-3,0,.5f) : Home;
        if (IsElectricGuitar) Position=new(4.2f,0,1.8f);
        if (IsSynthesizer) Position=new(5.4f,0,1.8f);
        if (IsDrums) Position=new(7.1f,0,2.1f);
        if (IsBeachBall) Position=new(8.2f,0,3.2f);
        CollisionLayer=0;
        AddChild(new CollisionShape3D { Position=Vector3.Up*(IsBeachBall ? .115f : .055f),
            Shape=IsBeachBall ? new SphereShape3D{Radius=.115f} : new BoxShape3D { Size=new(.15f,.10f,.27f) } });
        if(StadiumPrize)GardenArt.Shape(this,new TorusMesh{InnerRadius=.035f,OuterRadius=.045f},Vector3.Up*.10f,Vector3.One,new("e9c96e"));
        if (IsDrums)
        {
            foreach(float x in new[]{-.095f,.095f})
            {
                GardenArt.Shape(this,new CylinderMesh { TopRadius=.084f,BottomRadius=.068f,Height=.16f,RadialSegments=12 },new(x,.09f,0),Vector3.One,new("9c6140"));
                GardenArt.Cylinder(this,new(x,.177f,0),.084f,.018f,new("e9d9b6"));
                var rim=GardenArt.Shape(this,new TorusMesh { InnerRadius=.077f,OuterRadius=.089f,Rings=12,RingSegments=6 },new(x,.171f,0),Vector3.One,new("58666b"));
                foreach(float z in new[]{-.05f,.05f}) GardenArt.Shape(this,new BoxMesh(),new(x,.019f,z),new(.024f,.038f,.024f),new("654933"));
            }
            return;
        }
        if (IsBeachBall)
        {
            // Six curved panels on a spherical beach ball, rather than stacked shapes.
            var mesh=new SurfaceTool(); mesh.Begin(Mesh.PrimitiveType.Triangles);
            Color[] colors={new("f5df65"),new("f3f1df"),new("64bdd8"),new("f3f1df"),new("e57569"),new("f3f1df")};
            Vector3 Point(float lat,float lon) => new Vector3(Mathf.Sin(lat)*Mathf.Cos(lon),Mathf.Cos(lat),Mathf.Sin(lat)*Mathf.Sin(lon))*.115f+Vector3.Up*.115f;
            for (int panel=0;panel<6;panel++) for (int y=0;y<10;y++) for (int x=0;x<5;x++)
            {
                float a=y*Mathf.Pi/10,b=(y+1)*Mathf.Pi/10,c=(panel+x/5f)*Mathf.Tau/6,d=(panel+(x+1)/5f)*Mathf.Tau/6;
                foreach (var point in new[]{Point(a,c),Point(b,c),Point(b,d),Point(a,c),Point(b,d),Point(a,d)})
                { mesh.SetColor(colors[panel]); mesh.AddVertex(point); }
            }
            mesh.GenerateNormals();
            ballSpin=new Node3D{Position=Vector3.Up*.115f};AddChild(ballSpin);
            ballSpin.AddChild(new MeshInstance3D { Position=Vector3.Down*.115f,Mesh=mesh.Commit(),MaterialOverride=new StandardMaterial3D { VertexColorUseAsAlbedo=true,CullMode=BaseMaterial3D.CullModeEnum.Disabled,Roughness=.55f } });
            return;
        }
        if (IsElectricGuitar)
        {
            // Drawn under one node at GuitarSize so a Tamagochi can hold it with its short arms.
            guitarArt=new Node3D { Name="GuitarArt",Scale=Vector3.One*GuitarSize };
            AddChild(guitarArt);
            GardenArt.Ball(guitarArt,new(-.025f,.05f,-.03f),new(.18f,.065f,.21f),new("a94052"));
            GardenArt.Ball(guitarArt,new(.035f,.05f,.04f),new(.13f,.06f,.13f),new("b84c58"));
            GardenArt.Shape(guitarArt,new BoxMesh(),new(0,.055f,.185f),new(.045f,.025f,.28f),new("aa835b"));
            GardenArt.Shape(guitarArt,new BoxMesh(),new(0,.055f,.34f),new(.067f,.032f,.07f),new("d0ad75"));
            for (int i=0;i<6;i++) GardenArt.Shape(guitarArt,new BoxMesh(),new(-.015f+i*.006f,.072f,.15f),new(.0015f,.002f,.35f),new("dad4c1"));
            for (int i=0;i<7;i++) GardenArt.Shape(guitarArt,new BoxMesh(),new(0,.073f,.07f+i*.032f),new(.046f,.002f,.002f),new("a8a7a0"));
            return;
        }
        if (IsSynthesizer)
        {
            GardenArt.Shape(this,new BoxMesh(),new(0,.06f,0),new(.36f,.07f,.18f),new("394555"));
            for (int i=0;i<12;i++)
            {
                GardenArt.Shape(this,new BoxMesh(),new(-.154f+i*.028f,.10f,.028f),new(.025f,.014f,.11f),new("ebece1"));
                if (i%7 is not 2 and not 6) GardenArt.Shape(this,new BoxMesh(),new(-.14f+i*.028f,.113f,.003f),new(.015f,.018f,.065f),new("20252c"));
            }
            for (int i=0;i<4;i++) GardenArt.Ball(this,new(-.12f+i*.035f,.104f,-.061f),new(.013f,.009f,.013f),new("75bdac"));
            strap=new Node3D { Name="ShoulderStrap",Visible=false };
            AddChild(strap);
            // Ends at the Tamagochi's chest now that the keyboard is held close (it no longer passes into the body).
            var path=new[]{new Vector3(-.155f,.065f,.055f),new Vector3(-.12f,.095f,.08f),new Vector3(.12f,.095f,.08f),new Vector3(.155f,.065f,.055f)};
            for(int i=0;i<path.Length-1;i++)
            {
                var axis=path[i+1]-path[i];
                var ribbon=GardenArt.Shape(strap,new BoxMesh(),(path[i+1]+path[i])*.5f,new(.021f,axis.Length(),.008f),new("9f675e"));
                ribbon.Quaternion=new Quaternion(Vector3.Up,axis.Normalized());
            }
            return;
        }
        if (IsRattle)
        {
            GardenArt.Ball(this,new(0,.069f,.065f),new(.14f,.14f,.14f),new("dfa648"));
            GardenArt.Ball(this,new(0,.038f,-.055f),new(.058f,.067f,.20f),new("70a9b2"));
            return;
        }
        if (IsFlute)
        {
            var tube=GardenArt.Cylinder(this,new(0,.039f,0),.023f,.31f,new("d5bd81"));
            tube.RotationDegrees=new(0,0,90);
            for (int i=0;i<5;i++)
                GardenArt.Ball(this,new(-.066f+i*.034f,.060f,0),new(.013f,.003f,.013f),new("665540"));
            return;
        }
        GardenArt.Shape(this,new BoxMesh(),new(0,.062f,0),new(.14f,.071f,.26f),new("b35b42"));
        GardenArt.Shape(this,new BoxMesh(),new(0,.111f,-.028f),new(.116f,.05f,.107f),new("a1b8ba"));
        for (int side=-1;side<=1;side+=2)
            for (int axle=-1;axle<=1;axle+=2)
                GardenArt.Cylinder(this,new(side*.071f,.039f,axle*.077f),.039f,.027f,
                    new("33383a")).RotationDegrees=new(0,0,90);
    }

    public virtual void Advance(float dt)
    {
        cooldown=Mathf.Max(0,cooldown-dt);
        if (inFlight)
        {
            inFlight=!ThrowMotion.StepItem(this,ref velocity,dt,ref bounces);
            return;
        }
        if(IsBeachBall){if(!held)AdvanceBall(dt);return;}
        if (player==null) return;
        if (!IsInstanceValid(player) || player.Position.DistanceTo(playOrigin)>1)
        {
            SetPlayResult(TamagochiActionOutcome.ExecutionFailed,"Player or toy moved out of reach");
            EndPlay();
            return;
        }
        float before=playing;
        if (playing<PlayDuration) playTamagochi?.EnjoyPlay((IsInstrument ? .65f : 9)*Mathf.Min(dt,PlayDuration-playing),ItemName);
        playing+=dt;
        if (playing<PlayDuration) return;
        if (before<PlayDuration)
        {
            SetPlayResult(TamagochiActionOutcome.Success,"Finished prescribed play time");
            bool shared=ensemble!=null;
            playTamagochi?.ObserveEvent(TamagochiStateEvent.PlayFinished,ItemName);
            CompleteLearnedPlay();
            FinishEnsemble(successful:true);
            if(!shared)CompleteSoloHabit();
            GetNodeOrNull<AudioStreamPlayer3D>(NodeNames.TamagochiCue)?.Stop();
            placementFrom=Position;
            placementRotation=Rotation; placementTurn=Quaternion.Normalized();
            placementTo=PlacementPoint(player);
        }
        float progress=Mathf.SmoothStep(0,1,Mathf.Clamp((playing-PlayDuration)/.45f,0,1));
        Position=placementFrom.Lerp(placementTo,progress);
        // Turned the short way round (a quaternion), so a held guitar or rattle never flips over on its way down.
        Quaternion=placementTurn.Slerp(Quaternion.FromEuler(new(0,player.Rotation.Y,0)),progress).Normalized();
        if (playing>=PlayDuration+.45f) EndPlay();
    }

    private Vector3 PlacementPoint(CharacterBody3D actor)
    {
        var space=GetWorld3D().DirectSpaceState;
        var origin=actor.Position+Vector3.Up*.21f;
        foreach (float angle in new[]{0f,.65f,-.65f})
        {
            var ahead=origin+playForward.Rotated(Vector3.Up,angle)*.78f;
            if (space.IntersectRay(PhysicsRayQueryParameters3D.Create(origin,ahead,1)).Count>0) continue;
            var floor=space.IntersectRay(PhysicsRayQueryParameters3D.Create(ahead,ahead+Vector3.Down*.8f,1));
            if (floor.Count>0) return (Vector3)floor["position"]+Vector3.Up*.009f;
        }
        return actor.Position+playForward*.64f;
    }

    private protected virtual void EndPlay()
    {
        if(IsInstrument && playTamagochi!=null && playing>2)TamagochiToyAutonomy.For(playTamagochi).FinishedMusic(playTamagochi,playing>=PlayDuration);
        FinishEnsemble();
        ReleasePlayGrip();
        socialActorId=null;
        preferenceSession="";
        habitSession="";
        GetNodeOrNull<AudioStreamPlayer3D>(NodeNames.TamagochiCue)?.Stop();
        if (IsInstanceValid(playArt)) { playArt!.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(this,null,false); ImportedTamagochi.PauseAfterAction(playArt); }
        if (strap!=null) strap.Hide();
        if (IsBeachBall) DropBall();
        player=null;
        playTamagochi=null;
        playArt=null;
        held=false;
        cooldown=18;
        ReleasePlaybackReservation();
        EndManagedPlay();
    }

    public bool TakeFromPlay(System.Action? stopSharedSession=null)
    {
        if (playTamagochi==null) return false;
        playTamagochi.ChangeRelationship(-.55f);
        stopSharedSession?.Invoke();
        if(player!=null)EndPlay();
        return true;
    }

    public void Hold(Vector3 at)
    {
        if (strap!=null) strap.Hide();
        held=true;ballVelocity=Vector3.Zero;ballTossed=false;ballHolder=null;catcher=null;catchWindow=null;
        Position=at;
    }

    public void Toss(Vector3 impulse)
    {
        // Leaving the paws: a Tamagochi's carry grip on the item ends here.
        ReleaseCarryGrip();
        if (strap!=null) strap.Hide();
        held=false;ballHolder=null;catcher=null;catchWindow=null;
        // The beach ball has its own physics (one motion owner): released, it bounces as a tossed ball.
        if(IsBeachBall){inFlight=false;ballVelocity=impulse;ballTossed=true;BallOnGround=false;return;}
        ballVelocity=Vector3.Zero;
        inFlight=true;
        velocity=impulse; bounces=0;
    }

    public void HoldByTamagochi(CharacterBody3D actor,Node3D art)
    {
        if (IsRattle) { RattleGrip(actor,art,0); return; }
        // Carried close to the body (a Tamagochi's arm reaches only about 11–13 cm from the shoulder),
        // placed for this Tamagochi's body size, in the Tamagochi's own frame.
        Hold(Held(actor,art,IsSynthesizer ? SynthHoldOffset : IsFlute ? FluteHoldOffset : new(0,IsDrums ? .05f : .15f,IsDrums ? .22f : .15f)));
        Basis=actor.Basis*(IsSynthesizer ? new Basis(Vector3.Up,Mathf.Pi) : Basis.Identity);
        // Carried in the paws: the item's own grip, held from the handoff until it is played or put down.
        if(!(IsSynthesizer || IsFlute || IsDrums) || !EnsurePlayGrip(art))return;
        if (IsSynthesizer)
            ImportedTamagochi.InstrumentHands(art,ToGlobal(new(.12f,.06f,.06f)),ToGlobal(new(-.12f,.06f,.06f)),playGrip);
        else if (IsFlute)
            ImportedTamagochi.InstrumentHands(art,ToGlobal(new(-.065f,.039f,0)),ToGlobal(new(.085f,.039f,0)),playGrip);
        else if (IsDrums)
            ImportedTamagochi.InstrumentHands(art,ToGlobal(new(-.095f,.15f,-.07f)),ToGlobal(new(.095f,.15f,-.07f)),playGrip);
    }
    // The handoff ends without play (thrown away, offer interrupted): the paws let go.
    internal void ReleaseCarryGrip(){if(player==null)ReleasePlayGrip();}

    private void RattleGrip(CharacterBody3D actor,Node3D art,float phase)
    {
        // Held by the end of the handle in the right paw, in the Tamagochi's own frame. The shake turns
        // the rattle about that grip so the ball swings up and down in front, away from the head
        // and body (checked against the real surfaces for every phase), and the grip point stays
        // in the paw. Phase 0 is the resting hold it returns to.
        var grip=Held(actor,art,RattleHoldOffset);
        held=player==null; inFlight=false;
        Basis=actor.Basis*new Basis(Vector3.Right,-(RattleTilt+RattleShake*Mathf.Sin(phase)));
        Position=grip-Basis*RattleGripPoint;
        if (player==actor) PlaceHeld(Position,Basis);
        var contact=ToGlobal(RattleGripPoint);
        if(player==actor)
        {
            ImportedTamagochi.Attend(art,this,contact,65);
            TamagochiGrip.OnePaw(art,contact,true,1,playGrip);
        }
        else if(EnsurePlayGrip(art))ImportedTamagochi.OnePawGrip(art,contact,right:true,token:playGrip);
    }

    internal void PushAside(Vector3 travel)
    {
        if (!CanPickUp || player!=null && !IsGroundToy) return;
        var before=Position;
        GardenContact.Move(this,travel);
        GardenContact.SupportItem(this,before.Y);
        var shift=Position-before;
        if (player!=null)
        {
            playOrigin+=shift;
            if (playing>=PlayDuration) { placementFrom+=shift; placementTo+=shift; }
        }
    }

    public virtual bool BeginPlay(CharacterBody3D actor,PetState tamagochi)
    {
        if (GardenArt.IsPondWater(actor.Position) || (!IsRattle && !IsInstrument && !IsBeachBall && !tamagochi.EnjoysToyCars) || tamagochi.Fun>=100) return false;
        if(!ReservePlayback(actor))return false;
        player=actor; playTamagochi=tamagochi; socialActorId=null;playing=phraseOffset=0; held=inFlight=false;
        preferenceSession=System.Guid.NewGuid().ToString("N");
        habitSession=preferenceSession;
        lastShake=-1;
        playForward=Vector3.Back.Rotated(Vector3.Up,actor.Rotation.Y);
        playOrigin=actor.Position+playForward*.30f;
        ballStarted=false;
        if(!IsBeachBall){tamagochi.EnjoyPlay(.5f,ItemName);tamagochi.ObserveEvent(TamagochiStateEvent.PlayStarted,ItemName);}
        if(!IsBeachBall)Position=playOrigin;
        holdFrom=Transform;
        return true;
    }

    // Puts a played item in the Tamagochi's paws. During the first moment of play it is lifted and
    // turned from where it lay by the shortest rotation, so it never flips or jumps.
    private const float LiftSeconds=.35f;
    private void PlaceHeld(Vector3 at,Basis basis)
    {
        var target=new Transform3D(basis.Orthonormalized(),at);
        float k=Mathf.SmoothStep(0,1,Mathf.Clamp(playing/LiftSeconds,0,1));
        if (k>=1 || !holdFrom.IsFinite()) { Transform=target; return; }
        var lifted=holdFrom.InterpolateWith(target,k);
        // The item travels on an arc out in front of the Tamagochi, so turning it round (a keyboard
        // turns half a circle to face the Tamagochi) happens away from the body, never through it.
        if (player!=null)
        {
            var outward=target.Origin-player.GlobalPosition;outward.Y=0;
            if (outward.LengthSquared()>1e-6f) lifted.Origin+=outward.Normalized()*.12f*Mathf.Sin(k*Mathf.Pi);
        }
        Transform=lifted;
    }

    public virtual bool PlayPose(CharacterBody3D actor,Node3D art)
    {
        if (player!=actor) return false;
        if(IsBeachBall && BallManaged)return false;
        if((IsInstrument || IsRattle) && playing<PlayDuration &&
            (!ImportedTamagochi.CanResetGripPose(art) || !EnsurePlayGrip(art)))return false;
        ImportedTamagochi.StandForAction(art);
        playArt=art;
        if (IsBeachBall)
        {
            ImportedTamagochi.ReceivePose(art,.80f);
            ImportedTamagochi.Attend(art,this,GlobalPosition+Vector3.Up*.115f,55);
            return true;
        }
        if (playing>=PlayDuration)
        {
            ReleasePlayGrip();
            ImportedTamagochi.ReceivePose(art,.55f);
            // The bow toward the item being put down starts once the item has left the body.
            float down=Mathf.Clamp((playing-PlayDuration)/.45f,0,1);
            art.Rotation=new(.33f*Mathf.SmoothStep(.45f,1,down),0,0);
            return true;
        }
        float wobble=Mathf.Sin(playing*7);
        if (IsDrums)
        {
            PlaceHeld(Held(actor,art,new(0,0,.20f)),actor.Basis); // drum shells clear of the feet
            GardenContact.SupportItem(this,actor.Position.Y+.04f);
            ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
            // The paws beat the near half of each drumhead, within the arm's natural reach.
            PlayHands(art,ToGlobal(new(-.095f,.19f+.04f*Mathf.Max(0,Mathf.Sin(playing*Mathf.Tau*2)),-.06f)),
                ToGlobal(new(.095f,.19f+.04f*Mathf.Max(0,-Mathf.Sin(playing*Mathf.Tau*2)),-.06f)));
            if (art.FindChild("HeadPivot",true,false) is Node3D head) head.Rotation=new(.12f,0,0);
            int hit=(int)(playing*4);
            if (hit!=lastShake) { TamagochiSounds.Play(this,"drums"); lastShake=hit; }
            return true;
        }
        if (IsElectricGuitar || IsSynthesizer)
        {
            if (IsElectricGuitar) PlaceHeld(Held(actor,art,GuitarHoldOffset),actor.Basis*GuitarHold);
            // Keyboard flat at belly height, its near keys within reach and clear of the chin (--prop-search).
            else PlaceHeld(Held(actor,art,SynthHoldOffset),actor.Basis*new Basis(Vector3.Up,Mathf.Pi));
            if (strap!=null) strap.Show();
            ImportedTamagochi.InstrumentPose(art,playing,IsElectricGuitar,playGrip);
            if (IsSynthesizer)
                {
                PlayHands(art,ToGlobal(new(.09f,.105f,.06f)),ToGlobal(new(-.09f,.105f+.009f*Mathf.Sin(playing*13),.06f)));
                var look=GlobalPosition;look.Y=actor.Position.Y+.26f*BodySize(art).Y;ImportedTamagochi.Attend(art,this,look,70);
            }
            else
                // Left paw on the neck (sliding a little between chords), right paw strumming
                // across the strings over the body, on the string surface the player sees.
            {
                PlayHands(art,GuitarPoint(new(0,.06f,.17f+.02f*Mathf.Sin(playing*1.3f))),
                    GuitarPoint(new(.016f*Mathf.Sin(playing*27),.08f,.03f)));
                // Watching the chord hand on the neck (as guitarists do), the head stays up and the
                // chin clear of the guitar body instead of looking down between the paws.
                var look=GuitarPoint(new(0,.06f,.30f));look.Y=actor.Position.Y+.26f*BodySize(art).Y;
                ImportedTamagochi.Attend(art,this,look,70);
            }
            int phrase=(int)((playing+phraseOffset)/1.20f);
            if (phrase!=lastShake) { TamagochiSounds.Play(this,IsElectricGuitar ? "guitar" : "synth",(playing+phraseOffset)%1.20f); lastShake=phrase; }
            return true;
        }
        if (IsFlute)
        {
            PlaceHeld(Held(actor,art,FluteHoldOffset+new Vector3(0,.004f*wobble,0)),actor.Basis*new Basis(Vector3.Back,.06f*wobble));
            ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
            PlayHands(art,ToGlobal(new(-.065f,.039f,0)),ToGlobal(new(.085f,.039f,0)));
            int phrase=(int)(playing/1.24f);
            if (phrase!=lastShake) { TamagochiSounds.Play(this,"flute"); lastShake=phrase; }
            return true;
        }
        if (IsRattle)
        {
            ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
            RattleGrip(actor,art,playing*12);
            int shake=(int)(playing*4);
            if (shake!=lastShake) { TamagochiSounds.Play(this,"rattle"); lastShake=shake; }
            return true;
        }
        Position=playOrigin+playForward*(.14f*(1+wobble));
        GardenContact.SupportItem(this,actor.Position.Y+.04f);
        Rotation=new(0,actor.Rotation.Y,0);
        ImportedTamagochi.EatPose(art,playing);
        art.Rotation=new(.35f+.11f*wobble,0,0);
        return true;
    }

    public bool Use(CharacterBody3D actor,Node3D art,PetState tamagochi,out Vector3 target)
    {
        target=Position-Vector3.Back*.40f;
        if (!Available(actor,tamagochi) || actor.Position.DistanceTo(target)>.25f) return false;
        actor.Rotation=Vector3.Zero;
        return BeginPlay(actor,tamagochi) && PlayPose(actor,art);
    }

    public virtual bool Available(CharacterBody3D actor,PetState tamagochi) => UsableBy(tamagochi) &&
        (!IsBeachBall || new Vector2(Position.X-TamagochiRest.Bed.X,Position.Z-TamagochiRest.Bed.Z).Length()>1.95f) && !GardenArt.IsPondWater(actor.Position) && (IsRattle || IsInstrument || IsBeachBall || tamagochi.EnjoysToyCars) && tamagochi.Fun<(IsFavorite(tamagochi) || IsBeachBall ? 92 : 72) && (!IsInstrument || TamagochiToyAutonomy.For(tamagochi).CanChooseMusic(tamagochi)) &&
        cooldown<=0 && player==null && CanPickUp && actor.Position.DistanceTo(Position)<(IsFavorite(tamagochi) || IsBeachBall ? 12 : 7);
}

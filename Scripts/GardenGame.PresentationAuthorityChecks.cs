using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// --presentation-authority-check (U.5): the same inputs through Mori, a garden resident and an
// expedition companion, each built and replaced by its own real path. It checks that protected
// poses hold their channels across frames until their owner ends, that paw grips keep one token
// for the whole handling, that a model replacement moves pose authority, grip, gaze, face and
// symbol to the new model (contact recomputed with the new arms), that attention, faces and
// symbols are owner-scoped, that simulation eyes follow posture but not head animation, and that
// all three roles end in identical local transforms.
public partial class GardenGame
{
    private sealed class PresentationRole(string name,CharacterBody3D actor,Func<Node3D> art,Action<string> replace)
    {
        internal readonly string Name=name;
        internal readonly CharacterBody3D Actor=actor;
        internal ImportedTamagochi Art=>(ImportedTamagochi)art();
        internal readonly Action<string> Replace=replace;
        internal readonly Dictionary<string,Transform3D> Digest=new();
        internal readonly Dictionary<string,Vector3> Eyes=new();
    }
    private bool presentationAuthorityStarted;

    private async void RunPresentationAuthorityChecks()
    {
        if(presentationAuthorityStarted)return;
        presentationAuthorityStarted=true;
        SetPhysicsProcess(false);
        int passed=0;
        try
        {
            void Check(bool ok,string message)
            {
                if(!ok)throw new InvalidOperationException(message);
                passed++;GD.Print("PRESENTATION_AUTHORITY_OK: "+message);
            }
            const float dt=1f/60;
            PetState Template()=>new(){Form="seed",Run=400,Swim=300,Fly=300,Power=300,Stamina=300,Energy=100,Fullness=100,Joy=60};
            var template=Template();
            if(!pet.CanAct)throw new InvalidOperationException("The isolated profile needs an acting Mori");
            if(carrying)throw new InvalidOperationException("Mori must not be carried at the start");

            // Mori: the garden's own model and replacement path.
            pet.Form="seed";
            friend.Position=new(20,0,24);
            ReplaceMoriModel(preserve:true);
            // Resident: a real GardenEgg node with its own replacement path.
            var residentState=Template();
            var resident=new GardenEgg{Data=new GardenEggState{Hatched=true,Tamagochi=residentState,Color="White"},Position=new(22,0,24)};
            world.AddChild(resident);
            // Companion: a real ExpeditionCompanion with its editor rebind.
            var companion=new ExpeditionCompanion(world,new("u5-authority-companion","White",Template()),new(24,0,24),0);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            resident.SetPhysicsProcess(false);
            var roles=new[]
            {
                new PresentationRole("Mori",friend,()=>friendArt,form=>{pet.Form=form;ReplaceMoriModel(preserve:true);}),
                new PresentationRole("Resident",resident,()=>resident.Art,form=>{resident.Data.Tamagochi!.Form=form;resident.RefreshArt(preserve:true);}),
                new PresentationRole("Companion",companion.Body,()=>companion.Art,form=>
                {
                    var next=SaveStore.Snapshot(companion.Pet.State);next.KeepCurrentRuntimeFrom(companion.Pet.State);next.Form=form;
                    companion.Rebind(new(companion.Pet.Id,companion.Pet.Color,next));
                }),
            };
            void Prepare(PresentationRole role)
            {
                var art=role.Art;art.SetPhysicsProcess(false);
                ImportedTamagochi.ApplyDevelopment(art,template);
                ImportedTamagochi.ResetPresentationIdentity(art,template,"u5-same-input");
            }
            void Present(PresentationRole role)=>role.Art._PhysicsProcess(dt);
            static Dictionary<string,Transform3D> Pose(ImportedTamagochi art)
            {
                var result=new Dictionary<string,Transform3D>{["root"]=art.Transform};
                foreach(string name in new[]{"HeadPivot","PaddleL","PaddleR","FootL","FootR"})
                    if(art.FindChild(name,true,false) is Node3D limb)result[name]=limb.Transform;
                return result;
            }
            static bool Same(Dictionary<string,Transform3D> a,Dictionary<string,Transform3D> b)=>
                a.Count==b.Count && a.All(p=>b.TryGetValue(p.Key,out var t) && p.Value.IsEqualApprox(t));
            // Roles stand at different world points: 0.1 mm absorbs float rounding of world-space contacts.
            static bool Close(Transform3D a,Transform3D b)=>a.Origin.DistanceTo(b.Origin)<1e-4f &&
                (a.Basis.X-b.Basis.X).Length()<1e-4f && (a.Basis.Y-b.Basis.Y).Length()<1e-4f && (a.Basis.Z-b.Basis.Z).Length()<1e-4f;
            void Foreign(PresentationRole role)=>ImportedTamagochi.MovePose(role.Art,1.3f,true,false,false,false,false,false,authoredPhase:true);

            foreach(var role in roles)
            {
                Prepare(role);
                var art=role.Art;
                ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);Present(role);

                // 1. Sleep: the sleeping executor owns the base pose across frames it does not write.
                bool sleeping=true;var sleeper=new object();
                for(int f=0;f<20;f++)
                {
                    using(var pose=ImportedTamagochi.AuthorizeSleep(art,sleeper,()=>sleeping))
                        if(pose.Granted)ImportedTamagochi.SleepPose(art,f*dt,50);
                    Present(role);
                }
                var slept=Pose(art);
                for(int f=0;f<3;f++){Foreign(role);ImportedTamagochi.Gait(art,2,true,false);Present(role);}
                bool allChannels=new[]{TamagochiVisualChannels.Body,TamagochiVisualChannels.Head,TamagochiVisualChannels.Legs,TamagochiVisualChannels.LeftArm,TamagochiVisualChannels.RightArm}
                    .All(art.VisualOwnership.Occupied);
                Check(art.PoseAuthorityKind==TamagochiPoseKind.Sleep && art.PoseAuthoritySource=="Sleep" && allChannels && Same(Pose(art),slept),
                    $"{role.Name}: sleep keeps body, head, legs and arms for frames its executor did not write "+
                    $"(kind {art.PoseAuthorityKind}, source {art.PoseAuthoritySource}, channels {allChannels}, same {Same(Pose(art),slept)}, "+
                    $"differs {string.Join(",",Pose(art).Where(p=>!p.Value.IsEqualApprox(slept[p.Key])).Select(p=>p.Key))})");
                Check(!ImportedTamagochi.CanResetGripPose(art) && TamagochiGrip.For(art).Claim(new object())==null && !TamagochiGrip.Owned(art),
                    $"{role.Name}: a grip cannot take the arms of a sleeping Tamagochi");

                // 2. The player's carry outranks sleep; the sleeping executor is refused meanwhile.
                ImportedTamagochi.BindPresentation(art,template,true,"u5-same-input");
                for(int f=0;f<6;f++){ImportedTamagochi.HeldPose(art,f*dt);Present(role);}
                bool refused;
                using(var pose=ImportedTamagochi.AuthorizeSleep(art,sleeper,()=>sleeping))refused=!pose.Granted;
                var carried=Pose(art);
                Foreign(role);Present(role);
                Check(refused && art.PoseAuthoritySource=="Player carry" && art.PoseKind==TamagochiPoseKind.Held && Same(Pose(art),carried),
                    $"{role.Name}: the carry owns the pose over a still-active sleep and refuses ground writes");
                ImportedTamagochi.BindPresentation(art,template,false,"u5-same-input");
                sleeping=false;
                Check(art.PoseAuthorityKind==null,$"{role.Name}: putting down and waking release every pose authority");

                // 3. Getting up holds Rise until the rising ends; then ground poses resume.
                var rising=new TamagochiRising();
                rising.Begin(art);
                for(int f=0;f<100 && rising.Active;f++)
                {
                    rising.Step(art,dt);Present(role);
                    if(f==40)
                    {
                        var during=Pose(art);Foreign(role);
                        Check(art.PoseAuthoritySource=="Getting up" && Same(Pose(art),during),$"{role.Name}: getting up refuses a late ground pose");
                    }
                }
                Check(!rising.Active && art.PoseAuthorityKind==null,$"{role.Name}: the rising authority ends with the rising");
                ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);Present(role);
                Check(art.PoseKind==TamagochiPoseKind.Idle,$"{role.Name}: ground pose is accepted after the protected poses ended");
                role.Digest.Clear();foreach(var (k,v) in Pose(art))role.Digest["after-rise/"+k]=v;

                // 4. A held item: one grip token for the whole handling, contact within reach.
                var item=new object();var holder=new TamagochiGripHolder(item);
                Vector3 Front(ImportedTamagochi model,bool right)
                {
                    TamagochiGrip.Shoulder(model,right,out var joint,out float reach);
                    return joint+role.Actor.GlobalBasis.Z*reach*.62f+Vector3.Down*reach*.25f;
                }
                var grip=holder.Hold(art);
                float gap=grip==null ? float.PositiveInfinity : TamagochiGrip.TwoPaws(art,Front(art,false),Front(art,true),1,grip);
                Present(role);
                var held=Pose(art);
                var token=holder.Lease;
                for(int f=0;f<3;f++){Foreign(role);Present(role);}
                var after=Pose(art);
                Check(grip!=null && gap<=TamagochiGrip.ContactTolerance && ReferenceEquals(holder.Hold(art),token) &&
                    after["PaddleL"].IsEqualApprox(held["PaddleL"]) && after["PaddleR"].IsEqualApprox(held["PaddleR"]),
                    $"{role.Name}: the grip keeps one token and both paws across frames (gap {gap:F4} m)");
                foreach(var (k,v) in held)role.Digest["grip/"+k]=v;

                // 5. Replacement with a different body: grip, gaze, face and symbol move; contact recomputed.
                var watcher=new object();
                ImportedTamagochi.Attend(art,watcher,role.Actor.GlobalPosition+role.Actor.GlobalBasis.Z*2+Vector3.Up*.3f,60,seconds:5);
                ImportedTamagochi.Express(art,watcher,TamagochiExpression.Delighted,5);
                art.GetNode<EmotionOrb>(NodeNames.MoodOrb).SetIdea(watcher,"!",true);
                Present(role);
                int transfers=TamagochiGrip.Transfers;
                var old=art;
                role.Replace("stone");
                var next=role.Art;Prepare(role);
                var moved=holder.Hold(next);
                float newGap=moved==null ? float.PositiveInfinity : TamagochiGrip.TwoPaws(next,Front(next,false),Front(next,true),1,moved);
                Present(role);
                Check(next!=old && TamagochiGrip.Transfers==transfers+1 && moved!=null && ReferenceEquals(moved,holder.Lease) &&
                    TamagochiGrip.Owned(next) && TamagochiGrip.OwnedBy(next,item) && newGap<=TamagochiGrip.ContactTolerance,
                    $"{role.Name}: the grip moves to the replacement and reaches with the new arms (gap {newGap:F4} m)");
                Check(next.GetNode<EmotionOrb>(NodeNames.MoodOrb).CurrentGlyph=="!" && next.Expression==TamagochiExpression.Delighted &&
                    next.ExpressionOwnerName=="Object",
                    $"{role.Name}: face and symbol keep their owner on the replacement");
                holder.Release();
                Check(!TamagochiGrip.Owned(next),$"{role.Name}: the owner's release frees the moved grip");

                // 6. Sleep authority moves with the model and ends with its owner.
                sleeping=true;
                using(var pose=ImportedTamagochi.AuthorizeSleep(next,sleeper,()=>sleeping))
                    if(pose.Granted)ImportedTamagochi.SleepPose(next,0,50);
                Present(role);
                int before=next.AuthorityTransfers;
                role.Replace("seed");
                var third=role.Art;Prepare(role);
                Check(third.PoseAuthorityKind==TamagochiPoseKind.Sleep && third.PoseAuthorityHeldBy(sleeper) && third.AuthorityTransfers==1,
                    $"{role.Name}: the sleep authority moves to the replacement model");
                Foreign(role);
                Check(third.PoseKind!=TamagochiPoseKind.Walk,$"{role.Name}: the replacement refuses ground writes while the moved sleep lasts");
                sleeping=false;
                ImportedTamagochi.MovePose(third,0,false,false,false,false,false,false);Present(role);
                Check(third.PoseAuthorityKind==null && third.PoseKind==TamagochiPoseKind.Idle,$"{role.Name}: the moved authority ends with its owner");
                _=before;

                // 7. Owner-scoped face and symbol: no foreign clear, freed owners lapse.
                var orb=third.GetNode<EmotionOrb>(NodeNames.MoodOrb);
                var a=new Node();AddChild(a);var b=new object();
                orb.SetIdea(a,"?",false);orb.SetIdea(b,null,false);
                Check(orb.CurrentGlyph=="?",$"{role.Name}: another owner cannot clear a symbol");
                ImportedTamagochi.Express(third,a,TamagochiExpression.Surprised,5);ImportedTamagochi.ClearExpression(third,b);Present(role);
                Check(third.Expression==TamagochiExpression.Surprised,$"{role.Name}: another owner cannot withdraw a face");
                a.Free();orb._PhysicsProcess(dt);Present(role);
                Check(orb.CurrentGlyph!="?" && third.ExpressionOwnerName==null,$"{role.Name}: a freed owner's symbol and face lapse");
                var slot=new TamagochiActionLifecycle(role.Name,Guid.NewGuid());
                var action=slot.TryPlan("test","test","target","test",null,ActivityInterruptibility.Atomic,0,"fixture")!;
                orb.SetIdea(b,"!",true,action);
                Check(orb.CurrentGlyph=="!",$"{role.Name}: an action-scoped symbol is shown");
                slot.End(action,TamagochiActionOutcome.Cancelled,"fixture");orb._PhysicsProcess(dt);
                Check(orb.CurrentGlyph!="!",$"{role.Name}: an action-scoped symbol lapses with its action");

                // 8. Simulation eyes follow posture, not the head.
                ImportedTamagochi.MovePose(third,0,false,false,false,false,false,false);Present(role);
                var standing=TamagochiPerception.Eyes(role.Actor)-role.Actor.GlobalPosition;
                if(third.FindChild("HeadPivot",true,false) is Node3D head)head.Rotation=new(.3f,.4f,0);
                Check((TamagochiPerception.Eyes(role.Actor)-role.Actor.GlobalPosition).IsEqualApprox(standing),$"{role.Name}: head animation leaves the eyes in place");
                sleeping=true;
                using(var pose=ImportedTamagochi.AuthorizeSleep(third,sleeper,()=>sleeping))
                    if(pose.Granted)ImportedTamagochi.SleepPose(third,1,50);
                var lying=TamagochiPerception.Eyes(role.Actor)-role.Actor.GlobalPosition;
                sleeping=false;
                // Lying on its back the face points up: the eye point moves back with the head (not the head's animation).
                var local=role.Actor.GlobalBasis.Inverse()*(lying-standing);
                Check(local.Z<-.1f && Mathf.Abs(lying.Y-standing.Y)<.1f,
                    $"{role.Name}: a lying Tamagochi's eyes move back with its body ({local.X:F3}, {local.Y:F3}, {local.Z:F3} m)");
                role.Eyes["standing"]=role.Actor.GlobalBasis.Inverse()*standing;role.Eyes["lying"]=role.Actor.GlobalBasis.Inverse()*lying;
                ImportedTamagochi.MovePose(third,0,false,false,false,false,false,false);Present(role);
            }

            // 9. Universality: identical inputs give identical results for every role.
            foreach(var role in roles.Skip(1))
            {
                Check(role.Digest.Count==roles[0].Digest.Count && role.Digest.All(p=>roles[0].Digest.TryGetValue(p.Key,out var t) && Close(p.Value,t)),
                    $"{role.Name} matches Mori in every local transform after rising and while holding an item (differs: "+
                    string.Join("; ",role.Digest.Where(p=>!roles[0].Digest.TryGetValue(p.Key,out var t) || !Close(p.Value,t)).Select(p=>$"{p.Key} {p.Value.Origin}/{roles[0].Digest.GetValueOrDefault(p.Key).Origin}"))+")");
                Check(role.Eyes.All(p=>p.Value.DistanceTo(roles[0].Eyes[p.Key])<1e-4f),$"{role.Name} matches Mori's standing and lying eyes");
            }
            Check(ImportedTamagochi.TransientGrips==0,"No game path used a one-call grip during the check");
            GD.Print($"PRESENTATION_AUTHORITY_DONE: {passed} checks");
            GetTree().Quit();
        }
        catch(Exception error)
        {
            GD.PushError("PRESENTATION_AUTHORITY_CHECK_FAILED: "+error);
            GetTree().Quit(1);
        }
    }
}

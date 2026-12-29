using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --karate-audit: Tamagochi Karate in the real window on a test profile (MORI_TEST_DIRECTORY).
// 1. the natural reach of every authored strike, 2. staged exchanges filmed from the side
// (five moves hitting and missing, guard, dodge, hit, knockdown/rise, meditation),
// 3. the five bout endings, 4. one full five-bout tournament with the ordinary camera.
// Rendered limbs are measured against the combat rules. Generated athletes only.
public partial class GardenGame
{
    private bool karateAuditStarted;
    private int karateAuditFrames;
    private void RunKarateAudit(){if(karateAuditStarted || ++karateAuditFrames<3)return;karateAuditStarted=true;AuditKarate();}

    private async void AuditKarate()
    {
        var log=new StringBuilder();int failures=0,checks=0;
        void Line(string text){GD.Print("KARATE_AUDIT: "+text);log.AppendLine(text);}
        void Check(bool ok,string text){checks++;if(!ok)failures++;Line((ok ? "PASS " : "FAIL ")+text);}
        string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
        try
        {
            SetPhysicsProcess(false);
            var space=GetWorld3D().DirectSpaceState;
            string only=OS.GetEnvironment("MORI_KARATE_ONLY");
            bool Want(string part)=>only.Length==0 || only.Split(',').Contains(part);
            StadiumSession session=null!;TamagochiKarate fight=null!;
            Node3D Body(int i)=>session.View!.Bodies[i];
            ImportedTamagochi Art(int i)=>Body(i).GetChildren().OfType<ImportedTamagochi>().Single();
            float Mat(Node3D body){var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(body.GlobalPosition+Vector3.Up*.3f,body.GlobalPosition+Vector3.Down*.8f,1));return hit.Count>0 ? ((Vector3)hit["position"]).Y : float.NaN;}
            var vertexCache=new Dictionary<MeshInstance3D,Vector3[]>();
            float Lowest(Node3D node)
            {
                float low=float.MaxValue;var meshes=node.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().ToList();if(node is MeshInstance3D own)meshes.Add(own);
                foreach(var mesh in meshes)
                {
                    if(mesh.Mesh==null || !mesh.IsVisibleInTree())continue;
                    if(!vertexCache.TryGetValue(mesh,out var vertices)){var list=new List<Vector3>();for(int s=0;s<mesh.Mesh.GetSurfaceCount();s++)list.AddRange(mesh.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array());vertexCache[mesh]=vertices=list.ToArray();}
                    foreach(var v in vertices)low=Mathf.Min(low,(mesh.GlobalTransform*v).Y);
                }
                return low;
            }
            float FeetGap(int i){var art=Art(i);float mat=Mat(Body(i));return Mathf.Min(Lowest((Node3D)art.FindChild("FootL",true,false)!),Lowest((Node3D)art.FindChild("FootR",true,false)!))-mat;}
            float BodyGap(int i)=>Lowest(Art(i).GetChild<Node3D>(0))-Mat(Body(i));
            // Lowest point of the torso itself: on the mat when sitting or lying, above the feet when standing.
            float TorsoGap(int i)=>Lowest((Node3D)Art(i).FindChild("Body_1",true,false)!)-Mat(Body(i));
            async Task Frame(float dt=1f/60){session.Step(dt,camera);UpdateUi();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            int focus=-1;
            void Side(float height=.24f,float distance=1.25f,float aim=.16f)
            {
                // Film across the fight line (the A-B axis is the ring X axis in staged scenes).
                var mid=focus>=0 ? Body(focus).GlobalPosition+Vector3.Right*.08f : (Body(0).GlobalPosition+Body(1).GlobalPosition)*.5f;camera.Fov=focus>=0 ? 30 : 38;
                camera.GlobalPosition=mid+new Vector3(0,height,distance);camera.LookAt(mid+Vector3.Up*aim);
            }
            async Task Shot(string name,bool side=true)
            {
                if(side)Side();
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            void Stage(float distance,PetState? attacker=null)
            {
                SetupStadiumDemo();session=stadium!;var fern=pet.GardenEggs[0].Tamagochi!;fern.Energy=100;
                session.Start("stadium-fern","karate-beginner");fight=session.Fight!;fight.Step(3.02f);
                foreach(var f in new[]{fight.A,fight.B}){f.Action=KarateAction.Wait;f.Duration=1000;f.ActionTime=0;f.Zeal=100;f.NeedsMeditation=false;f.Push=System.Numerics.Vector2.Zero;f.Health=f.MaxHealth;}
                fight.A.Position=new(-distance/2,0);fight.B.Position=new(distance/2,0);fight.A.Facing=System.Numerics.Vector2.UnitX;fight.B.Facing=-System.Numerics.Vector2.UnitX;
            }
            void Attack(KarateFighter f,KarateFighter target,int kind,float duration=1.0f)
            {
                f.Previous=f.Action;f.Action=KarateAction.Attack;f.ActionTime=0;f.Duration=duration;f.AttackKind=kind;f.Struck=false;f.AttackSerial++;target.ObservedAttack=f.AttackSerial;
            }
            string[] names={"jab-left","straight-right","front-kick","strong-palms","spin-kick"};

            // 1. Natural reach of each authored contact pose (no target in range, so nothing is aimed).
            if(Want("reach"))
            {
                Stage(1.6f);focus=0;
                // Silhouette of a standing opponent: how far its surface reaches towards the attacker at each height.
                {
                    var opponent=Art(1);await Frame(0);var toward=-Body(1).GlobalBasis.Z;var centre=Body(1).GlobalPosition;var text=new StringBuilder("SILHOUETTE front radius by height:");
                    foreach(float h in new[]{.03f,.06f,.085f,.11f,.13f,.15f,.17f,.19f,.21f,.24f,.27f,.30f})
                    {
                        float most=0;foreach(var mesh in opponent.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
                        {
                            if(mesh.Mesh==null || !mesh.IsVisibleInTree())continue;
                            for(int s=0;s<mesh.Mesh.GetSurfaceCount();s++)foreach(var v in mesh.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
                            {var p=mesh.GlobalTransform*v;if(Mathf.Abs(p.Y-centre.Y-h)<.012f){var flat=p-centre;flat.Y=0;if(Mathf.Abs(flat.Dot(Body(1).GlobalBasis.X))<.04f)most=Mathf.Max(most,flat.Dot(-toward));}}
                        }
                        text.Append($" {h:0.000}:{most:0.000}");
                    }
                    Line(text.ToString());
                }
                for(int kind=0;kind<KarateContact.Moves;kind++)
                {
                    Attack(fight.A,fight.B,kind);fight.A.ActionTime=KarateContact.ImpactAt(kind)*fight.A.Duration;await Frame(0);await Frame(0);
                    var body=Body(0);var tip=body.ToLocal(ImportedTamagochi.SportTip(Art(0),KarateContact.Limb(kind)));var pivot=body.ToLocal(ImportedTamagochi.SportPivot(Art(0),KarateContact.Limb(kind)));
                    Line($"REACH {names[kind]} limb={KarateContact.Limb(kind)} tip forward={tip.Z:0.000} side={tip.X:0.000} height={tip.Y:0.000} limb-length={tip.DistanceTo(pivot):0.000} | rules reach={KarateContact.Reach(kind):0.000} side={KarateContact.Lateral(kind):0.000} height={KarateContact.Height(kind):0.000}");
                    Check(Mathf.Abs(tip.Z-KarateContact.Reach(kind))<.02f && Mathf.Abs(tip.X-KarateContact.Lateral(kind))<.03f && Mathf.Abs(tip.Y-KarateContact.Height(kind))<.03f,$"{names[kind]}: the rules' reach is the limb's own extended pose");
                    if(kind is 2 or 4)Check(Mathf.Abs(Lowest((Node3D)Art(0).FindChild("FootL",true,false)!)-Mat(body))<.012f,$"{names[kind]}: the supporting foot stays on the mat while kicking");
                    await Shot("reach-"+names[kind]);
                }
                if(only.Contains("debug"))for(int kind=2;kind<5;kind+=2)foreach(float apart in new[]{1.6f,.27f})
                {
                    fight.A.Position=new(-apart/2,0);fight.B.Position=new(apart/2,0);
                    foreach(float before in new[]{.04f,.01f,.001f})
                    {
                        Attack(fight.A,fight.B,kind);fight.A.ActionTime=(KarateContact.ImpactAt(kind)-before)*fight.A.Duration;await Frame(0);
                        Line($"DEBUG kind={kind} apart={apart} phase=-{before} tip={Body(0).ToLocal(ImportedTamagochi.SportTip(Art(0),"FootR"))} pivot={Body(0).ToLocal(ImportedTamagochi.SportPivot(Art(0),"FootR"))} art={Art(0).Rotation}");
                    }
                }
                focus=-1;
            }

            // 2a. Each move against a standing opponent in range, then out of range.
            if(Want("moves"))for(int kind=0;kind<KarateContact.Moves;kind++)foreach(bool inRange in new[]{true,false})
            {
                Stage(inRange ? .27f : .52f);var a=fight.A;var b=fight.B;Attack(a,b,kind);
                float health=b.Health,contact=KarateContact.ImpactAt(kind);int hits=0;float swingAtHit=-1,resolvedAfter=-1,gap=float.NaN,stretch=0;var stages=new HashSet<string>();
                string tag=names[kind]+(inRange ? "-hit" : "-miss");
                for(int frame=0;frame<120 && (a.Action==KarateAction.Attack || frame<4);frame++)
                {
                    float before=a.Swing;int impact=a.Impact,misses=a.Misses;
                    await Frame();
                    if(a.Impact!=impact)
                    {
                        hits++;swingAtHit=before;gap=session.View!.LastHitGap;resolvedAfter=a.Swing;
                        var contactAt=session.View.Root.ToGlobal(StadiumArt.Ring+new Vector3(a.ImpactPoint.X,.03f+KarateContact.Height(kind),a.ImpactPoint.Y));var limbName=KarateContact.Limb(kind);
                        Line($"CONTACT {names[kind]} tip={Body(0).ToLocal(ImportedTamagochi.SportTip(Art(0),limbName))} pivot={Body(0).ToLocal(ImportedTamagochi.SportPivot(Art(0),limbName))} target={Body(0).ToLocal(contactAt)} art-rot={Art(0).Rotation}");
                    }
                    if(a.Misses!=misses){swingAtHit=before;resolvedAfter=a.Swing;}
                    var art=Art(0);var limb=KarateContact.Limb(kind);float length=ImportedTamagochi.SportTip(art,limb).DistanceTo(ImportedTamagochi.SportPivot(art,limb));
                    if(a.Action==KarateAction.Attack)stretch=Mathf.Max(stretch,length);
                    string stage=a.Action!=KarateAction.Attack ? "stance" : a.Swing<contact*.4f ? "prepare" : a.Swing<contact-.03f ? "windup" : a.Swing<contact+.1f ? (inRange ? "contact" : "miss") : "return";
                    if(stages.Add(stage) && (inRange || stage=="miss"))await Shot($"move-{tag}-{stages.Count}-{stage}");
                }
                for(int i=0;i<12;i++)await Frame();if(inRange)await Shot($"move-{tag}-9-stance");
                Line($"MOVE {tag}: hits={hits} misses={a.Misses} damage={health-b.Health:0.00} resolved between swing {swingAtHit:0.000} and {resolvedAfter:0.000} (contact {contact:0.00}) tip-gap={gap:0.000} limb-length max={stretch:0.000} stages={string.Join(">",stages)}");
                if(inRange)
                {
                    Check(hits==1 && b.Health<health && swingAtHit<contact && resolvedAfter>=contact,$"{tag}: lands once, only once the swing reached its contact phase");
                    Check(float.IsFinite(gap) && gap<.02f,$"{tag}: the striking {(KarateContact.Kick(kind) ? "foot" : "paw")} is on the contact point when damage is dealt ({gap:0.000} m)");
                }
                else Check(hits==0 && a.Misses==1 && b.Health==health,$"{tag}: an out-of-range move misses with no damage");
                Check(stretch<=.112f,$"{tag}: the limb never gets longer than its rest length 0.106 m ({stretch:0.000} m)");
                if(kind==0 && inRange)Line($"VIEW camera={camera.GlobalPosition} A at {Body(0).GlobalPosition} forward {Body(0).GlobalBasis.Z} B forward {Body(1).GlobalBasis.Z}");
            }

            // 2b. Guard raised in time, guard too late, dodge, hit, knockdown -> rise -> fighting again.
            if(Want("defence"))
            {
                Stage(.27f);var a=fight.A;var b=fight.B;b.Action=KarateAction.Guard;b.Duration=1.2f;b.ActionTime=0;Attack(a,b,1);
                float health=b.Health;bool shock=false;
                for(int f=0;f<70;f++){await Frame();if(b.ActionTime>.05f && b.ActionTime<.07f)await Shot("guard-1-raise");if(b.ActionTime>.25f && b.ActionTime<.27f)await Shot("guard-2-hold");if(b.BlockAge<.09f && b.BlockAge>.05f && !shock){shock=true;await Shot("guard-3-block");}if(b.Action!=KarateAction.Guard){await Shot("guard-4-lowered");break;}}
                float guarded=health-b.Health;Line($"GUARD raised: blocks={b.Blocks} damage={guarded:0.00} action-after={b.Action}");
                Stage(.27f);a=fight.A;b=fight.B;Attack(a,b,1);float hitDamage=b.Health;for(int f=0;f<60 && a.Action==KarateAction.Attack;f++)await Frame();hitDamage-=b.Health;
                Stage(.27f);a=fight.A;b=fight.B;Attack(a,b,1);a.ActionTime=KarateContact.ImpactAt(1)*a.Duration-.05f;b.Action=KarateAction.Guard;b.Duration=1.2f;b.ActionTime=0;health=b.Health;
                for(int f=0;f<20;f++)await Frame();
                Line($"GUARD late: blocks={b.Blocks} damage={health-b.Health:0.00} open-hit={hitDamage:0.00} action={b.Action}");
                Check(guarded>0 && guarded<hitDamage*.5f && fight.B.Blocks==0 && health-fight.B.Health>hitDamage*.9f,"Guard reduces damage only once the paws are up; a late guard takes the full blow");

                Stage(.27f);a=fight.A;b=fight.B;Attack(a,b,0);b.Action=KarateAction.Dodge;b.Duration=.7f;b.ActionTime=0;b.Previous=KarateAction.Wait;
                // Rules direction for a dodge begun from the centre.
                var side=new System.Numerics.Vector2(-b.Facing.Y,b.Facing.X);b.DodgeDirection=side;var start=b.Position;var startBody=Body(1).GlobalPosition;health=b.Health;float lean=0;
                for(int f=0;f<50;f++){await Frame();if(b.Action==KarateAction.Dodge && Mathf.Abs(b.ActionTime-.22f)<.01f){lean=Art(1).Rotation.Z;await Shot("dodge-1-step");}if(b.Action==KarateAction.Dodge && Mathf.Abs(b.ActionTime-.62f)<.01f)await Shot("dodge-2-return");}
                var moved=b.Position-start;var movedBody=Body(1).GlobalPosition-startBody;var rightOfB=Body(1).GlobalBasis.X;
                Line($"DODGE moved={moved.Length():0.000} m along={System.Numerics.Vector2.Dot(moved,b.DodgeDirection):0.000} body={movedBody.Length():0.000} dodges={b.Dodges} damage={health-b.Health:0.00} lean={lean:0.00} side-dot={movedBody.Normalized().Dot(rightOfB):0.00}");
                Check(b.Dodges==1 && b.Health==health && System.Numerics.Vector2.Dot(moved,b.DodgeDirection)>.10f && movedBody.Length()>.10f,"A successful dodge really moves the Tamagochi about 12 cm across the attack line");
                Check(Mathf.Sign(lean)==-Mathf.Sign(movedBody.Dot(rightOfB)) && Mathf.Abs(lean)>.15f,"The dodge lean goes the way the rules move the body");
                await Shot("dodge-3-stance");

                Stage(.27f);a=fight.A;b=fight.B;Attack(a,b,1);var hitShots=0;
                for(int f=0;f<80;f++){await Frame();if(b.Action==KarateAction.Hit && b.ActionTime>.06f && hitShots==0){hitShots++;await Shot("hit-1-recoil");}if(b.Action==KarateAction.Recover && b.Previous==KarateAction.Hit && hitShots==1){hitShots++;await Shot("hit-2-regain");}if(hitShots==2 && b.Action==KarateAction.Wait){await Frame();await Shot("hit-3-stance");break;}}
                Check(hitShots==2 && fight.B.Knockdowns==0,"A plain hit staggers and returns to the stance without falling");

                // A landed blow on an opponent whose Zeal it empties knocks it down (existing rule: Zeal 0 and damage > 8).
                Stage(.27f);a=fight.A;b=fight.B;b.Zeal=5;b.Duration=1000;Attack(a,b,3,1.1f);var downActions=new List<string>();float lowest=9;string lowestAt="";var downShots=new HashSet<string>();
                for(int f=0;f<900;f++)
                {
                    await Frame();if(downActions.Count==0 || downActions[^1]!=b.Action.ToString())downActions.Add(b.Action.ToString());
                    if(b.Action is KarateAction.Knockdown or KarateAction.Rise){float g=BodyGap(1);if(g<lowest){lowest=g;lowestAt=$"{b.Action}/{b.Previous} t={b.ActionTime:0.00} at {b.Position} mat={Mat(Body(1)):0.000} body={Body(1).GlobalPosition} art={Art(1).Position} rot={Art(1).Rotation}";}}
                    if(b.Action==KarateAction.Knockdown && b.ActionTime>.2f && downShots.Add("fall"))await Shot("knockdown-1-fall");
                    if(b.Action==KarateAction.Knockdown && b.ActionTime>.9f && downShots.Add("down"))await Shot("knockdown-2-down");
                    if(b.Action==KarateAction.Rise && b.ActionTime>.35f && downShots.Add("sit"))await Shot("knockdown-3-rising");
                    if(b.Action==KarateAction.Rise && b.ActionTime>.85f && downShots.Add("crouch"))await Shot("knockdown-4-standing");
                    if(downShots.Contains("crouch") && b.Action!=KarateAction.Rise && downShots.Add("back")){await Frame();await Shot("knockdown-5-fighting");}
                    if(downShots.Contains("back") && b.Action is KarateAction.Attack or KarateAction.Guard or KarateAction.Approach or KarateAction.Dodge or KarateAction.Retreat){downActions.Add(b.Action.ToString());break;}
                }
                
                Line($"KNOCKDOWN actions={string.Join(">",downActions)} lowest-body-gap={lowest:0.000} {lowestAt}");
                Check(downActions.Take(3).SequenceEqual(new[]{"Wait","Knockdown","Rise"}) && downActions.Count>3,"A strong blow knocks down; the Tamagochi lies, rises and only then fights again");
                Check(lowest>-.01f,"Lying and rising stay on top of the mat");

                Stage(.6f);await Frame(0);float standHead=Art(0).FindChild("HeadPivot",true,false) is Node3D standing ? standing.GlobalPosition.Y-Mat(Body(0)) : 0;a=fight.A;b=fight.B;a.Zeal=0;a.NeedsMeditation=true;a.Action=KarateAction.Wait;a.Duration=0;float sitHeight=9;var medShots=new HashSet<string>();
                for(int f=0;f<900;f++)
                {
                    if(a.Action==KarateAction.Meditate && a.ActionTime>1.2f && session.CanCheer && f%3==0)session.Cheer();
                    await Frame();
                    if(a.Action==KarateAction.Meditate){sitHeight=Mathf.Min(sitHeight,Art(0).FindChild("HeadPivot",true,false) is Node3D head ? head.GlobalPosition.Y-Mat(Body(0)) : 9);if(a.ActionTime>.8f && medShots.Add("sit"))await Shot("meditate-1-sitting");}
                    if(a.Action==KarateAction.Wait && a.Previous==KarateAction.Meditate && a.ActionTime>.2f && medShots.Add("exit"))await Shot("meditate-2-standing-up");
                    if(medShots.Contains("exit") && a.Action!=KarateAction.Meditate && a.Previous!=KarateAction.Meditate){await Shot("meditate-3-fighting");break;}
                }
                Line($"MEDITATE head height sitting={sitHeight:0.000} standing={standHead:0.000} zeal-after={a.Zeal:0.0}");
                Check(medShots.Contains("sit") && medShots.Contains("exit") && sitHeight<standHead-.03f,"Meditation is a seated pose, ends after Zeal returns and stands back up into the fight");
            }

            // 3. Bout endings (B is the rival; A is the selected Tamagochi).
            if(Want("endings"))
            {
                string[] endings={"win-knockout","loss-knockout","ring-out","loss-time-up","draw"};
                foreach(string ending in endings)
                {
                    Stage(.27f);var a=fight.A;var b=fight.B;System.Numerics.Vector2 fallStart=default;
                    switch(ending)
                    {
                        case "win-knockout":b.Health=1;Attack(a,b,2);break;
                        case "loss-knockout":a.Health=1;b.Pet.Power=900;Attack(b,a,3,1.1f);break;
                        case "ring-out":a.Position=new(.80f,0);b.Position=new(1.06f,0);b.Pet.Swim=990;b.Pet.Stamina=990;b.Health=b.MaxHealth;Attack(a,b,3);break;
                        // Both simply stand until the bell: Zeal is kept up so neither has to meditate and restart the fight.
                        case "loss-time-up":case "draw":
                            a.Health=40;b.Health=ending=="draw" ? 40 : 45;
                            for(int s=0;s<87;s++){a.Zeal=b.Zeal=100;a.Duration=b.Duration=2000;fight.Step(1);}
                            break;
                    }
                    Line($"ENDING-SETUP {ending}: A {a.Action} hp={a.Health:0.0}/{a.MaxHealth:0} at {a.Position} | B {b.Action} hp={b.Health:0.0}/{b.MaxHealth:0} at {b.Position} remaining={fight.Remaining:0.00}");
                    for(int f=0;f<900 && !fight.Finished;f++)await Frame();
                    Line($"ENDING-END {ending}: A {a.Action}/{a.Previous} t={a.ActionTime:0.00} hp={a.Health:0.0} | B {b.Action}/{b.Previous} t={b.ActionTime:0.00} hp={b.Health:0.0}");
                    var loserIndex=fight.Winner==fight.A.Id ? 1 : 0;var loser=loserIndex==0 ? a : b;var landed=Body(loserIndex).GlobalPosition;fallStart=loser.Position;
                    float age=0,maxJump=0;var last=Body(loserIndex).GlobalPosition;bool knockedFlat=false;
                    foreach(float at in new[]{.6f,2.4f,4.0f})
                    {
                        while(age<at){await Frame();age+=1f/60;var now=Body(loserIndex).GlobalPosition;maxJump=Mathf.Max(maxJump,now.DistanceTo(last));last=now;if(age>.5f && age<1.8f && Mathf.Abs(Art(loserIndex).Rotation.X)>1.3f)knockedFlat=true;}
                        // Film both from the ordinary bout camera and from the side.
                        await Shot($"ending-{ending}-{at:0.0}s-camera",false);await Shot($"ending-{ending}-{at:0.0}s-side");
                    }
                    Line($"ENDING-POSE {ending}: loser art rot={Art(loserIndex).Rotation} pos={Art(loserIndex).Position} winner art rot={Art(1-loserIndex).Rotation}");
                    float loserTorso=TorsoGap(loserIndex),winnerTorso=TorsoGap(1-loserIndex);
                    float loserBody=BodyGap(loserIndex),loserHead=Art(loserIndex).FindChild("HeadPivot",true,false) is Node3D lh ? lh.GlobalPosition.Y-Mat(Body(loserIndex)) : 0;
                    Line($"ENDING {ending}: method={fight.Method} winner={fight.Winner ?? "none"} loser-pos={loser.Position} outside={loser.RingFalling} height={loser.OutsideHeight:0.00} body-gap={loserBody:0.000} head={loserHead:0.000} torso-gap loser={loserTorso:0.000} other={winnerTorso:0.000} max-step={maxJump:0.000}");
                    switch(ending)
                    {
                        case "win-knockout":Check(fight.Method=="Knockout" && fight.Winner==fight.A.Id,"Selected Tamagochi wins by knockout and celebrates");break;
                        case "loss-knockout":Check(fight.Method=="Knockout" && fight.Winner==fight.B.Id && loserTorso<.015f && knockedFlat,"Knockout loser stays down, then sits up dejected (head stays low)");break;
                        case "ring-out":Check(fight.Method=="Ring Out" && b.RingFalling && (Mathf.Abs(b.Position.X)>TamagochiKarate.HalfExtent || Mathf.Abs(b.Position.Y)>TamagochiKarate.HalfExtent) && maxJump<.05f,"Ring Out loser stays outside the arena without any teleport");break;
                        case "loss-time-up":Check(fight.Method=="Time Up" && fight.Winner==fight.B.Id && loserTorso<.015f && loserBody>-.01f,"Ordinary loss: sits on the mat, head down");break;
                        case "draw":Check(fight.Method=="Draw" && fight.Winner==null && loserTorso>.02f && winnerTorso>.02f,"Draw: both stay standing, tired, without celebrating");break;
                    }
                }
            }

            // 4. One full tournament with the ordinary camera and pace.
            if(Want("tournament"))
            {
                SetupStadiumDemo();session=stadium!;var athlete=pet.GardenEggs[0].Tamagochi!;athlete.Energy=100;session.Start("stadium-fern","karate-beginner");
                var kinds=new int[5];var landed=new int[5];int frames=0,feetFrames=0,floating=0,sinking=0;float maxGap=0,feetLow=9,feetHigh=-9;var actions=new HashSet<string>();var methods=new List<string>();var tShots=new HashSet<string>();int bouts=0;float clock=0;
                while(!session.ResultsReady && clock<900)
                {
                    fight=session.Fight!;
                    for(int sub=0;sub<2 && !session.ResultsReady;sub++)
                    {
                        int[] serial={fight.A.AttackSerial,fight.B.AttackSerial},impacts={fight.A.Impact,fight.B.Impact};
                        session.Step(1f/60,camera);if(sub==0)UpdateUi();clock+=1f/60;frames++;
                        var fs=new[]{fight.A,fight.B};
                        for(int i=0;i<2;i++)
                        {
                            var f=fs[i];actions.Add(f.Action.ToString());
                            if(f.AttackSerial!=serial[i])kinds[f.AttackKind]++;
                            if(f.Impact!=impacts[i]){landed[f.StrikeKind]++;if(float.IsFinite(session.View!.LastHitGap))maxGap=Mathf.Max(maxGap,session.View.LastHitGap);}
                            if(!fight.Finished && !ImportedTamagochi.IsCrawling(Art(i)) &&
                                f.Action is KarateAction.Wait or KarateAction.Approach or KarateAction.Attack or KarateAction.Guard or KarateAction.Dodge or KarateAction.Recover or KarateAction.Retreat)
                            {
                                float g=FeetGap(i);feetFrames++;feetLow=Mathf.Min(feetLow,g);feetHigh=Mathf.Max(feetHigh,g);if(g>.02f)floating++;if(g<-.008f)sinking++;
                            }
                        }
                    }
                    if(fight.Countdown<1 && fight.Countdown>.5f && bouts==0)await Shot("tournament-start",false);
                    foreach(var f in new[]{fight.A,fight.B})
                    {
                        if(f.Action==KarateAction.Attack && Mathf.Abs(f.Swing-KarateContact.ImpactAt(f.AttackKind))<.03f)
                        {string move=names[f.AttackKind];string? take=tShots.Add(move+"-a") ? "a" : tShots.Add(move+"-b") ? "b" : null;if(take!=null)await Shot("tournament-"+move+"-"+take,false);}
                        if(f.Action==KarateAction.Guard && f.GuardUp && tShots.Add("guard"))await Shot("tournament-guard",false);
                        if(f.Action==KarateAction.Dodge && f.ActionTime>.2f && tShots.Add("dodge"))await Shot("tournament-dodge",false);
                        if(f.Action==KarateAction.Knockdown && f.ActionTime>.6f && tShots.Add("knockdown"))await Shot("tournament-knockdown",false);
                        if(f.Action==KarateAction.Meditate && f.ActionTime>.6f && tShots.Add("meditate"))await Shot("tournament-meditate",false);
                    }
                    if(fight.Finished)
                    {
                        float wait=0;while(wait<2.2f){await Frame();wait+=1f/60;}
                        await Shot($"tournament-bout{bouts+1}-{fight.Method.ToLowerInvariant().Replace(' ','-')}",false);methods.Add(fight.Method+(fight.Winner==fight.A.Id ? " (won)" : fight.Winner==null ? "" : " (lost)"));
                        if(session.BetweenBouts){bouts++;session.Next();continue;}
                        break;
                    }
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                for(int i=0;i<60;i++)await Frame();await Shot("tournament-results",false);
                var record=athlete.Athletics.Results.GetValueOrDefault("karate-beginner");
                Line($"TOURNAMENT wins={session.BoutWins} bouts={methods.Count} methods=[{string.Join(", ",methods)}] seconds={clock:0.0} cup={athlete.Athletics.Cups.Contains("karate-beginner")} rank={athlete.Athletics.KarateRank} entries={record?.Entries} wins-recorded={record?.Wins}");
                Line($"TOURNAMENT attacks by move={string.Join("/",kinds)} landed={string.Join("/",landed)} max-tip-gap={maxGap:0.000} actions={string.Join(",",actions.OrderBy(x=>x))}");
                Line($"TOURNAMENT feet-on-mat frames={feetFrames} gap {feetLow:0.000}..{feetHigh:0.000} floating={floating} sinking={sinking}");
                Check(session.ResultsReady && session.BoutWins==5 && methods.Count==5 && athlete.Athletics.Cups.Contains("karate-beginner"),"Full five-bout tournament finished, the selected Tamagochi's cup and record were saved");
                Check(kinds.All(k=>k>0) && landed.Count(k=>k>0)>=4 && maxGap<.02f,"All five moves were used in the tournament and every landed blow met its limb");
                Check(floating==0 && sinking==0,"Standing fighters keep their feet on the mat");
                session.Leave();Save();
                var loaded=SaveStore.Load(savePath,out var warning);
                Check(warning.Length==0 && loaded.GardenEggs.Single(e=>e.Id=="stadium-fern").Tamagochi!.Athletics.Cups.Contains("karate-beginner"),"Tournament result reloads from the test profile");
            }
        }
        catch(Exception ex){failures++;Line("EXCEPTION "+ex);}
        Line(failures==0 ? $"KARATE_AUDIT_OK {checks}/{checks}" : $"KARATE_AUDIT_FAILED {checks-failures}/{checks}");
        File.WriteAllText(Path.Combine(directory,"karate-audit.txt"),log.ToString());
        GetTree().Quit(failures==0 ? 0 : 1);
    }
}

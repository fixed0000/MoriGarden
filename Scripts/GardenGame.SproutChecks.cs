using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// -- --sprout-check: how the head of a child grows with its abilities and its Alignment, and that nothing else does.
public partial class GardenGame
{
    private bool sproutChecking;
    private async void RunSproutCheck()
    {
        if(sproutChecking)return;sproutChecking=true;
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool pictures=DisplayServer.GetName()!="headless";
            int passed=0;void Check(bool ok,string text){GD.Print($"SPROUT: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)throw new Exception(text);passed++;}
            var root=new Node3D{Position=new(0,60,0)};world.AddChild(root);root.AddChild(new MeshInstance3D{Mesh=new PlaneMesh{Size=new(12,8)},MaterialOverride=new StandardMaterial3D{AlbedoColor=new("dfe3d2"),Roughness=.9f}});
            foreach(int way in new[]{-1,1})root.AddChild(new MeshInstance3D{Mesh=new BoxMesh{Size=new(12,5,.1f)},Position=new(0,2,way*4),MaterialOverride=new StandardMaterial3D{AlbedoColor=new("cdd8c6"),Roughness=.9f}});
            PetState Child(float mood,params (string Name,int Level)[] practice){var s=new PetState{Name="Pet",IsEgg=false,Stage=PetState.Child,AlignmentValue=mood};s.EnsureStatistics();foreach(string n in TamagochiStatistics.Names)s.Stat(n).Level=1;foreach(var (n,l) in practice)s.Stat(n).Level=l;return s;}
            (ImportedTamagochi Art,Node3D Body) Make(PetState s,Vector3 at,string coat="Default"){var body=new Node3D{Position=at};root.AddChild(body);var art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(body,s,coat);return (art,body);}
            MeshInstance3D Head(ImportedTamagochi art)=>(MeshInstance3D)art.FindChild("Head_1",true,false);
            Color Paint(ImportedTamagochi art)=>((StandardMaterial3D)Head(art).MaterialOverride).AlbedoColor;
            // How far the drawn head is from an ordinary child's, at its farthest vertex.
            float Far(ImportedTamagochi art,bool face=false)
            {
                var head=Head(art);if(head.Mesh is not ArrayMesh {} m || m.GetBlendShapeCount()==0)return 0;float most=0;var values=Enumerable.Range(0,m.GetBlendShapeCount()).Select(i=>head.GetBlendShapeValue(i)).ToArray();
                for(int s=0;s<m.GetSurfaceCount();s++)
                {
                    var plain=m.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array();var shapes=m.SurfaceGetBlendShapeArrays(s).Select(a=>a[(int)Mesh.ArrayType.Vertex].AsVector3Array()).ToArray();
                    for(int i=0;i<plain.Length;i++){if(face && plain[i].Z<.086f)continue;var moved=Vector3.Zero;for(int k=0;k<shapes.Length;k++)moved+=(shapes[k][i]-plain[i])*values[k];most=Math.Max(most,moved.Length());}
                }
                return most;
            }
            var grown=Child(0);var (one,_)=Make(grown,new(0,0,-3));Check(Far(one)==0 && Head(one).MaterialOverride==null,"a new child has the head it was born with");
            var steps=new List<float>();foreach(int level in Enumerable.Range(2,10)){grown.Stat("Fly").Level=level;ImportedTamagochi.ApplyDevelopment(one,grown);steps.Add(Far(one));}
            Check(steps[0] is >.002f and <.012f && steps.Zip(steps.Skip(1)).All(p=>p.Second>p.First+.001f) && steps[^1] is >.035f and <.075f,$"each level of flying moves the head a little further: {string.Join(", ",steps.Select(s=>$"{s*1000:0}"))} mm");
            Check(Far(one,true)==0,"the face keeps its place");
            grown.Stat("Fly").Level=1;var points=new List<float>();for(int v=1;v<=40;v++){grown.AlignmentValue=v;ImportedTamagochi.ApplyDevelopment(one,grown);points.Add(Far(one));}
            Check(points.Zip(points.Skip(1)).All(p=>p.Second>p.First) && points[0] is >.0003f and <.004f,$"every point of kindness shows: {points[0]*1000:0.0} mm after one, {points[^1]*1000:0} mm after forty");
            var tinted=Head(one).MaterialOverride;grown.AlignmentValue=0;ImportedTamagochi.ApplyDevelopment(one,grown);Check(tinted!=null && Head(one).MaterialOverride==null && Far(one)==0,"a child of the ordinary colour turns lighter with it, and back again");
            var red=Child(-40,("Power",11));var (own,_)=Make(red,new(1,0,-3),"Red");var reds=Child(0,("Power",11));var (calm,_)=Make(reds,new(2,0,-3),"Red");
            Check(Paint(own)==Paint(calm) && Far(own)>Far(calm)*.9f,"a child with a colour of its own keeps it");
            Check(one.Scale==own.Scale && one.Sprout==default && own.Sprout.Power==1,"the size is the same for all of them");
            var size=own.Scale;red.Stage=PetState.Adult;red.Specialization="Power";ImportedTamagochi.ApplyDevelopment(own,red);Check(own.Sprout==default && own.Scale.Y>size.Y && Head(own).Layers==0,"after the cocoon only the head of its type is seen");
            if(pictures)
            {
                foreach(var art in new[]{one,own,calm})art.GetParent().QueueFree();
                gardenHudRoot.Hide();foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;HideNameTags();
                async System.Threading.Tasks.Task Row(string name,PetState[] states,bool back=false)
                {
                    var bodies=states.Select((s,i)=>Make(s,new((i-(states.Length-1)/2f)*.52f,0,0))).ToArray();
                    foreach(bool behind in back ? new[]{false,true} : new[]{false})
                    {
                        foreach(var (_,b) in bodies)b.Rotation=new(0,behind ? Mathf.Pi*.80f : .42f,0);camera.Fov=30;camera.GlobalPosition=root.ToGlobal(new(0,.62f,2.5f*states.Length/4.4f));camera.LookAt(root.GlobalPosition+new Vector3(0,.24f,0));
                        for(int i=0;i<4;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,$"{name}{(behind ? "-back" : "")}.png"));
                    }
                    foreach(var (_,b) in bodies)b.QueueFree();
                }
                foreach(string skill in PetState.Specializations.Skip(1))await Row(skill.ToLowerInvariant(),new[]{1,4,7,11}.Select(l=>Child(0,(skill,l))).ToArray(),true);
                await Row("mood",new[]{-40f,-20,0,20,40}.Select(v=>Child(v)).ToArray(),true);
            }
            GD.Print($"SPROUT_CHECK_OK: {passed} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("SPROUT_CHECK_FAILED: "+error);GetTree().Quit(1);}
    }
}

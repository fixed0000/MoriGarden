using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

// --water-jump-check: Mori (a swimmer) and a resident that cannot swim drop into the garden pond
// in the real game loop. The motion that owned the airborne pose must hand it to its own water
// pose on landing: Mori swims, the non-swimmer flails. Before the fix the old Air lease refused
// the Water pose every frame and both Tamagochi froze in their last airborne frame. Synthetic profile.
public partial class GardenGame
{
    private bool waterJumpStarted;private int waterJumpFrames;
    private void RunWaterJumpChecks(){if(waterJumpStarted || ++waterJumpFrames<3)return;waterJumpStarted=true;CheckWaterJump();}

    private sealed class WaterJumpTrack
    {
        public int LandedFrame=-1, WaterFrames, RefusedWater, OwnedByWater;
        public float MinRoll=float.MaxValue, MaxRoll=float.MinValue, MinLift=float.MaxValue, MaxLift=float.MinValue, Pitch;
        public string LastRefusal="";
    }

    private async void CheckWaterJump()
    {
        var failures=new List<string>();var report=new Dictionary<string,object>();
        void Check(bool ok,string text){GD.Print($"WATER_JUMP: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
        try
        {
            GetWindow().Title="MoriGarden — GENERATED WATER JUMP TEST";
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            PetState Tamagochi(string name,int swim)=>new(){Name=name,IsEgg=false,Run=150,Swim=swim,Bond=40,Energy=80,Fullness=80,Fun=70,Joy=50};
            pet=Tamagochi("Mori",244);
            pet.GardenEggs.Add(new(){Id="jump-resident",Hatched=true,Color="Blue",X=22,Z=19,Tamagochi=Tamagochi("Resident",0)});
            petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            for(int i=0;i<30;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            friend.Visible=true;
            var resident=GardenResidents.Single(e=>e.Data.Id=="jump-resident");
            Check(TamagochiTraversalProfile.CanSwim(pet) && !TamagochiTraversalProfile.CanSwim(resident.Tamagochi!),"Mori can swim, the resident cannot");
            void Sample(WaterJumpTrack t,CharacterBody3D actor,Node3D art,TamagochiMotion motion,int frame)
            {
                if(art is not ImportedTamagochi model || !motion.IsSwimmingAt(actor))return;
                if(t.LandedFrame<0)t.LandedFrame=frame;
                if(frame-t.LandedFrame<3)return; // the landing step itself
                t.WaterFrames++;
                if(model.PoseKind==TamagochiPoseKind.Water && model.PoseAuthorityKind==TamagochiPoseKind.Water)t.OwnedByWater++;
                var refusal=JsonDocument.Parse(JsonSerializer.Serialize(ImportedTamagochi.VisualSnapshot(art,actor,default))).RootElement.GetProperty("RejectedPose").ToString();
                if(refusal.StartsWith("Water:")){t.RefusedWater++;t.LastRefusal=refusal;}
                t.MinRoll=Mathf.Min(t.MinRoll,art.RotationDegrees.Z);t.MaxRoll=Mathf.Max(t.MaxRoll,art.RotationDegrees.Z);
                t.MinLift=Mathf.Min(t.MinLift,art.Position.Y);t.MaxLift=Mathf.Max(t.MaxLift,art.Position.Y);t.Pitch=art.RotationDegrees.X;
            }
            foreach(var at in new[]{new Vector3(-6,1.6f,-5),new Vector3(-7,.7f,-1.5f)})
            {
                tamagochiMotion.Reset();friend.Position=at;friend.ResetPhysicsInterpolation();
                resident.Motion.Reset();resident.Position=at+new Vector3(-1.6f,0,-.8f);resident.ResetPhysicsInterpolation();
                var mori=new WaterJumpTrack();var res=new WaterJumpTrack();
                for(int f=0;f<200;f++)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    Sample(mori,friend,friendArt,tamagochiMotion,f);Sample(res,resident,resident.Visual,resident.Motion,f);
                }
                string where=$"drop from {at.Y:0.0} m at ({at.X},{at.Z})";
                foreach(var (name,t) in new[]{("Mori",mori),("resident",res)})
                {
                    report[$"{name} {where}"]=new{t.LandedFrame,t.WaterFrames,t.OwnedByWater,t.RefusedWater,t.LastRefusal,t.MinRoll,t.MaxRoll,t.MinLift,t.MaxLift,t.Pitch};
                    Check(t.LandedFrame>=0 && t.WaterFrames>100,$"{name}, {where}: lands in the pond and stays in the water ({t.WaterFrames} frames)");
                    Check(t.RefusedWater==0 && t.OwnedByWater==t.WaterFrames,$"{name}, {where}: the motion's Water pose owns every frame after the landing ({t.OwnedByWater}/{t.WaterFrames}, refused {t.RefusedWater} {t.LastRefusal})");
                    Check(t.MaxLift-t.MinLift>.01f,$"{name}, {where}: the body bobs in the water (lift {t.MinLift:0.000}..{t.MaxLift:0.000})");
                }
                Check(Mathf.Abs(mori.Pitch-85)<1 && mori.MaxRoll-mori.MinRoll<1,$"{where}: Mori swims (pitch {mori.Pitch:0}, no rolling)");
                Check(res.MaxRoll-res.MinRoll>20,$"{where}: the non-swimmer flails (roll {res.MinRoll:0}..{res.MaxRoll:0})");
            }
            File.WriteAllText(Path.Combine(directory,"water-jump-check.json"),JsonSerializer.Serialize(new{passed=failures.Count==0,failures,report},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch(Exception e){failures.Add(e.ToString());}
        if(failures.Count==0){GD.Print("WATER_JUMP_OK: Mori swims and a non-swimmer flails after dropping into the pond; the motion hands its pose from Air to Water");GetTree().Quit(0);}
        else{GD.PrintErr("WATER_JUMP_FAILED: "+string.Join(" | ",failures));GetTree().Quit(1);}
    }
}

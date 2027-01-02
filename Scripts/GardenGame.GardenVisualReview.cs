using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;

namespace Mori;

// --garden-visual-review: fixed Mori Garden camera shots plus frame-cost figures, for before/after comparisons.
// Runs only on a copied save (MORI_SAVE_DIRECTORY inside project artifacts) and never advances the garden.
public partial class GardenGame
{
    private sealed record GardenShot(string Name,Vector3 Camera,Vector3 Target,double Seconds);
    // Garden clock positions: 60 s = midday, 250 s = early dusk, 355 s = night (GardenDayCycle).
    private const double ReviewDay=60, ReviewDusk=250, ReviewNight=355;
    // MORI_REVIEW_SET=tour: a walk round the whole garden, first from above.
    private static readonly GardenShot[] GardenTour={
        new("01-top-west",new(-16,58,8.1f),new(-16,0,8),ReviewDay),new("02-top-east",new(37,58,8.1f),new(37,0,8),ReviewDay),
        new("03-walk-start",new(3,2.2f,16),new(-4,1,-4),ReviewDay),new("04-to-plaza-gate",new(-26,2.4f,-4),new(-19,1.2f,-16),ReviewDay),
        new("05-west-meadow",new(-22,3,18),new(-46,1,12),ReviewDay),new("06-south-terrace",new(-6,3.4f,14),new(9,.6f,27),ReviewDay),
        new("07-terrace-back",new(12,3,38),new(3,1,18),ReviewDay),new("08-to-courtyard",new(12,2.6f,5),new(37,1,-1),ReviewDay),
        new("09-courtyard-inside",new(28,2.4f,6),new(40,1,-3),ReviewDay),new("10-east-end",new(60,2.4f,4.6f),new(70,.8f,.4f),ReviewDay),
        new("11-east-to-west",new(66,5,26),new(20,1,2),ReviewDay),new("12-south-west",new(-37.5f,2.6f,8.5f),new(-48,.8f,3),ReviewDay),
        new("13-pond-west",new(-27,2.6f,-8),new(-10,.5f,-11),ReviewDay),new("14-ledges",new(3.4f,2.4f,-7),new(-4,1.6f,-13),ReviewDay),
        new("15-whole-south-east",new(50,16,40),new(0,0,0),ReviewDay),new("16-whole-west",new(-48,14,30),new(0,0,0),ReviewDay),
    };
    private static readonly GardenShot[] GardenShots=OS.GetEnvironment("MORI_REVIEW_SET")=="tour" ? GardenTour : new GardenShot[]{
        new("01-overview",new(15,11.5f,23),new(-6,1,-8),ReviewDay),
        new("02-grass-paths",new(5.5f,1.7f,12.5f),new(1.2f,0,3),ReviewDay),
        new("03-pond-shore",new(1.5f,3.4f,1.5f),new(-10,-.3f,-10),ReviewDay),
        new("04-waterfall-ledges",new(-.5f,3.6f,-3.2f),new(-9,3.4f,-17),ReviewDay),
        new("05-mountain-balcony-gate",new(-6.5f,4.5f,-4.5f),new(-15,3.4f,-17.5f),ReviewDay),
        new("06-fruit-trees",new(13,2.4f,16),new(12,2.6f,2),ReviewDay),
        new("07-overview-dusk",new(15,11.5f,23),new(-6,1,-8),ReviewDusk),
        new("08-overview-night",new(15,11.5f,23),new(-6,1,-8),ReviewNight),
        new("09-cliff-closeup",new(-3.5f,2.4f,-8.5f),new(-6.5f,2.2f,-19),ReviewDay),
        new("10-tree-closeup",new(-3.2f,2.1f,6.8f),new(-7,3.2f,3),ReviewDay),
        // Refinement 1.1: lawn up close and from the play camera, ferns by the fall, rocks and trees, plain bark.
        new("11-grass-closeup",new(11.5f,1.05f,12.5f),new(10,0,9.6f),ReviewDay),
        new("12-grass-game-camera",new(4.2f,3.3f,14.5f),new(2.6f,.7f,7.2f),ReviewDay),
        new("13-ferns-waterfall",new(6.5f,2.3f,-11.2f),new(-9,2.2f,-17.5f),ReviewDay),
        new("14-ferns-rocks",new(15.5f,2.3f,-14.5f),new(8,.9f,-23),ReviewDay),
        new("15-ferns-tree",new(25.5f,2.6f,-1.5f),new(19,1.2f,-8.5f),ReviewDay),
        new("16-trunk-closeup",new(9.4f,1.7f,10.6f),new(8,1.9f,7),ReviewDay),
        new("17-tree-whole",new(15,3.2f,17.5f),new(8,3.6f,7),ReviewDay),
        new("18-ferns-waterfall-dusk",new(6.5f,2.3f,-11.2f),new(-9,2.2f,-17.5f),ReviewDusk),
        // Ruined Courtyard paving from a low camera: it must lie almost flush with the lawn Tamagochi walk on.
        new("19-courtyard-paving",new(20.5f,.8f,-2.5f),new(29,0,-1),ReviewDay),
    };
    private const int ShotSettle=40, ShotMeasure=120, MotionFrames=8;
    private int visualFrame=-1, visualShot;
    private double visualTimeSum, visualWorst;
    private readonly Stopwatch visualClock=new();
    private readonly StringBuilder visualReport=new();
    private string visualFolder="", visualVersion="";
    private readonly List<double> visualFps=new();

    private bool GardenVisualReviewActive => OS.GetCmdlineUserArgs().Contains("--garden-visual-review");

    private void ReviewGardenVisuals()
    {
        visualFrame++;
        if(visualFrame==0)
        {
            string copy=OS.GetEnvironment("MORI_SAVE_DIRECTORY");
            string artifacts=System.IO.Path.GetFullPath(ProjectSettings.GlobalizePath("res://artifacts"));
            if(string.IsNullOrWhiteSpace(copy) || !System.IO.Path.GetFullPath(copy).StartsWith(artifacts,System.StringComparison.OrdinalIgnoreCase))
            { GD.PushError("GARDEN_VISUAL_REVIEW_FAILED: run it on a copied save inside artifacts (MORI_SAVE_DIRECTORY)."); GetTree().Quit(1); return; }
            visualVersion=OS.GetCmdlineUserArgs().Contains("--review-before") ? "before" : "after";
            string tag=OS.GetEnvironment("MORI_REVIEW_TAG");
            if(string.IsNullOrWhiteSpace(tag) || tag.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0 || tag.Contains("..")) tag="garden-visual";
            visualFolder=ProjectSettings.GlobalizePath("res://artifacts/"+tag);
            System.IO.Directory.CreateDirectory(visualFolder);
            if(zone!=GardenZone.Garden) { carrying=false; SwitchZone(GardenZone.Garden); }
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(),true);
            foreach(var layer in GetChildren().OfType<CanvasLayer>()) layer.Visible=false;
            player.Position=new(40,0,36);
            var meshes=world.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().ToArray();
            var materials=new HashSet<ulong>();
            foreach(var mesh in meshes)
            {
                if(mesh.MaterialOverride!=null) materials.Add(mesh.MaterialOverride.GetInstanceId());
                else if(mesh.Mesh!=null)
                    for(int s=0;s<mesh.Mesh.GetSurfaceCount();s++)
                        if(mesh.Mesh.SurfaceGetMaterial(s) is Material m) materials.Add(m.GetInstanceId());
            }
            int multi=world.FindChildren("*","MultiMeshInstance3D",true,false).Count;
            int bodies=world.FindChildren("*","StaticBody3D",true,false).Count;
            var ferns=world.FindChildren("Fern*","MultiMeshInstance3D",true,false).OfType<MultiMeshInstance3D>().ToArray();
            visualReport.AppendLine($"ferns: {ferns.Sum(f=>f.Multimesh.InstanceCount)} plants in {ferns.Length} MultiMeshInstance3D, "+
                $"{ferns.Sum(f=>f.Multimesh.Mesh.GetFaces().Length/3)} triangles across the fern meshes, {GardenFern.Rejected} group members found no free spot");
            foreach(var group in GardenFern.Placed.GroupBy(p=>p.Group))
                visualReport.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"  {group.Key}: {string.Join(", ",group.Select(p=>$"{p.Kind} ({p.Position.X:0.0},{p.Position.Z:0.0}) x{p.Scale:0.00}"))}"));
            visualReport.AppendLine($"Mori Garden visual review ({visualVersion}), window {GetViewport().GetVisibleRect().Size}, MSAA 3D 2x, GL Compatibility, vsync off");
            visualReport.AppendLine($"scene: {meshes.Length} MeshInstance3D, {multi} MultiMeshInstance3D, {materials.Count} distinct materials, {bodies} static bodies");
            visualReport.AppendLine("shot | avg fps | avg frame ms | worst ms | draw calls | objects | primitives | cpu render ms | gpu render ms");
        }
        int shotIndex=visualShot;
        if(shotIndex<GardenShots.Length)
        {
            var shot=GardenShots[shotIndex];
            int local=visualFrame-shotIndex*(ShotSettle+ShotMeasure+1);
            PlaceReviewCamera(shot.Camera,shot.Target,shot.Seconds);
            if(local==ShotSettle)
                GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(visualFolder,$"{visualVersion}-{shot.Name}.png"));
            if(local==ShotSettle+1) { visualTimeSum=0; visualWorst=0; visualClock.Restart(); }
            else if(local>ShotSettle+1)
            {
                double ms=visualClock.Elapsed.TotalMilliseconds; visualClock.Restart();
                visualTimeSum+=ms; visualWorst=System.Math.Max(visualWorst,ms);
            }
            if(local==ShotSettle+ShotMeasure)
            {
                double average=visualTimeSum/(ShotMeasure-1);
                var rid=GetViewport().GetViewportRid();
                visualFps.Add(1000/average);
                visualReport.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"{shot.Name} | {1000/average:0.0} | {average:0.00} | {visualWorst:0.0} | {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} | {Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame)} | {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} | {RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid):0.00} | {RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid):0.00}"));
                visualShot++;
            }
            return;
        }
        // A slow orbit around the pond for seams, shimmer, z-fighting and transparency in motion.
        int motion=visualFrame-GardenShots.Length*(ShotSettle+ShotMeasure+1);
        float turn=motion/(MotionFrames*12f)*1.2f;
        var around=new Vector3(-8,0,-9);
        PlaceReviewCamera(around+new Vector3(Mathf.Sin(turn+.25f)*15,4.2f,Mathf.Cos(turn+.25f)*15),around+new Vector3(0,1.6f,0),ReviewDay);
        if(motion%12==11 && motion/12<MotionFrames)
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(visualFolder,$"{visualVersion}-motion-{motion/12:00}.png"));
        if(motion<MotionFrames*12) return;
        visualReport.AppendLine(string.Create(CultureInfo.InvariantCulture,$"mean of shot fps: {visualFps.Average():0.0}"));
        visualReport.AppendLine($"texture memory: {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed)/1048576:0.0} MB, video memory: {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed)/1048576:0.0} MB");
        System.IO.File.WriteAllText(System.IO.Path.Combine(visualFolder,$"{visualVersion}-metrics.txt"),visualReport.ToString());
        GD.Print(visualReport.ToString());
        GD.Print("GARDEN_VISUAL_REVIEW_OK");
        GetTree().Quit();
    }

    private void PlaceReviewCamera(Vector3 at,Vector3 target,double seconds)
    {
        pet.GardenSeconds=seconds;
        gardenSky.Advance(seconds,true);
        camera.GlobalPosition=at;
        camera.LookAt(target);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// --prop-search: finds instrument holds where the prop does not pass through the Chao's real
// body/head/feet surfaces and both paws reach their grip with natural arm length, for the
// smallest (Mori) and widest (power) bodies. Offsets are in body units (scaled by the model).
public partial class ChaoArmReview
{
    private sealed record Body(ChaoBodyGeometry Solid,Vector3 Size,Vector3 ShoulderL,Vector3 ShoulderR,float Reach);

    private Body Measure(Form form)
    {
        Build(form);Idle(10);art.IdleGestureWeight=0;ImportedChao.MovePose(art,0,false,false,false,false,false,false);
        var l=(Node3D)art.FindChild("PaddleL",true,false);var r=(Node3D)art.FindChild("PaddleR",true,false);
        var (_,_,length)=ImportedChao.ArmAtRest(art,l);float world=length*l.GetParentNode3D().GlobalBasis.Scale.Y;
        return new(ChaoBodyGeometry.Capture(art),art.GetChild<Node3D>(0).GlobalBasis.Scale,l.GlobalPosition,r.GlobalPosition,world*(1+ImportedChao.ArmGive));
    }

    private static float Gap(Vector3 shoulder,float reach,Vector3 target)=>Mathf.Max(0,shoulder.DistanceTo(target)-reach);

    private void PropSearch()
    {
        var bodies=new[]{Measure(Forms[0]),Measure(Forms[3])};
        // Sanity of the inside test on Mori.
        var mori=bodies[0];
        foreach(var probe in new[]{new Vector3(0,.10f,0),new Vector3(0,.10f,.07f),new Vector3(0,.27f,0),new Vector3(0,.20f,.10f),new Vector3(-.046f,.02f,0),new Vector3(0,.10f,.11f),new Vector3(0,.10f,.20f),new Vector3(.2f,.15f,0),new Vector3(0,.30f,.16f)})
            GD.Print($"SEARCH winding {probe}: {mori.Solid.Describe(probe)} inside {mori.Solid.Inside(probe)}");
        if(OS.GetEnvironment("MORI_SEARCH")=="probe"){GetTree().Quit();return;}
        GD.Print($"SEARCH inside: body centre {mori.Solid.Inside(new(0,.10f,0))}, head centre {mori.Solid.Inside(new(0,.27f,.0f))}, foot {mori.Solid.Inside(new(-.046f,.02f,.0f))}, front air {mori.Solid.Inside(new(0,.10f,.20f))}, side air {mori.Solid.Inside(new(.2f,.15f,0))}");
        GD.Print($"SEARCH shoulders Mori {mori.ShoulderL} {mori.ShoulderR} reach {mori.Reach:0.000}; power {bodies[1].ShoulderL} reach {bodies[1].Reach:0.000} size {bodies[1].Size}");
        string mode=OS.GetEnvironment("MORI_SEARCH") ?? "guitar";
        if(mode=="guitar")SearchGuitar(bodies);else if(mode=="synth")SearchSynth(bodies);else SearchRattle(bodies);
        GetTree().Quit();
    }

    private List<Vector3> LocalPoints(ToyCar toy)
    {
        AddChild(toy);toy.GlobalTransform=Transform3D.Identity;
        var points=ChaoBodyGeometry.SurfacePoints(toy,m=>m.GetParent()?.Name!="ShoulderStrap");
        RemoveChild(toy);toy.QueueFree();
        // Thin the cloud a little for speed but keep every vertex-derived point of small parts.
        return points.Where((p,i)=>i%2==0).ToList();
    }

    private void SearchGuitar(Body[] bodies)
    {
        var points=LocalPoints(new ToyCar{IsElectricGuitar=true});
        GD.Print($"SEARCH guitar points {points.Count}");
        // The current (pre-search) hold for reference.
        var results=new List<(float Score,string Text)>();
        foreach(float g in new[]{1f,.85f,.72f})
        foreach(float a in new[]{10f,20f,30f,40f,50f})
        foreach(float b in new[]{0f,10f,20f,30f})
        foreach(float c in new[]{-25f,0f,25f})
        foreach(float ox in new[]{.05f,.08f,.11f,.14f,.17f})
        foreach(float oy in new[]{.05f,.08f,.11f,.14f})
        foreach(float oz in new[]{.08f,.10f,.12f,.14f,.16f})
        {
            float ar=Mathf.DegToRad(a),br=Mathf.DegToRad(b);
            var zl=new Vector3(-Mathf.Cos(br)*Mathf.Cos(ar),Mathf.Sin(br),Mathf.Sin(ar)*Mathf.Cos(br)).Normalized();
            var yl=(Vector3.Back-Vector3.Back.Dot(zl)*zl).Normalized().Rotated(zl,Mathf.DegToRad(c));
            if(yl.Z<.55f)continue; // strings must face away from the Chao, toward the player in front
            var basis=new Basis(yl.Cross(zl),yl,zl).Scaled(Vector3.One*g);
            float worst=0;int inside=0;string detail="";
            foreach(var body in bodies)
            {
                var t=new Transform3D(basis,new Vector3(ox,oy,oz)*body.Size);
                // 2.5 cm clearance: the head turns to look at the strings while playing.
                var centre=new Vector3(0,.17f,0)*body.Size;
                foreach(var p in points){var q=t*p;if(body.Solid.Inside(q) || body.Solid.Inside(q+(centre-q).Normalized()*.025f)){inside++;break;}}
                if(inside>0)break;
                float strum=new[]{-.02f,.03f,.08f}.Min(z=>Gap(body.ShoulderR,body.Reach,t*new Vector3(0,.075f,z)));
                float neck=new[]{.12f,.17f,.22f,.27f}.Min(z=>Gap(body.ShoulderL,body.Reach,t*new Vector3(0,.055f,z)));
                worst=Mathf.Max(worst,strum+neck);detail+=$" [{strum:0.000}/{neck:0.000}]";
            }
            if(inside>0)continue;
            results.Add((worst+.04f*(1-g),$"g {g} a {a} b {b} c {c} O ({ox},{oy},{oz}) gaps{detail}"));
        }
        foreach(var r in results.OrderBy(r=>r.Score).Take(15))GD.Print($"SEARCH guitar {r.Score:0.000} {r.Text}");
        GD.Print($"SEARCH guitar candidates without penetration: {results.Count}");
    }

    private void SearchRattle(Body[] bodies)
    {
        var points=LocalPoints(new ToyCar{IsRattle=true});
        var results=new List<(float Score,string Text)>();
        foreach(float gz in new[]{-.13f,-.09f})
        foreach(float e in new[]{20f,35f,50f,65f})
        foreach(float yaw in new[]{0f,20f,40f})
        foreach(float shake in new[]{.15f,.25f})
        foreach(float hx in new[]{.03f,.06f,.09f,.12f})
        foreach(float hy in new[]{.06f,.09f,.12f,.15f})
        foreach(float hz in new[]{.05f,.08f,.11f,.14f})
        {
            var grip=new Vector3(0,.038f,gz);
            float worst=0;bool hit=false;string detail="";
            foreach(var body in bodies)
            {
                var at=new Vector3(hx,hy,hz)*body.Size;float g=0;
                for(int k=0;k<=8 && !hit;k++)
                {
                    float angle=Mathf.DegToRad(e)+shake*Mathf.Sin(k/8f*Mathf.Tau);
                    var basis=new Basis(Vector3.Up,Mathf.DegToRad(yaw))*new Basis(Vector3.Right,-angle);
                    var t=new Transform3D(basis,at-basis*grip);
                    foreach(var p in points)if(body.Solid.Inside(t*p)){hit=true;break;}
                    g=Mathf.Max(g,Gap(body.ShoulderR,body.Reach,t*grip));
                }
                if(hit)break;
                worst=Mathf.Max(worst,g);detail+=$" [{g:0.000}]";
            }
            if(hit)continue;
            results.Add((worst-.02f*shake,$"gz {gz} tilt {e} yaw {yaw} shake {shake} grip ({hx},{hy},{hz}) gaps{detail}"));
        }
        foreach(var r in results.OrderBy(r=>r.Score).Take(15))GD.Print($"SEARCH rattle {r.Score:0.000} {r.Text}");
        GD.Print($"SEARCH rattle candidates without penetration: {results.Count}");
    }
    // Keyboard played standing upright: distance, height and tilt toward the Chao; the paws on the
    // near keys (2.5 cm clearance for the head looking down at the keys).
    private void SearchSynth(Body[] bodies)
    {
        var points=LocalPoints(new ToyCar{IsSynthesizer=true});
        var results=new List<(float Score,string Text)>();
        foreach(float d in new[]{.17f,.19f,.21f,.23f,.25f})
        foreach(float h in new[]{-.01f,.01f,.03f,.05f,.065f})
        foreach(float tilt in new[]{-.45f,-.25f,0f})
        {
            var basis=new Basis(Vector3.Up,Mathf.Pi)*new Basis(Vector3.Right,tilt);
            float worst=0;bool hit=false;string detail="";
            foreach(var body in bodies)
            {
                var t=new Transform3D(basis,new Vector3(0,h,d)*body.Size);var centre=new Vector3(0,.17f,0)*body.Size;
                foreach(var p in points){var q=t*p;if(body.Solid.Inside(q) || body.Solid.Inside(q+(centre-q).Normalized()*.025f)){hit=true;break;}}
                if(hit)break;
                float g=new[]{.02f,.06f}.Min(z=>Gap(body.ShoulderL,body.Reach,t*new Vector3(.09f,.105f,z))+Gap(body.ShoulderR,body.Reach,t*new Vector3(-.09f,.105f,z)));
                worst=Mathf.Max(worst,g);detail+=$" [{g:0.000}]";
            }
            if(hit)continue;
            results.Add((worst,$"d {d} h {h} tilt {tilt} gaps{detail}"));
        }
        foreach(var r in results.OrderBy(r=>r.Score).Take(10))GD.Print($"SEARCH synth {r.Score:0.000} {r.Text}");
        GD.Print($"SEARCH synth candidates without penetration: {results.Count}");
    }
}
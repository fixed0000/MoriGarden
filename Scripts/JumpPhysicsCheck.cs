using System;
using Godot;

namespace Mori;

public sealed partial class JumpPhysicsCheck : Node3D
{
    public override async void _Ready()
    {
        try
        {
            foreach(float dt in new[]{1f/30,1f/60,1f/120})
                foreach(float height in new[]{-.35f,0,.45f})
                    foreach(int points in new[]{0,400,3266})
                        await Measure(dt,height,points,false);
            await Measure(1f/60,0,0,true);
            GD.Print("JUMP_PHYSICS_OK: 27 landings and a blocked jump");
            GetTree().Quit();
        }
        catch(Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async System.Threading.Tasks.Task Measure(float dt,float height,int points,bool wall)
    {
        var fixture=new Node3D();
        AddChild(fixture);
        AddBox(fixture,new(-1.9f,2.5f,0),new(4,1,3));
        AddBox(fixture,new(3.4f,2.5f+height,0),new(5.5f,1,3));
        AddBox(fixture,new(3,1,0),new(12,1,4)); // fallback floor below an unsuccessful jump
        if(wall)AddBox(fixture,new(.45f,4,0),new(.16f,3,3));
        var body=new CharacterBody3D {Position=new(0,3.02f,0),CollisionMask=1,CollisionLayer=0};
        body.AddChild(new CollisionShape3D {Position=new(0,.18f,0),Shape=new SphereShape3D {Radius=.17f}});
        fixture.AddChild(body);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        var pet=new PetState();
        pet.EnsureStatistics();
        pet.Run=pet.Power=points;
        var jump=TamagochiTraversalProfile.WaterJump(pet);
        bool predicted=TamagochiMotion.TryJumpLanding(body,jump,Vector3.Right,dt,out var landing);
        Require(predicted!=wall,$"Prediction at {points} / {height} / {dt} / wall {wall}");
        if(predicted)
        {
            float range=jump.LandingRange(landing.Y-body.Position.Y,dt);
            Require(Math.Abs(range-(landing.X-body.Position.X))<=jump.Pace*dt+.01f,
                "Discrete range estimate agrees with first collision-free contact");
        }
        var motion=new TamagochiMotion { GardenPond=false };
        Require(motion.LaunchWaterJump(body,Vector3.Right,pet,false),"Launch had floor support");
        bool reached=false;
        float previous=body.Position.Y;
        for(int step=0;step<240 && motion.Airborne;step++)
        {
            motion.Step(body,Vector3.Right*6,pet,false,false,dt,false,out _);
            if(!wall && previous>landing.Y+.003f && Math.Abs(body.Position.Y-landing.Y)<.003f)
            {
                Require(Math.Abs(body.Position.X-landing.X)<jump.Pace*dt*.26f+.013f,"First contact agrees with the swept prediction");
                reached=true;
                break;
            }
            previous=body.Position.Y;
        }
        if(wall)Require(!motion.Airborne && body.Position.X<.38f,$"Blocked jump settles without crossing the wall: {body.Position}, airborne={motion.Airborne}");
        else Require(reached,$"Measured landing on expected surface ({points} / {height} / {dt})");
        fixture.QueueFree();
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
    }

    private static void AddBox(Node3D parent,Vector3 at,Vector3 size)
    {
        var body=new StaticBody3D {Position=at};
        body.AddChild(new CollisionShape3D {Shape=new BoxShape3D {Size=size}});
        parent.AddChild(body);
    }

    private static void Require(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }
}

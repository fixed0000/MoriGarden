using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;

namespace Mori;

// U.8.0 measurement (read-only for the game rules): one and the same Tamagochi ("twin", identical PetState,
// start spot, fixture and seed) driven once by Mori's loop (GardenGame.MoveFriend) and once by a
// resident's loop (GardenEgg.AdvanceTamagochi), with the other Tamagochi absent. It records what the loop
// does frame by frame so the two runs can be compared: the first frame where they part and the
// distributions of the free run, plus short scenarios for the known behavioural differences.
//
// Deliberately a separate class that reads GardenGame through reflection: GardenGame itself gets no
// new members, because the seeded garden simulation is sensitive to the object layout of GardenGame
// (FIX.U7B: one unused field changes the outcome of seed 31). The garden keeps its own rules: the
// probe only builds a fixture (like --personality-decisions-check) and drives the existing loop.
//
// Determinism (the reason the U.8.0 baseline uses this probe and not --personality-decisions-check):
// the existing garden simulation steps the loop manually but yields a real engine frame every 30
// frames, and two things then depend on wall-clock time: TamagochiLeisure's reachability cache expires
// after 8000 ms of REAL time (Time.GetTicksMsec), and the presentation of every model
// (ImportedTamagochi/EmotionOrb._PhysicsProcess) and the pond life advance once per REAL tick. The harness
// below drives those three on simulated time instead: presentation and pond once per simulated frame,
// the reachability cache forgotten every 240 simulated frames (8 s). A third one is TamagochiMotion.Driving
// (pose authority of a body in the air, water or rising): it compares with Engine.GetPhysicsFrames(),
// which advances by however many real ticks a yielded frame happens to contain; the harness keeps
// each motion's "frames since driven" across the yield. Fourth: the physics server's own steps during a
// yielded frame (broadphase upkeep) change the order of equal contacts, which moved a Tamagochi by a
// millimetre on a terrace step in 1 of 4 runs; the manual loops run with the physics server inactive
// (direct space queries and MoveAndCollide still work, the game has no Area3D). Game code is not changed.
//
// Environment: MORI_TWIN_VARIANT=mori|resident (live: active|cocoon), MORI_TWIN_SCENARIO=free|call|
// call-pet|call-meal|swim-pet|swim-pickup|garden|live, MORI_TWIN_SEED, MORI_TWIN_SECONDS,
// MORI_TWIN_DISTANCE (call).
internal static class AutonomyTwinProbe
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly;
    private static bool started;

    // Returns true while the probe owns the frame (manual stepping); false lets the live game loop run.
    internal static bool Run(GardenGame game)
    {
        if(live)return false;
        if(started)return true;
        started=true;
        _=Execute(game);
        return true;
    }
    private static bool live;

    internal static object? Get(object o,string name)
    {
        for(var t=o.GetType();t!=null;t=t.BaseType)
        {
            if(t.GetField(name,Flags) is {} f)return f.GetValue(o);
            if(t.GetProperty(name,Flags) is {} p)return p.GetValue(o);
        }
        throw new MissingMemberException(o.GetType().Name,name);
    }
    internal static T Get<T>(object o,string name)=>(T)Get(o,name)!;
    internal static void Set(object o,string name,object? value)
    {
        for(var t=o.GetType();t!=null;t=t.BaseType)
        {
            if(t.GetField(name,Flags) is {} f){f.SetValue(o,value);return;}
            if(t.GetProperty(name,Flags) is {} p && p.CanWrite){p.SetValue(o,value);return;}
        }
        throw new MissingMemberException(o.GetType().Name,name);
    }
    internal static object? Call(object o,string name,params object?[] args)
    {
        for(var t=o.GetType();t!=null;t=t.BaseType)
            foreach(var m in t.GetMethods(Flags).Where(m=>m.Name==name && m.GetParameters().Length==args.Length))
                return m.Invoke(o,args);
        throw new MissingMethodException(o.GetType().Name,name);
    }


    // Simulated-time driver for what the engine would otherwise advance on wall-clock time.
    internal sealed class Harness
    {
        private readonly GardenGame game;
        private readonly List<Node> presentation=new();
        private GardenPondLife? pond;
        private readonly List<(TamagochiMotion Motion,ulong Since)> held=new();
        private static readonly FieldInfo DrivenFrame=typeof(TamagochiMotion).GetField("drivenFrame",BindingFlags.Instance|BindingFlags.NonPublic)!;
        public Harness(GardenGame g){game=g;Refresh();}
        private IEnumerable<TamagochiMotion> Motions()=>new[]{Get<TamagochiMotion>(game,"tamagochiMotion")}.Concat(((GardenEgg[])Get(game,"GardenResidents")!).Select(e=>e.Motion));
        // Real engine ticks during a yielded frame must not reach the simulated "frames since driven".
        public void BeforeYield()
        {
            held.Clear();ulong now=Engine.GetPhysicsFrames();
            foreach(var m in Motions()){var f=(ulong)DrivenFrame.GetValue(m)!;held.Add((m,f==ulong.MaxValue ? ulong.MaxValue : now-f));}
        }
        public void AfterYield()
        {
            ulong now=Engine.GetPhysicsFrames();
            foreach(var (m,since) in held)DrivenFrame.SetValue(m,since==ulong.MaxValue ? ulong.MaxValue : now-since);
        }
        public void Refresh()
        {
            presentation.Clear();
            var roots=new List<Node>{Get<CharacterBody3D>(game,"friend")};
            roots.AddRange((GardenEgg[])Get(game,"GardenResidents")!);
            foreach(var root in roots)Collect(root);
            pond=Get<Node3D>(game,"world").FindChild("GardenPondLife",true,false) as GardenPondLife;
            if(pond!=null)pond.ManualClock=true;
        }
        private void Collect(Node node)
        {
            if(node is ImportedTamagochi or EmotionOrb){node.SetPhysicsProcess(false);presentation.Add(node);}
            foreach(var child in node.GetChildren())Collect(child);
        }
        public void Step(int frame,float dt)
        {
            foreach(var node in presentation)
                if(GodotObject.IsInstanceValid(node) && node.IsInsideTree())node._PhysicsProcess(dt);
            pond?.Advance(dt);
            if(frame%240==239)TamagochiLeisure.ForgetReachability();
        }
    }

    // The call needs Bond >= CallBondThreshold (both loops); the free fixture keeps Bond 0, so only call scenarios raise it.
    private static void Bonded(Subject s)=>s.State.Bond=Math.Max(s.State.Bond,PetState.CallBondThreshold);

    internal static PetState Twin(string name)=>new()
    {
        Name=name,Run=180,Swim=320,Fullness=80,Energy=80,Fun=65,SocialNeed=35,PersonalitySchemaVersion=1,
        Personality=new(){Curious=60,Energetic=60,Carefree=40,Chatty=0,Solitude=0},FavoriteToy="Rattle",
        // U.9.1b: seeded by the name, so the saved twin is the same in every run (the game keeps Random.Shared).
        FavoriteFruit=FruitKinds.NewFavorite(new Random(name.Aggregate(17,(h,c)=>unchecked(h*31+c))))
    };

    // The subject's view, identical keys for both loops.
    private sealed class Subject
    {
        public required string Variant;
        public required Func<Vector3> Position;
        public required Func<Vector3> WanderGoal;
        public required Func<string> Flags;
        public required Func<float> Gait;
        public required Func<string> Leisure;
        public required PetState State;
        public required CharacterBody3D Body;
    }

    private static Subject MoriSubject(GardenGame g,PetState s)
    {
        var friend=Get<CharacterBody3D>(g,"friend");
        var pillar=Get(g,"moriPillar")!;var leisure=Get(g,"moriLeisure")!;var interests=Get(g,"moriInterests")!;
        var rest=Get(g,"moriRest")!;var nap=Get(g,"moriIslandNap")!;var motion=Get<TamagochiMotion>(g,"tamagochiMotion");
        var swim=Get<TamagochiSwimOuting>(g,"moriSwim");var touch=Get(g,"moriTouch")!;var rising=Get(g,"moriRising")!;
        return new Subject{Variant="mori",State=s,Body=friend,Position=()=>friend.Position,WanderGoal=()=>Get<Vector3>(g,"wanderTarget"),
            Gait=()=>Get<float>(g,"tamagochiGait"),Leisure=()=>((TamagochiLeisure)leisure).CurrentDestinationId ?? "",
            Flags=()=>FlagString(Get<bool>(g,"sleeping"),swim.Active,Get<bool>(pillar,"Active"),Get<bool>(leisure,"Active"),
                Get<bool>(interests,"Busy"),Get<bool>(rest,"Requested"),Get<bool>(nap,"IsVisiting"),motion.Airborne,
                Get<float>(g,"callTime")>0,Get<bool>(touch,"Active"),Get<bool>(g,"carrying"),motion.IsSwimmingAt(friend),
                Get<bool>(rising,"Active"),Get<bool>(g,"swimmingTrip"))};
    }
    private static Subject ResidentSubject(GardenEgg e,PetState s)
    {
        var interests=Get(e,"interests")!;var rest=Get(e,"rest")!;var nap=Get(e,"islandNap")!;var rising=Get(e,"rising")!;
        return new Subject{Variant="resident",State=s,Body=e,Position=()=>e.Position,WanderGoal=()=>e.WanderGoal,Gait=()=>Get<float>(e,"gait"),Leisure=()=>e.LeisureExecutor.CurrentDestinationId ?? "",
            Flags=()=>FlagString(e.Asleep,e.SwimOuting.Active,e.Perch.Active,e.LeisureExecutor.Active,Get<bool>(interests,"Busy"),
                Get<bool>(rest,"Requested"),Get<bool>(nap,"IsVisiting"),e.Motion.Airborne,e.CalledByPlayer,e.BeingPetted,e.IsCarried,
                e.Motion.IsSwimmingAt(e),Get<bool>(rising,"Active"),e.SwimOuting.Active)};
    }
    // S sleep, O swim outing, P perch, L leisure, I interests, R rest requested, N island nap, A airborne,
    // C called, T touched, H held, Q in water, U rising, w Mori's swimmingTrip flag (resident: = O).
    private static string FlagString(params bool[] f)
    {
        const string letters="SOPLIRNACTHQUw";
        var chars=new char[f.Length];
        for(int i=0;i<f.Length;i++)chars[i]=f[i] ? letters[i] : '.';
        return new string(chars);
    }

    private static async System.Threading.Tasks.Task Execute(GardenGame g)
    {
        try
        {
            string variant=OS.GetEnvironment("MORI_TWIN_VARIANT") is {Length:>0} v ? v : "mori";
            string scenario=OS.GetEnvironment("MORI_TWIN_SCENARIO") is {Length:>0} sc ? sc : "free";
            ulong seed=ulong.TryParse(OS.GetEnvironment("MORI_TWIN_SEED"),out var sd) ? sd : 1450;
            int seconds=int.TryParse(OS.GetEnvironment("MORI_TWIN_SECONDS"),out var secs) ? secs : scenario=="free" ? 1800 : 60;
            float distance=float.TryParse(OS.GetEnvironment("MORI_TWIN_DISTANCE"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var dd) ? dd : 8;
            string directory=Path.GetDirectoryName(Get<string>(g,"savePath"))!;
            Directory.CreateDirectory(directory);
            if(scenario=="live"){await Live(g,directory,variant);return;}
            if(scenario=="garden"){await Garden(g,directory,seed,seconds);return;}
            g.SetPhysicsProcess(false);GD.Seed(seed);
            var twin=Twin("Twin");
            if(OS.GetCmdlineUserArgs().Contains("--expedition-audit-twin"))
                twin.FavoriteFruit=FruitKinds.Blue;
            if(scenario is "call-meal"){twin.Fullness=12;}
            var host=variant=="mori" ? twin : Twin("Host");
            host.GardenEggs.Clear();
            // MORI_TWIN_ID: the resident's id. Per-actor random streams (leisure destinations, presentation,
            // idle gestures) are seeded from the id, so a second resident id is the control for "identity only".
            string residentId=OS.GetEnvironment("MORI_TWIN_ID") is {Length:>0} rid ? rid : "twin";
            if(variant=="resident")host.GardenEggs.Add(new(){Id=residentId,Hatched=true,Color="White",X=20,Z=14,Tamagochi=twin});
            Set(g,"pet",host);Set(g,"petZone",GardenZone.Garden);Set(g,"carrying",false);Set(g,"callTime",0f);Set(g,"mainActivity",null);
            Call(g,"SwitchZone",GardenZone.Garden,true);
            var friend=Get<CharacterBody3D>(g,"friend");var friendArt=Get<Node3D>(g,"friendArt");var player=Get<CharacterBody3D>(g,"player");
            if(variant=="mori"){friend.Position=new(20,0,14);friend.Visible=true;}
            else{friend.Visible=false;friend.Position=new(0,-40,0);}
            player.Position=new(35,0,25);Set(g,"wanderTarget",friend.Position);Set(g,"wanderTime",0f);
            ImportedTamagochi.ClearActionPause(friendArt);ImportedTamagochi.CloseEyes(friendArt,false);
            var world=Get<Node3D>(g,"world");
            for(int i=0;i<3;i++)
            {
                var food=new FruitTree{IsFeeder=true,SingleUse=true};world.AddChild(food);food.Place(new(20+i*1.5f,.18f,14.8f));
                var toy=new ToyCar{IsRattle=true};world.AddChild(toy);toy.Position=new(20+i*1.5f,.02f,13.3f);
            }
            await g.ToSignal(g.GetTree(),SceneTree.SignalName.PhysicsFrame);
            await g.ToSignal(g.GetTree(),SceneTree.SignalName.PhysicsFrame);
            Subject subject=variant=="mori" ? MoriSubject(g,twin) : ResidentSubject(((GardenEgg[])Get(g,"GardenResidents")!).Single(),twin);
            TamagochiLeisure.ForgetReachability();var harness=new Harness(g);PhysicsServer3D.SetActive(false);

            var events=new List<object>();var positions=new List<object>();var decisions=new List<object>();var picks=new List<object>();var marks=new List<object>();
            var activitySeconds=new Dictionary<string,double>();var flagSeconds=new Dictionary<char,double>();
            string lastKey="";int lastSelections=-1;Vector3 lastGoal=subject.WanderGoal();float lastPickAt=0;
            const float dt=1f/30;
            int frames=seconds*30;
            // Scenario script: (frame, action). Actions run before the frame is stepped.
            var script=Scenario(g,scenario,subject,distance,player,marks);
            for(int frame=0;frame<frames;frame++)
            {
                float t=frame*dt;
                if(script.TryGetValue(frame,out var action))action();
                host.GardenSeconds+=dt;
                if(variant=="mori")g.StepMoriPhysiology(dt);
                g._PhysicsProcess(dt);harness.Step(frame,dt);
                string activity=twin.GardenActivity?.SelectedActivity?.ToString() ?? "-";
                string flags=subject.Flags();
                activitySeconds[activity]=activitySeconds.GetValueOrDefault(activity)+dt;
                foreach(char ch in flags)if(ch!='.')flagSeconds[ch]=flagSeconds.GetValueOrDefault(ch)+dt;
                string key=activity+"|"+flags+"|"+subject.Leisure();
                var p=subject.Position();
                if(key!=lastKey){events.Add(new{f=frame,a=activity,s=flags,l=subject.Leisure(),x=Math.Round(p.X,2),z=Math.Round(p.Z,2)});lastKey=key;}
                if(twin.GardenActivity is {} c0 && c0.Selections!=lastSelections)
                {lastSelections=c0.Selections;decisions.Add(new{f=frame,choice=c0.SelectedActivity?.ToString(),reason=c0.LastDecision});}
                var goal=subject.WanderGoal();
                if(goal.DistanceSquaredTo(lastGoal)>1e-6f)
                {picks.Add(new{f=frame,d=Math.Round(new Vector2(goal.X-p.X,goal.Z-p.Z).Length(),3),after=Math.Round(t-lastPickAt,3),gx=Math.Round(goal.X,2),gz=Math.Round(goal.Z,2)});lastGoal=goal;lastPickAt=t;}
                if(frame%30==0)positions.Add(new[]{Math.Round(p.X,3),Math.Round(p.Y,3),Math.Round(p.Z,3),Math.Round(twin.Energy,3),Math.Round(twin.Fullness,3),Math.Round(twin.Fun,3),Math.Round(subject.Gait(),3)});
                if(frame%30==0){harness.Refresh();harness.BeforeYield();await g.ToSignal(g.GetTree(),SceneTree.SignalName.ProcessFrame);harness.AfterYield();}
            }
            var c=twin.GardenActivity;
            var result=new
            {
                Variant=variant,Scenario=scenario,Seed=seed,Seconds=seconds,Distance=distance,
                Summary=new
                {
                    ActivitySeconds=activitySeconds.OrderBy(k=>k.Key).ToDictionary(k=>k.Key,k=>Math.Round(k.Value,2)),
                    FlagSeconds=flagSeconds.OrderBy(k=>k.Key).ToDictionary(k=>k.Key.ToString(),k=>Math.Round(k.Value,2)),
                    Selections=c?.Selections,Events=events.Count,WanderPicks=picks.Count,
                    Final=new{twin.Energy,twin.Fullness,twin.Fun,twin.Joy,twin.SocialNeed},
                    PhysiologySteps=twin.Physiology.Steps,PhysiologySeconds=Math.Round(twin.Physiology.Seconds,3)
                },
                Marks=marks,Events=events,Decisions=decisions,WanderPicks=picks,Positions=positions
            };
            string file=Path.Combine(directory,$"twin-{variant}-{scenario}-{seed}.json");
            File.WriteAllText(file,JsonSerializer.Serialize(result));
            GD.Print($"AUTONOMY_TWIN_OK: {variant} {scenario} seed {seed}: {events.Count} events, {decisions.Count} decisions, {picks.Count} wander picks -> {file}");
            g.GetTree().Quit();
        }
        catch(Exception error){GD.PushError("AUTONOMY_TWIN_FAILED: "+error);g.GetTree().Quit(1);}
    }

    // Short scripted situations for the behavioural (type C) differences. Each one uses only the
    // player's own entry points (CallTamagochi, PetFriend, Interact), as a key press would.
    private static Dictionary<int,Action> Scenario(GardenGame g,string scenario,Subject s,float distance,CharacterBody3D player,List<object> marks)
    {
        var script=new Dictionary<int,Action>();
        void Mark(string what)=>marks.Add(new{what,flags=s.Flags(),x=Math.Round(s.Position().X,2),z=Math.Round(s.Position().Z,2),
            toPlayer=Math.Round(new Vector2(s.Position().X-player.Position.X,s.Position().Z-player.Position.Z).Length(),2)});
        void Place(Vector3 at){s.Body.Position=at;s.Body.ResetPhysicsInterpolation();}
        void PlacePlayer(Vector3 at){player.Position=at;player.ResetPhysicsInterpolation();}
        void Face(){var d=s.Position()-player.Position;player.Rotation=new(0,Mathf.Atan2(d.X,d.Z),0);}
        const int warm=20*30;
        switch(scenario)
        {
            case "call":
                // Call from a set distance on open lawn (the FIX.U7B call spot).
                script[warm]=()=>{Place(new(14,0,16));PlacePlayer(new(14+distance,0,16));Mark("before call");Bonded(s);Call(g,"CallTamagochi");Mark("called");};
                for(int k=1;k<=30;k++){int f=warm+k*30;int sec=k;script[f]=()=>Mark($"t+{sec}s");}
                break;
            case "call-pet":
                // Called, then petted half-way (player steps next to it): does the call survive the petting?
                script[warm]=()=>{Place(new(14,0,16));PlacePlayer(new(22,0,16));Bonded(s);Call(g,"CallTamagochi");Mark("called");};
                script[warm+45]=()=>{PlacePlayer(s.Position()+new Vector3(1.1f,0,0));Face();Call(g,"PetFriend");Mark("petted");};
                for(int k=1;k<=20;k++){int f=warm+45+k*30;int sec=k;script[f]=()=>Mark($"pet+{sec}s");}
                break;
            case "call-meal":
                // A hungry twin next to the feeders: once it eats, the player calls from 6 m.
                int fired=0;
                for(int f=30;f<seconds(55);f+=15)
                {
                    int at=f;
                    script[at]=()=>
                    {
                        if(fired!=0)return;
                        if(!s.Flags().Contains('I'))return;
                        bool meal=s.Variant=="mori" ? Get<bool>(Get(g,"moriInterests")!,"HasMeal") : ((GardenEgg)s.Body).HasMeal;
                        if(!meal)return;
                        fired=at;PlacePlayer(s.Position()+new Vector3(6,0,0));Mark("eating, before call");Bonded(s);Call(g,"CallTamagochi");Mark("called while eating");
                        for(int k=1;k<=15;k++){int ff=at+k*30;int sec=k;script[ff]=()=>Mark($"t+{sec}s");}
                    };
                }
                break;
            case "swim-pet":
            case "swim-pickup":
                // A Leisure swim is planned (forced like a request), and before the twin reaches the
                // water the player pets it or picks it up and sets it down again.
                script[warm]=()=>
                {
                    Place(new(14,0,16));
                    if(s.Variant=="mori"){Set(g,"swimmingTrip",true);Set(g,"leavingWater",false);}
                    else((GardenEgg)s.Body).SwimOuting.TryStart(s.State,GD.Randf,force:true);
                    Mark("swim planned");
                };
                script[warm+30]=()=>
                {
                    PlacePlayer(s.Position()+new Vector3(1.0f,0,0));Face();
                    if(scenario=="swim-pet")Call(g,"PetFriend");else Call(g,"Interact");
                    Mark(scenario=="swim-pet" ? "petted" : "picked up");
                };
                if(scenario=="swim-pickup")script[warm+30+60]=()=>{Call(g,"Interact");Mark("set down");};
                for(int k=1;k<=30;k++){int f=warm+30+k*30;int sec=k;script[f]=()=>Mark($"t+{sec}s");}
                break;
        }
        return script;
        static int seconds(int s)=>s*30;
    }


    // U.8 garden baseline: the --personality-decisions-check fixture (Mori "Explorer" and two residents,
    // feeders and rattles) on the deterministic harness. Records what U.8.1-U.8.4 must reproduce:
    // the shared physiology probe, the social probe, each actor's decisions and a per-frame trace hash.
    private static async System.Threading.Tasks.Task Garden(GardenGame g,string directory,ulong seed,int seconds)
    {
        g.SetPhysicsProcess(false);GD.Seed(seed);
        PetState Actor(string name,TamagochiPersonality traits)=>new(){Name=name,Run=180,Fullness=80,Energy=80,Fun=65,SocialNeed=35,PersonalitySchemaVersion=1,Personality=traits,FavoriteToy="Rattle"};
        var pet=Actor("Explorer",new(){Curious=90,Energetic=65,Carefree=30,Chatty=-30,Solitude=40});
        pet.GardenEggs.Clear();
        pet.GardenEggs.Add(new(){Id="decision-social",Hatched=true,Color="White",X=21.5f,Z=14,Tamagochi=Actor("Social",new(){Chatty=90,Solitude=-70,Curious=20,Energetic=40})});
        pet.GardenEggs.Add(new(){Id="decision-playful",Hatched=true,Color="Yellow",X=23,Z=14,Tamagochi=Actor("Playful",new(){Energetic=90,Carefree=85,Curious=20})});
        Set(g,"pet",pet);Set(g,"petZone",GardenZone.Garden);Set(g,"carrying",false);Set(g,"callTime",0f);Set(g,"mainActivity",null);
        Call(g,"SwitchZone",GardenZone.Garden,true);
        var friend=Get<CharacterBody3D>(g,"friend");var friendArt=Get<Node3D>(g,"friendArt");
        friend.Position=new(20,0,14);friend.Visible=true;
        Get<CharacterBody3D>(g,"player").Position=new(35,0,25);Set(g,"wanderTarget",friend.Position);Set(g,"wanderTime",0f);
        ImportedTamagochi.ClearActionPause(friendArt);ImportedTamagochi.CloseEyes(friendArt,false);
        var world=Get<Node3D>(g,"world");
        for(int i=0;i<3;i++)
        {
            var food=new FruitTree{IsFeeder=true,SingleUse=true};world.AddChild(food);food.Place(new(20+i*1.5f,.18f,14.8f));
            var toy=new ToyCar{IsRattle=true};world.AddChild(toy);toy.Position=new(20+i*1.5f,.02f,13.3f);
        }
        var pets=new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!)).ToArray();
        var ids=new[]{"main"}.Concat(pet.GardenEggs.Select(e=>e.Id)).ToArray();
        var socialType=typeof(GardenGame).GetNestedType("SocialSimProbe",BindingFlags.NonPublic)!;
        var social=Activator.CreateInstance(socialType,true)!;
        var sampleSocial=socialType.GetMethod("Sample",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!;
        var physiology=new PhysiologyProbe();
        TamagochiLeisure.ForgetReachability();var harness=new Harness(g);PhysicsServer3D.SetActive(false);
        var trace=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        var activitySeconds=ids.ToDictionary(i=>i,_=>new Dictionary<string,double>());
        var decisions=ids.ToDictionary(i=>i,_=>new List<object>());var lastSel=ids.ToDictionary(i=>i,_=>-1);
        var positions=new List<object>();
        // MORI_TWIN_WINDOW=from-to: a per-frame dump of every body (diagnostics for determinism).
        int windowFrom=-1,windowTo=-2;var window=new List<string>();
        if(OS.GetEnvironment("MORI_TWIN_WINDOW") is {Length:>0} w && w.Split('-') is {Length:2} ww){windowFrom=int.Parse(ww[0]);windowTo=int.Parse(ww[1]);}
        const float dt=1f/30;
        for(int frame=0;frame<seconds*30;frame++)
        {
            pet.GardenSeconds+=dt;
            g.StepMoriPhysiology(dt);
            g._PhysicsProcess(dt);harness.Step(frame,dt);
            var eggs=(GardenEgg[])Get(g,"GardenResidents")!;
            physiology.Sample("main",pet,Get<bool>(g,"sleeping") || Get<bool>(Get(g,"moriIslandNap")!,"IsNapping"),false,Get<bool>(g,"carrying"),dt);
            foreach(var egg in eggs.Where(e=>e.Tamagochi!=null))physiology.Sample(egg.Data.Id,egg.Tamagochi!,egg.SleepingView,false,egg.IsCarried,dt);
            sampleSocial.Invoke(social,new object[]{g});
            var sb=new System.Text.StringBuilder();sb.Append(frame);
            for(int i=0;i<ids.Length;i++)
            {
                var state=pets[i];Vector3 at=i==0 ? friend.Position : eggs.FirstOrDefault(e=>e.Data.Id==ids[i])?.Position ?? Vector3.Inf;
                string a=state.GardenActivity?.SelectedActivity?.ToString() ?? "-";
                activitySeconds[ids[i]][a]=activitySeconds[ids[i]].GetValueOrDefault(a)+dt;
                if(state.GardenActivity is {} co && co.Selections!=lastSel[ids[i]]){lastSel[ids[i]]=co.Selections;decisions[ids[i]].Add(new{f=frame,choice=a,reason=co.LastDecision});}
                sb.Append('|').Append(a).Append(':').Append(at.X.ToString("R",System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(at.Z.ToString("R",System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(state.Energy.ToString("R",System.Globalization.CultureInfo.InvariantCulture))
                  .Append(',').Append(state.Fullness.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                if(frame%30==0)positions.Add(new object[]{frame,ids[i],Math.Round(at.X,3),Math.Round(at.Z,3),a});
            }
            trace.AppendData(System.Text.Encoding.UTF8.GetBytes(sb.ToString()));
            if(frame>=windowFrom && frame<=windowTo)
            {
                var motions=new[]{Get<TamagochiMotion>(g,"tamagochiMotion")}.Concat(eggs.Select(e=>e.Motion)).ToArray();
                var bodies=new CharacterBody3D[]{friend}.Concat(eggs).ToArray();
                for(int i=0;i<bodies.Length;i++)
                    window.Add(string.Join(' ',frame,i,bodies[i].GlobalPosition.ToString("R"),bodies[i].Rotation.Y.ToString("R"),motions[i].GroundSpeed.ToString("R"),
                        motions[i].BlockedTime.ToString("R"),motions[i].Driving,Engine.GetPhysicsFrames()));
            }
            if(frame%30==0){harness.Refresh();harness.BeforeYield();await g.ToSignal(g.GetTree(),SceneTree.SignalName.ProcessFrame);harness.AfterYield();}
        }
        var socialResult=socialType.GetMethod("Result",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.Invoke(social,new object[]{g,dt});
        var result=new
        {
            Seed=seed,Seconds=seconds,TraceSha256=Convert.ToHexString(trace.GetHashAndReset()),
            Physiology=physiology.Result(),Social=socialResult,
            Actors=ids.Select((id,i)=>new{Id=id,pets[i].GardenActivity?.Selections,pets[i].GardenActivity?.Interruptions,pets[i].GardenActivity?.FailedAttempts,
                ActivitySeconds=activitySeconds[id].OrderBy(k=>k.Key).ToDictionary(k=>k.Key,k=>Math.Round(k.Value,2)),
                Final=new{pets[i].Energy,pets[i].Fullness,pets[i].Fun,pets[i].Joy,pets[i].SocialNeed},Decisions=decisions[id]}).ToArray(),
            Reservations=((TamagochiReservations)Get(g,"Reservations")!).Metrics(),
            Positions=positions
        };
        if(window.Count>0)File.WriteAllLines(Path.Combine(directory,$"u8-garden-{seed}-window.txt"),window);
        string file=Path.Combine(directory,$"u8-garden-{seed}.json");
        File.WriteAllText(file,JsonSerializer.Serialize(result));
        GD.Print($"AUTONOMY_TWIN_OK: garden seed {seed}, trace {result.TraceSha256[..16]} -> {file}");
        g.GetTree().Quit();
    }

    // Live loop (no manual stepping): Mori and a resident copy of the same twin, both in a cocoon or
    // both active, run by the real _Process/_PhysicsProcess for a while. Measures in which phase
    // each one's physiology is stepped and how much simulated time it receives.
    private static async System.Threading.Tasks.Task Live(GardenGame g,string directory,string variant)
    {
        GD.Seed(1450);
        bool cocoon=variant=="cocoon";
        var mori=Twin("Mori twin");var resident=Twin("Resident twin");
        if(cocoon){mori.CocoonSeconds=resident.CocoonSeconds=600;}
        mori.GardenEggs.Clear();mori.GardenEggs.Add(new(){Id="twin",Hatched=true,Color="White",X=23,Z=14,Tamagochi=resident});
        Set(g,"pet",mori);Set(g,"petZone",GardenZone.Garden);Set(g,"carrying",false);Set(g,"mainActivity",null);
        Call(g,"SwitchZone",GardenZone.Garden,true);
        var friend=Get<CharacterBody3D>(g,"friend");friend.Position=new(20,0,14);friend.Visible=true;
        Get<CharacterBody3D>(g,"player").Position=new(35,0,25);
        Set(g,"testMode",false);
        long m0=mori.Physiology.Steps,r0=resident.Physiology.Steps;double ms0=mori.Physiology.Seconds,rs0=resident.Physiology.Seconds;
        ulong p0=Engine.GetPhysicsFrames(),f0=Engine.GetProcessFrames();
        live=true;
        var start=Time.GetTicksMsec();
        while(Time.GetTicksMsec()-start<20000)await g.ToSignal(g.GetTree(),SceneTree.SignalName.ProcessFrame);
        live=false;
        var result=new
        {
            Variant=variant,WallSeconds=(Time.GetTicksMsec()-start)/1000.0,
            ProcessFrames=Engine.GetProcessFrames()-f0,PhysicsFrames=Engine.GetPhysicsFrames()-p0,
            Mori=new{Steps=mori.Physiology.Steps-m0,Seconds=Math.Round(mori.Physiology.Seconds-ms0,3),mori.CanAct,mori.Energy,mori.Fullness,mori.Fun},
            Resident=new{Steps=resident.Physiology.Steps-r0,Seconds=Math.Round(resident.Physiology.Seconds-rs0,3),resident.CanAct,resident.Energy,resident.Fullness,resident.Fun}
        };
        string file=Path.Combine(directory,$"twin-live-{variant}.json");
        File.WriteAllText(file,JsonSerializer.Serialize(result));
        GD.Print("AUTONOMY_TWIN_OK: live "+JsonSerializer.Serialize(result));
        g.GetTree().Quit();
    }
}

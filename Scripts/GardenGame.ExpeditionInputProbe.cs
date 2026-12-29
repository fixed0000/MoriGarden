using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    // Position-controlled throws complement player-actions-check, which tests
    // the full keyboard-to-carry path. Motion and recovery use the live team.
    private async Task MeasureExpeditionFlightSurfaces(ExpeditionTeam team)
    {
        team.Discoveries.Enabled=false;
        team.Command("Wait",player.Position);
        var member=team.Members.First(m=>m.Pet.Id=="main");
        var nav=team.Navigation;
        var ground=StraightExpeditionLine(nav,8)!.Value.From;
        var rock=world.GetChildren().OfType<MeadowObstacleSite>()
            .First(site=>site.Data.Kind==MeadowObstacleKind.ClimbableRock).Data.Landings[0];
        var lake=new Vector2(49,-47);
        var edge=nav.Ground.Bounds!.Value.End;
        float outsideX=edge.X+2;
        var cases=new (string Surface,Vector3 Start)[]{
            ("dry ground",ground+Vector3.Up),
            ("rock shelf",rock+Vector3.Left*3.8f+Vector3.Up),
            ("deep water",new(lake.X,nav.Water.LevelAt(lake)+1,lake.Y)),
            ("below expedition edge",new(outsideX,nav.Height(outsideX,0)-4.1f,0))
        };
        var results=new List<object>();
        bool allLandedSafely=true;
        foreach(var test in cases)
        {
            member.AbortFlight();
            member.SetIntent(ExpeditionIntent.Observe,member.Body.Position,30);
            member.Body.Position=test.Start;
            member.Body.ResetPhysicsInterpolation();
            var state=member.Pet.State;
            float joy=state.Joy;
            float relationship=state.RelationshipWith();
            int upsets=member.Impact.Upsets;
            member.Thrown(Vector3.Right*6.2f+Vector3.Up*4.6f);
            int ticks=0;
            var previous=test.Start;
            float largestMotion=0;
            while(member.InFlight && ticks<600)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                largestMotion=Mathf.Max(largestMotion,previous.DistanceTo(member.Body.Position));
                previous=member.Body.Position;
                ticks++;
            }
            bool landed=!member.InFlight,safe=nav.Safe(previous);
            allLandedSafely&=landed && safe;
            results.Add(new { test.Surface,ticks,landed,safe,
                finalPosition=previous.ToString(),largestMotion,joyChange=state.Joy-joy,
                relationshipChange=state.RelationshipWith()-relationship,
                upsets=member.Impact.Upsets-upsets,pose=(member.Art as ImportedTamagochi)?.PoseKind.ToString() });
        }
        string path=Path.Combine(Path.GetDirectoryName(savePath)!,"expedition-flight-surfaces.json");
        File.WriteAllText(path,JsonSerializer.Serialize(results));
        GD.Print("EXPEDITION_FLIGHT_SURFACES: "+path);
        if(!allLandedSafely)throw new System.InvalidOperationException("A controlled throw did not land on safe expedition ground");
    }

    // Measure the actual keyboard dispatch on the expedition scene. This probe
    // owns its isolated player and member positions, but does not step the team.
    private async Task MeasureExpeditionInputs(ExpeditionTeam team)
    {
        var member=team.Members.First(m=>m.Pet.Id=="main");
        if(int.TryParse(OS.GetEnvironment("MORI_EXPEDITION_PROBE_RUN"),out int run))
            member.Pet.State.Run=run;
        team.Discoveries.Enabled=false;
        team.Command("Wait",player.Position);
        var line=StraightExpeditionLine(team.Navigation,18)
            ?? throw new System.InvalidOperationException("Probe needs a safe, straight 18 m approach");
        void Press(Key key)=>_UnhandledKeyInput(new InputEventKey { PhysicalKeycode=key,Pressed=true });
        async Task Frame()=>await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);

        var calls=new List<object>();
        foreach(int distance in new[]{8,15,17})
        {
            member.SetIntent(ExpeditionIntent.Observe,line.From,30);
            member.Body.Position=line.From;
            member.Body.ResetPhysicsInterpolation();
            var at=line.From+line.Direction*distance;
            at.Y=team.Navigation.Height(at.X,at.Z);
            player.Position=at;
            player.ResetPhysicsInterpolation();
            member.Pet.State.Bond=90;
            await Frame();
            var start=member.Body.Position;
            Press(Key.Q);
            bool answered=member.AnsweringCall;
            int ticks=0;
            while(member.AnsweringCall && ticks<60*16){await Frame();ticks++;}
            calls.Add(new { distance,actualDistance=start.DistanceTo(at),answered,ticks,
                remainingDistance=ExpeditionCompanion.Flat(member.Body.Position,player.Position) });
        }

        member.SetIntent(ExpeditionIntent.Observe,line.From,30);
        member.Body.Position=line.From;
        member.Body.ResetPhysicsInterpolation();
        player.Position=line.From+line.Direction;
        player.Position=new(player.Position.X,team.Navigation.Height(player.Position.X,player.Position.Z),player.Position.Z);
        player.ResetPhysicsInterpolation();
        Face(member.Body.Position);
        float bond=member.Pet.State.Bond;
        Press(Key.Q);
        bool callBeforePet=member.AnsweringCall;
        Press(Key.F);
        bool petSession=pettedTamagochi?.Body==member.Body;
        bool callAfterPet=member.AnsweringCall;
        float petBondChange=member.Pet.State.Bond-bond;
        for(int tick=0;tick<240 && pettedTamagochi!=null;tick++)await Frame();
        player.Position=member.Body.Position+line.Direction;
        player.ResetPhysicsInterpolation();
        Face(member.Body.Position);
        member.Pet.State.Fullness=55;
        float fullnessBefore=member.Pet.State.Fullness;
        pet.BagFruit++;
        Press(Key.H);
        bool fruitInHand=heldFruit!=null;
        bool fruitOffered=false;
        int bites=0;
        for(int tick=0;tick<1800 && heldFruit!=null;tick++)
        {
            await Frame();
            fruitOffered|=offeredTamagochi?.Body==member.Body;
            bites=heldFruit?.Bites ?? bites;
            if(bites>0)break;
        }
        float foodGain=member.Pet.State.Fullness-fullnessBefore;
        if(offeredTamagochi!=null)FinishOffer();
        if(heldFruit is {} fruit){fruit.Regrow();heldFruit=null;}
        player.Position=member.Body.Position+line.Direction;
        player.ResetPhysicsInterpolation();
        Face(member.Body.Position);
        Press(Key.E);
        for(int tick=0;tick<60;tick++)await Frame();
        bool held=member.Held;
        string? heldPose=(member.Art as ImportedTamagochi)?.PoseKind.ToString();
        Press(Key.E);
        for(int tick=0;tick<120 && member.Held;tick++)await Frame();
        var setDown=new { held,heldPose,released=!member.Held,remaining=member.Remaining,
            pose=(member.Art as ImportedTamagochi)?.PoseKind.ToString() };

        object Snapshot(ExpeditionCompanion subject)=>new {
            subject.Held,subject.Distressed,impact=subject.Impact.Snapshot(),
            vocal=(subject.Art as ImportedTamagochi)?.VocalDiagnostics,
            rest=subject.Pet.State.RestCycle.Phase.ToString(),subject.Sleeping };
        var resting=team.Members.First(m=>m!=member);
        resting.SetIntent(ExpeditionIntent.Sleep,resting.Body.Position,30);
        for(int tick=0;tick<180;tick++)await Frame();
        player.Position=member.Body.Position+line.Direction;
        player.ResetPhysicsInterpolation();
        Face(member.Body.Position);
        Press(Key.E);
        for(int tick=0;tick<60;tick++)await Frame();
        var heldBefore=Snapshot(member);
        var restingBefore=Snapshot(resting);
        travel.ExpeditionArea=WorldCatalog.Greenhouse;
        SwitchZone(GardenZone.Expedition);
        await Frame();
        var next=expeditionTeam!;
        var moved=next.Members.Single(m=>m.Pet.Id==member.Pet.Id);
        var other=next.Members.Single(m=>m.Pet.Id==resting.Pet.Id);
        var travelResult=new { heldBefore,heldAfter=Snapshot(moved),restingBefore,restingAfter=Snapshot(other),
            sameHeldState=ReferenceEquals(member.Pet.State,moved.Pet.State),
            sameRestingState=ReferenceEquals(resting.Pet.State,other.Pet.State) };
        var result=new { run=member.Pet.State.Run,calls,care=new { petSession,petBondChange,callBeforePet,callAfterPet,fruitInHand,
            fruitOffered,bites,foodGain },setDown,travel=travelResult };
        string path=Path.Combine(Path.GetDirectoryName(savePath)!,"expedition-inputs.json");
        File.WriteAllText(path,JsonSerializer.Serialize(result));
        GD.Print("EXPEDITION_INPUTS: "+path);
    }
}

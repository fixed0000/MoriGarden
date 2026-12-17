using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    // Measure the actual keyboard dispatch on the expedition scene. This probe
    // owns its isolated player and member positions, but does not step the team.
    private async Task MeasureExpeditionInputs(ExpeditionTeam team)
    {
        var member=team.Members.First(m=>m.Pet.Id=="main");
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
        Press(Key.F);
        bool petSession=pettedChao?.Body==member.Body;
        pet.BagFruit++;
        Press(Key.H);
        bool fruitInHand=heldFruit!=null;
        for(int tick=0;tick<30;tick++)await Frame();
        bool fruitOffered=offeredChao?.Body==member.Body;
        if(offeredChao!=null)FinishOffer();
        if(heldFruit is {} fruit){fruit.Regrow();heldFruit=null;}
        player.Position=member.Body.Position+line.Direction;
        player.ResetPhysicsInterpolation();
        Face(member.Body.Position);
        Press(Key.E);
        for(int tick=0;tick<60;tick++)await Frame();
        bool held=member.Held;
        string? heldPose=(member.Art as ImportedChao)?.PoseKind.ToString();
        Press(Key.E);
        for(int tick=0;tick<120 && member.Held;tick++)await Frame();
        var setDown=new { held,heldPose,released=!member.Held,remaining=member.Remaining,
            pose=(member.Art as ImportedChao)?.PoseKind.ToString() };

        object Snapshot(ExpeditionCompanion subject)=>new {
            subject.Held,subject.Distressed,impact=subject.Impact.Snapshot(),
            vocal=(subject.Art as ImportedChao)?.VocalDiagnostics,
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
        var result=new { calls,care=new { petSession,bondChange=member.Pet.State.Bond-bond,fruitInHand,
            fruitOffered },setDown,travel=travelResult };
        string path=Path.Combine(Path.GetDirectoryName(savePath)!,"expedition-inputs.json");
        File.WriteAllText(path,JsonSerializer.Serialize(result));
        GD.Print("EXPEDITION_INPUTS: "+path);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// U.6 FIX cases of --physiology-check: the shared impact contract (rock bump, throw, hard landing) with
// the same result for Mori, a resident and a companion; the adapters' held flags as views of the carry
// contract in every frame (also inside --carry-check); expedition sleep from the TamagochiNeeds Fatigue
// scale; critical hunger keeping a companion with the player. A synthetic profile only.
public partial class GardenGame
{
    private int heldAuditFrames, heldAuditMismatches;
    private string heldAuditFirst="";

    // Every audited frame: each adapter's held flag equals its Tamagochi's TamagochiCarryState.Held.
    internal void AuditHeldFlags(string where)
    {
        heldAuditFrames++;
        void Same(bool flag,bool contract,string who)
        {
            if(flag==contract)return;
            heldAuditMismatches++;
            if(heldAuditFirst.Length==0)heldAuditFirst=$"{where}: {who} flag {flag}, Carry.Held {contract}";
        }
        if(saveLoaded)Same(carrying,pet.Carry.Held,"Mori");
        foreach(var egg in GardenResidents)
            if(IsInstanceValid(egg) && egg.Data.Hatched && egg.Tamagochi is {} state)Same(egg.IsCarried,state.Carry.Held,egg.Data.Id);
        if(expeditionTeam!=null)
            foreach(var member in expeditionTeam.Members)Same(member.Held,member.Pet.State.Carry.Held,member.Pet.Id);
    }
    internal string HeldAuditSummary=>$"{heldAuditFrames} frames, {heldAuditMismatches} mismatches"+(heldAuditFirst.Length>0 ? " (first: "+heldAuditFirst+")" : "");

    private readonly record struct ImpactResult(float Joy,int Upsets,string Source,float Shown);

    private async Task CheckPhysiologyFixGarden(Action<bool,string> Check,List<string> notes,GardenEgg resident,Func<int,Task> Frames,Dictionary<string,ImpactResult> impacts)
    {
        const float dt=1f/60;
        var residentState=resident.Tamagochi!;
        // ---- A flight into a rock: the waterfall's solid wall (the smoke test's spot).
        {
            pet.Joy=50;upsetTime=0;sleeping=false;moriRest.Cancel();tamagochiMotion.Reset();tossedMori=false;
            friend.Position=new(-13.6f,2,-14.5f);friend.ResetPhysicsInterpolation();throwVelocity=Vector3.Forward*8;
            moriImpact.BeginFlight();moriInFlight=true;int before=moriImpact.Upsets;
            for(int i=0;i<180 && moriInFlight;i++)MoveFriend(dt);
            impacts["Mori rock"]=new(pet.Joy-50,moriImpact.Upsets-before,moriImpact.LastSource,moriImpact.ShowSeconds);

            residentState.Joy=50;resident.ClearUpset();
            resident.Position=new(-13.6f,2,-14.5f);resident.ResetPhysicsInterpolation();
            before=resident.Impact.Upsets;resident.Release(Vector3.Forward*8,false);
            for(int i=0;i<180 && resident.InFlight;i++)resident.Advance(dt);
            impacts["Resident rock"]=new(residentState.Joy-50,resident.Impact.Upsets-before,resident.Impact.LastSource,resident.Impact.ShowSeconds);
            var m=impacts["Mori rock"];var r=impacts["Resident rock"];
            Check(m.Upsets==1 && r.Upsets==1 && Math.Abs(m.Joy+8)<.05f && Math.Abs(r.Joy+8)<.05f && m.Source=="rock bump" && r.Source=="rock bump",
                $"a flight into the rock wall: one RockBump each for Mori and a resident (Joy {m.Joy:0.00} / {r.Joy:0.00}, upsets {m.Upsets}/{r.Upsets})");
            Check(m.Shown>9 && r.Shown>9 && Math.Abs(m.Shown-r.Shown)<1.5f,$"the same display from the contract (Mori {m.Shown:0.0} s, resident {r.Shown:0.0} s of 12)");
        }

        // ---- Thrown from the arms: the same Thrown reaction; held flags follow the contract.
        {
            for(int i=0;i<240 && moriInFlight;i++)MoveFriend(dt);
            moriInFlight=tossedMori=false;tamagochiMotion.Reset();friend.Position=new(12,0,9);friend.ResetPhysicsInterpolation();
            await Frames(120);pet.Joy=50;
            StandBesideForPickup(friend,friend.Position);Interact();
            Check(carrying && pet.Carry.Held,$"Mori picked up: carrying is the contract's Held (carrying {carrying}, distress {moriDistress.Busy}, sleeping {sleeping}, flight {moriInFlight})");
            await Frames(20);ReleaseMori(true);
            Check(!carrying && !pet.Carry.Held && Math.Abs(pet.Joy-46)<.05f,$"Mori thrown: released, Thrown upset (Joy {pet.Joy:0.00})");
            for(int i=0;i<240 && moriInFlight;i++)MoveFriend(dt);

            residentState.Joy=50;resident.Position=new(18,0,16);resident.ResetPhysicsInterpolation();
            resident.Hold(resident.Position+Vector3.Up*.6f,false,dt);
            Check(resident.IsCarried && residentState.Carry.Held,"resident picked up: IsCarried is the contract's Held");
            for(int i=0;i<20;i++)resident.Hold(resident.Position,false,dt);
            resident.Release(Vector3.Forward*4+Vector3.Up*3,true);
            Check(!resident.IsCarried && !residentState.Carry.Held && Math.Abs(residentState.Joy-46)<.05f,$"resident thrown: released, Thrown upset (Joy {residentState.Joy:0.00})");
            await Frames(240);
        }

        // ---- A hard landing from a tall fall (the smoke test's spot).
        {
            pet.Joy=50;moriInFlight=false;sleeping=false;tamagochiMotion.Reset();upsetTime=0;
            friend.Position=new(8,2.5f,0);friend.ResetPhysicsInterpolation();int before=moriImpact.Upsets;
            for(int i=0;i<240 && moriImpact.Upsets==before;i++)MoveFriend(dt);
            impacts["Mori landing"]=new(pet.Joy-50,moriImpact.Upsets-before,moriImpact.LastSource,moriImpact.ShowSeconds);

            residentState.Joy=50;resident.ClearUpset();
            resident.Position=new(8,2.5f,0);resident.ResetPhysicsInterpolation();before=resident.Impact.Upsets;
            for(int i=0;i<240 && resident.Impact.Upsets==before;i++)resident.Advance(dt);
            impacts["Resident landing"]=new(residentState.Joy-50,resident.Impact.Upsets-before,resident.Impact.LastSource,resident.Impact.ShowSeconds);
            var m=impacts["Mori landing"];var r=impacts["Resident landing"];
            Check(m.Upsets==1 && r.Upsets==1 && m.Source=="hard landing" && r.Source=="hard landing" && Math.Abs(m.Joy-r.Joy)<.05f && Math.Abs(m.Joy+5)<.1f,
                $"hard landing from 2.5 m: one HardLanding each (Joy {m.Joy:0.00} / {r.Joy:0.00})");
            Check(Math.Abs(m.Shown-r.Shown)<.2f && m.Shown>8.5f,$"hard landing display 9 s from the contract (Mori {m.Shown:0.00}, resident {r.Shown:0.00})");
        }

        // ---- Rebind from the editor while held: the flag stays the contract's view.
        {
            resident.Hold(resident.Position+Vector3.Up*.6f,false,dt);
            var old=resident.Tamagochi!;var copy=SaveStore.Snapshot(old);copy.KeepCurrentRuntimeFrom(old);
            resident.Data.Tamagochi=copy;RebindGardenExecutors(resident.Data.Id,copy);
            Check(resident.IsCarried && copy.Carry.HeldBy(ImportedTamagochi.PlayerCarry) && copy.Carry.Pickups==old.Carry.Pickups,"rebind while held: the new state is held, the flag follows it, no second pickup");
            for(int i=0;i<10;i++)resident.Hold(resident.Position,false,dt);
            resident.Release(Vector3.Zero,false);
            Check(!resident.IsCarried && !copy.Carry.Held,"set down after the rebind");
            await Frames(60);
        }

        // ---- The carrier's hold disappears (the adapter node is gone): the contract ends the carry.
        {
            var temp=GardenResidents.Single(e=>e.Data.Id=="phys-temp");var state=temp.Tamagochi!;
            temp.Hold(temp.Position+Vector3.Up*.6f,false,dt);
            Check(state.Carry.Held && temp.IsCarried,"temporary resident held");
            temp.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(!state.Carry.Held,"its adapter node is gone: Carry.Held is false at once (read-only)");
            GardenPhysiology.BeginStep();state.Physiology.Step(GardenPhysiology,dt);
            Check(state.Carry.Phase==TamagochiCarryPhase.None && state.Carry.LastSetDown=="attachment ended","the next physiological step releases the carry ('attachment ended')");
            await Frames(10);
        }
        notes.Add("held-flag audit (garden): "+HeldAuditSummary);
    }

    private async Task CheckPhysiologyFixExpedition(Action<bool,string> Check,List<string> notes,ExpeditionTeam team,ExpeditionCompanion member,Func<int,Task> Frames,Dictionary<string,ImpactResult> impacts)
    {
        const float dt=1f/60;
        var s=member.Pet.State;
        // ---- A companion's fall lands through the same contract.
        {
            var nav=team.Navigation;Vector3? spot=null;
            for(float x=-20;x<40 && spot==null;x+=1)for(float z=-20;z<40 && spot==null;z+=1)
            {var p=new Vector3(x,nav.Height(x,z),z);if(nav.Safe(p) && !WindfallMeadow.Water.Contains(p))spot=p;}
            if(spot is {} ground)
            {
                s.Joy=50;member.SetIntent(ExpeditionIntent.Observe,ground,8);member.Body.Position=ground+Vector3.Up*2.6f;member.Body.ResetPhysicsInterpolation();
                int before=member.Impact.Upsets;
                for(int i=0;i<240 && member.Impact.Upsets==before;i++){team.Physiology.BeginStep();member.Step(dt,nav,camera,player.Position);}
                impacts["Companion landing"]=new(s.Joy-50,member.Impact.Upsets-before,member.Impact.LastSource,member.Impact.ShowSeconds);
                var c=impacts["Companion landing"];var m=impacts["Mori landing"];
                Check(c.Upsets==1 && c.Source=="hard landing" && Math.Abs(c.Joy-m.Joy)<.05f && Math.Abs(c.Shown-m.Shown)<.2f,
                    $"a companion's fall from 2.6 m: one HardLanding through the same contract (Joy {c.Joy:0.00}, Mori {m.Joy:0.00})");
            }
            else Check(false,"found safe dry ground in Windfall Meadow for the fall");
        }
        // ---- Sleep readiness from the shared Fatigue scale, with hysteresis.
        {
            s.Energy=41;var notTired=TamagochiRestPolicy.SleepReadiness(s,TamagochiRestContext.Expedition);
            s.Energy=39;var tired=TamagochiRestPolicy.SleepReadiness(s,TamagochiRestContext.Expedition);
            s.Energy=43;var still=TamagochiRestPolicy.SleepReadiness(s,TamagochiRestContext.Expedition);
            ExpeditionDecisions.Choose(s,true,new Random(5),true,true,false,out var snapshot);
            var sleepRow=snapshot.Options.Single(o=>o.Option.ActionId=="Sleep");
            Check(!notTired.Allowed && tired.Reason=="Tired: Fatigue > 60" && still.Allowed && sleepRow.Option.Feasibility!=TamagochiFeasibility.Unavailable,
                $"companion sleep from TamagochiNeeds Fatigue: 59 no, 61 yes, 57 after 61 still yes ({notTired.Reason} | {tired.Reason} | {still.Reason})");
            s.Energy=47;Check(!TamagochiRestPolicy.SleepReadiness(s,TamagochiRestContext.Expedition).Allowed,"below the 5-point band (Fatigue 53) not ready");
            s.Energy=60;
        }
        // ---- Critical hunger: the companion keeps to the player.
        {
            float fullness=s.Fullness;s.Fullness=10;s.Energy=80;
            var intent=ExpeditionDecisions.Choose(s,true,new Random(5),true,true,false,out var snapshot);
            Check(intent==ExpeditionIntent.Follow && snapshot.Decision.Reason.StartsWith("Critical hunger"),$"critical hunger on an expedition: Follow ({intent}, {snapshot.Decision.Reason})");
            s.Fullness=fullness;
        }
        // ---- Held flag after an editor rebind and across the carry.
        {
            team.Hold(member);await Frames(5);
            var old=member.Pet.State;var copy=SaveStore.Snapshot(old);copy.KeepCurrentRuntimeFrom(old);
            pet.GardenEggs.Single(e=>e.Id==member.Pet.Id).Tamagochi=copy;team.RefreshStates(pet);
            Check(member.Held && copy.Carry.Held,"companion rebind while held: Held is the new state's contract");
            await Frames(5);member.EndHeld(member.Body.Position);
            Check(!member.Held && !copy.Carry.Held,"companion set down: both false");
            await Frames(10);
        }
        notes.Add("held-flag audit (all roles): "+HeldAuditSummary);
    }
}

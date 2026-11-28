using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;
public partial class GardenGame
{
    private static Vector3 MachineRest => ZoneArt.ChaoMachine+Vector3.Up*.22f;

    private void UpdateMachineLoad(float dt)
    {
        if (zone!=GardenZone.Garden) return;
        var hatch=world.GetNodeOrNull<Node3D>("MachineHatch");
        if (hatch==null) return;
        if (machineLoad<=0 && !machineOpen && !machineOpening && !pickingItem &&
            (carrying && pet.CanAct && pickupTime>=PickupDuration || heldEgg?.Chao!=null) &&
            player.Position.Y>=.09f && player.Position.Y<.27f &&
            FlatDistance(player.Position,ZoneArt.MachineStep)<.53f)
        {
            machineLoad=.90f;
            machineThrowStarted=false;
            Face(ZoneArt.ChaoMachine);
        }
        if (machineLoad<=0)
        {
            hatch.Rotation=new(Mathf.MoveToward(hatch.Rotation.X,machineOpen || machineOpening ? 1.68f : 0,dt*6),0,0);
            if (machineOpening && Mathf.IsEqualApprox(hatch.Rotation.X,1.68f))
            {
                machineOpening=false;
                machineOpen=true;
                machinePanel.Show();
                machineChime.Play();
            }
            return;
        }
        Face(ZoneArt.ChaoMachine);
        machineLoad=Math.Max(0,machineLoad-dt);
        hatch.Rotation=new(Mathf.MoveToward(hatch.Rotation.X,1.68f,dt*5),0,0);
        if (machineLoad>.52f) return;
        if (!machineThrowStarted)
        {
            machineThrowStarted=true;
            machineTossStart=heldEgg?.Position ?? friend.Position;
        }
        float t=1-machineLoad/.52f;
        Vector3 at=machineTossStart.Lerp(MachineRest,t)+Vector3.Up*(Mathf.Sin(t*Mathf.Pi)*.34f);
        if (heldEgg!=null) heldEgg.Position=at;
        else friend.Position=at;
        if (machineLoad>0) return;
        if (heldEgg?.Chao is PetState resident)
        {
            var actor=heldEgg;
            heldEgg=null;
            actor.Park(MachineRest);
            OpenMachine(resident,actor);
        }
        else if (carrying && pet.CanAct)
        {
            carrying=false;
            friend.Position=MachineRest;
            OpenMachine(pet,null);
        }
    }

    private bool CanOpenEmptyMachine() => zone==GardenZone.Garden && !carrying &&
        heldEgg==null && heldFruit==null && heldAnimal==null && heldToy==null &&
        FlatDistance(player.Position,ZoneArt.MachineStep)<1.45f;

    private void OpenMachine(PetState? chao,GardenEgg? resident)
    {
        machinePet=chao; machineResident=resident; machineOpening=true;
        machineTitle.Text=$"CHAO MACHINE · {chao?.Name ?? "No Chao"}";
        renameInput.Text=chao?.Name ?? "";
        renameButton.Disabled=renameApply.Disabled=chao==null;
        renameInput.Hide(); renameApply.Hide();
    }

    private void RenameChao(string requested)
    {
        if (machinePet==null) return;
        string name=requested.Trim();
        if (name.Length==0) return;
        machinePet.Name=name.Length>18 ? name[..18] : name;
        Save();
        Notify($"Name saved: {machinePet.Name}");
        CloseMachine();
    }

    private void CloseMachine()
    {
        machineOpen=machineOpening=false;
        if (machineResident!=null) machineResident.Park(ZoneArt.ChaoMachine+Vector3.Back*2.50f);
        else if (machinePet==pet) { friend.Position=ZoneArt.ChaoMachine+Vector3.Back*2.50f; wanderTime=0; }
        machineResident=null; machinePet=null;
        machinePanel.Hide();
        Save();
    }
}

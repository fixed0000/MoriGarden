using System;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private void RestoreEggShells()
    {
        foreach(var shell in pet.GardenEggShells.Where(s=>new[]{s.Half(false),s.Half(true)}.Any(h=>h.OwnerId!=null || h.Area==travel.AreaId(zone))))
            if(world.GetNodeOrNull("Eggshell_"+shell.Id)==null)
            {
                var node=GardenEggShell.Restore(world,shell);
                foreach(var half in node.GetChildren().OfType<EggShellBody>())half.SetArea(travel.AreaId(zone));
            }
    }
    internal void LeaveEggShells(CharacterBody3D actor,string color,bool large)
    {
        var bottom=actor.Position;
        var floor=TamagochiGroundNavigation.CheckPoint(actor,bottom,NavigationContext.Open,bottom.Y,checkBody:false,drop:32);
        if(floor.Ok)bottom=floor.Floor;
        var direction=actor.Basis.X;direction.Y=0;direction=direction.Normalized();
        var top=bottom+direction*(large ? .55f : .45f);
        foreach(float angle in new[]{0f,Mathf.Pi/2,Mathf.Pi,-Mathf.Pi/2})
        {
            var point=bottom+direction.Rotated(Vector3.Up,angle)*(large ? .55f : .45f);
            var probe=TamagochiGroundNavigation.CheckPoint(actor,point,NavigationContext.Open,bottom.Y,checkBody:true,drop:3);
            if(probe.Ok){top=probe.Floor;break;}
        }
        var record=new GardenEggShellState{Id=Guid.NewGuid().ToString("N"),Area=travel.AreaId(zone),Color=color,Large=large,
            Bottom=GardenEggShell.ToPoint(bottom),Top=GardenEggShell.ToPoint(top),Yaw=actor.Rotation.Y+.35f};
        pet.GardenEggShells.Add(record);GardenEggShell.Restore(world,record,true);
    }
    private void AdvanceMoriLife(float dt)
    {
        if(pet.IsEgg && (MainLayer.Held || MainLayer.InFlight))return; // U.8.5в: as a resident egg (in the hands or in flight)
        bool wasEgg=pet.IsEgg,wasCocoon=pet.InCocoon;string previousForm=pet.Form;
        if(!pet.AdvanceLife(dt))
        {
            if(pet.CanAct && pet.Grown)ImportedTamagochi.ApplyDevelopment(friendArt,pet);
            return;
        }
        if(wasEgg && !pet.IsEgg)LeaveEggShells(friend,MainTamagochiColor,true);
        if(!wasEgg && !wasCocoon && pet.CanAct && pet.Grown && previousForm==pet.Form)
        {ImportedTamagochi.ApplyDevelopment(friendArt,pet);Notify($"{pet.Name} reached second evolution.",8);Save();return;}
        OnLifeChanged();if(!pet.InCocoon)ShowLifeMoment(pet,friend,wasEgg);
    }
    private bool HatchMori()
    {
        if(!pet.Hatch())return false;
        LeaveEggShells(friend,MainTamagochiColor,true);OnLifeChanged();ShowLifeMoment(pet,friend,true);return true;
    }
}

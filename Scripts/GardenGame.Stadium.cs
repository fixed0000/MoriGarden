using Godot;

namespace Mori;

public partial class GardenGame
{
    private StadiumSession? stadium;
    private bool racing=>stadium?.InCompetition==true;
    private bool StadiumBlocking=>stadium?.Blocking==true;
    private void ConfigureStadium()
    {
        if(zone!=GardenZone.Stadium)return;
        stadium=new(this,world,()=>pet,Save,text=>Notify(text,7),visible=>{friend.Visible=visible && petZone==zone && !MoriAtSchool;ShowHall(visible);}){ViewBuilt=ApplyRenderDistance};stadium.Started=()=>ShowCourse(stadium);ShowHall(true);
    }
    // During a competition the hall is not drawn; afterwards it shows what has been won.
    private void ShowHall(bool visible){if(world.GetNodeOrNull<StadiumHall>("StadiumHall") is {} hall){hall.Visible=visible;if(visible)hall.Show(pet);}}
    private void StartRace(){if(zone==GardenZone.Stadium){EmptyHandsOfTamagochi();stadium?.Open();}}
    private bool CanCheer()=>stadium?.CanCheer==true;
    private void Cheer()=>stadium?.Cheer();
    private void UpdateRace(float dt){if(!cinema.Active)stadium?.Step(dt,camera);}
    private void FinishRace(int reward,bool cancelled=false)=>stadium?.Leave();
}

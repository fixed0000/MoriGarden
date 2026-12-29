using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The rest on the way. Everybody gathers, the picture goes dark for a moment, and the camp stands: a fixed view, the
// hero on a stone by the fire, the Pets free to do what they like. Afterwards the walk goes on from the same step.
public partial class GardenGame
{
    private CampLife? camp;
    private CampStage? campStage;
    private CampUi campUi=null!;
    private Vector3 campFrom;
    private float campYaw,campTurn=-1,campPose;
    private Action? campSwap;
    private (ExpeditionCompanion Pet,Key Wish)? campCall;
    private string campHeard="";
    private const float CampFade=.5f;
    internal bool Camping=>camp!=null;
    private bool CampBusy=>camp!=null || campTurn>=0;

    private void BuildCampUi()
    {
        AddChild(campUi=new CampUi { Name="CampUi" });
        campUi.Pick=i=>campUi.Choose(i);campUi.Feed=()=>CampKey(Key.H);campUi.Stroke=()=>CampKey(Key.F);campUi.Journal=()=>CampKey(Key.N);campUi.Wood=()=>CampKey(Key.E);campUi.Leave=()=>CampKey(Key.R);
    }
    private string WalkArea=>travel.AreaId(zone);
    private CampSite? NearbyCamp()=>!OnWalk || CampBusy || GatheringTeam || !HandsAvailable || expeditionTeam is not {Members.Count:>0} || SiteMission!=null && !CampSites.In(WalkArea).Any() ? null :
        CampSites.In(WalkArea).FirstOrDefault(s=>FlatDistance(player.Position,new(s.X,0,s.Z))<2.8f);
    private void MakeCamp(CampSite site)
    {
        if(PhotoActive || HidePlaying || ShowingScene)return;
        GatherTeam(site.Title,()=>CampTurn(()=>OpenCamp(site,player.Position,player.Rotation.Y)));
    }
    private void CampTurn(Action swap){if(campTurn>=0)return;campTurn=0;campSwap=swap;}

    private bool OpenCamp(CampSite site,Vector3 from,float yaw,float seconds=0)
    {
        if(CampRefused(site) || expeditionTeam?.Discoveries.Fires.FirstOrDefault(f=>f.Interest.Definition.Id==site.Id) is not {} fire){Notify("No camp can be made here now.",3);return false;}
        var team=expeditionTeam;campFrom=from;campYaw=yaw;campCall=null;campHeard=toast.Text;
        fire.Light();campStage=CampStage.Build(world,site,fire.GlobalPosition,team.Navigation);camp=new CampLife(site,fire,team,campStage.Seat) { Seconds=seconds,Arrived=CampArrived };
        foreach(var m in team.Members)
            if(campStage.InTheWay(m.Body.Position)){m.Body.Position=team.Navigation.Nearest(camp.At(.2f+.8f*team.Members.IndexOf(m),2.3f));m.Body.ResetPhysicsInterpolation();}
        team.EnterCamp(camp);campStage.Film(camera);campPose=0;verticalSpeed=0;player.Velocity=Vector3.Zero;
        SeatHero();playerArt.Rotation=Vector3.Zero;avatarWalk?.ClearSupport();player.ResetPhysicsInterpolation();CampHeroPose(1/60f);
        campUi.Open(site.Title,team);campUi.Say("Everybody rests as they like.",4);
        foreach(var m in team.Members)m.Pet.State.History.Record(TamagochiMemoryKind.SharedRest,"camp-rest",team.Navigation.Area,"Rested in the "+site.Title.ToLowerInvariant()+" with "+GameCharacters.Named(GameContext.ActiveCharacter)+".",.7f,.7f);
        UpdateUi();Save();return true;
    }
    private bool CampRefused(CampSite site)=>camp!=null || expeditionTeam==null || expeditionTeam.Ended || expeditionTeam.Members.Count==0 || WalkArea!=site.Area || heldCompanion!=null || heldFruit!=null || transition>=0;
    private void SeatHero(){player.Position=camp!.Seat;player.Rotation=new(0,Mathf.Atan2(camp.Front.X,camp.Front.Z),0);}
    // The walk goes on from where it stopped.
    private void CloseCamp()
    {
        if(camp==null)return;
        EndPetSession();PutCampFruitAway();FinishOffer();offerTime=thinkTime=eatTime=0;offerLean=petLean=0;
        expeditionTeam?.LeaveCamp(campFrom);camp=null;campCall=null;campStage?.QueueFree();campStage=null;campUi.Close();
        player.Position=campFrom;player.Rotation=new(0,campYaw,0);playerArt.Position=playerArt.Rotation=Vector3.Zero;avatarWalk?.ClearSupport();player.ResetPhysicsInterpolation();
        camera.MakeCurrent();cameraRig.Follow(player.Position,0,true);
        messageTime=0;UpdateUi();
    }
    private void LeaveCamp()=>CampTurn(()=>{CloseCamp();Save();Notify("On the way again.",3);});

    private void AdvanceCamp(float dt)
    {
        if(campTurn>=0)
        {
            float was=campTurn;campTurn+=dt;campUi.Shade=1-Mathf.Abs(campTurn-CampFade)/CampFade*1.15f+.12f;
            if(was<CampFade && campTurn>=CampFade){var swap=campSwap;campSwap=null;swap?.Invoke();}
            if(campTurn>=2*CampFade+.1f){campTurn=-1;campUi.Shade=0;}
        }
        if(camp is not {} here || expeditionTeam is not {} team)return;
        if(team.Ended || campStage==null || !IsInstanceValid(campStage)){CloseCamp();return;}
        // What the garden would say in its corner is said here at the bottom.
        if(messageTime>0 && toast.Text!=campHeard){campHeard=toast.Text;campUi.Say(campHeard,messageTime);}else if(messageTime<=0)campHeard="";
        if(campCall is {} call && (here.Of(call.Pet)?.What!=CampActivity.Called)){campCall=null;Notify(call.Pet.Pet.State.Name+" has something else in mind.",3);}
        campUi.Refresh(team,here,!JournalOpen && !paused,pet.BagFruit,heldFruit is {Bites:0} && offerTime<=0 && eatTime<=0,dt);
        gardenHudRoot.Visible=false;
    }
    private ExpeditionCompanion? CampChoice=>expeditionTeam is {} team && campUi.Picked<team.Members.Count ? team.Members[campUi.Picked] : null;
    // True: the key belongs to the camp (all of them do, but the menu).
    private bool CampKey(Key code)
    {
        if(!CampBusy)return false;
        if(camp is not {} here || campTurn>=0 || paused)return true;
        if(code is >=Key.Key1 and <=Key.Key3){campUi.Choose((int)(code-Key.Key1));return true;}
        switch(code)
        {
            case Key.R:LeaveCamp();break;
            case Key.N:OpenJournal();break;
            case Key.E:here.Fire.Light();campPose=1.2f;Notify("You added some wood.",3);break;
            case Key.H or Key.V:
                if(heldFruit!=null){if(offerTime<=0 && eatTime<=0)PutCampFruitAway();break;}
                if((code==Key.V ? pet.BagHeartFruit : pet.BagFruit)<=0){Notify("There is no fruit in the bag.",3);break;}
                CallInCamp(code);break;
            case Key.F:
                if(pettedTamagochi==null)CallInCamp(code);break;
        }
        return true;
    }
    private void CallInCamp(Key wish)
    {
        if(CampChoice is not {} who || offerTime>0 || eatTime>0 || thinkTime>0 || pettedTamagochi!=null)return;
        string name=who.Pet.State.Name;
        if(camp!.Come(who,wish!=Key.F) is {} why){Notify(why,3);return;}
        campCall=(who,wish);Notify(name+" comes to you.",3);
    }
    private void CampArrived(ExpeditionCompanion who)
    {
        if(campCall is not {} call || call.Pet!=who)return;
        campCall=null;
        if(call.Wish==Key.F){if(who.Layer.CanPet)PetFriend(who.Layer);return;}
        bool heart=call.Wish==Key.V;if((heart ? pet.BagHeartFruit : pet.BagFruit)<=0 || heldFruit!=null)return;
        var fruit=new FruitTree { IsFeeder=true,SingleUse=true,IsHeartFruit=heart,Position=player.Position };world.AddChild(fruit);heldFruit=fruit;fruit.Hold(HandPosition());
        if(heart)pet.BagHeartFruit--;else pet.BagFruit--;
    }
    private void PutCampFruitAway()
    {
        if(heldFruit is not {SingleUse:true} fruit)return;
        if(fruit.Bites==0 && fruit.Berry==null)pet.AddFruit(fruit.Kind,1);
        heldFruit=null;fruit.QueueFree();
    }
    // The seated hero: warms the hands, looks round at the Pets, strokes the one in front.
    private void CampHeroPose(float dt)
    {
        if(camp is not {} here)return;
        SeatHero();campPose=Mathf.Max(0,campPose-dt);
        if(pettedTamagochi==null)pettingTime=Mathf.Max(0,pettingTime-dt);
        petLean=Mathf.MoveToward(petLean,pettingTime>0 && pettedTamagochi!=null ? 1 : 0,dt*3.4f);if(offerTime<=0)offerLean=Mathf.MoveToward(offerLean,0,dt*2.8f);
        if(avatarWalk is not {} body)return;
        float drop=body.SitDrop(CampStage.SeatHeight),clock=here.Seconds,warm=Mathf.SmoothStep(-.2f,.5f,Mathf.Sin(clock*.23f))*(1-petLean)*(1-offerLean),wood=Mathf.Sin(Mathf.Clamp(campPose/1.2f,0,1)*Mathf.Pi);
        playerArt.Position=Vector3.Down*drop;playerArt.Rotation=Vector3.Zero;bool full=heldFruit!=null;
        body.Step(dt,0,true,false,0,busy:true);
        body.UpperBody(.10f+.12f*warm+.42f*petLean+.36f*offerLean+.25f*wood+.018f*Mathf.Sin(clock*1.5f),.02f*Mathf.Sin(clock*.4f));body.Sit(drop,clock);
        body.Arms(full && offerTime<=0 && eatTime<=0,0,0);
        var across=Vector3.Right.Rotated(Vector3.Up,player.Rotation.Y);
        if(!full || eatTime>0)
        {
            // Hands on the knees; now and then held out to the fire.
            foreach(bool right in new[]{false,true})
            {
                if(right && petLean>.02f)continue;
                var knee=body.KneePosition(right)+Vector3.Up*.075f-here.Front*.05f;float side=(knee-player.Position).Dot(across);
                var fire=player.Position+Vector3.Up*(.60f+.02f*Mathf.Sin(clock*2.1f+(right ? 1 : 0)))+here.Front*.44f+across*Mathf.Sign(side)*.10f;
                body.ReachWithHands(knee.Lerp(fire,Mathf.Max(warm,wood)),across,1,0,right ? 1 : -1);
            }
        }
        ExpeditionCompanion? near=expeditionTeam?.Members.OrderBy(m=>FlatDistance(m.Body.Position,player.Position)).FirstOrDefault();
        if(petLean>0 && pettedTamagochi is {} stroked)body.ReachWithHands(stroked.Body.Position+Vector3.Up*.43f*stroked.Art.Scale.Y+across*(.03f+.04f*Mathf.Sin(time*9)),across,petLean,0,1);
        Vector3? attention=pettedTamagochi is {} p ? p.Body.GlobalPosition+Vector3.Up*.3f : offeredTamagochi is {} r ? r.Body.GlobalPosition+Vector3.Up*.3f : near!=null && Mathf.PosMod(clock,11)<5 ? near.Body.GlobalPosition+Vector3.Up*.3f : here.Fire.GlobalPosition+Vector3.Up*.4f;
        body.UpdateEyes(dt,attention);if(offerTime<=0)SwayScarf(dt);
    }

    // ---- The journey in the save ----
    private void CaptureJourney()
    {
        if(zone is not (GardenZone.Expedition or GardenZone.CoastalCove) || player==null){pet.Expedition.Party=null;return;}
        var at=Camping ? campFrom : player.Position;
        pet.Expedition.Party=new()
        {
            Area=WalkArea,Waiting=expeditionTeam?.Waiting==true,X=at.X,Y=at.Y,Z=at.Z,Yaw=Camping ? campYaw : player.Rotation.Y,Camp=camp?.Site.Id,CampSeconds=camp?.Seconds ?? 0,
            Members=expeditionTeam?.Members.Select(m=>{var p=m.Held ? at : m.Body.Position;return new PartyMember { Id=m.Pet.Id,X=p.X,Y=p.Y,Z=p.Z };}).ToList() ?? new()
        };
    }
    // Everybody back in place after the world is built: positions, the order, and the camp they rested in.
    private void RestoreParty(PartyRecord? party)
    {
        if(party==null || party.Area!=WalkArea || expeditionTeam is not {} team)return;
        team.PlaceMembers(party.Members);team.Restore(party.Waiting ? ExpeditionOrder.Wait : ExpeditionOrder.Follow,player.Position);
        if(CampSites.Find(party.Camp) is {} site)OpenCamp(site,player.Position,party.Yaw,party.CampSeconds);
    }
    // The game was closed on the way: it goes on there, not at home.
    private void RestoreJourney()
    {
        if(pet.Expedition.Party is not {} party || zone!=GardenZone.Garden)return;
        bool beach=party.Area==WorldCatalog.Cove;
        if(!beach && (travel.RestoreArea(party.Area,pet.Expedition)!=party.Area || party.Area!=WorldCatalog.Shrine && ExpeditionRoster.Free(pet).Count==0))return;
        if(!beach)travel.ExpeditionArea=party.Area;
        SwitchZone(beach ? GardenZone.CoastalCove : GardenZone.Expedition,restoring:true);
        var at=new Vector3(party.X,party.Y,party.Z);
        player.Position=beach ? CoastalCove.Restore(at) : ExpeditionArt.RestorePosition(at,player,travel.ExpeditionArea);player.Rotation=new(0,party.Yaw,0);
        expeditionTeam?.Reposition(player.Position);RestoreParty(party);
        player.ResetPhysicsInterpolation();cameraRig.Yaw=party.Yaw+Mathf.Pi;cameraRig.Follow(player.Position,0,true);portalCooldown=2;travel.Arrived();travel.Detect(zone,player.Position,pet.Expedition);UpdateUi();
    }
}

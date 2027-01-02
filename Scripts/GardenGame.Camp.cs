using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The rest on the way. Everybody gathers, the picture goes dark, and an evening in the camp is shown as a scene of its
// own: seen from the side and near, with big buttons at both sides. The number of deeds is limited; towards the end the
// Pets get sleepy, and it is time for bed. Afterwards the walk goes on from the same step.
public partial class GardenGame
{
    private CampShow? camp;
    private CampStage? campStage;
    private CampUi campUi=null!;
    private Vector3 campFrom;
    private float campYaw,campTurn=-1,campPose,campFacing,campNight=-1;
    private Action? campSwap;
    private (ExpeditionCompanion Pet,Key Wish)? campCall;
    private ExpeditionCompanion? campGuest;
    private string campHeard="";
    private const float CampFade=.5f,CampNightSeconds=8;
    internal bool Camping=>camp!=null;
    private bool CampBusy=>camp!=null || campTurn>=0;

    private void BuildCampUi(){AddChild(campUi=new CampUi { Name="CampUi" });campUi.Pick=i=>campUi.Choose(i);campUi.Press=k=>CampKey(k);campUi.Tree.Start=BuildInCamp;campUi.Tree.Ask=AskInCamp;campUi.Tree.Preview=u=>campStage?.Improve(camp!.Record,u);campUi.Tree.Closed=()=>{if(camp!=null && campStage!=null){campStage.Planning=false;campStage.Improve(camp.Record);}};campUi.Tree.Named=HelperName;}
    private string WalkArea=>travel.AreaId(zone);
    private CampSite? NearbyCamp()=>!OnWalk || CampBusy || GatheringTeam || !HandsAvailable || expeditionTeam is not {Members.Count:>0} || SiteMission!=null && !CampSites.In(WalkArea).Any() ? null :
        CampSites.In(WalkArea).FirstOrDefault(s=>FlatDistance(player.Position,new(s.X,0,s.Z))<2.8f);
    private void MakeCamp(CampSite site)
    {
        if(PhotoActive || HidePlaying || ShowingScene)return;
        GatherTeam(site.Title,()=>CampTurn(()=>OpenCamp(site,player.Position,player.Rotation.Y)));
    }
    private void CampTurn(Action swap){if(campTurn>=0)return;campTurn=0;campSwap=swap;}

    private bool OpenCamp(CampSite site,Vector3 from,float yaw,PartyRecord? kept=null)
    {
        if(CampRefused(site) || expeditionTeam?.Discoveries.Fires.FirstOrDefault(f=>f.Interest.Definition.Id==site.Id) is not {} fire){Notify("No camp can be made here now.",3);return false;}
        var team=expeditionTeam;campFrom=from;campYaw=yaw;campCall=null;campGuest=null;campHeard=toast.Text;campNight=-1;campFacing=0;
        fire.Light();team.EnterCamp();campStage=CampStage.Build(this,site);
        team.BeginCamp(camp=new CampShow(site,campStage,team,kept is {CampSince:>0} ? kept.CampSince : pet.GardenSeconds,kept?.CampDeeds ?? 0,kept?.CampSeconds ?? 0,CampBook(site,kept)) { Came=CampArrived });
        campStage.Film(camera);campPose=0;verticalSpeed=0;player.Velocity=Vector3.Zero;
        SeatHero();playerArt.Rotation=Vector3.Zero;avatarWalk?.ClearSupport();player.ResetPhysicsInterpolation();CampHeroPose(1/60f);
        campUi.Open(site.Title,team,camp.Record.Deeds);campUi.Say(camp.Left>0 ? "The evening is yours. What do you do together?" : "Everybody is tired. Time to sleep.",5);
        if(kept==null)foreach(var m in team.Members)m.Pet.State.History.Record(TamagochiMemoryKind.SharedRest,"camp-rest",team.Navigation.Area,"Rested in the "+site.Title.ToLowerInvariant()+" with "+GameCharacters.Named(GameContext.ActiveCharacter)+".",.7f,.7f);
        int unloaded=UnloadInCamp();if(unloaded>0)campUi.Say($"Put into the store: {unloaded}",4);
        UpdateUi();Save();return true;
    }
    private bool CampRefused(CampSite site)=>camp!=null || expeditionTeam==null || expeditionTeam.Ended || expeditionTeam.Members.Count==0 || WalkArea!=site.Area || heldCompanion!=null || heldFruit!=null || transition>=0;
    private Node3D? campBowl;
    private void SeatHero(){player.Position=camp!.Seat;player.Rotation=new(0,Mathf.Atan2(camp.Front.X,camp.Front.Z)+campFacing,0);}
    // The walk goes on from where it stopped.
    private void CloseCamp()
    {
        if(camp==null)return;
        EndPetSession();PutCampFruitAway();FinishOffer();offerTime=thinkTime=eatTime=0;offerLean=petLean=0;
        // The hours of the evening have really passed.
        pet.GardenSeconds=Math.Max(pet.GardenSeconds,camp.Clock);
        expeditionTeam?.LeaveCamp(campFrom);camp=null;campCall=null;campGuest=null;campNight=-1;playerArt.Visible=true;campBowl=null;campStage?.QueueFree();campStage=null;campUi.Close();
        player.Position=campFrom;player.Rotation=new(0,campYaw,0);playerArt.Position=playerArt.Rotation=Vector3.Zero;avatarWalk?.ClearSupport();player.ResetPhysicsInterpolation();
        camera.MakeCurrent();cameraRig.Follow(player.Position,0,true);
        messageTime=0;UpdateUi();
    }
    private void LeaveCamp()=>CampTurn(()=>{CloseCamp();Save();Notify("On the way again.",3);});
    private void WakeInCamp()=>CampTurn(()=>{bool warm=camp!.Warm;camp.PassTheNight();CloseCamp();Save();Notify(warm ? "Good morning! Everybody has slept well." : "Good morning. It was a cold night.",4);});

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
        // The meal or the cuddle is over: back to the evening.
        if(campGuest is {} guest && offerTime<=0 && eatTime<=0 && thinkTime<=0 && heldFruit==null && pettedTamagochi==null && !guest.Layer.PlayerCareActive){campGuest=null;here.Dismiss(guest);SayWhatIsLeft();}
        if(here.Over && campTurn<0)CampTurn(FinishDeed);
        else if(here.Deed is {} deed)campUi.Caption(CampPlan.Line(deed,here.Site,here.DeedTime/here.DeedLength,GameCharacters.Named(GameContext.ActiveCharacter),MeadowNight.IsNight));
        if(campNight>=0 && campTurn<0){campNight+=dt;if(campNight>=CampNightSeconds){campNight=-1;WakeInCamp();}}
        campUi.Refresh(team,here,!JournalOpen && !paused,here.Deed==null && !here.Asleep && campTurn<0,pet.BagFruit,heldFruit is {Bites:0} && offerTime<=0 && eatTime<=0,dt);
        gardenHudRoot.Visible=false;
    }
    private void FinishDeed()
    {
        if(camp is not {Deed:not null} here)return;
        here.Finish();campUi.Caption("");if(here.Result.Length>0 && here.Left>2)campUi.Say(here.Result,5);else SayWhatIsLeft();Save();
    }
    private void SayWhatIsLeft(){if(camp is {} here)campUi.Say(here.Left switch { 0=>"The eyes fall shut everywhere. Time to sleep.",1=>"It is late. One more thing, and then to bed.",2=>"The first ones are yawning.",_=>"" },here.Left<3 ? 5 : 0);}
    private ExpeditionCompanion? CampChoice=>expeditionTeam is {} team && campUi.Picked<team.Members.Count ? team.Members[campUi.Picked] : null;
    // True: the key belongs to the camp (all of them do, but the menu).
    private bool CampKey(Key code)
    {
        if(!CampBusy)return false;
        if(camp is not {} here || campTurn>=0 || paused)return true;
        if(here.Asleep){if(campNight>1.5f)campNight=CampNightSeconds;return true;}
        // The song or the story can be cut short.
        if(here.Deed!=null){if(code is Key.Escape or Key.Space or Key.Enter)CampTurn(FinishDeed);return true;}
        if(campUi.Tree.Visible){if(code is Key.Escape or Key.U or Key.B)campUi.Tree.Shut();return true;}
        if(code is >=Key.Key1 and <=Key.Key3){campUi.Choose((int)(code-Key.Key1));return true;}
        bool hands=campCall==null && campGuest==null && heldFruit==null && offerTime<=0 && eatTime<=0 && thinkTime<=0 && pettedTamagochi==null;
        CampDeed? together=code switch { Key.T=>CampDeed.Story,Key.G=>CampDeed.Song,Key.P=>CampDeed.Game,Key.L=>CampDeed.Sky,Key.W=>CampDeed.Fetch,Key.O=>CampDeed.Forage,Key.C=>CampDeed.Cook,Key.M=>CampDeed.Gather,_=>null };
        if(together is {} deed)
        {
            if(here.Left<=0)Notify("Everybody is too sleepy for that. Time to sleep.",3);
            else if(deed==CampDeed.Cook && here.Missing(pet.BagFruit) is {} missing)Notify(missing,3);
            else if(hands)CampTurn(()=>{if(deed==CampDeed.Cook)pet.BagFruit-=here.IntoThePot();here.Start(deed);here.Spend();});
            return true;
        }
        switch(code)
        {
            case Key.B:if(hands)CampTurn(()=>{here.GoToBed();campNight=0;playerArt.Visible=false;campUi.Caption(here.Warm ? "A good log for the night. Good night." : "No wood is left. Move closer together. Good night.");});break;
            case Key.R:if(!hands)break;if(here.Left<=0)Notify("Everybody is too sleepy to walk on. Sleep first.",3);else LeaveCamp();break;
            case Key.N:OpenJournal();break;
            case Key.U:if(hands){campStage!.Planning=true;campUi.Tree.Open(here.Record);}break;
            case Key.H or Key.V:
                if(heldFruit!=null){if(offerTime<=0 && eatTime<=0)PutCampFruitAway();break;}
                if(here.Left<=0){Notify("Everybody is too sleepy to eat. Time to sleep.",3);break;}
                if((code==Key.V ? pet.BagHeartFruit : pet.BagFruit)<=0){Notify("There is no fruit in the bag.",3);break;}
                if(hands)CallInCamp(code);break;
            case Key.F:
                if(here.Left<=0){Notify("Everybody is too sleepy now. Time to sleep.",3);break;}
                if(hands)CallInCamp(code);break;
        }
        return true;
    }
    private void CallInCamp(Key wish)
    {
        if(CampChoice is not {} who)return;
        if(camp!.Call(who,wish!=Key.F) is {} why){Notify(why,3);return;}
        campCall=(who,wish);Notify(who.Pet.State.Name+" comes to you.",3);
    }
    private string HelperName(string id)=>id.StartsWith("hero/") ? GameCharacters.Named(id[5..]) : expeditionTeam?.Members.FirstOrDefault(m=>m.Pet.Id==id)?.Pet.State.Name ?? "Friend";
    // An evening from before the store: the wood and water written down with the journey are the camp's.
    private ResourceBook CampBook(CampSite site,PartyRecord? kept)
    {
        var book=pet.Expedition.Resources??=new();
        if(kept is {CampSince:>0} && !book.Camps.ContainsKey(site.Id)){var store=(book.Camps[site.Id]=new()).Store;store.Add(ResourceKind.Brushwood,kept.CampWood,CampStock.Most);store.Add(ResourceKind.Water,kept.CampWater,CampStock.Most);}
        return book;
    }
    private void BuildInCamp(CampUpgrade u)
    {
        if(camp is not {Deed:null} here || campTurn>=0)return;
        if(here.Left<=0){Notify("Everybody is too sleepy for that. Time to sleep.",3);return;}
        if(here.Record.Under!=u && !here.Record.Begin(u)){Notify(here.Record.Refuses(u) ?? "More materials are needed.",3);return;}
        campUi.Tree.Shut();CampTurn(()=>{here.Start(CampDeed.Build);here.Spend();});
    }
    private void AskInCamp(ResourceKind kind)
    {
        if(camp is not {Deed:null} here || campTurn>=0)return;
        if(here.Left<=0){Notify("Everybody is too sleepy for that. Time to sleep.",3);return;}
        CampTurn(()=>{here.Start(CampSources.DeedFor(kind),kind);here.Spend();});
    }
    private void CampArrived(ExpeditionCompanion who)
    {
        if(campCall is not {} call || call.Pet!=who)return;
        campCall=null;campGuest=who;camp!.Spend();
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
        // Turned a little to the one who came, otherwise to the fire.
        float want=campGuest!=null || campCall!=null ? here.TurnTo(here.Before) : here.Deed!=null ? .15f : Mathf.Sin(here.Seconds*.23f)>-.1f ? .75f : 0;campFacing=Mathf.MoveToward(campFacing,want,dt*1.6f);
        SeatHero();campPose=Mathf.Max(0,campPose-dt);
        if(pettedTamagochi==null)pettingTime=Mathf.Max(0,pettingTime-dt);
        petLean=Mathf.MoveToward(petLean,pettingTime>0 && pettedTamagochi!=null ? 1 : 0,dt*3.4f);if(offerTime<=0)offerLean=Mathf.MoveToward(offerLean,0,dt*2.8f);
        if(avatarWalk is not {} body)return;
        float drop=body.SitDrop(CampStage.SeatHeight),clock=here.Seconds,warm=Mathf.SmoothStep(-.2f,.5f,Mathf.Sin(clock*.23f))*(1-petLean)*(1-offerLean),wood=Mathf.Sin(Mathf.Clamp(campPose/1.2f,0,1)*Mathf.Pi);
        playerArt.Position=Vector3.Down*drop;playerArt.Rotation=Vector3.Zero;bool full=heldFruit!=null;
        body.Step(dt,0,true,false,0,busy:true);
        body.UpperBody(.10f+.12f*warm+.42f*petLean+.36f*offerLean+.25f*wood+.018f*Mathf.Sin(clock*1.5f),.02f*Mathf.Sin(clock*.4f));body.Sit(drop,clock);
        body.Arms(full && offerTime<=0 && eatTime<=0,0,0);
        var across=Vector3.Right.Rotated(Vector3.Up,player.Rotation.Y);var front=Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y);
        if(!full || eatTime>0)
        {
            // Hands on the knees; now and then held out to the fire.
            foreach(bool right in new[]{false,true})
            {
                if(right && petLean>.02f)continue;
                var knee=body.KneePosition(right)+Vector3.Up*.075f-front*.05f;float side=(knee-player.Position).Dot(across);
                var fire=player.Position+Vector3.Up*(.60f+.02f*Mathf.Sin(clock*2.1f+(right ? 1 : 0)))+front*.44f+across*Mathf.Sign(side)*.10f;
                if(here.Deed is {} deed)
                {
                    // Telling with the hands, clapping, or one arm up to the sky.
                    float t=here.DeedTime,on=Mathf.SmoothStep(0,.8f,t)*Mathf.SmoothStep(0,.8f,here.DeedLength-t),turn=Mathf.Sin(t*(right ? 1.5f : 1.17f)+(right ? 0 : 1.9f)),clap=Mathf.Abs(Mathf.Sin(t*3.4f));
                    var chest=player.Position+Vector3.Up*.80f;
                    var hand=deed switch
                    {
                        CampDeed.Story=>chest+front*(.36f+.06f*turn)+across*Mathf.Sign(side)*(.22f+.13f*turn)+Vector3.Up*(.10f*Mathf.Max(0,turn)),
                        // Stirring the bowl; waving after those who go.
                        CampDeed.Cook=>right ? chest+front*.36f-Vector3.Up*.02f+across*.05f*Mathf.Sin(t*4.2f)+front*.05f*Mathf.Cos(t*4.2f) : chest+front*.32f-across*.06f-Vector3.Up*.14f,
                        CampDeed.Fetch or CampDeed.Forage or CampDeed.Gather=>right && t<5 ? chest+front*.20f+across*(.34f+.07f*Mathf.Sin(t*8))+Vector3.Up*.38f : knee,
                        CampDeed.Song or CampDeed.Game=>chest+front*.34f+across*Mathf.Sign(side)*(.045f+.13f*clap),
                        _=>right && Mathf.PosMod(t,7)<4.6f ? chest+front*.34f+across*Mathf.Sign(side)*.16f+Vector3.Up*.42f : knee
                    };
                    body.ReachWithHands(knee.Lerp(hand,on),across,1,0,right ? 1 : -1);continue;
                }
                body.ReachWithHands(knee.Lerp(fire,Mathf.Max(warm,wood)),across,1,0,right ? 1 : -1);
            }
        }
        if(here.Deed==CampDeed.Cook && campBowl==null){campBowl=CampStage.Load("bowl");campBowl.Scale=Vector3.One*1.5f;here.Stage.AddChild(campBowl);}
        else if(here.Deed!=CampDeed.Cook && campBowl!=null){if(IsInstanceValid(campBowl))campBowl.QueueFree();campBowl=null;}
        if(campBowl!=null)campBowl.GlobalPosition=player.Position+Vector3.Up*.72f+front*.36f;
        ExpeditionCompanion? near=expeditionTeam?.Members.OrderBy(m=>FlatDistance(m.Body.Position,player.Position)).FirstOrDefault();
        if(petLean>0 && pettedTamagochi is {} stroked)body.ReachWithHands(stroked.Body.Position+Vector3.Up*.43f*stroked.Art.Scale.Y+across*(.03f+.04f*Mathf.Sin(time*9)),across,petLean,0,1);
        Vector3? attention=pettedTamagochi is {} p ? p.Body.GlobalPosition+Vector3.Up*.3f : offeredTamagochi is {} r ? r.Body.GlobalPosition+Vector3.Up*.3f : near!=null && Mathf.PosMod(clock,11)<5 ? near.Body.GlobalPosition+Vector3.Up*.3f : Mathf.PosMod(clock,11)<8 ? here.Fire.GlobalPosition+Vector3.Up*.4f : here.Stage.Lens.GlobalPosition;
        body.UpdateEyes(dt,attention);if(offerTime<=0)SwayScarf(dt);
    }

    // ---- The journey in the save ----
    private void CaptureJourney()
    {
        if(zone is not (GardenZone.Expedition or GardenZone.CoastalCove) || player==null){pet.Expedition.Party=null;return;}
        var at=Camping ? campFrom : player.Position;
        pet.Expedition.Party=new()
        {
            Area=WalkArea,Waiting=expeditionTeam?.Waiting==true,X=at.X,Y=at.Y,Z=at.Z,Yaw=Camping ? campYaw : player.Rotation.Y,Camp=camp is {Asleep:false} ? camp.Site.Id : null,CampSeconds=camp?.Seconds ?? 0,CampDeeds=camp?.Used ?? 0,CampSince=camp?.Arrived ?? 0,CampWood=camp?.Stock.Wood ?? 0,CampWater=camp?.Stock.Water ?? 0,
            Members=expeditionTeam?.Members.Select(m=>{var p=m.Held ? at : camp?.HomeOf(m).At ?? m.Body.Position;return new PartyMember { Id=m.Pet.Id,X=p.X,Y=p.Y,Z=p.Z };}).ToList() ?? new()
        };
    }
    // Everybody back in place after the world is built: positions, the order, and the camp they rested in.
    private void RestoreParty(PartyRecord? party)
    {
        if(party==null || party.Area!=WalkArea || expeditionTeam is not {} team)return;
        team.PlaceMembers(party.Members);team.Restore(party.Waiting ? ExpeditionOrder.Wait : ExpeditionOrder.Follow,player.Position);
        if(CampSites.Find(party.Camp) is {} site)OpenCamp(site,player.Position,party.Yaw,party);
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

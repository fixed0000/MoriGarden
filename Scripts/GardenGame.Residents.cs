using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;
public partial class GardenGame
{
    private void PopulateEggs()
    {
        if (testMode && zone==GardenZone.Garden)
            for (int i=0;i<3;i++)
                world.AddChild(new FruitTree { IsFeeder=true,Position=new(-5.46f+i*.46f,.37f,4) });
        if (zone!=GardenZone.Garden) return;
        foreach (var egg in pet.GardenEggs)
            world.AddChild(new GardenEgg { Data=egg,Position=GardenArt.RelocateFromRear(new(egg.X,egg.Y,egg.Z)),BedSpaces=bedSpaces,IslandSpaces=islandSpaces,Courtship=courtship });
    }

    private GardenEgg? NearbyEgg() => zone!=GardenZone.Garden ? null :
        world.GetChildren().OfType<GardenEgg>().Where(egg=>egg!=machineResident && !egg.InFlight && !courtship.IsPaired(egg) &&
            player.Position.DistanceTo(egg.Position)<1.25f).OrderBy(egg=>player.Position.DistanceSquaredTo(egg.Position)).FirstOrDefault();

    private void UpdateEggs(float dt)
    {
        recentCardTime=Math.Max(0,recentCardTime-dt);
        if (zone!=GardenZone.Garden) return;
        foreach (var egg in world.GetChildren().OfType<GardenEgg>())
        {
            if (egg==machineResident) continue;
            if ((GardenSocialUses(egg)))
            { egg.Chao?.Tick(dt,false); egg.PrepareActivityFrame(dt); continue; }
            if (egg==heldEgg)
            {
                egg.Hold(CarryPoint(HandPosition()-Vector3.Up*(egg.Data.Hatched ? .14f : .19f)),
                    !egg.Data.Hatched && Held(Key.X),dt);
                egg.Rotation=player.Rotation; egg.PrepareActivityFrame(dt);
                continue;
            }
            bool wasHatched=egg.Data.Hatched;
            if (!egg.Advance(dt,FruitSlots(),world.GetNodeOrNull<ToyCar>("ToyCar"),FruitCarrier,
                world.GetNodeOrNull<ToyCar>("Rattle"),world.GetNodeOrNull<ToyCar>("Flute"),CanInGarden,world.GetChildren().OfType<ToyCar>())) continue;
            if (!wasHatched && egg.Data.Hatched)
            {
                recentHatch=egg;
                recentCardTime=8;
                Notify("The shell cracked. A new Chao hatched!");
            }
            Save();
        }
    }

    private IReadOnlyList<ChaoIntroductions.Candidate> BallParticipants()
    {
        var result=new List<ChaoIntroductions.Candidate>();
        if (friend.Visible && !carrying && !moriInFlight && !sleeping) result.Add(new("main",friend,friendArt,pet));
        foreach (var egg in world.GetChildren().OfType<GardenEgg>())
            if (egg!=heldEgg && egg.Data.Hatched && egg.Chao is {} state)
                result.Add(new(egg.Data.Id,egg,egg.Art,state));
        return result;
    }

    private IReadOnlyList<ChaoIntroductions.Candidate> SocialCandidates() => SocialCandidates(false);
    private void PauseForSocial(ChaoIntroductions.Candidate candidate)
    {
        AdapterFor(candidate.Actor).ReserveSocial();
        if(candidate.Actor is GardenEgg egg) egg.PauseForSocial();
        else { moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt); ImportedChao.ClearActionPause(friendArt); }
    }
    private IReadOnlyList<ChaoIntroductions.Candidate> SocialCandidates(bool forPlay,bool respectCoordinator=true,bool includeCasual=false)
    {
        var candidates=new List<ChaoIntroductions.Candidate>();
        if (racing || machineOpen || machineOpening || machineLoad>0) return candidates;
        bool mainFree=(includeCasual || !casualSocial.Uses(friend)) && !moriRising.Active && !moriTouch.Active && !ImportedChao.Pausing(friendArt) && !ballGame.Uses(friend) && !musicGroup.Uses(friend) && !introductions.Uses(friend) && friend.Visible && pet.CanAct && !carrying && !sleeping && !moriInFlight &&
            !moriDistress.Busy && !moriRest.Requested && !moriIslandNap.IsVisiting && !moriPillar.Active &&
            (!moriInterests.Busy || forPlay && moriInterests.CanPauseForSocial) &&
            (!moriLeisure.Active || forPlay && moriLeisure.CanPauseForSocial) && !moriFruitReaction.Busy && !swimmingTrip && !chaoMotion.Airborne &&
            !chaoMotion.Recovering && !chaoMotion.LeavingPond && !chaoMotion.OnCliffRoute && callTime<=0 &&
            pettingTime<=0 && releasePose<=0 && !GardenArt.IsPondWater(friend.Position) &&
            (offeredResident!=null || (offerTime<=0 && thinkTime<=0 && eatTime<=0));
        if (mainFree && CanSocializeHere(friend))
            candidates.Add(new("main",friend,friendArt,pet));
        foreach (var egg in world.GetChildren().OfType<GardenEgg>())
            if ((includeCasual || !casualSocial.Uses(egg)) && !ballGame.Uses(egg) && !musicGroup.Uses(egg) && !introductions.Uses(egg) && egg!=heldEgg && egg!=machineResident && egg!=offeredResident && (forPlay ? egg.CanJoinPlay : egg.CanSocialize) && !ImportedChao.Pausing(egg.Art) && CanSocializeHere(egg))
                candidates.Add(new(egg.Data.Id,egg,egg.Art,egg.Chao!));
        return respectCoordinator ? candidates.Where(SocialLeaseable).ToArray() : candidates;
    }

    private bool CanSocializeHere(CharacterBody3D actor) =>
        !courtship.IsBlooming(actor) && !courtship.IsPaired(actor) && CanInGarden?.IsUsing(actor)!=true &&
        !world.GetChildren().OfType<ToyCar>().Any(toy=>toy.PlayedBy(actor)) &&
        actor.MoveAndCollide(Vector3.Down*.14f,testOnly:true) is { } floor && floor.GetNormal().Y>.65f;

    private void PairChao(CharacterBody3D a,CharacterBody3D b)
    {
        string Id(CharacterBody3D actor) => actor is GardenEgg egg ? egg.Data.Id : "main";
        var link=pet.SocialLink(Id(a),Id(b),create:true);
        if (link==null) return;
        link.Partner=true;
        link.Score=Math.Max(link.Score,55);
    }

    private void LayGardenEgg(Vector3 position,string color)
    {
        if (pet.GardenEggs.Count>=12) return;
        var state=new GardenEggState { Color=color,X=position.X,Y=position.Y,Z=position.Z };
        pet.GardenEggs.Add(state);
        world.AddChild(new GardenEgg { Data=state,Position=position,BedSpaces=bedSpaces,IslandSpaces=islandSpaces,Courtship=courtship });
        Notify($"A {color.ToLowerInvariant()} egg appeared!");
        Save();
    }

    private void EnsureGardenTrees()
    {
        pet.GardenTrees ??= GardenArt.TreePositions.Select(position=>
            new GardenTreeState { X=position.X,Z=position.Z }).ToList();
        foreach(var tree in pet.GardenTrees)
        {
            var at=GardenArt.RelocateFromRear(new(tree.X,0,tree.Z));
            float dx=at.X-tree.X,dz=at.Z-tree.Z;
            if (dx==0 && dz==0) continue;
            tree.X=at.X; tree.Z=at.Z;
            if (tree.Fruits!=null) tree.Fruits=tree.Fruits.Select(slot=>slot with {
                X=slot.X.HasValue ? slot.X+dx : null,Z=slot.Z.HasValue ? slot.Z+dz : null }).ToArray();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    [Export] public int ShellMinimumIntelligence {get;set;}=ChaoShellPolicy.DefaultMinimumIntelligence;
    [Export] public double ShellRemovalSeconds {get;set;}=ChaoShellPolicy.DefaultRemovalWindow;
    private EggShellBody? heldShell;
    private bool shellAccepted;
    private Transform3D shellDressFrom;
    private ChaoGripHolder? shellGrip;
    private void ReleaseShellGrip(){shellGrip?.Release();shellGrip=null;}
    private Random shellRandom=new();
    private readonly Dictionary<CharacterBody3D,Vector3> shellContacts=new();
    private IEnumerable<EggShellBody> ShellBodies=>CurrentGardenNodes.Shells;
    private EggShellBody? NearbyShell()=>ShellBodies.Where(s=>s.Available && s.GlobalPosition.DistanceTo(player.Position)<1.6f)
        .OrderBy(s=>s.GlobalPosition.DistanceSquaredTo(player.Position)).FirstOrDefault();
    private GardenEggShellState? WornShell(string id,bool top)=>pet.GardenEggShells.FirstOrDefault(p=>p.Half(top).OwnerId==id);
    private void CaptureEggShells()
    {
        if(world==null)return;
        foreach(var pair in GardenShellPairs)
        {
            var data=pet.GardenEggShells.FirstOrDefault(p=>p.Id==pair.Data.Id);if(data==null)continue;
            pair.Data=data;
            foreach(var half in pair.GetChildren().OfType<EggShellBody>())
                if(half.Visible)half.Capture(travel.AreaId(zone));
        }
    }
    private void SyncEggShells()
    {
        foreach(var shell in ShellBodies)shell.Pause(paused || teamUi.Choosing || transition>=0 || StadiumBlocking);
        void Bind(string id,PetState state,Node3D art,CharacterBody3D actor,bool held)
        {
            ChaoShellAttachment.Sync(art,false,state.CanAct ? WornShell(id,false) : null);
            ChaoShellAttachment.Sync(art,true,state.CanAct ? WornShell(id,true) : null);
            // Chao deliberately use collision layer 0 for their existing navigation.
            // This shell-only contact surface leaves that navigation and player contacts intact.
            var contact=actor.GetNodeOrNull<AnimatableBody3D>("ShellContact");
            if(contact==null)
            {
                contact=new AnimatableBody3D{Name="ShellContact",Position=new(0,.225f,0),SyncToPhysics=false,CollisionMask=EggShellBody.ShellLayer};
                actor.AddChild(contact);contact.AddChild(new CollisionShape3D{Shape=new CapsuleShape3D{Radius=.14f,Height=.41f}});
            }
            uint layer=!held && actor.Visible && state.CanAct ? EggShellBody.ChaoContactLayer : 0;
            if(contact.CollisionLayer!=layer)contact.CollisionLayer=layer;
        }
        if(friendArt!=null)Bind("main",pet,friendArt,friend,carrying || moriInFlight);
        foreach(var egg in GardenResidents)if(egg.Chao is {} chao)Bind(egg.Data.Id,chao,egg.Art,egg,egg.IsCarried || egg.InFlight);
        if(expeditionTeam!=null)foreach(var member in expeditionTeam.Members)Bind(member.Pet.Id,member.Pet.State,member.Art,member.Body,false);
    }
    private void PushEggShells(float dt)
    {
        var actors=GardenResidents.Where(e=>!e.IsCarried).Cast<CharacterBody3D>().ToList();
        actors.Add(player);if(friend.Visible && !carrying)actors.Add(friend);
        foreach(var actor in actors)
        {
            var movement=actor.Position-shellContacts.GetValueOrDefault(actor,actor.Position);
            if(movement.LengthSquared()<1)foreach(var shell in ShellBodies)shell.Push(actor.Position,movement,actor==player ? .30f : .14f,dt);
            shellContacts[actor]=actor.Position;
        }
        foreach(var key in shellContacts.Keys.Where(k=>!GodotObject.IsInstanceValid(k) || !actors.Contains(k)).ToArray())shellContacts.Remove(key);
    }
    private void BeginShellThought(PetState state)
    {
        ReleaseShellGrip();
        string id=offeredResident?.Data.Id ?? "main";
        shellAccepted=WornShell(id,heldShell!.Top)==null && shellRandom.NextDouble()<ChaoShellPolicy.WearChance(state,ShellMinimumIntelligence);
        var profile=ChaoDecisionEngine.Deliberate(state,new("shell","Consider offered shell",
            .55f,.45f,0,.3f,.12f,2));
        ChaoDecisionEngine.BeginThought(state,offeringThought,profile);
        thinkTime=profile.Seconds+(shellAccepted ? 1.25f : 0);
        shellDressFrom=heldShell.GlobalTransform;
    }
    private void ShellThoughtPose(Node3D art,CharacterBody3D actor)
    {
        if(heldShell==null)return;
        if(!shellAccepted || thinkTime>1.25f)
        {if(ChaoDecisionEngine.OwnsThought(offeredResident?.Chao ?? pet,offeringThought))art.GetNodeOrNull<EmotionOrb>("MoodOrb")?.SetThinking(true);heldShell.Hold(actor.Position+actor.Basis.Z*.16f+Vector3.Up*.19f);shellDressFrom=heldShell.GlobalTransform;return;}
        var grip=(shellGrip??=new(heldShell)).Hold(art);
        ImportedChao.EndThink(art);
        float blend=Mathf.SmoothStep(0,1,Mathf.Clamp(1-thinkTime/1.25f,0,1));
        var target=ChaoShellAttachment.Target(art,heldShell.Top);
        heldShell.DressPose(shellDressFrom,target,blend);
        var contact=heldShell.GlobalPosition-heldShell.GlobalBasis.Y*(heldShell.Top ? .055f : 0);
        if(grip!=null)ChaoGrip.TwoPaws(art,contact-heldShell.GlobalBasis.X*.065f,contact+heldShell.GlobalBasis.X*.065f,1,grip);
    }
    private void CompleteShellOffer(CharacterBody3D subject,PetState recipient,Node3D art)
    {
        ReleaseShellGrip();
        if(heldShell==null)return;
        string id=offeredResident?.Data.Id ?? "main";
        if(shellAccepted && WornShell(id,heldShell.Top)==null && recipient.CanAct)
        {
            heldShell.Worn(id,pet.GardenSeconds,travel.AreaId(zone));SyncEggShells();
            Notify($"{recipient.Name} put on the {heldShell.ItemName}.");
        }
        else
        {
            ImportedChao.DiscardPose(art);
            if(!heldShell.Release(subject.Position+subject.Basis.Z*.38f+Vector3.Up*.38f,RejectImpulse(subject)*.35f,travel.AreaId(zone)))
            {heldShell.ResetHeldMesh();shellAccepted=false;return;}
            Notify($"{recipient.Name} decided not to wear the {heldShell.ItemName}.");
        }
        heldShell=null;shellAccepted=false;
    }
    private (string Id,CharacterBody3D Body,Node3D Art)? NearbyShellWearer()
    {
        if(!HandsAvailable || zone is not (GardenZone.Garden or GardenZone.CoastalCove))return null;
        var options=new List<(string,CharacterBody3D,Node3D)>();
        if(friend.Visible && pet.CanAct && !sleeping && !moriIslandNap.IsNapping && !moriInFlight && !moriRising.Active && !moriDistress.Busy && !UsingItem(friend) && !GardenSocialUses(friend))
            options.Add(("main",friend,friendArt));
        foreach(var egg in GardenResidents)if(egg.Chao?.CanAct==true && egg.CanReceive && !egg.IsCarried && !UsingItem(egg) && !GardenSocialUses(egg))options.Add((egg.Data.Id,egg,egg.Art));
        return options.Where(c=>c.Item2.Position.DistanceTo(player.Position)<1.5f && (WornShell(c.Item1,true)!=null || WornShell(c.Item1,false)!=null))
            .OrderBy(c=>c.Item2.Position.DistanceSquaredTo(player.Position)).Select(c=>((string,CharacterBody3D,Node3D)?)c).FirstOrDefault();
    }
    private void RemoveShell(bool top)
    {
        var wearer=NearbyShellWearer();if(wearer==null)return;
        var data=WornShell(wearer.Value.Id,top);if(data==null){Notify("That half is not being worn.");return;}
        var state=data.Half(top);
        if(!ChaoShellPolicy.CanRemove(state,pet.GardenSeconds,ShellRemovalSeconds)){Notify("This shell has settled in and can no longer be removed normally.");return;}
        var half=ShellBodies.Single(s=>s.Pair.Data.Id==data.Id && s.Top==top);
        var point=HandPosition();state.OwnerId=null;state.WornAtSeconds=null;data.SetHalf(top,state);
        half.ResetHeldMesh();half.Hold(point);heldShell=half;
        SyncEggShells();BeginPickup(point);Save();Notify($"Removed the {half.ItemName}. E: set down; face another Chao to offer.");
    }
    private string ShellRemovalHint()
    {
        var wearer=NearbyShellWearer();if(wearer==null)return "";
        var hints=new List<string>();foreach(bool top in new[]{true,false})
        {
            var pair=WornShell(wearer.Value.Id,top);if(pair==null)continue;
            hints.Add(ChaoShellPolicy.CanRemove(pair.Half(top),pet.GardenSeconds,ShellRemovalSeconds) ? (top ? "T: Remove head shell" : "Y: Remove lower shell") : (top ? "Head shell settled" : "Lower shell settled"));
        }
        return string.Join("  |  ",hints);
    }
}

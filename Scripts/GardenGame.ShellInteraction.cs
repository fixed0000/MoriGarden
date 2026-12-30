using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    [Export] public int ShellMinimumIntelligence {get;set;}=TamagochiShellPolicy.DefaultMinimumIntelligence;
    [Export] public double ShellRemovalSeconds {get;set;}=TamagochiShellPolicy.DefaultRemovalWindow;
    private EggShellBody? heldShell;
    private bool shellAccepted;
    private Transform3D shellDressFrom;
    private TamagochiGripHolder? shellGrip;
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
            TamagochiShellAttachment.Sync(art,false,state.CanAct ? WornShell(id,false) : null);
            TamagochiShellAttachment.Sync(art,true,state.CanAct ? WornShell(id,true) : null);
            TamagochiWear.Sync(art,state,WornShell(id,true)!=null);
            // Tamagochi deliberately use collision layer 0 for their existing navigation.
            // This shell-only contact surface leaves that navigation and player contacts intact.
            var contact=actor.GetNodeOrNull<AnimatableBody3D>(NodeNames.ShellContact);
            if(contact==null)
            {
                contact=new AnimatableBody3D{Name="ShellContact",Position=new(0,.225f,0),SyncToPhysics=false,CollisionMask=EggShellBody.ShellLayer};
                actor.AddChild(contact);contact.AddChild(new CollisionShape3D{Shape=new CapsuleShape3D{Radius=.14f,Height=.41f}});
            }
            uint layer=!held && actor.Visible && state.CanAct ? EggShellBody.TamagochiContactLayer : 0;
            if(contact.CollisionLayer!=layer)contact.CollisionLayer=layer;
        }
        foreach(var layer in GardenTamagochi())if(layer.Distress.TakeStrike() is {} side)KnockShellsOff(layer,side);
        if(friendArt!=null)Bind("main",pet,friendArt,friend,MainLayer.Held || MainLayer.InFlight);
        foreach(var egg in GardenResidents)if(egg.Tamagochi is {} tamagochi)Bind(egg.Data.Id,tamagochi,egg.Art,egg,egg.IsCarried || egg.InFlight);
        if(expeditionTeam!=null)foreach(var member in expeditionTeam.Members)Bind(member.Pet.Id,member.Pet.State,member.Art,member.Body,false);
    }
    // A thrown Tamagochi has struck a thing: what it wears of the egg flies off, unless it has grown up in it.
    private void KnockShellsOff(TamagochiInteractionLayer layer,Vector3 side)
    {
        if(layer.State is not {} state)return;var lost=new List<string>();
        foreach(bool top in new[]{true,false})
        {
            if(WornShell(layer.Id,top) is not {} data)continue;
            var half=data.Half(top);if(!TamagochiShellPolicy.FallsOff(half,state,pet.GardenSeconds))continue;
            if(ShellBodies.FirstOrDefault(s=>s.Pair.Data.Id==data.Id && s.Top==top) is not {} body)continue;
            var (owner,at,stage)=(half.OwnerId,half.WornAtSeconds,half.WornAs);
            half.OwnerId=null;half.WornAtSeconds=null;half.WornAs=null;data.SetHalf(top,half);body.ResetHeldMesh();
            var away=(side with{Y=0}).Normalized();
            if(body.Release(layer.Body.Position+away*.22f+Vector3.Up*(top ? .46f : .24f),away*(top ? 1.5f : 1.1f)+Vector3.Up*(top ? 2.4f : 1.6f),travel.AreaId(zone)))lost.Add(body.ItemName);
            else {half.OwnerId=owner;half.WornAtSeconds=at;half.WornAs=stage;data.SetHalf(top,half);body.Visible=false;}
        }
        if(lost.Count==0)return;
        Notify($"The {string.Join(" and the ",lost)} flew off {state.Name}.");Save();
    }
    private void PushEggShells(float dt)
    {
        var actors=GardenTamagochi().Where(c=>!c.Held).Select(c=>c.Body).ToList(); // U.8.5з: every Tamagochi of the area
        actors.Add(player);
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
        string id=offeredTamagochi!.Id;
        shellAccepted=WornShell(id,heldShell!.Top)==null && shellRandom.NextDouble()<TamagochiShellPolicy.WearChance(state,ShellMinimumIntelligence);
        var profile=TamagochiDecisionEngine.Deliberate(state,new("shell","Consider offered shell",
            .55f,.45f,0,.3f,.12f,2));
        TamagochiDecisionEngine.BeginThought(state,offeringThought,profile);
        thinkTime=profile.Seconds+(shellAccepted ? 1.25f : 0);
        shellDressFrom=heldShell.GlobalTransform;
    }
    private void ShellThoughtPose(Node3D art,CharacterBody3D actor)
    {
        if(heldShell==null)return;
        if(!shellAccepted || thinkTime>1.25f)
        {if(TamagochiDecisionEngine.OwnsThought(offeredTamagochi!.State!,offeringThought))art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetThinking(true);heldShell.Hold(actor.Position+actor.Basis.Z*.16f+Vector3.Up*.19f);shellDressFrom=heldShell.GlobalTransform;return;}
        var grip=(shellGrip??=new(heldShell)).Hold(art);
        ImportedTamagochi.EndThink(art);
        float blend=Mathf.SmoothStep(0,1,Mathf.Clamp(1-thinkTime/1.25f,0,1));
        var target=TamagochiShellAttachment.Target(art,heldShell.Top);
        heldShell.DressPose(shellDressFrom,target,blend);
        var contact=heldShell.GlobalPosition-heldShell.GlobalBasis.Y*(heldShell.Top ? .055f : 0);
        if(grip!=null)TamagochiGrip.TwoPaws(art,contact-heldShell.GlobalBasis.X*.065f,contact+heldShell.GlobalBasis.X*.065f,1,grip);
    }
    private void CompleteShellOffer(CharacterBody3D subject,PetState recipient,Node3D art)
    {
        ReleaseShellGrip();
        if(heldShell==null)return;
        string id=offeredTamagochi!.Id;
        if(shellAccepted && WornShell(id,heldShell.Top)==null && recipient.CanAct)
        {
            heldShell.Worn(id,pet.GardenSeconds,travel.AreaId(zone),recipient.LifeStage);SyncEggShells();
            Notify($"{recipient.Name} put on the {heldShell.ItemName}.");
        }
        else
        {
            ImportedTamagochi.DiscardPose(art);
            if(!heldShell.Release(subject.Position+subject.Basis.Z*.38f+Vector3.Up*.38f,RejectImpulse(subject)*.35f,travel.AreaId(zone)))
            {heldShell.ResetHeldMesh();shellAccepted=false;return;}
            Notify($"{recipient.Name} decided not to wear the {heldShell.ItemName}.");
        }
        heldShell=null;shellAccepted=false;
    }
    private (string Id,CharacterBody3D Body,Node3D Art)? NearbyShellWearer()
    {
        if(!HandsAvailable || zone is not (GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle))return null;
        var options=new List<(string,CharacterBody3D,Node3D)>();
        foreach(var tamagochi in GardenTamagochi()) // U.8.5з: one rule for every Tamagochi
            if(tamagochi.State?.CanAct==true && tamagochi.CanReceive && !tamagochi.Held && !UsingItem(tamagochi.Body) && !GardenSocialUses(tamagochi.Body))options.Add((tamagochi.Id,tamagochi.Body,tamagochi.Art));
        return options.Where(c=>c.Item2.Position.DistanceTo(player.Position)<1.5f && (WornShell(c.Item1,true)!=null || WornShell(c.Item1,false)!=null))
            .OrderBy(c=>c.Item2.Position.DistanceSquaredTo(player.Position)).Select(c=>((string,CharacterBody3D,Node3D)?)c).FirstOrDefault();
    }
    private void RemoveShell(bool top)
    {
        var wearer=NearbyShellWearer();if(wearer==null)return;
        var data=WornShell(wearer.Value.Id,top);if(data==null){Notify("That half is not being worn.");return;}
        var state=data.Half(top);
        if(!TamagochiShellPolicy.CanRemove(state,pet.GardenSeconds,ShellRemovalSeconds)){Notify("This shell has settled in and can no longer be removed normally.");return;}
        var half=ShellBodies.Single(s=>s.Pair.Data.Id==data.Id && s.Top==top);
        var point=HandPosition();state.OwnerId=null;state.WornAtSeconds=null;state.WornAs=null;data.SetHalf(top,state);
        half.ResetHeldMesh();half.Hold(point);heldShell=half;
        SyncEggShells();BeginPickup(point);Save();Notify($"Removed the {half.ItemName}. E: set down; face another Tamagochi to offer.");
    }
    private string ShellRemovalHint()
    {
        var wearer=NearbyShellWearer();if(wearer==null)return "";
        var hints=new List<string>();foreach(bool top in new[]{true,false})
        {
            var pair=WornShell(wearer.Value.Id,top);if(pair==null)continue;
            hints.Add(TamagochiShellPolicy.CanRemove(pair.Half(top),pet.GardenSeconds,ShellRemovalSeconds) ? (top ? "T: Remove head shell" : "Y: Remove lower shell") : (top ? "Head shell settled" : "Lower shell settled"));
        }
        return string.Join("  |  ",hints);
    }
}

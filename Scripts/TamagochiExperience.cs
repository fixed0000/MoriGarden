using System;
using System.Linq;

namespace Mori;

internal static class TamagochiExperience
{
    internal static string AreaTitle(string area)=>WorldCatalog.Default.Areas.TryGetValue(area,out var definition) ?
        System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(definition.Title.ToLowerInvariant()) : "a quiet place";
    internal static void Study(PetState pet,DiscoveryDefinition item,bool requested,string? guide=null,TamagochiFindPlan? find=null,string? title=null)
    {
        pet.ObserveEvent(TamagochiStateEvent.DiscoveryFinished,item.Id);
        string place=AreaTitle(item.AreaId);
        var kind=guide!=null ? TamagochiMemoryKind.SharedStudy : requested ? TamagochiMemoryKind.PlayerDiscovery : TamagochiMemoryKind.IndependentStudy;
        string description=guide!=null ? $"Explored a discovery with {guide}'s guidance." : requested ? $"Studied something interesting in {place} with your encouragement." : $"Explored something interesting in {place} independently.";
        var (valence,importance)=find==null ? (.65f,.55f) : TamagochiFindReactions.Feels(find.Feeling);
        if(find!=null && title!=null)description=TamagochiFindReactions.Remembers(find.Feeling,title.ToLowerInvariant())+(guide!=null ? $" {guide} showed the way." : requested ? " You asked for it." : "");
        if(find?.Feeling==TamagochiFindFeeling.Scared)pet.ObserveEvent(TamagochiStateEvent.Frightened,item.Id);
        if(pet.History.Record(kind,item.Id,item.AreaId,description,valence,importance,place:item.Position))
            pet.History.Grow(pet,item.Id,"Curiosity",.18f);
    }
    // ---- U.7 physical experience: one record per event, bound to its place and object. ----
    // Unpleasant records with a place or object feed PlaceBias/ObjectBias (fear as memory data) and
    // decay by the common Influence rule; there is no separate fear mechanism.
    internal static TamagochiExperienceSite SiteAt(PetState state,float x,float y,float z,string? source=null,string fallbackArea="garden")=>
        new(DiscoveryMemory.ValidId(state.History.LastArea) ? state.History.LastArea : fallbackArea,new WorldPoint(x,y,z),source);
    internal static bool Excursion(PetState pet,string perch,bool flew,TamagochiExperienceSite site)=>
        pet.History.Record(TamagochiMemoryKind.Pleasant,"perch-"+perch,site.Area,
            flew ? "Climbed up high and flew back down." : "Climbed up high and looked around.",.4f,.45f,place:site.Place);
    internal static bool HardLanding(PetState pet,TamagochiExperienceSite site)=>
        pet.History.Record(TamagochiMemoryKind.Unpleasant,site.Source ?? "hard-landing",site.Area,"Landed hard after a fall.",-.45f,.5f,place:site.Place);
    internal static bool Bumped(PetState pet,TamagochiExperienceSite site)=>
        pet.History.Record(TamagochiMemoryKind.Unpleasant,site.Source ?? "rock-bump",site.Area,"Bumped into a rock while flying.",-.35f,.45f,place:site.Place);

    internal static void Together(PetState owner,string first,PetState a,string second,PetState b,TamagochiMemoryKind kind,string source,string area,bool relationship=true)
    {
        string verb=kind==TamagochiMemoryKind.SharedRest ? "Rested" : kind==TamagochiMemoryKind.Introduction ? "Became acquainted" : "Explored";
        bool added=a.History.Record(kind,source,area,$"{verb} with {b.Name}.",.6f,.65f,new[]{second});
        bool other=b.History.Record(kind,source,area,$"{verb} with {a.Name}.",.6f,.65f,new[]{first});
        if(added)a.ObserveEvent(TamagochiStateEvent.PositiveSocial,"shared-"+source,source+"@"+a.History.Seconds.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
        if(other)b.ObserveEvent(TamagochiStateEvent.PositiveSocial,"shared-"+source,source+"@"+b.History.Seconds.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
        if(added)a.History.Grow(a,source+"-"+second,"Sociability",.16f);
        if(other)b.History.Grow(b,source+"-"+first,"Sociability",.16f);
        if(!relationship || !added || !other)return;
        var link=owner.SocialLink(first,second);if(link?.Met!=true)return;
        void Credit(string id,string peer,PetState state)
        {
            int count=state.History.Events.Count(e=>e.Participants.Contains(peer) && e.Valence>.2f);
            string key="friendship-"+peer+"-"+count/5;
            if(count>=5 && state.History.GrowthSources.Count<128 && state.History.GrowthSources.Add(key))link.SetScoreFrom(id,Math.Min(100,link.ScoreFrom(id)+1));
        }
        Credit(first,second,a);Credit(second,first,b);
    }
}

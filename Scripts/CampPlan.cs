using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum CampKind { Forest,Shore,Mountain,Snow,Ruins }
public enum CampActivity { Sleep,Rest,Fireside,BesideHero,Watch,Sing,Dance,Play,Talk,Game,Called,Doze }

// Where a camp can be made. Yaw: which way the camera of the camp looks from (it stands on the +Z side of the fire).
// The three fires of the meadow exist by themselves (Campfire.Places); the others are put there for the camp.
public sealed record CampSite(string Id,string Area,string Title,CampKind Kind,float X,float Z,float Yaw,bool OwnFire=true);

public static class CampSites
{
    public static readonly IReadOnlyList<CampSite> All=new CampSite[]
    {
        new("camp/gate",WorldCatalog.Meadow,"Meadow camp",CampKind.Forest,-9.5f,17,.4f,false),
        new("camp/clearing",WorldCatalog.Meadow,"Forest camp",CampKind.Forest,-51,15.5f,2.1f,false),
        new("camp/south",WorldCatalog.Meadow,"South camp",CampKind.Forest,24,62,1.2f,false),
        new("camp/heights",WorldCatalog.Meadow,"Mountain camp",CampKind.Mountain,-51.5f,-50.5f,.15f),
        new("camp/birches",WorldCatalog.Birches,"Birch camp",CampKind.Forest,-10,0,.4f),
        new("camp/snow",WorldCatalog.SnowPass,"Snow camp",CampKind.Snow,7,17,.5f),
        new("camp/cove",WorldCatalog.Cove,"Beach camp",CampKind.Shore,3,3,1.45f),
        new("camp/greenhouse",WorldCatalog.Greenhouse,"Camp in the ruins",CampKind.Ruins,-2,3,0)
    };
    public static CampSite? Find(string? id)=>id==null ? null : All.FirstOrDefault(s=>s.Id==id);
    public static IEnumerable<CampSite> In(string area)=>All.Where(s=>s.Area==area);
}

// What a Pet knows when it chooses what to do in the camp.
public sealed record CampFacts(float Dark,bool Wet=false,bool FireFree=true,bool FriendFree=false,int Singing=0,int Dancing=0,bool SomebodySleeps=false,CampActivity? Last=null,string? Hero=null,float Sleepy=0);

// The choice itself: the shared decision engine with the needs, the character, the hour and the bond with this very hero.
public static class CampPlan
{
    public static IReadOnlyList<TamagochiOptionScore> Weigh(PetState pet,CampFacts f)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        float tired=Math.Clamp((72-pet.Energy)/72f,0,1),bored=Math.Clamp((90-pet.Fun)/90f,0,1),hungry=Math.Clamp((45-pet.Fullness)/45f,0,1),night=Math.Clamp(f.Dark,0,1),fresh=Math.Clamp((pet.Energy-20)/50f,0,1);
        bool wary=pet.WaryOf(f.Hero);float bond=Math.Clamp(pet.BondWith(f.Hero)/100f,0,1);float late=Math.Clamp(f.Sleepy,0,1);bool sleepy=late>.66f || pet.Energy<26;
        var rows=new List<TamagochiOptionScore>();
        void Add(CampActivity what,bool can,string why,float seconds,TamagochiDecisionFactors factors)
        {
            var option=new TamagochiOption(what.ToString(),null,can ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,why,seconds);
            var row=TamagochiDecisionEngine.Evaluate(option,factors);
            // Not the same thing twice in a row, except that the sleepy sleep on.
            rows.Add(f.Last==what && what!=CampActivity.Sleep ? TamagochiDecisionEngine.Evaluate(option,factors,row.BeforeRepeat*.72f) : row);
        }
        Add(CampActivity.Sleep,sleepy,sleepy ? "Tired enough" : "Not sleepy",90,new(.02f,.95f*tired,-.10f*t.Energetic,Rhythm:.10f*night+1.5f*Math.Max(0,late-.62f)));
        Add(CampActivity.Rest,true,"A mat by the tents",24,new(.07f,.30f*tired,.09f*t.Carefree-.10f*t.Energetic,Rhythm:.03f*night+.10f*late));
        Add(CampActivity.Fireside,f.FireFree,"A warm fire",45,new(.22f,.10f*tired,.10f*t.Chatty-.11f*t.Solitude-.07f*t.Energetic,Rhythm:.08f*night+(f.Wet ? .06f : 0)+.06f*late));
        Add(CampActivity.BesideHero,!wary,wary ? "Wary of this person" : "Room beside the stone",26,new(.02f,.45f*hungry,.05f*t.Kindness-.05f*t.Solitude,Preference:.30f*bond));
        Add(CampActivity.Watch,true,"A view",18,new(.10f+(wary ? .10f : 0),.05f*bored,.15f*t.Curious+.12f*t.Solitude,Rhythm:f.Wet ? -.05f : .04f*night));
        Add(CampActivity.Sing,f.Singing>0 && pet.Energy>15,f.Singing>0 ? "Has learned to sing" : "Singing not learned",20,new(.12f+.02f*f.Singing,.08f*bored,.07f*t.Chatty+.03f*t.Charm,Rhythm:(f.SomebodySleeps ? -.14f : 0)-.10f*late));
        Add(CampActivity.Dance,f.Dancing>0 && pet.Energy>42,f.Dancing>0 ? "Has learned to dance" : "Dancing not learned",14,new(.11f+.02f*f.Dancing,.10f*bored,.10f*t.Energetic+.04f*t.Charm,Rhythm:-.22f*late));
        Add(CampActivity.Play,pet.Energy>34,"Free ground",9,new(.12f*fresh,.18f*bored*fresh,.16f*t.Energetic+.05f*t.Naive,Rhythm:-.30f*late));
        Add(CampActivity.Talk,f.FriendFree,f.FriendFree ? "A friend is free" : "Nobody to talk to",20,new(.15f,.06f*bored,.15f*t.Chatty-.13f*t.Solitude+.05f*t.Kindness,Rhythm:.05f*night));
        Add(CampActivity.Game,f.FriendFree && pet.Energy>38,f.FriendFree ? "A friend is free" : "Nobody to play with",14,new(.11f*fresh,.17f*bored*fresh,.15f*t.Energetic-.09f*t.Solitude+.05f*t.Naive,Rhythm:-.30f*late));
        Add(CampActivity.Doze,late>.34f,late>.34f ? "The eyes fall shut" : "Wide awake",18,new(.02f,.20f*tired,-.05f*t.Energetic,Rhythm:.42f*late));
        return rows;
    }
    public static (CampActivity What,TamagochiDecisionSnapshot Decision) Choose(PetState pet,CampFacts facts,Random random)
    {
        var rows=Weigh(pet,facts);var picked=TamagochiDecisionEngine.PickWeighted(rows,random) ?? rows.First(r=>r.Option.ActionId==nameof(CampActivity.Watch));
        return (Enum.Parse<CampActivity>(picked.Option.ActionId),new("Camp",new(picked.Option,picked.Option.AvailabilityReason),rows));
    }
    // How the player's wish is met: the tired sleep on, who does not trust this person comes only for food.
    public static string? Refuses(PetState pet,bool asleep,bool food,string? hero=null)=>asleep ? "sleeps. Let it rest." : pet.WaryOf(hero) && !(food && pet.Fullness<80) ? "is wary of you and keeps away." : null;
    // What is said under the picture while something is done together.
    public static string Line(CampDeed deed,CampSite site,float done,string hero,bool night)
    {
        string[] lines=deed switch
        {
            CampDeed.Story=>site.Kind switch
            {
                CampKind.Shore=>new[]{hero+" tells of a shell that wanted to hear the sea.","It asked every wave. Nobody had time to answer.","Then the biggest wave of all came up, dark as the night…","…and it only wanted to say good night."},
                CampKind.Mountain=>new[]{hero+" tells of a cloud that was afraid of heights.","It held on to the top of the mountain all day.","In the evening the wind pulled, and the cloud let go…","…and found out that it could fly."},
                CampKind.Snow=>new[]{hero+" tells of somebody who followed footprints in the snow.","Round one tree, and round the next, further and further.","There was somebody walking right behind them…","…it was the same one, all the way round."},
                CampKind.Ruins=>new[]{hero+" tells of a seed that slept under the old glass.","The house got empty, and still the seed waited.","One night the roof cracked, and something cold fell in…","…rain. In the morning there was a flower."},
                _=>new[]{hero+" tells of a very small light in a very big wood.","It asked every tree the way. The trees only rustled.","Then something big moved between the trunks…","…and it was a friend, looking for the same light."}
            },
            CampDeed.Song=>new[]{hero+" claps the time, and somebody begins.","Everybody joins in as well as they can."},
            CampDeed.Fetch=>new[]{"Off for wood and water!","The bucket goes along, too.","Here they come, everybody with an armful."},
            CampDeed.Gather=>new[]{"Who finds something to build with?","Everybody looks in its own way.","One armful after another."},
            CampDeed.Build=>new[]{"Hands and paws to work!","It is growing.","A little more, and another knock."},
            CampDeed.Forage=>new[]{"Who finds something to eat?","They look under every leaf.","Something good for the bag!"},
            CampDeed.Cook=>new[]{"The pot hangs over the fire.",hero+" stirs, and it smells good.","Everybody gets a bowl.","Warm and full."},
            CampDeed.Game=>new[]{hero+" shows it: hands up, turn round, clap, jump!","Again, and faster!"},
            _=>night ? new[]{"All lie quiet and look up.","So many stars."} : new[]{"The clouds go slowly by.","One of them looks like a fruit."}
        };
        string line=lines[Math.Clamp((int)(done*lines.Length),0,lines.Length-1)];return char.ToUpperInvariant(line[0])+line[1..];
    }
    public static string Saying(CampActivity what)=>what switch
    {
        CampActivity.Sleep=>"asleep",CampActivity.Rest=>"resting",CampActivity.Fireside=>"by the fire",CampActivity.BesideHero=>"beside you",CampActivity.Watch=>"looking around",CampActivity.Sing=>"singing",
        CampActivity.Dance=>"dancing",CampActivity.Play=>"playing",CampActivity.Talk=>"talking",CampActivity.Doze=>"nodding off",CampActivity.Game=>"playing together",_=>"with you"
    };
}

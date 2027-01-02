using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// What the player can do with an evening in the camp. The number of deeds is limited; then it is time to sleep.
public enum CampDeed { Feed,Cuddle,Story,Song,Game,Sky,Fetch,Forage,Cook,Gather,Build }
public enum CampSpot { Mat,Fire,Hero,View,Floor }
// Places on the stage, seen from the side: X to the right, Z towards the camera, the fire in the middle.
public readonly record struct CampPlace(CampSpot Spot,int Index,float X,float Z)
{
    public float To(CampPlace other)=>MathF.Sqrt((X-other.X)*(X-other.X)+(Z-other.Z)*(Z-other.Z));
}
public sealed record CampBeat(CampActivity What,CampPlace Place,string? Peer=null,int Take=0,bool First=true);
public sealed record CampCast(string Id,PetState Pet,CampPlace From);

// What the camp has to live on: wood for the fire and water for the pot. Food comes from the bag, and what is found goes there.
public readonly record struct CampStock(int Wood,int Water)
{
    public const int Most=6,Meal=2;
    public static readonly CampStock Fresh=new(2,1);
    public CampStock Add(int wood,int water)=>new(Math.Clamp(Wood+wood,0,Most),Math.Clamp(Water+water,0,Most));
    // Every second deed the fire wants another log.
    public CampStock After(int used)=>used%2==0 ? Add(-1,0) : this;
    // Null: the pot can be hung up. Otherwise what is missing.
    public string? Missing(int fruit)=>Water<1 ? "There is no water for the pot." : Wood<1 ? "There is no wood for the fire." : fruit<Meal ? $"The pot needs {Meal} fruit from the bag." : null;
}
public static class CampSupplies
{
    // Too tired or too wary: it stays by the fire.
    public static bool Goes(PetState pet,float evening)=>CampScript.Sleepy(pet,evening)<.80f && pet.Energy>=15;
    // Wood and water: everybody brings an armful, and one of them the bucket.
    public static (int Wood,int Water) Fetched(IReadOnlyCollection<PetState> goers)=>(Math.Max(1,goers.Count),goers.Count>1 ? 2 : 1);
    // Food: quick legs and curious eyes find more.
    public static int Found(PetState pet,Random random)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);float able=Math.Clamp((pet.Run+pet.Swim+pet.Fly)/2400f,0,1);
        return 1+(random.NextDouble()<.22+.30*able+.24*t.Curious ? 1 : 0);
    }
}

// The evening is written beforehand: while the scene is loading and again after every long deed. Nobody thinks on the
// stage; a few rounds are laid down for everybody at once, so friends meet and places are never taken twice. When the
// player waits, the rounds begin again. Pure rules, no scene.
public static class CampScript
{
    public const int Deeds=8,Rounds=4;
    public const float RoundSeconds=17;
    public static readonly CampPlace[] Mats={new(CampSpot.Mat,0,.88f,-.52f),new(CampSpot.Mat,1,1.36f,-.38f),new(CampSpot.Mat,2,1.84f,-.24f)};
    private static readonly CampPlace[] fire={new(CampSpot.Fire,0,.80f,.34f),new(CampSpot.Fire,1,.32f,.84f),new(CampSpot.Fire,2,.38f,-.80f)};
    private static readonly CampPlace[] hero={new(CampSpot.Hero,0,-1.66f,.40f),new(CampSpot.Hero,1,-.44f,.82f)};
    private static readonly CampPlace[] view={new(CampSpot.View,0,1.44f,.80f),new(CampSpot.View,1,-1.44f,1.06f),new(CampSpot.View,2,.94f,1.26f)};
    private static readonly CampPlace[] floor={new(CampSpot.Floor,0,1.06f,.96f),new(CampSpot.Floor,1,.10f,1.36f),new(CampSpot.Floor,2,-.90f,1.36f),new(CampSpot.Floor,3,1.32f,.34f)};
    public const float Pair=.29f;
    public static IReadOnlyList<CampPlace> Places(CampSpot spot)=>spot switch { CampSpot.Mat=>Mats,CampSpot.Fire=>fire,CampSpot.Hero=>hero,CampSpot.View=>view,_=>floor };
    public static CampSpot SpotFor(CampActivity what)=>what switch
    {
        CampActivity.Sleep or CampActivity.Rest=>CampSpot.Mat,CampActivity.Fireside or CampActivity.Doze=>CampSpot.Fire,CampActivity.BesideHero=>CampSpot.Hero,CampActivity.Watch=>CampSpot.View,_=>CampSpot.Floor
    };
    public static bool Long(CampDeed deed)=>deed is not (CampDeed.Feed or CampDeed.Cuddle);
    public static float Evening(int used)=>Math.Clamp(used/(float)Deeds,0,1);
    // How sleepy: the hour of the evening, what was left of its strength before, and its temper.
    public static float Sleepy(PetState pet,float evening)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.72f*evening+.55f*(1-Math.Clamp(pet.Energy/100,0,1))-.09f*t.Energetic*(1-.5f*evening)+(pet.Stage==PetState.Child ? .05f : 0),0,1);
    }
    public static float Pace(PetState pet,bool running,float sleepy)=>TamagochiPlayerCall.Pace(pet.Run,pet.RunAbility,running && sleepy<.4f)*(1-.32f*sleepy);

    // feels: how one Pet feels about another, -100..100.
    public static List<Dictionary<string,CampBeat>> Write(IReadOnlyList<CampCast> cast,Func<string,string,float> feels,float evening,float dark,bool wet,string hero,Random random)
    {
        var rounds=new List<Dictionary<string,CampBeat>>();var at=cast.ToDictionary(c=>c.Id,c=>c.From);var last=new Dictionary<string,CampActivity>();var abed=new HashSet<string>();
        for(int r=0;r<Rounds;r++)
        {
            var round=new Dictionary<string,CampBeat>();var taken=new List<(string Id,CampPlace At)>();
            foreach(string id in abed){var bed=Mats[Bed(cast,id)];round[id]=new(CampActivity.Sleep,bed);taken.Add((id,bed));}
            foreach(var actor in cast.OrderBy(_=>random.Next()).ToArray())
            {
                if(round.ContainsKey(actor.Id))continue;
                var pet=actor.Pet;float sleepy=Sleepy(pet,Math.Min(1,evening+.02f*r));
                var friend=cast.Where(c=>c!=actor && !round.ContainsKey(c.Id) && feels(actor.Id,c.Id)>=0 && feels(c.Id,actor.Id)>=0 && Sleepy(c.Pet,evening)<.7f).OrderByDescending(c=>feels(actor.Id,c.Id)+20*random.NextDouble()).FirstOrDefault();
                var facts=new CampFacts(dark,wet,true,friend!=null,TamagochiCreativeSkills.Level(pet,TamagochiCreativeSkills.Singing),TamagochiCreativeSkills.Level(pet,TamagochiCreativeSkills.Dancing),abed.Count>0,last.TryGetValue(actor.Id,out var was) ? was : null,hero,sleepy);
                var what=CampPlan.Choose(pet,facts,random).What;
                // At the end of the evening nobody has the strength for more: the calm ones nod off, the others drop on the mat.
                if(sleepy>.74f && what is not (CampActivity.Sleep or CampActivity.Rest or CampActivity.Doze or CampActivity.BesideHero))what=random.NextDouble()<.62 ? CampActivity.Doze : CampActivity.Sleep;
                // Two songs at once are only noise.
                if(what==CampActivity.Sing && round.Values.Any(b=>b.What==CampActivity.Sing))what=CampActivity.Fireside;
                if(what is CampActivity.Talk or CampActivity.Game && friend!=null && Find(cast,actor,CampSpot.Floor,at,taken,feels,.95f,random) is {} ground)
                {
                    int take=random.Next(100);round[actor.Id]=new(what,ground with { X=ground.X-Pair },friend.Id,take);round[friend.Id]=new(what,ground with { X=ground.X+Pair },actor.Id,take,false);
                    foreach(string id in new[]{actor.Id,friend.Id}){at[id]=round[id].Place;taken.Add((id,at[id]));last[id]=what;}
                    continue;
                }
                if(what is CampActivity.Talk or CampActivity.Game)what=CampActivity.Watch;
                if(what is CampActivity.Sleep or CampActivity.Rest)
                {
                    var bed=Mats[Bed(cast,actor.Id)];if(what==CampActivity.Sleep)abed.Add(actor.Id);
                    round[actor.Id]=new(what,bed,Take:random.Next(100));at[actor.Id]=bed;taken.Add((actor.Id,bed));last[actor.Id]=what;continue;
                }
                var place=Find(cast,actor,SpotFor(what),at,taken,feels,.62f,random);
                if(place==null){what=CampActivity.Watch;place=Find(cast,actor,CampSpot.View,at,taken,feels,.62f,random) ?? Mats[Bed(cast,actor.Id)];if(place.Value.Spot==CampSpot.Mat)what=CampActivity.Rest;}
                round[actor.Id]=new(what,place.Value,Take:random.Next(100));at[actor.Id]=place.Value;taken.Add((actor.Id,place.Value));last[actor.Id]=what;
            }
            rounds.Add(round);
        }
        return rounds;
    }
    private static int Bed(IReadOnlyList<CampCast> cast,string id){for(int i=0;i<cast.Count;i++)if(cast[i].Id==id)return i%Mats.Length;return 0;}
    // A free place of this kind: not beside somebody it cannot stand, and for slow legs not at the other end.
    private static CampPlace? Find(IReadOnlyList<CampCast> cast,CampCast actor,CampSpot spot,Dictionary<string,CampPlace> at,List<(string Id,CampPlace At)> taken,Func<string,string,float> feels,float room,Random random)
    {
        float reach=Pace(actor.Pet,false,.3f)*9;
        return Places(spot).Where(p=>taken.All(t=>t.At.To(p)>=room)).Select(p=>(CampPlace?)p)
            .OrderBy(p=>Math.Max(0,at[actor.Id].To(p!.Value)-reach)*3+taken.Count(t=>feels(actor.Id,t.Id)<0 && t.At.To(p.Value)<1.4f)*4+random.NextDouble()).FirstOrDefault();
    }
}

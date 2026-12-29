using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum KarateStyle { Balanced,Aggressive,Defensive,Cautious,Swift,Power,Counter }

// How somebody fights: which action it prefers and how long it thinks. It never touches what a blow does: damage, health,
// speed, defence and Zeal come from the abilities alone (TamagochiKarate). 1 is the behaviour without any style.
public readonly record struct KarateManner(float Attack,float Guard,float Dodge,float Retreat,float Wait,float Pause,float Counter,float Heavy,float Distance)
{
    // Attack..Wait: weights of the choice. Pause: length of a wait. Counter: answers a blow that was blocked or avoided.
    // Heavy: +1 always the heavy blows, -1 always the quick ones. Distance: stays out of reach and looks for an opening.
    public static readonly KarateManner Plain=new(1,1,1,1,1,1,0,0,0);
    internal static KarateManner Mix(IEnumerable<(KarateManner Manner,float Share)> parts)
    {
        float total=0,a=0,g=0,d=0,r=0,w=0,p=0,c=0,h=0,o=0;
        foreach(var (m,s) in parts){total+=s;a+=m.Attack*s;g+=m.Guard*s;d+=m.Dodge*s;r+=m.Retreat*s;w+=m.Wait*s;p+=m.Pause*s;c+=m.Counter*s;h+=m.Heavy*s;o+=m.Distance*s;}
        return total<=0 ? Plain : new(a/total,g/total,d/total,r/total,w/total,p/total,c/total,h/total,o/total);
    }
}

public static class KarateStyles
{
    public static readonly KarateStyle[] All={KarateStyle.Aggressive,KarateStyle.Defensive,KarateStyle.Cautious,KarateStyle.Swift,KarateStyle.Power,KarateStyle.Counter};
    public static KarateManner Of(KarateStyle style)=>style switch
    {
        KarateStyle.Aggressive=>new(1.7f,.45f,.75f,.1f,.2f,.5f,.10f,.10f,0),
        KarateStyle.Defensive=>new(.88f,3.1f,.7f,1,.9f,1,.25f,0,0),
        KarateStyle.Cautious=>new(.8f,1.2f,1,4,1.5f,1.3f,.15f,.1f,.6f),
        KarateStyle.Swift=>new(.8f,.2f,1.5f,1.2f,1,1.1f,0,-.6f,0),
        KarateStyle.Power=>new(1.45f,1.3f,.70f,.3f,.6f,.6f,.20f,.70f,0),
        KarateStyle.Counter=>new(.30f,1.25f,.70f,1.2f,2.4f,1.2f,.75f,0,.10f),
        _=>KarateManner.Plain
    };
    public static string Note(KarateStyle style)=>style switch
    {
        KarateStyle.Aggressive=>"Attacks without a pause and hardly guards.",
        KarateStyle.Defensive=>"Keeps its paws up and lets the blows come.",
        KarateStyle.Cautious=>"Stays out of reach and waits for an opening.",
        KarateStyle.Swift=>"Quick light blows and many sidesteps.",
        KarateStyle.Power=>"Goes forward with heavy blows.",
        KarateStyle.Counter=>"Lets the other one miss and answers at once.",
        _=>"No habit of its own: a little of everything."
    };
    private static float Unit(float value)=>Math.Clamp(value,-1,1);

    // How much of every style there is in a Pet: its character, and what it is good at compared with its other abilities.
    // Two Pets with the same points and another character fight differently, and the other way round.
    public static Dictionary<KarateStyle,float> Leanings(PetState pet)
    {
        var p=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);var temper=TamagochiConflictPolicy.Temper(pet);
        float run=pet.RunAbility/990f,fly=pet.FlyAbility/990f,swim=pet.SwimAbility/990f,power=pet.PowerAbility/990f,stamina=pet.StaminaAbility/990f,wit=pet.IntelligenceAbility/990f,mean=(run+fly+swim+power+stamina)/5;
        float Best(float ability)=>Unit((ability-mean)*2.2f);
        float bold=Unit(pet.Aggressiveness/100f),eager=Unit(pet.Initiative/990f*2-1)*(pet.Initiative>0 ? 1 : 0);
        return new()
        {
            [KarateStyle.Aggressive]=.95f*bold+.35f*p.Energetic+.25f*eager-.25f*p.Kindness,
            [KarateStyle.Defensive]=.80f*Best(swim)+.35f*Best(stamina)-.35f*bold+.30f*p.Regain,
            [KarateStyle.Cautious]=1.3f*(temper.Timid-.22f)+.25f*p.Solitude-.35f*bold-.25f*p.Naive,
            [KarateStyle.Swift]=.85f*Best(run)+.35f*Best(fly)+.35f*p.Energetic+.25f*p.Fickle,
            [KarateStyle.Power]=1.05f*Best(power)+.20f*bold+.25f*p.Vitality,
            [KarateStyle.Counter]=.85f*Math.Max(0,wit-.35f)+.65f*Best(fly)+.35f*p.Skillful-.30f*bold-.15f*p.Energetic
        };
    }
    private const float Least=.14f;
    public static KarateStyle StyleOf(PetState pet){var best=Leanings(pet).OrderByDescending(l=>l.Value).First();return best.Value>Least ? best.Key : KarateStyle.Balanced;}
    public static KarateManner Of(PetState pet)=>KarateManner.Mix(new[]{(KarateManner.Plain,.30f)}.Concat(Leanings(pet).Where(l=>l.Value>Least).Select(l=>(Of(l.Key),l.Value*1.6f*l.Value+.4f*(l.Value-Least)))));

    // The state of the moment on top of the habit: wounds, Zeal, tiredness and mood change what a fighter dares to do.
    internal static KarateManner Now(KarateFighter f)
    {
        var m=f.Manner;var temper=f.Temper;
        float hurt=Math.Clamp((.5f-f.Health/f.MaxHealth)/.5f,0,1),weary=Math.Clamp((40-f.Zeal)/40,0,1),tired=Math.Clamp((60-f.Pet.Energy)/60,0,1),low=Math.Clamp((45-f.Pet.Joy)/45,0,1),wit=f.Pet.IntelligenceAbility/990f;
        // A wounded timid one covers itself, an irritable one strikes all the harder.
        float shy=hurt*temper.Timid*2,wild=hurt*temper.Irritable;
        return m with
        {
            Attack=m.Attack*(1+.6f*wild)/(1+.8f*shy)*(1-.25f*low),
            Guard=m.Guard*(1+1.4f*shy+.5f*low),
            Dodge=m.Dodge*(1+.6f*shy)*(1-.5f*tired),
            Retreat=m.Retreat*(1+5*shy),
            // The clever ones save what Zeal is left instead of wasting it on a miss.
            Wait=m.Wait*(1+3*weary*wit+1.2f*tired),
            Pause=m.Pause*(1+.6f*tired+.25f*low),
            Counter=Math.Clamp(m.Counter*(1-.4f*tired),0,1)
        };
    }
}

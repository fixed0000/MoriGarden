using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// What two Pets who already know each other do when they meet: twelve ways, from a polite bow to a clapping game.
public enum MeetingKind { Wave,Bow,HighFive,PatACake,NoseTouch,Secret,Twirl,Copycat,Comfort,ShowOff,Flower,WhoIsTaller }

// The choice, without the engine. It follows how fond they are of each other, their characters and their moods, and it
// draws from a hash of its own: no decision of the garden is moved by it, and nothing about it is saved.
internal static class TamagochiMeetings
{
    internal static float Seconds(MeetingKind kind)=>kind switch
    {
        MeetingKind.Wave=>2,MeetingKind.Bow=>2.2f,MeetingKind.HighFive=>2.3f,MeetingKind.NoseTouch=>2.6f,MeetingKind.Twirl=>2.4f,MeetingKind.PatACake=>3.2f,_=>3
    };
    internal static IReadOnlyList<(MeetingKind Kind,float Weight)> Weights(PetState a,PetState b,float fondness)
    {
        var x=TamagochiPersonalityActivityWeights.Normalize(a.Personality);var y=TamagochiPersonalityActivityWeights.Normalize(b.Personality);
        float energetic=(x.Energetic+y.Energetic)/2,chatty=(x.Chatty+y.Chatty)/2,curious=(x.Curious+y.Curious)/2,solitude=(x.Solitude+y.Solitude)/2;
        float glad=Math.Min(a.Mood.Snapshot.Valence,b.Mood.Snapshot.Valence),low=glad;float near=Math.Clamp(fondness/100,-1,1);
        // After a quarrel nobody jumps for joy: a bow, at most a wave.
        if(near<0)return new[]{(MeetingKind.Bow,3f),(MeetingKind.Wave,1f)};
        float W(float value)=>Math.Clamp(value,0,4);
        return new[]
        {
            (MeetingKind.Wave,W(1.1f-.5f*near)),
            (MeetingKind.Bow,W(.7f-.9f*near+.4f*solitude)),
            (MeetingKind.HighFive,W(near<.15f ? 0 : .7f+.9f*energetic+.3f*glad)),
            (MeetingKind.PatACake,W(near<.35f ? 0 : .7f+.6f*energetic+.5f*near)),
            (MeetingKind.NoseTouch,W(near<.45f ? 0 : 1.5f*near-.3f*energetic)),
            (MeetingKind.Secret,W(near<.25f ? 0 : .6f+.9f*chatty)),
            (MeetingKind.Twirl,W(near<.20f || glad<.05f ? 0 : .4f+1.1f*glad+.5f*energetic)),
            (MeetingKind.Copycat,W(near<.10f ? 0 : .55f+.9f*curious)),
            (MeetingKind.Comfort,W(near<.10f || low>-.12f ? 0 : 2.2f)),
            (MeetingKind.Flower,W(near<.30f ? 0 : .35f+.8f*near+.5f*(x.Kindness+y.Kindness)/2)),
            (MeetingKind.WhoIsTaller,W(near<.15f ? 0 : .35f+.5f*curious+.4f*energetic)),
            (MeetingKind.ShowOff,W(near<.05f ? 0 : .35f+Math.Max(a.PowerAbility,b.PowerAbility)/990f*.8f))
        }.Where(w=>w.Item2>.001f).ToArray();
    }
    internal static MeetingKind Choose(string first,PetState a,string second,PetState b,float fondness,int meeting,MeetingKind? last=null)
    {
        uint hash=2166136261;foreach(char c in string.CompareOrdinal(first,second)<0 ? first+"|"+second+"#"+meeting : second+"|"+first+"#"+meeting)hash=(hash^c)*16777619;
        hash^=hash>>15;hash*=2246822519;hash^=hash>>13;
        // Not the same twice running, if there is anything else.
        var all=Weights(a,b,fondness);var offered=all.Where(w=>w.Kind!=last).ToArray();if(offered.Length==0)offered=all.ToArray();
        float at=hash/(float)uint.MaxValue*offered.Sum(w=>w.Weight);foreach(var (kind,weight) in offered){at-=weight;if(at<=0)return kind;}return offered[^1].Kind;
    }
}

using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Read-only social metrics for the long garden simulations (before/after comparisons).
// It samples the executors' own Uses() flags and counters; it never draws random values
// or changes game state.
public partial class GardenGame
{
    private sealed class SocialSimProbe
    {
        private readonly Dictionary<string,int> entries=new(),frames=new();
        private readonly HashSet<string> using_=new();
        private readonly List<string> timeline=new();private int tick;
        // U.7: partners of every shared session (type + sorted participants), counted once per session.
        private readonly SortedDictionary<string,int> partners=new(System.StringComparer.Ordinal);
        private readonly HashSet<System.Guid> seenSessions=new();
        internal static string PairKey(string type,IEnumerable<string> ids)=>type+":"+string.Join("+",ids.OrderBy(i=>i,System.StringComparer.Ordinal));
        internal void Sample(GardenGame game)
        {
            tick++;var actors=new List<(string Id,CharacterBody3D Actor)>{("main",game.friend)};
            if(game.sharedSessions!=null)
                foreach(var session in game.sharedSessions.Active)
                    if(session.Members.Count>1 && seenSessions.Add(session.Id)){string key=PairKey(session.Type,session.Members.Select(m=>m.TamagochiId));partners[key]=partners.GetValueOrDefault(key)+1;}
            actors.AddRange(game.world.GetChildren().OfType<GardenEgg>().Where(e=>e.Data.Hatched).Select(e=>(e.Data.Id,(CharacterBody3D)e)));
            foreach(var (id,actor) in actors)
            foreach(var (name,uses) in new (string,bool)[]{("Introduction",game.introductions.Uses(actor)),("Ball",game.ballGame.Uses(actor)),
                ("Music",game.musicGroup.Uses(actor)),("Greeting",game.casualSocial.Uses(actor)),("Tag",game.tag.Uses(actor)),("Together",game.together.Uses(actor)),("Conflict",game.conflicts.Uses(actor)),("Walk",game.companionWalk.Uses(actor)),("SharedRest",game.sharedRest.Uses(actor))})
            {
                string key=name+"/"+id;
                if(uses){frames[name]=frames.GetValueOrDefault(name)+1;if(using_.Add(key)){entries[name]=entries.GetValueOrDefault(name)+1;if(timeline.Count<60)timeline.Add(tick+":"+key);}}
                else using_.Remove(key);
            }
        }
        internal object Result(GardenGame game,float frameSeconds)=>new
        {
            ParticipantEntries=entries,Timeline=timeline,
            Partners=partners,
            MemoryKinds=new[]{game.pet}.Concat(game.pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)).SelectMany(p=>p.History.Events)
                .GroupBy(e=>e.Kind.ToString()).OrderBy(g=>g.Key,System.StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>new{Records=g.Count(),Occurrences=g.Sum(e=>e.Occurrences)}),
            Relationships=game.pet.SocialLinks.OrderBy(l=>l.First,System.StringComparer.Ordinal).ThenBy(l=>l.Second,System.StringComparer.Ordinal)
                .Select(l=>new{Pair=l.First+"+"+l.Second,Forward=l.ScoreFrom(l.First),Reverse=l.ScoreFrom(l.Second),l.Met,l.Partner}).ToArray(),
            ParticipantSeconds=frames.ToDictionary(p=>p.Key,p=>p.Value*frameSeconds),
            Ball=new{game.ballGame.SessionsStarted,game.ballGame.GroundSessions,game.ballGame.TossSessions,game.ballGame.Invitations,game.ballGame.Accepted,
                game.ballGame.Refused,game.ballGame.SoloCompleted,game.ballGame.SharedCompleted,game.ballGame.RepeatedThinking},
            Tag=new{game.tag.Starts,game.tag.Completed,game.tag.Touches},
            Reconciliation=new{game.PeaceOccasions,game.conflicts.PeaceWalks,game.conflicts.PeaceMeetings,game.conflicts.MadeUp,Declined=game.conflicts.PeaceDeclined,Unfinished=game.conflicts.PeaceInterrupted,Answers=game.conflicts.ByAnswer,Open=game.pet.SocialLinks.Count(l=>l.Grievance!=null)},
            Conflict=new{game.ConflictOccasions,game.conflicts.Wishes,Refusals=game.socialReactions.Refused,game.conflicts.Started,game.conflicts.Quarrels,game.conflicts.Settled,game.conflicts.Interrupted,Causes=game.conflicts.ByCause,Replies=game.conflicts.ByReply},
            Walk=new{game.companionWalk.Completed,game.companionWalk.Cancelled},
            SharedRest=new{game.sharedRest.Completed,game.sharedRest.Cancelled},
            Greeting=new{game.casualSocial.Runtime.Successful,game.casualSocial.Runtime.Cancelled},
            Introduced=game.pet.SocialLinks.Count(l=>l.Introduced),
            Reservations=game.Reservations.Metrics(),
            Sessions=game.sharedSessions?.Metrics(),
            Music=new{game.musicGroup.Joins,game.musicGroup.Handovers},
            LegacySocialCancels=game.LegacySocialCancels,
            LegacySharedFrames=new[]{game.MainActivity.LegacySharedFrames}.Concat(game.GardenResidents.Select(e=>e.ActivityAdapter.LegacySharedFrames)).Sum(),
            Lifecycle=new[]{game.pet}.Concat(game.pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!))
                .Select(p=>new{p.Name,Starts=p.GardenActivity?.Lifecycle?.ConfirmedStarts,Results=p.GardenActivity?.Lifecycle?.Results}).ToArray()
        };
    }
}

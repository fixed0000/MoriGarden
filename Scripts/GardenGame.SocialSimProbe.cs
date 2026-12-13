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
        internal void Sample(GardenGame game)
        {
            tick++;var actors=new List<(string Id,CharacterBody3D Actor)>{("main",game.friend)};
            actors.AddRange(game.world.GetChildren().OfType<GardenEgg>().Where(e=>e.Data.Hatched).Select(e=>(e.Data.Id,(CharacterBody3D)e)));
            foreach(var (id,actor) in actors)
            foreach(var (name,uses) in new (string,bool)[]{("Introduction",game.introductions.Uses(actor)),("Ball",game.ballGame.Uses(actor)),
                ("Music",game.musicGroup.Uses(actor)),("Greeting",game.casualSocial.Uses(actor)),("Walk",game.companionWalk.Uses(actor)),("SharedRest",game.sharedRest.Uses(actor))})
            {
                string key=name+"/"+id;
                if(uses){frames[name]=frames.GetValueOrDefault(name)+1;if(using_.Add(key)){entries[name]=entries.GetValueOrDefault(name)+1;if(timeline.Count<60)timeline.Add(tick+":"+key);}}
                else using_.Remove(key);
            }
        }
        internal object Result(GardenGame game,float frameSeconds)=>new
        {
            ParticipantEntries=entries,Timeline=timeline,
            ParticipantSeconds=frames.ToDictionary(p=>p.Key,p=>p.Value*frameSeconds),
            Ball=new{game.ballGame.SessionsStarted,game.ballGame.GroundSessions,game.ballGame.TossSessions,game.ballGame.Invitations,game.ballGame.Accepted,
                game.ballGame.Refused,game.ballGame.SoloCompleted,game.ballGame.SharedCompleted,game.ballGame.RepeatedThinking},
            Walk=new{game.companionWalk.Completed,game.companionWalk.Cancelled},
            SharedRest=new{game.sharedRest.Completed,game.sharedRest.Cancelled},
            Greeting=new{game.casualSocial.Runtime.Successful,game.casualSocial.Runtime.Cancelled},
            Introduced=game.pet.SocialLinks.Count(l=>l.Introduced),
            Reservations=game.Reservations.Metrics(),
            Sessions=game.sharedSessions?.Metrics(),
            Music=new{game.musicGroup.Joins,game.musicGroup.Handovers},
            LegacySocialCancels=game.LegacySocialCancels,
            LegacySharedFrames=new[]{game.MainActivity.LegacySharedFrames}.Concat(game.GardenResidents.Select(e=>e.ActivityAdapter.LegacySharedFrames)).Sum(),
            Lifecycle=new[]{game.pet}.Concat(game.pet.GardenEggs.Where(e=>e.Chao!=null).Select(e=>e.Chao!))
                .Select(p=>new{p.Name,Starts=p.GardenActivity?.Lifecycle?.ConfirmedStarts,Results=p.GardenActivity?.Lifecycle?.Results}).ToArray()
        };
    }
}

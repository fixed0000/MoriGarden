using Godot;

namespace Mori;

internal static class DiscoveryPresentation
{
    // The one player-facing name of a research object: node names are internal.
    internal static string Title(DiscoveryInterest item)
    {
        string id=item.Definition.Id;
        if(item.Interaction is WildAnimal animal)return animal.Species.Name;
        if(item.Interaction is BerryBush bush)return bush.Title;
        if(item.Interaction is Campfire fire)return fire.Title;
        if(item.GetParent() is PuzzleElement element)return element.Kind switch
        {
            PuzzleElementKind.Switch=>"Lever",PuzzleElementKind.Rotary=>"Valve wheel",PuzzleElementKind.Plate=>"Pressure plate",_=>"Reset button"
        };
        return MeadowDiscoveries.Find(id)?.Title ?? item.Definition.Kind switch
        {
            DiscoveryKind.Plant=>"Plant",DiscoveryKind.Stone=>"Stone",DiscoveryKind.Shelter=>"Hideout",DiscoveryKind.Vista=>"View",
            DiscoveryKind.Water=>"Water",DiscoveryKind.Sound=>"Sound",DiscoveryKind.Hidden=>"Hidden thing",DiscoveryKind.Animal=>"Animal",_=>"Find"
        };
    }
    internal static string Doing(DiscoverySession session)
    {
        if(session.Item.Interaction?.Doing(session.Pet.Pet.State) is {} doing)return doing;
        if(session.Item.Interaction!=null)return session.Item.Definition.Kind==DiscoveryKind.Animal ? "Says hello" : "Tries the mechanism";
        return session.Find is {} find ? ChaoFindReactions.Doing(ChaoFindPlan.At(find.Examine,session.PhaseTime).Beat.Gesture) : "Studies it";
    }
    internal static string Label(DiscoverySession session)
    {
        if(session.Item.Interaction is Campfire {Seated:>0} fire)return fire.Title+"\n"+fire.Headline;
        string phase=session.Phase switch
        {
            DiscoveryPhase.Notice=>session.Requested ? "Came because you asked" : session.Novel ? "Noticed something new!" : "Noticed it",
            DiscoveryPhase.Think=>"Thinks about it",
            DiscoveryPhase.Travel=>"Goes to look",
            DiscoveryPhase.Inspect=>Doing(session),
            DiscoveryPhase.Observe=>"Watches from a distance",
            _=>session.Result ?? "Nothing came of it"
        };
        string who=session.Pet.Pet.State.Name+(session.Guide is {} guide ? " ← "+guide.Pet.State.Name : "");
        return Title(session.Item)+" · "+who+"\n"+phase;
    }
    internal static void Clear(DiscoverySession session)
    {
        // Cut short in the middle of it: whatever is still in the paws is let go.
        session.Item.Interaction?.EndPose(session.Pet);
        ChaoThought.Clear(session.Pet.Art,session.Pet.Pet.State,session);
        if(ImportedChao.ShowsFind(session.Pet.Art,session))ImportedChao.EndFindPose(session.Pet.Art,session);
        session.Pet.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(session.AttentionOwner,null,false);
        ImportedChao.ReleaseAttention(session.Pet.Art,session.AttentionOwner);
    }
    internal static void Look(ExpeditionCompanion pet,Vector3 target,float dt)
    {
        pet.Face(target,dt);
        ImportedChao.Attend(pet.Art,pet,target,80,action:pet.Action);
    }
    internal static void Pose(DiscoverySession session,Vector3 player,float dt)
    {
        var pet=session.Pet;var item=session.Item;
        if(!GodotObject.IsInstanceValid(item))return;
        var orb=pet.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb);
        if(session.Phase!=DiscoveryPhase.Inspect)item.Interaction?.EndPose(pet);
        if(session.Phase==DiscoveryPhase.Travel)
        {
            ImportedChao.Express(pet.Art,session,ChaoExpression.Curious,.3f,action:session.Action);
            ImportedChao.Attend(pet.Art,session.AttentionOwner,item.LookPoint,80,action:session.Action);
            return;
        }
        var target=session.Phase is DiscoveryPhase.CallPlayer or DiscoveryPhase.Acknowledge || session.Phase==DiscoveryPhase.AwaitPlayer && session.PhaseTime%6>3 ? player+Vector3.Up :
            session.PeerLook is {} peer && session.Age<session.PeerLookUntil ? peer : item.LookPoint;
        pet.Face(target,dt*(session.Phase is DiscoveryPhase.Inspect or DiscoveryPhase.React ? 2 : 1));
        ImportedChao.Attend(pet.Art,session.AttentionOwner,target,80,action:session.Action);
        void Act(ChaoFindGesture gesture,float time,float seconds)
        {
            // The gesture moves the head itself.
            ImportedChao.ReleaseAttention(pet.Art,session.AttentionOwner);
            ImportedChao.FindPose(pet.Art,session,gesture,time,seconds,session.Action);
            if(ImportedChao.FindSound(gesture,time-dt,time) is {} cue)ChaoSounds.Play(pet.Art,cue);
            item.Answer(gesture,time,dt);
        }
        void Play(System.Collections.Generic.IReadOnlyList<ChaoFindBeat> beats)
        {
            var (beat,time,_)=ChaoFindPlan.At(beats,session.PhaseTime);
            Act(beat.Gesture,time,beat.Seconds);
        }
        void Plain(ChaoExpression face)=>ImportedChao.Express(pet.Art,session,face,.3f,action:session.Action);
        switch(session.Phase)
        {
            case DiscoveryPhase.Notice:
                orb?.SetIdea(session.AttentionOwner,session.Novel ? "!" : null,false,session.Action);
                Act(ChaoFindGesture.Spot,session.PhaseTime,1.5f);break;
            case DiscoveryPhase.Think: Plain(ChaoExpression.Curious);ChaoThought.Present(pet.Art,pet.Pet.State,session);break;
            case DiscoveryPhase.Inspect:
                if(item.Interaction?.Draw(session,dt)==true)break;
                if(item.Interaction?.Gesture(pet,session.PhaseTime) is {} way_)Act(way_.Gesture,way_.Time,way_.Seconds);
                else if(item.Interaction!=null && !(item.Definition.Kind==DiscoveryKind.Animal && session.PhaseTime<2.4f)){Plain(ChaoExpression.Focused);item.Interaction.Pose(pet,session.PhaseTime);}
                else if(session.Find is {} way)Play(way.Examine);
                else Plain(ChaoExpression.Focused);
                break;
            case DiscoveryPhase.Observe: Act(ChaoFindGesture.Watch,session.PhaseTime,7);break;
            case DiscoveryPhase.React:
                if(session.Find is not {} find){Plain(ChaoExpression.Curious);break;}
                orb?.SetIdea(session.AttentionOwner,Glyph(find.Feeling),find.Feeling is ChaoFindFeeling.Loves or ChaoFindFeeling.Likes or ChaoFindFeeling.Proud,session.Action);
                Play(find.Verdict);break;
            case DiscoveryPhase.CallPlayer: orb?.SetIdea(session.AttentionOwner,"!",true,session.Action);Act(ChaoFindGesture.Wave,session.PhaseTime,2);break;
            case DiscoveryPhase.AwaitPlayer: Act(ChaoFindGesture.Smile,session.PhaseTime,10);break;
            case DiscoveryPhase.Acknowledge: orb?.SetIdea(session.AttentionOwner,"♥",true,session.Action);Act(ChaoFindGesture.Cheer,session.PhaseTime,2);break;
            case DiscoveryPhase.Settle: ImportedChao.EndFindPose(pet.Art,session);break;
        }
    }
    private static string? Glyph(ChaoFindFeeling feeling)=>feeling switch
    {
        ChaoFindFeeling.Loves=>"♥",ChaoFindFeeling.Amazed or ChaoFindFeeling.Proud=>"!",ChaoFindFeeling.Unsure or ChaoFindFeeling.Puzzled=>"?",
        ChaoFindFeeling.Dislikes or ChaoFindFeeling.Scared=>"spring",_=>null
    };
}

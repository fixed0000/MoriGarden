using Godot;

namespace Mori;

internal static class DiscoveryPresentation
{
    internal static string Label(DiscoverySession session)
    {
        string phase=session.Phase switch
        {
            DiscoveryPhase.Notice=>"Заметил",
            DiscoveryPhase.Think=>"Размышляет",
            DiscoveryPhase.Travel=>"Подходит",
            DiscoveryPhase.Inspect=>"Исследует",
            DiscoveryPhase.Observe=>"Наблюдает",
            DiscoveryPhase.React when !session.Completed=>"Не удалось",
            _=>session.Completed ? "Завершил исследование" : "Завершает наблюдение"
        };
        return session.Item.Name+" · "+session.Pet.Pet.State.Name+"\n"+phase;
    }
    internal static void Clear(DiscoverySession session)
    {
        ChaoThought.Clear(session.Pet.Art,session.Pet.Pet.State,session);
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
        ImportedChao.Express(pet.Art,session,session.Phase switch { DiscoveryPhase.Notice=>session.Novel ? ChaoExpression.Surprised : ChaoExpression.Curious,
            DiscoveryPhase.Think=>ChaoExpression.Curious,DiscoveryPhase.Inspect=>ChaoExpression.Focused,
            DiscoveryPhase.React when !session.Completed=>ChaoExpression.Curious,
            DiscoveryPhase.React or DiscoveryPhase.Acknowledge=>ChaoExpression.Delighted,
            _=>ChaoExpression.Neutral },.3f,action:session.Action);
        if(session.Phase!=DiscoveryPhase.Inspect)item.Interaction?.EndPose(pet);
        if(session.Phase==DiscoveryPhase.Travel)
        {
            ImportedChao.Attend(pet.Art,session.AttentionOwner,item.LookPoint,80,action:session.Action);
            return;
        }
        var target=session.Phase==DiscoveryPhase.CallPlayer ? player+Vector3.Up : session.PeerLook is {} peer && session.Age<session.PeerLookUntil ? peer : item.LookPoint;
        pet.Face(target,dt);
        ImportedChao.Attend(pet.Art,session.AttentionOwner,target,80,action:session.Action);
        switch(session.Phase)
        {
            case DiscoveryPhase.Notice: orb?.SetIdea(session.AttentionOwner,session.Novel ? "!" : null,false,session.Action);break;
            case DiscoveryPhase.Think: ChaoThought.Present(pet.Art,pet.Pet.State,session);break;
            case DiscoveryPhase.Inspect:
                if(item.Interaction!=null)item.Interaction.Pose(pet,session.PhaseTime);
                else if((item.Definition.Reactions & DiscoveryReaction.Touch)!=0)
                    ImportedChao.ReceivePose(pet.Art,Mathf.Sin(Mathf.Min(session.PhaseTime/4,1)*Mathf.Pi)*.7f);
                break;
            case DiscoveryPhase.React: orb?.SetIdea(session.AttentionOwner,session.Novel ? "!" : null,true,session.Action);break;
            case DiscoveryPhase.CallPlayer: orb?.SetIdea(session.AttentionOwner,"!",true,session.Action);break;
            case DiscoveryPhase.AwaitPlayer:
                if(session.PhaseTime%6>3)
                {
                    pet.Face(player+Vector3.Up,dt);
                    ImportedChao.Attend(pet.Art,session.AttentionOwner,player+Vector3.Up,80,action:session.Action);
                }
                break;
            case DiscoveryPhase.Acknowledge: orb?.SetIdea(session.AttentionOwner,"!",true,session.Action);break;
        }
    }
}

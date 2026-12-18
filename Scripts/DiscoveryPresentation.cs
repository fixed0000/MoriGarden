using Godot;

namespace Mori;

internal static class DiscoveryPresentation
{
    // One reusable manner per object, derived from its declared reactions: touch, lean in, listen or watch.
    internal enum Manner { Mechanism, Touch, Lean, Listen, Watch }
    internal static Manner MannerOf(DiscoveryInterest item)
    {
        var r=item.Definition.Reactions;
        return item.Interaction!=null ? Manner.Mechanism : (r & DiscoveryReaction.Touch)!=0 ? Manner.Touch :
            (r & DiscoveryReaction.Inspect)!=0 ? Manner.Lean : (r & DiscoveryReaction.Listen)!=0 ? Manner.Listen : Manner.Watch;
    }
    // The one player-facing name of a research object: node names are internal.
    internal static string Title(DiscoveryInterest item)
    {
        string id=item.Definition.Id;
        if(item.Interaction is WildAnimal animal)return animal.Species.Id switch
        {
            "rabbit"=>"Кролик","songbird"=>"Певчая птица","bear-cub"=>"Медвежонок","penguin"=>"Пингвин","parrot"=>"Попугай","gorilla"=>"Горилла",_=>animal.Species.Name
        };
        if(item.GetParent() is PuzzleElement element)return element.Kind switch
        {
            PuzzleElementKind.Switch=>"Рычаг",PuzzleElementKind.Rotary=>"Поворотный вентиль",PuzzleElementKind.Plate=>"Нажимная плита",_=>"Кнопка сброса"
        };
        return id switch
        {
            "windfall/bellflowers"=>"Колокольчики","windfall/veined-stone"=>"Камень с прожилками","windfall/hollow-timber"=>"Полое бревно",
            "windfall/pond-ripples"=>"Рябь на пруду","windfall/woodland-overlook"=>"Вид на лес","windfall/rustling-grass"=>"Шуршащая трава",
            "windfall/fern-nest"=>"Гнездо в папоротнике",
            _=>item.Definition.Kind switch
            {
                DiscoveryKind.Plant=>"Растение",DiscoveryKind.Stone=>"Камень",DiscoveryKind.Shelter=>"Укрытие",DiscoveryKind.Vista=>"Вид",
                DiscoveryKind.Water=>"Вода",DiscoveryKind.Sound=>"Звук",DiscoveryKind.Hidden=>"Тайник",DiscoveryKind.Animal=>"Животное",_=>"Находка"
            }
        };
    }
    internal static string Doing(DiscoveryInterest item)=>MannerOf(item) switch
    {
        Manner.Mechanism=>item.Definition.Kind==DiscoveryKind.Animal ? "Знакомится" : "Пробует механизм",
        Manner.Touch=>"Трогает",Manner.Lean=>"Рассматривает вблизи",Manner.Listen=>"Слушает",_=>"Наблюдает"
    };
    internal static string Label(DiscoverySession session)
    {
        string phase=session.Phase switch
        {
            DiscoveryPhase.Notice=>session.Requested ? "Пришёл по просьбе" : "Заметил",
            DiscoveryPhase.Think=>"Решает",
            DiscoveryPhase.Travel=>"Подходит",
            DiscoveryPhase.Inspect=>Doing(session.Item),
            DiscoveryPhase.Observe=>"Наблюдает издали",
            DiscoveryPhase.React or DiscoveryPhase.CallPlayer or DiscoveryPhase.AwaitPlayer or DiscoveryPhase.Acknowledge=>session.Result ?? "Без результата",
            _=>session.Result ?? "Закончил"
        };
        string who=session.Pet.Pet.State.Name+(session.Guide is {} guide ? " ← "+guide.Pet.State.Name : "");
        return Title(session.Item)+" · "+who+"\n"+phase;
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
                else if(MannerOf(item) is Manner.Touch or Manner.Lean)
                    ImportedChao.ReceivePose(pet.Art,Mathf.Sin(Mathf.Min(session.PhaseTime/4,1)*Mathf.Pi)*(MannerOf(item)==Manner.Touch ? .7f : .3f));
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

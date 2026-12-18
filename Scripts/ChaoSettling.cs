using Godot;

namespace Mori;

internal static class ChaoThought
{
    public const float Minimum=4;
    // Returns true while the owner's thought still occupies this step.
    internal static bool Continue(Node3D art,PetState pet,object owner,float dt)
    {
        if(ChaoDecisionEngine.AdvanceThought(pet,owner,dt))
        {
            Clear(art,pet,owner);
            return false;
        }
        Present(art,pet,owner);
        return true;
    }
    internal static void Present(Node3D art, PetState pet,object owner)
    {
        if (ChaoDecisionEngine.OwnsThought(pet,owner) && pet.Deliberation is {} thought)
            ImportedChao.ThinkPose(art,(float)thought.Remaining);
    }
    internal static void Clear(Node3D art,PetState pet,object owner)
    {
        if(ChaoDecisionEngine.ForeignThought(pet,owner))return;
        ImportedChao.EndThink(art);
        art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(owner,null,false);
    }
}

internal sealed class ChaoSettling
{
    private float time,from,to;
    public bool Active { get; private set; }
    public void Begin(CharacterBody3D actor)
    {
        Active=true; time=0; from=actor.Rotation.Y;
        to=from+Mathf.Lerp(-Mathf.Pi,Mathf.Pi,GD.Randf());
    }
    public void Cancel() { Active=false; time=0; }
    public bool Step(CharacterBody3D actor,Node3D? art,int manners,float dt)
    {
        if (!Active) Begin(actor);
        time+=dt;
        actor.Rotation=new(0,Mathf.LerpAngle(from,to,Mathf.SmoothStep(0,1,Mathf.Clamp(time/.9f,0,1))),0);
        if (art!=null)
        {
            if (time<2.2f)
            {
                ImportedChao.MovePose(art,time*8,time<.9f,false,false,false,false,false);
                if (art.FindChild("HeadPivot",true,false) is Node3D head)
                    head.Rotation=new(.45f,time<.9f ? 0 : Mathf.Sin((time-.9f)/1.3f*Mathf.Tau)*.55f,0);
            }
            else
            {
                using var pose=ImportedChao.AuthorizeSleep(art,this,()=>Active && time>=2.2f);
                if(pose.Granted)ImportedChao.LieDown(art,(time-2.2f)/1.3f,manners);
            }
        }
        if (time<3.5f) return false;
        Active=false; return true;
    }
}

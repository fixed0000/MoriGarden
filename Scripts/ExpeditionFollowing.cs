using System;

namespace Mori;

// How a Pet of the team answers when the player goes away. Together: it is free. CatchingUp: it comes after by itself.
// Calling: it is far behind, comes and calls. Cut: no way leads there, it stays where it is safe and calls.
// Waiting: it was told to stay. Apart: a story has parted it from the player (nothing in the game does so yet).
public enum FollowStage { Together,CatchingUp,Calling,Cut,Waiting,Apart }

// Where the two borders lie for one Pet, in metres.
public readonly record struct FollowReach(float CatchUp,float Call);

// Pure rules: no scene, no route, only distances and time.
public sealed class ExpeditionFollowing
{
    public const float Near=4,FailSeconds=3.5f,RetryFirst=9,RetryLongest=40,MovedOn=5,Hysteresis=2.5f,CallPause=6.5f,WaitingFar=14;
    public FollowStage Stage { get; private set; }
    public float Distance { get; private set; }
    public int Failures { get; private set; }
    public int Calls { get; private set; }
    public int Retries { get; private set; }
    // It has just made up its mind to call: once in a while, not every frame.
    public bool CallsNow { get; private set; }
    public bool Parted { get; set; }
    private float failing,retry,moved,call;

    // A slow, small or tired Pet notices earlier that it falls behind, and calls earlier too.
    public static FollowReach Reach(PetState pet)
    {
        float pace=TamagochiWalkingPace.Evaluate(pet.Run,pet.RunAbility,true),slow=1-Math.Clamp((pace-.4f)/2.6f,0,1),tired=Tired(pet) ? 1 : 0,child=pet.Stage==PetState.Child ? 1 : 0;
        float catchUp=9+(pet.Curiosity+100)*.012f-2.0f*slow-.8f*child-1.2f*tired;
        return new(Math.Max(5.5f,catchUp),Math.Max(9,catchUp+9-3.0f*slow-1.0f*child-2.0f*tired));
    }
    // On the way a call lasts until even a slow one can be there: half as long again as the straight way takes it.
    // The call is answered at a walk (TamagochiPlayerCall.Runs), so its walk is what counts.
    public static float CallSeconds(PetState pet,float distance)=>
        Math.Clamp(distance*1.5f/Math.Max(.3f,TamagochiWalkingPace.Evaluate(pet.Run,pet.RunAbility,false)),12,80);
    // Too tired to run after anybody: it walks.
    public static bool Tired(PetState pet)=>pet.Energy<14;
    public float RetryAfter=>Math.Min(RetryLongest,RetryFirst*(1+Failures));

    // failing: the way to the player is closed or no step brings it nearer. playerMoved: metres since the last frame.
    public void Step(float dt,float distance,FollowReach reach,bool waiting,bool blocked,float playerMoved)
    {
        CallsNow=false;Distance=distance;moved+=playerMoved;
        if(Parted){Stage=FollowStage.Apart;return;}
        if(waiting){Stage=FollowStage.Waiting;failing=0;Failures=0;return;}
        if(distance<Near){Settle();return;}
        failing=blocked ? failing+dt : Math.Max(0,failing-2*dt);
        if(Stage==FollowStage.Cut)
        {
            retry-=dt;
            // Another try when there is a reason for it: some time has passed, or the player stands somewhere else.
            if(retry<=0 || moved>MovedOn && retry<RetryAfter-2.5f)TryAgain();
            else {Cry(dt);return;}
        }
        else if(failing>=FailSeconds){Failures=Math.Min(6,Failures+1);Stage=FollowStage.Cut;retry=RetryAfter;moved=0;failing=0;call=Math.Min(call,.6f);Cry(dt);return;}
        bool far=distance>reach.Call-(Stage==FollowStage.Calling ? Hysteresis : 0);
        if(far){Stage=FollowStage.Calling;Cry(dt);}
        else if(distance>reach.CatchUp-(Stage is FollowStage.CatchingUp or FollowStage.Calling ? Hysteresis : 0))Stage=FollowStage.CatchingUp;
        else {Stage=FollowStage.Together;Failures=0;}
    }
    private void Cry(float dt){call-=dt;if(call>0)return;call=CallPause+Math.Min(6,Calls%4*1.5f);Calls++;CallsNow=true;}
    private void Settle(){Stage=FollowStage.Together;Failures=0;failing=0;retry=0;moved=0;call=.4f;}
    // The player calls, sets it down somewhere else, or it has found a way over the water.
    public void TryAgain(){if(Stage==FollowStage.Cut){Stage=FollowStage.CatchingUp;Retries++;}failing=0;moved=0;}
    public void Reset(){Settle();call=.4f;}
}

using Godot;

namespace Mori;

internal sealed class FruitMeal
{
    private float elapsed;
    private readonly float[] bitesAt=new float[FruitTree.BiteCount];
    private readonly float[] animationsAt=new float[FruitTree.BiteCount];
    private int startBites;
    private int plannedBites;
    private bool fullAtStart;
    private string? giver;
    private float duration;
    private Vector3 from;
    private string completionId="";
    private int consumedBites;
    private bool preferenceCompleted;
    private TamagochiGripHolder? mealGrip;
    internal void ReleaseGrip()=>mealGrip?.Release();
    public float Duration => duration;
    public float Remaining => Duration-elapsed;
    // Who gave the fruit: a person the player was then, another Pet, or nobody.
    internal string? Giver=>giver;
    public bool Rejected { get; private set; }
    public bool RejectedForTaste { get; private set; }

    public void Begin(FruitTree fruit,PetState tamagochi,Vector3 start,bool alreadyFull=false,string? givenBy=null)
    {
        ReleaseGrip();
        elapsed=0;
        completionId=System.Guid.NewGuid().ToString("N");consumedBites=0;preferenceCompleted=false;
        from=start;
        startBites=fruit.Bites;
        Rejected=false;
        giver=givenBy;
        RejectedForTaste=fruit.IsSpecial && fruit.Kind!=tamagochi.FavoriteFruit;
        if (RejectedForTaste)
        {
            plannedBites=startBites;
            animationsAt[startBites]=0;
            bitesAt[startBites]=duration=tamagochi.Fullness>=75 ? 3 : tamagochi.Fullness<=25 || tamagochi.Glutton ? 1 : 2;
            fullAtStart=false;
            return;
        }
        fullAtStart=!fruit.IsHeartFruit && (alreadyFull || tamagochi.Fullness>=99.9f);
        if (fullAtStart)
        {
            plannedBites=startBites+(startBites<FruitTree.BiteCount-1 && GD.Randf()<.24f ? 1 : 0);
            animationsAt[startBites]=0;
            bitesAt[startBites]=duration=3;
            return;
        }
        bool hungry=tamagochi.Fullness<=25;
        int quickBites=hungry && GD.Randf()<(tamagochi.Glutton ? .65f : .32f) ? GD.RandRange(2,3) : 1;
        float time=0;
        plannedBites=bitesAt.Length;
        for (int i=startBites;i<plannedBites;i++)
        {
            float fullness=tamagochi.Fullness+(i-startBites)*6;
            float chewing=fruit.IsHeartFruit ? .9f : fullness>=75 ? 3 : (hungry || tamagochi.Glutton) ? 1 : 2;
            animationsAt[i]=time;
            bitesAt[i]=time+chewing;
            time=bitesAt[i]+(fruit.IsHeartFruit ? .5f : i-startBites+1<quickBites ? 0 : hungry ? 2 : 5);
        }
        duration=bitesAt[^1];
    }

    public void Advance(float dt,FruitTree fruit,PetState tamagochi,Node3D art,Vector3 mouth)
    {
        ImportedTamagochi.Attend(art,this,fruit.FruitPosition,75);
        elapsed=Mathf.Min(Duration,elapsed+dt);
        var forward=((Node3D)art.GetParent()).GlobalBasis.Z.Normalized();
        int next=Mathf.Min(fruit.Bites,bitesAt.Length-1);
        bool pause=elapsed<animationsAt[next];
        float elapsedPause=fruit.Bites>startBites ? elapsed-bitesAt[fruit.Bites-1] : 0;
        float chewTime=Mathf.Max(0,elapsed-animationsAt[next]);
        // Leaning in for a bite, then easing back over the same time once it is taken (a bite does
        // not snap the held fruit back to the resting point).
        float leanIn=pause ? 0 : Mathf.SmoothStep(0,.42f,chewTime);
        float leanBack=fruit.Bites>startBites ? 1-Mathf.SmoothStep(0,.42f,elapsedPause) : 0;
        float lean=Mathf.Max(leanIn,leanBack);
        // Everything in the measure of this body: a small one holds its fruit lower and closer.
        var actor=(Node3D)art.GetParent();var size=ToyCar.BodySize(art);
        mouth=actor.GlobalPosition+actor.GlobalBasis.Orthonormalized()*(new Vector3(0,.225f,.135f)*size);
        var bite=mouth+forward*(Mathf.Lerp(.175f,.112f,lean)*size.Z)+Vector3.Up*(Mathf.Lerp(-.106f,-.079f,lean)*size.Y);
        float reach=Mathf.Clamp(elapsed/.28f,0,1);
        fruit.Hold(reach>=1 ? bite : from.Lerp(bite,reach)+forward*(Mathf.Sin(reach*Mathf.Pi)*.10f));
        while (fruit.Bites<plannedBites && elapsed>=bitesAt[fruit.Bites])
        {
            bool favoriteGift=giver!=null && fruit.IsSpecial && fruit.Kind==tamagochi.FavoriteFruit && fruit.Bites==0;
            fruit.TakeBite();
            consumedBites++;
            if (favoriteGift)
            {
                tamagochi.ReceiveFavoriteGift(giver!);
            }
            tamagochi.FeedBite(fruit.Bites==FruitTree.BiteCount,fruit.Kind,giver);
            if(fruit.Bites==FruitTree.BiteCount)tamagochi.History.Record(TamagochiMemoryKind.Pleasant,"food-"+fruit.Kind.ToLowerInvariant().Replace(' ','-'),tamagochi.History.LastArea,
                $"Enjoyed eating {fruit.Kind.ToLowerInvariant()}.",.5f,.35f,giver==null ? null : new[]{giver});
            TamagochiSounds.Play(art,"bite");
            if (fruit.IsHeartFruit && fruit.Bites==FruitTree.BiteCount)
                tamagochi.BecomeReadyForCourtship("heart fruit");
            if (!fruit.IsHeartFruit && tamagochi.Fullness>=100 && fruit.Bites<bitesAt.Length)
            {
                Rejected=true;
                duration=elapsed;
                break;
            }
        }
        if ((fullAtStart || RejectedForTaste) && elapsed>=Duration) Rejected=true;
        if(!preferenceCompleted && !RejectedForTaste && consumedBites>0 && elapsed>=Duration)
        {
            preferenceCompleted=true;
            tamagochi.LearnedPreferences.Credit(LearnedItemGroup.Fruit,fruit.Kind,tamagochi.History.Seconds,completionId);
        }
        // Holding the fruit: one grip from the first bite to the last (or until the meal ends).
        var grip=(mealGrip??=new(this)).Hold(art);
        bool posed=grip!=null && ImportedTamagochi.ApplyEatPose(art,pause ? 0 : chewTime,grip);
        if (posed && reach>=1)LayPaws(fruit,actor,art,forward,grip!);
        if (posed && art.FindChild("HeadPivot",true,false) is Node3D head)
            head.Rotation=new(0,pause ? Mathf.Sin(elapsedPause*1.75f)*.33f : 0,0);
        if (art.FindChild("MoodOrb",true,false) is EmotionOrb orb)
        {
            orb.SetMealHappy(fruit.IsSpecial && fruit.Kind==tamagochi.FavoriteFruit && !Rejected && fruit.Bites<FruitTree.BiteCount);
            // A short grumble between bites only when there is a reason to see: the Tamagochi is already nearly full.
            // (Low Joy alone is a slow background meter and used to make every meal look cross.)
            orb.SetMealUpset(pause && tamagochi.Fullness>=75 && elapsedPause>.35f && elapsedPause<1.24f);
        }
        if(elapsed>=Duration || Rejected || fruit.Bites>=FruitTree.BiteCount)ReleaseGrip();
    }

    // Both paws on the sides of the fruit; where the arms are too short, the fruit comes to them.
    internal float Gap { get; private set; }
    private void LayPaws(FruitTree fruit,Node3D actor,Node3D art,Vector3 forward,TamagochiGrip.Lease grip)
    {
        var side=actor.GlobalBasis.X.Normalized();var centre=fruit.FruitPosition;float r=fruit.Girth*.92f;
        if(!TamagochiGrip.Shoulder(art,false,out var l,out _) || !TamagochiGrip.Shoulder(art,true,out var right,out _))return;
        if((l-right).Dot(side)>0)side=-side;
        (Vector3,Vector3) Sides(Vector3 at){var back=-forward*.55f-Vector3.Up*.25f;return (at+(-side+back).Normalized()*r,at+(side+back).Normalized()*r);}
        var (a,b)=Sides(centre);var chest=(l+right)*.5f+forward*r*.8f-Vector3.Up*r*.35f;
        for(int i=0;i<8 && TamagochiGrip.Shortfall(art,a,b)>TamagochiGrip.ContactTolerance;i++){centre=centre.Lerp(chest,.16f);(a,b)=Sides(centre);}
        if(centre!=fruit.FruitPosition)fruit.Hold(centre);
        Gap=TamagochiGrip.TwoPaws(art,a,b,1,grip);
    }

    public void ThrowBehind(FruitTree fruit,CharacterBody3D tamagochi,Node3D art)
    {
        ReleaseGrip();
        ImportedTamagochi.DiscardPose(art);
        var back=-tamagochi.GlobalBasis.Z.Normalized();
        fruit.Hold(tamagochi.Position+back*.24f+Vector3.Up*.38f);
        fruit.Release(back*2.8f+Vector3.Up*2.25f);
        if (RejectedForTaste)
            art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.ReactUpset(1);
    }
}

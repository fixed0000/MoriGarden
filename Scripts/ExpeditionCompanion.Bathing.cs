using System;
using Godot;

namespace Mori;

// The player stands in the river or the lake. One Pet jumps in and swims round the player, another only wets its feet at
// the edge, a third watches from the bank, a timid one that is fond of the player worries and calls it back, and a loner
// goes on with its own things. Who does what follows from the character, the taste for water and what it has lived through.
internal sealed partial class ExpeditionCompanion
{
    internal enum BathChoice { Ignore,Watch,Worry,Paddle,Join }
    private enum BathStage { Approach,Think,Wade,Swim,Shore,Out }
    private sealed class BathTrip
    {
        internal BathStage Stage;internal BathChoice Choice;internal Vector3 Bank,Edge;internal float Time,Total,Stall,Best=float.MaxValue,Angle,Splash;
        internal bool Called,Remembered;internal int Turn;
    }
    private BathTrip? bath;
    private float bathCheck;
    internal bool Bathing=>bath is { Stage:BathStage.Swim or BathStage.Wade };
    internal bool AtTheWater=>bath!=null;
    internal BathChoice? LastBath { get; private set; }
    internal string BathDebug=>bath is {} b ? $"{b.Stage}/{b.Choice} {b.Time:0.0}s bank={b.Bank}" : "none";

    // -1 (never) .. 1 (nothing better than water). It belongs to the Pet like every taste; a bad fall spoils it for a while.
    internal static float WaterLiking(string id,PetState pet,string area="")
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        float lived=area.Length==0 ? 0 : pet.History.ObjectBias("crossing/river",area)+pet.History.ObjectBias("crossing/lake",area)+pet.History.ObjectBias("bath",area);
        return Math.Clamp(.02f+.52f*(TamagochiCreativeSkills.Individual(id,"taste/water")*2-1)+.42f*pet.SwimAbility/990f+.18f*t.Energetic+.10f*t.Carefree-.34f*TamagochiFindReactions.Temper(pet).Timid+.4f*lived,-1,1);
    }
    internal static BathChoice ChooseBath(string id,PetState p,string area)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(p.Personality);var temper=TamagochiFindReactions.Temper(p);
        float liking=WaterLiking(id,p,area),bond=Math.Clamp(p.Bond/100f,0,1),energy=p.Energy/100f;
        float join=TamagochiTraversalProfile.CanSwim(p) && p.Energy>=30 ? .24f+.75f*liking+.20f*bond+.15f*energy-.18f*t.Solitude : -9;
        float paddle=p.Energy>=20 ? .42f+.34f*liking+.20f*t.Curious+.10f*bond : -9;
        float watch=.30f+.24f*temper.Calm-.14f*t.Energetic+.10f*bond;
        float worry=.10f+.70f*temper.Timid+.34f*bond*MathF.Max(0,.4f-liking)+.10f*t.Kindness;
        float ignore=.34f+.36f*t.Solitude-.28f*bond+.10f*(1-energy);
        var best=BathChoice.Ignore;float value=ignore;
        void Try(BathChoice choice,float score){if(score>value){best=choice;value=score;}}
        Try(BathChoice.Watch,watch);Try(BathChoice.Worry,worry);Try(BathChoice.Paddle,paddle);Try(BathChoice.Join,join);
        return best;
    }
    private static bool PlayerBathes(ExpeditionNavigation nav,Vector3 player)
    {
        var at=new Vector2(player.X,player.Z);
        return nav.Water.Depth(at)>.14f && player.Y<nav.Water.LevelAt(at)+.12f;
    }
    // Called while it follows the player. True when the water holds its attention and nothing else should be planned.
    internal bool ConsiderBath(float dt,ExpeditionNavigation nav,Vector3 player)
    {
        if(bath!=null)return true;
        bathCheck-=dt;
        if(bathCheck>0 || nav.Area is not (WorldCatalog.Meadow or WorldCatalog.Cove) || !ReadyForDiscovery || Pet.State.Energy<12 || !PlayerBathes(nav,player) || Flat(Body.Position,player)>14)return false;
        bathCheck=1.2f;
        var bank=nav.Nearest(player);
        if(Flat(bank,player)>9 || !nav.Safe(bank))return false;
        // Not all at the same place: each has its own spot along the bank.
        var side=player-bank;side.Y=0;side=side.Normalized().Cross(Vector3.Up)*(1.5f*(TamagochiCreativeSkills.Individual(Pet.Id,"lane")*2-1));
        var own=nav.Nearest(bank+side);if(nav.Safe(own) && Flat(own,bank)<2.6f)bank=own;
        CancelWaterPlanning();bath=new(){Bank=bank,Angle=Mathf.Tau*TamagochiCreativeSkills.Individual(Pet.Id,"bath/side")};
        UpdateGoal(bank);return true;
    }
    internal void StopBath()
    {
        if(bath is not {} trip)return;
        TamagochiDecisionEngine.CancelThought(Pet.State,trip,"The bathing ended");TamagochiThought.Clear(Art,Pet.State,trip);
        ImportedTamagochi.EndFindPose(Art,trip);Orb?.SetIdea(this,null,false);bath=null;TargetTolerance=.45f;
    }
    // True while it holds the body; on the way to the bank the ordinary walk goes on.
    private bool StepBath(float dt,ExpeditionNavigation nav,Vector3 player)
    {
        if(bath is not {} trip)return false;
        var p=Pet.State;trip.Time+=dt;trip.Total+=dt;bool there=PlayerBathes(nav,player);
        var at=new Vector2(Body.Position.X,Body.Position.Z);float depth=nav.Water.Depth(at),surface=nav.Water.LevelAt(at);bool wet=depth>.05f && !motion.Airborne;
        if(TamagochiDecisionEngine.CriticalNeed(p) && !wet){StopBath();return false;}
        void Next(BathStage stage){ImportedTamagochi.EndFindPose(Art,trip);trip.Stage=stage;trip.Time=trip.Stall=0;trip.Best=float.MaxValue;}
        switch(trip.Stage)
        {
            case BathStage.Approach:
                if(!there || trip.Time>16 || wet){StopBath();bathCheck=3;return false;}
                TargetTolerance=.3f;
                if(Flat(Body.Position,trip.Bank)>.6f)return false;
                trip.Choice=ChooseBath(Pet.Id,p,nav.Area);LastBath=trip.Choice;Next(BathStage.Think);
                float liking=WaterLiking(Pet.Id,p,nav.Area);
                p.ExpeditionDecision=new("Player in the water",new(new(trip.Choice.ToString(),"bath",TamagochiFeasibility.Routine,"The player is in the water",20),$"Likes water {liking:+0.00;-0.00}"),Array.Empty<TamagochiOptionScore>());
                return true;
            case BathStage.Think:
            {
                Face(player,dt);Still(dt);
                float ponder=trip.Choice==BathChoice.Join ? 1.1f : 1.9f;
                ImportedTamagochi.FindPose(Art,trip,trip.Choice switch{BathChoice.Worry=>TamagochiFindGesture.Peek,BathChoice.Join=>TamagochiFindGesture.Spot,BathChoice.Paddle=>TamagochiFindGesture.DipPaw,_=>TamagochiFindGesture.Watch},trip.Time,ponder,Action);
                if(trip.Time<ponder)return true;
                if(trip.Choice==BathChoice.Ignore){StopBath();bathCheck=40;SetIntent(ExpeditionIntent.Observe,Body.Position,2);return false;}
                if(trip.Choice is BathChoice.Join or BathChoice.Paddle)
                {
                    Orb?.SetIdea(this,"!",true);
                    if(trip.Choice==BathChoice.Paddle){if(ShallowBy(nav,trip.Bank,player) is not {} edge){trip.Choice=LastBath!=null ? BathChoice.Watch : trip.Choice;Next(BathStage.Shore);return true;}trip.Edge=edge;}
                    Next(BathStage.Wade);return true;
                }
                Next(BathStage.Shore);return true;
            }
            case BathStage.Shore:
            {
                // On the bank: looks on, or worries and calls.
                Face(player,dt);Still(dt);
                if(!there){Shown(trip,nav,trip.Choice==BathChoice.Worry ? .25f : .2f,trip.Choice==BathChoice.Worry ? "Was glad when the gardener came out of the water." : "Watched the gardener in the water.");
                    ImportedTamagochi.FindPose(Art,trip,TamagochiFindGesture.Smile,Mathf.Min(trip.Splash+=dt,1.5f),1.6f,Action);if(trip.Splash<1.5f)return true;StopBath();bathCheck=12;return false;}
                if(Flat(Body.Position,player)>12 || trip.Total>70){StopBath();bathCheck=30;return false;}
                bool worried=trip.Choice==BathChoice.Worry && trip.Total<26;float beat=worried ? 2.2f : 3.4f;int turn=(int)(trip.Time/beat);
                var gesture=worried ? (turn%3) switch{0=>TamagochiFindGesture.Wave,1=>TamagochiFindGesture.Cower,_=>TamagochiFindGesture.Peek} : (turn%4) switch{0=>TamagochiFindGesture.Watch,1=>TamagochiFindGesture.Smile,2=>TamagochiFindGesture.Gaze,_=>TamagochiFindGesture.Wave};
                if(turn!=trip.Turn){trip.Turn=turn;ImportedTamagochi.EndFindPose(Art,trip);if(worried && turn%3==0)TamagochiSounds.Play(Art,"voice");}
                ImportedTamagochi.FindPose(Art,trip,gesture,trip.Time-turn*beat,beat,Action);
                return true;
            }
            case BathStage.Wade when trip.Choice==BathChoice.Paddle:
            case BathStage.Swim when trip.Choice==BathChoice.Paddle:
            {
                if(!there || trip.Total>60 || p.Energy<16){LeaveWater(trip,nav,player,"Splashed at the edge of the water.",.35f);return true;}
                if(Flat(Body.Position,trip.Edge)>.16f && trip.Stage==BathStage.Wade && trip.Time<6){Move(Flattened(trip.Edge-Body.Position),p,false,false,dt);phase+=motion.GroundSpeed*dt*5.4f;ImportedTamagochi.MovePose(Art,phase,true,false,false,false,motion.Airborne,false);return true;}
                if(trip.Stage==BathStage.Wade)Next(BathStage.Swim);
                Face(player,dt);Still(dt);
                float round=trip.Time%4.4f;bool splash=round<2;
                if(splash && round-dt<0 || trip.Time<=dt)ImportedTamagochi.EndFindPose(Art,trip);
                if(splash && round>=.45f && round-dt<.45f || splash && round>=1.05f && round-dt<1.05f){MeadowPuddles.Throw(Body.Position,surface,.45f);p.EnjoyPlay(1.2f,"paddling");}
                ImportedTamagochi.FindPose(Art,trip,splash ? TamagochiFindGesture.Splash : TamagochiFindGesture.Smile,splash ? round : round-2,splash ? 2 : 2.4f,Action);
                return true;
            }
            case BathStage.Wade:
            case BathStage.Swim:
            {
                if(trip.Time>.8f)Orb?.SetIdea(this,null,false);
                if(!there || p.Energy<22 || trip.Total>150 || trip.Stall>6 || Flat(Body.Position,player)>12){LeaveWater(trip,nav,player,"Swam together with the gardener.",.6f);return true;}
                // Round the player, sometimes the other way; every now and then it stops in front of the player and splashes.
                trip.Angle+=dt*.55f*(TamagochiCreativeSkills.Individual(Pet.Id,"bath/turn")<.5f ? 1 : -1);
                Vector3? aim=null;
                for(int i=0;i<8 && aim==null;i++)
                {
                    float a=trip.Angle+i*.7f;var c=player+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*1.35f;var xz=new Vector2(c.X,c.Z);
                    if(nav.Water.Depth(xz)>.12f && nav.ClearWaterLine(c with { Y=nav.Water.LevelAt(xz)-.08f }))aim=c;
                }
                var toward=Flattened((aim ?? player)-Body.Position);bool swims=TamagochiTraversalProfile.InDeepWater(depth,TamagochiBody.FeetY(Body),surface);
                if(swims && trip.Stage==BathStage.Wade)Next(BathStage.Swim);
                bool arrived=toward.Length()<.35f;trip.Stall=!arrived && motion.GroundSpeed<.08f ? trip.Stall+dt : 0;
                bool moving=Move(arrived ? Vector3.Zero : toward,p,false,TamagochiTraversalProfile.InWater(depth,TamagochiBody.FeetY(Body),surface),dt,surface);
                if(arrived)Face(player,dt);
                phase+=Mathf.Max(motion.GroundSpeed,.25f)*dt*9;ImportedTamagochi.MovePose(Art,phase,moving,swims,true,false,motion.Airborne,false);
                if(swims && (trip.Splash-=dt)<0){trip.Splash=5+5*(float)Random.NextDouble();if(trip.Time>2){MeadowPuddles.Throw(Body.Position,surface,.5f);p.EnjoyPlay(2.5f,"bathing");if(Random.NextDouble()<.5)TamagochiSounds.Play(Art,"cheer");}}
                return true;
            }
            default:
            {
                // Out again: to the bank nearest to the player, wherever that is now.
                bool swims=TamagochiTraversalProfile.InDeepWater(depth,TamagochiBody.FeetY(Body),surface);
                var way=Flattened(trip.Bank-Body.Position);float left=way.Length();
                if(depth<=.01f && nav.Safe(Body.Position) && (left<1.2f || trip.Time>3))
                {
                    if(trip.Turn!=-1){trip.Turn=-1;trip.Splash=0;}
                    trip.Splash+=dt;Still(dt);ImportedTamagochi.FindPose(Art,trip,TamagochiFindGesture.ShakeOff,trip.Splash,1.3f,Action);
                    if(trip.Splash<1.3f)return true;
                    StopBath();bathCheck=14;waterCheck=2;return false;
                }
                if(left<trip.Best-.03f){trip.Best=left;trip.Stall=0;}else trip.Stall+=dt;
                // Cannot get out here: the ordinary rescue looks for another bank.
                if(trip.Stall>4 || trip.Time>40){StopBath();bathCheck=20;return false;}
                bool moving=Move(way,p,false,TamagochiTraversalProfile.InWater(depth,TamagochiBody.FeetY(Body),surface),dt,surface);
                phase+=motion.GroundSpeed*dt*(swims ? 9 : 5.4f);ImportedTamagochi.MovePose(Art,phase,moving,swims,TamagochiTraversalProfile.CanSwim(p),false,motion.Airborne,false);
                return true;
            }
        }
    }
    private static Vector3 Flattened(Vector3 v)=>v with{Y=0};
    private void Still(float dt)=>Move(Vector3.Zero,Pet.State,false,false,dt);
    private void Shown(BathTrip trip,ExpeditionNavigation nav,float weight,string text)
    {
        if(trip.Remembered)return;trip.Remembered=true;
        Pet.State.History.Record(TamagochiMemoryKind.Pleasant,"bath",nav.Area,text,weight,.4f,trip.Choice==BathChoice.Join ? new[]{GameContext.ActiveCharacter} : null);
    }
    private void LeaveWater(BathTrip trip,ExpeditionNavigation nav,Vector3 player,string text,float weight)
    {
        if(trip.Total>8)Shown(trip,nav,weight,text);
        ImportedTamagochi.EndFindPose(Art,trip);trip.Stage=BathStage.Out;trip.Time=trip.Stall=0;trip.Best=float.MaxValue;
        // A swimmer comes out where the player does; the others go back to where they came from.
        if(trip.Choice==BathChoice.Join)trip.Bank=nav.Nearest(Pet.State.Energy<22 ? Body.Position : player);
        // A little way up from the edge, not just to it.
        float best=float.MaxValue;var edge=trip.Bank;
        for(int i=0;i<12;i++)
        {
            var c=edge+Vector3.Right.Rotated(Vector3.Up,Mathf.Tau*i/12)*1.1f;c.Y=nav.Height(c.X,c.Z)+.02f;
            float far=Flat(c,Body.Position)+Flat(c,player)*.2f;
            if(far<best && nav.Water.Depth(new(c.X,c.Z))<=.001f && nav.Safe(c)){best=far;trip.Bank=c;}
        }
    }
    // A place at the edge where the water only covers the feet.
    private static Vector3? ShallowBy(ExpeditionNavigation nav,Vector3 bank,Vector3 player)
    {
        var way=Flattened(player-bank).Normalized();
        for(float a=0;a<1.3f;a+=.3f)foreach(int sign in new[]{1,-1})
            for(float d=.2f;d<2.6f;d+=.08f)
            {
                var c=bank+way.Rotated(Vector3.Up,a*sign)*d;float depth=nav.Water.Depth(new(c.X,c.Z));
                if(depth>.10f)break;
                if(depth>.03f)return c with{Y=nav.Height(c.X,c.Z)};
            }
        return null;
    }
}

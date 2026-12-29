using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// G.5A: the finished drawings that lie on the ground. A garden drawing has no paper: its lines are on the
// ground itself (DrawingSheet, ground mode) and stay there for a while after the Tamagochi has got up, so the
// player and the other Tamagochi can look at them. Then they fade. Only the picture on the ground goes: the
// album keeps the record, which this class never touches. Not saved: the ground is clean after loading.
public sealed record GroundDrawingConfig(float LifetimeSeconds,float FadeSeconds,float UnfinishedSeconds,int Maximum,float Spacing)
{
    // LifetimeSeconds: how long a finished drawing lies before it starts to fade; FadeSeconds: how long it
    // fades; UnfinishedSeconds: an interrupted one fades at once in this time; Maximum: how many lie at
    // most (the oldest starts fading when one more is finished); Spacing: room between drawings (metres).
    public static readonly GroundDrawingConfig Default=new(300,15,2.5f,6,.7f);
    public GroundDrawingConfig Checked()
    {
        if(!float.IsFinite(LifetimeSeconds) || LifetimeSeconds<=0 || !float.IsFinite(FadeSeconds) || FadeSeconds<=0 || !float.IsFinite(UnfinishedSeconds) || UnfinishedSeconds<=0 ||
           Maximum is <1 or >24 || !float.IsFinite(Spacing) || Spacing<0)throw new ArgumentException("Invalid ground drawing configuration");
        return this;
    }
}

internal static class TamagochiGroundDrawings
{
    internal static GroundDrawingConfig Config=GroundDrawingConfig.Default.Checked();
    internal sealed class Lying(DrawingSheet sheet,string id,string author,string title,float left,float fade,bool finished)
    {
        internal readonly DrawingSheet Sheet=sheet;
        internal readonly string Id=id,Author=author,Title=title;
        internal readonly bool Finished=finished;
        internal float Left=left,Fade=fade;
        internal bool Fading=>Left<=0;
    }
    private static readonly List<Lying> lying=new();
    private static bool Live(Lying d)=>GodotObject.IsInstanceValid(d.Sheet) && d.Sheet.IsInsideTree() && !d.Sheet.IsQueuedForDeletion();
    // A drawing whose world is gone (a zone change) is simply forgotten.
    private static void Clean()=>lying.RemoveAll(d=>!Live(d));
    internal static IReadOnlyList<Lying> All{get{Clean();return lying.ToArray();}}

    internal static void Leave(DrawingSheet sheet,TamagochiDrawingRecord record,bool finished)
    {
        Clean();
        sheet.PutDown();
        lying.Add(new(sheet,record.Id,record.AuthorId,record.Title,finished ? Config.LifetimeSeconds : 0,finished ? Config.FadeSeconds : Config.UnfinishedSeconds,finished));
        // Never an endless pile: beyond the maximum the oldest starts to fade now.
        foreach(var old in lying.Where(d=>d.Finished && !d.Fading).Take(Math.Max(0,lying.Count(d=>d.Finished && !d.Fading)-Config.Maximum)).ToArray())old.Left=0;
    }
    // One step of the garden's own time (it stands still while the game is paused).
    internal static void Advance(float dt)
    {
        if(lying.Count==0)return;
        Clean();
        for(int i=lying.Count-1;i>=0;i--)
        {
            var d=lying[i];
            if(!d.Fading){d.Left-=dt;continue;}
            float total=d.Finished ? Config.FadeSeconds : Config.UnfinishedSeconds;
            d.Fade-=dt;d.Sheet.Fade(Mathf.SmoothStep(0,1,Mathf.Clamp(d.Fade/total,0,1)));
            if(d.Fade>0)continue;
            lying.RemoveAt(i);d.Sheet.GetParent()?.RemoveChild(d.Sheet);d.Sheet.QueueFree();
        }
    }
    // Room for a new drawing: not over one that still lies there.
    internal static bool Free(World3D? world,Vector3 at)=>!All.Any(d=>!d.Fading && d.Sheet.GetWorld3D()==world && new Vector2(d.Sheet.GlobalPosition.X-at.X,d.Sheet.GlobalPosition.Z-at.Z).Length()<Config.Spacing);
    // A finished drawing close to a Tamagochi and in front of it (the watcher looks at each one once).
    internal static Lying? Before(CharacterBody3D self,float radius,ICollection<string> seen)
    {
        if(lying.Count==0)return null;
        var world=self.GetWorld3D();Lying? best=null;float nearest=radius;
        foreach(var d in All)
        {
            if(!d.Finished || d.Fading || seen.Contains(d.Id) || d.Sheet.GetWorld3D()!=world)continue;
            var to=d.Sheet.GlobalPosition-self.GlobalPosition;float distance=to.Length();
            if(distance>=nearest || to.Normalized().Dot(self.GlobalBasis.Z.Normalized())<.35f)continue;
            nearest=distance;best=d;
        }
        return best;
    }
}

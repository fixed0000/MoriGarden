using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The Pets of the house as explorers, and the small card that sums up a walk.
internal sealed partial class ExpeditionJournalUi
{
    private const float StorySeconds=16;
    private VBoxContainer household=null!;
    private Label petName=null!,petRank=null!,interestTitle=null!;
    private Control interests=null!,tastes=null!;
    private Label ways=null!;
    internal string WaysText=>ways.Text;
    private VBoxContainer diary=null!;
    private SubViewport petStage=null!;
    private Portrait? portrait;
    private readonly Dictionary<string,Button> petRows=new(StringComparer.Ordinal);
    private Panel? card;
    private float cardTime;
    private event Action? PictureReady;
    internal string? SelectedPet { get; private set; }
    internal bool PetsOpen=>Open && petsPage.Visible;
    internal string PetText=>petName.Text+" | "+petRank.Text;
    internal string[] TasteTexts=>tastes.GetChildren().OfType<Label>().Select(l=>l.Text).ToArray();
    internal string[] DiaryTexts=>diary.GetChildren().OfType<Label>().Select(l=>l.Text).ToArray();
    internal string StoryText=>card is {Visible:true} ? string.Join("\n",card.GetChildren().OfType<Label>().Select(l=>l.Text)) : "";

    // Everybody hatched, also a Pet that sleeps or stays at school.
    internal static IReadOnlyList<ExpeditionPet> Household(PetState owner)=>
        new[]{new ExpeditionPet("main","Default",owner)}.Concat(owner.GardenEggs.Where(e=>e.Hatched && e.Tamagochi!=null).Select(e=>new ExpeditionPet(e.Id,e.Color,e.Tamagochi!))).ToArray();

    private void BuildPets()
    {
        var scroll=Add(petsPage,new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled },new(46,98,474,532));
        household=new VBoxContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };household.AddThemeConstantOverride("separation",8);scroll.AddChild(household);
        Box(petsPage,new(572,84,188,232),new("e9f0dc"),12,Line,2);
        petStage=new SubViewport { Size=new(376,464),OwnWorld3D=true,TransparentBg=true,Msaa3D=Viewport.Msaa.Msaa4X,RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled };AddChild(petStage);Light(petStage);
        petStage.GetNode<Camera3D>("Eye").Current=true;
        Add(petsPage,new TextureRect { Texture=petStage.GetTexture(),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore },new(572,84,188,232));
        petName=Say(petsPage,"",27,new(778,88,260,38),Ink);petRank=Say(petsPage,"",15,new(778,124,260,22),Faint);
        ways=Say(petsPage,"",13,new(778,145,266,20),new("5f8f5a"));ways.ClipText=true;ways.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;ways.Size=new(266,20);
        interestTitle=Say(petsPage,"DRAWN TO",13,new(778,170,260,20),Faint);
        interests=Add(petsPage,new Control { MouseFilter=Control.MouseFilterEnum.Ignore },new(778,188,262,124));
        tastes=Add(petsPage,new Control { MouseFilter=Control.MouseFilterEnum.Ignore },new(572,326,472,150));
        Add(petsPage,new ColorRect { Color=Line,MouseFilter=Control.MouseFilterEnum.Ignore },new(580,484,456,2));
        Say(petsPage,"REMEMBERS",13,new(580,492,200,20),Faint);
        diary=Add(petsPage,new VBoxContainer { MouseFilter=Control.MouseFilterEnum.Ignore },new(580,514,456,116));diary.AddThemeConstantOverride("separation",2);
        PictureReady+=()=>{if(PetsOpen && SelectedPet is {} id){SelectedPet=null;SelectPet(id);}};
    }
    internal void TurnToPets()
    {
        if(owner==null)return;
        HidePhotos();HideGifts();findsPage.Hide();mapPage.Hide();momentsPage.Hide();CountFinds();petsPage.Show();stage.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;
        foreach(var (tab,open) in new[]{(findsTab,false),(petsTab,true),(momentsTab,false),(mapTab,false)})Dress(tab,open ? new Color("ffffff") : new("ece0c2"),new("fbf6e8"),Red);
        foreach(var row in household.GetChildren()){household.RemoveChild(row);row.QueueFree();}petRows.Clear();
        var team=owner.Expedition.LastTeamIds;
        // Those of the last walk come first.
        foreach(var pet in Household(owner).OrderBy(p=>team.Contains(p.Id) ? 0 : 1))
        {
            string id=pet.Id;var profile=ExpeditionJournal.Profile(owner.Expedition,id,MeadowDiscoveries.Ids);
            var row=new Button { ToggleMode=true,ClipContents=true,CustomMinimumSize=new(460,66) };Dress(row,new("fbf6e8"),new("ffffff"),Red);household.AddChild(row);
            Say(row,pet.State.Name,19,new(16,8,240,28),Ink);Say(row,profile.Found>0 ? $"{profile.Rank}  ·  {profile.Found} of {MeadowDiscoveries.All.Count} finds" : profile.Rank,14,new(16,36,280,22),Faint);
            // The path walked so far.
            var line=Add(row,new ColorRect { Color=Line,MouseFilter=Control.MouseFilterEnum.Ignore },new(300,30,144,6));
            Add(line,new ColorRect { Color=new("7fae4e"),MouseFilter=Control.MouseFilterEnum.Ignore },new(0,0,144f*profile.Found/MeadowDiscoveries.All.Count,6));
            row.Pressed+=()=>SelectPet(id);row.FocusEntered+=()=>SelectPet(id);petRows[id]=row;
        }
        string first=SelectedPet is {} before && petRows.ContainsKey(before) ? before : petRows.Keys.First();
        SelectedPet=null;petRows[first].GrabFocus();SelectPet(first);
    }
    private int StudiedOnBeach(string id)=>owner!.Expedition.Discoveries.TryGetValue(id,out var memory) ? BeachDiscoveries.Ids.Count(f=>memory.Find(f) is {Visits:>0}) : 0;
    internal void SelectPet(string id)
    {
        if(owner==null || SelectedPet==id || Household(owner).FirstOrDefault(p=>p.Id==id) is not {} pet)return;
        SelectedPet=id;foreach(var (key,row) in petRows)row.SetPressedNoSignal(key==id);
        var profile=ExpeditionJournal.Profile(owner.Expedition,id,MeadowDiscoveries.Ids,BeachDiscoveries.Ids);int sea=StudiedOnBeach(id);
        petName.Text=pet.State.Name;petRank.Text=profile.Found>0 ? $"{profile.Rank}  ·  {profile.Found} of {MeadowDiscoveries.All.Count} finds" : profile.Rank;if(sea>0)petRank.Text+=$"  ·  {sea} on the beach";
        ways.Text=string.Join("  ·  ",ExpeditionJournal.Ways(pet.State.History));
        foreach(var box in new[]{interests,tastes})foreach(var old in box.GetChildren()){box.RemoveChild(old);old.QueueFree();}
        foreach(var old in diary.GetChildren()){diary.RemoveChild(old);old.QueueFree();}
        interestTitle.Visible=profile.Interests.Count>0;
        for(int i=0;i<profile.Interests.Count;i++)
        {
            var (kind,level)=profile.Interests[i];Say(interests,Many(kind),15,new(0,i*29,110,24),Ink);
            Box(interests,new(116,i*29+7,140,10),Line,5);Box(interests,new(116,i*29+7,Mathf.Max(10,140*level),10),new("7fae4e"),5);
        }
        void Tiles(string heading,IReadOnlyList<JournalTaste> list,float x,int most,string none)
        {
            Say(tastes,heading,13,new(x+4,0,200,20),Faint);
            if(list.Count==0){Wrapped(tastes,none,14,new(x+4,26,most*88-12,60),Faint);return;}
            for(int i=0;i<Math.Min(most,list.Count);i++)
            {
                var find=MeadowDiscoveries.Find(list[i].Id)!;var tile=new Rect2(x+i*88,24,82,124);Box(tastes,tile,new("fbf6e8"),8,Line,1);
                if(pictures.TryGetValue(find.Id,out var picture))Add(tastes,new TextureRect { Texture=picture,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore },new(tile.Position+new Vector2(6,4),new(70,72)));
                Add(tastes,new FeelingDot { Feeling=list[i].Feeling,MouseFilter=Control.MouseFilterEnum.Ignore },new(tile.Position+new Vector2(58,4),new(20,20)));
                var name=Wrapped(tastes,find.Title,12,new(tile.Position+new Vector2(3,80),new(76,42)),Ink);name.HorizontalAlignment=HorizontalAlignment.Center;name.VerticalAlignment=VerticalAlignment.Center;
            }
        }
        Tiles("FAVOURITES",profile.Loves,4,3,profile.Found>0 ? "Nothing has won its heart yet." : "Take it along to Windfall Meadow.");
        Tiles("KEEPS AWAY FROM",profile.Avoids,292,2,profile.Found>0 ? "Nothing so far." : "");
        var memories=pet.State.History.Events.Where(e=>e.Area==WorldCatalog.Meadow && e.Kind!=TamagochiMemoryKind.ReturnVisit).OrderByDescending(e=>e.LastAt).Take(5).ToArray();
        foreach(string text in memories.Length>0 ? memories.Select(e=>"·  "+e.Description) : new[]{"·  Nothing about the meadow yet."})
        {
            var label=new Label { Text=text,ClipText=true,TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis,CustomMinimumSize=new(456,0) };label.AddThemeFontSizeOverride("font_size",15);label.AddThemeColorOverride("font_color",Ink);diary.AddChild(label);
        }
        ClearPortrait();portrait=new(petStage,pet);petStage.RenderTargetUpdateMode=SubViewport.UpdateMode.Always;
    }
    private static string Many(DiscoveryKind kind)=>kind switch
    {
        DiscoveryKind.Plant=>"Plants",DiscoveryKind.Stone=>"Stones",DiscoveryKind.Shelter=>"Hideouts",DiscoveryKind.Vista=>"Views",DiscoveryKind.Water=>"Water",
        DiscoveryKind.Sound=>"Sounds",DiscoveryKind.Hidden=>"Hidden things",DiscoveryKind.Animal=>"Animals",_=>"Mysteries"
    };
    // A label must know that it wraps before it gets its text, or the text widens it.
    private static Label Wrapped(Control parent,string text,int size,Rect2 at,Color color)
    { var label=Say(parent,"",size,at,color);label.AutowrapMode=TextServer.AutowrapMode.WordSmart;label.Size=at.Size;label.Text=text;return label; }
    private void ClearPortrait(){portrait?.Remove();portrait=null;if(petStage!=null)petStage.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;}
    private sealed class Portrait
    {
        private readonly SubViewport port;
        private readonly Node3D root,art;
        private float time;
        internal Portrait(SubViewport port,ExpeditionPet pet)
        {
            this.port=port;root=new Node3D();port.AddChild(root);art=GardenEgg.BuildTamagochiArt(root,pet.State,pet.Color);ImportedTamagochi.BindPresentation(art,pet.State,false,pet.Id);
            TamagochiFigure.Portrait(port.GetNode<Camera3D>("Eye"),new(.54f,.44f,1.26f),new(0,.232f,0),pet.State);
        }
        internal void Move(float dt){time+=dt;root.Rotation=new(0,.18f*Mathf.Sin(time*.6f),0);}
        internal void Remove(){port.RemoveChild(root);root.QueueFree();}
    }

    // ---- The way home: a card at the side for a while, nothing to click. ----
    internal void TellStory(JournalStory story,int filled,bool beach=false)
    {
        HideStory();TakePictures();
        int fresh=story.Fresh.Count,shown=Math.Min(5,fresh);float y=52;
        card=new Panel { MouseFilter=Control.MouseFilterEnum.Ignore };AddChild(card);card.AddThemeStyleboxOverride("panel",Style(Paper,12,new("7a5236"),3));
        Say(card,beach ? "BACK FROM COASTAL COVE" : "BACK FROM WINDFALL MEADOW",17,new(18,12,330,26),Ink);
        int minutes=Math.Max(1,(int)Math.Round(story.Seconds/60));
        Say(card,$"{minutes} min  ·  {(fresh>0 ? $"{fresh} new" : "no new")} {(fresh==1 ? "find" : "finds")}  ·  {filled} of {(beach ? BeachDiscoveries.All : MeadowDiscoveries.All).Count} in the journal",14,new(18,36,340,22),Faint);y=66;
        if(shown>0)
        {
            var places=new List<(string Id,TextureRect At)>();
            for(int i=0;i<shown;i++)
            {
                Box(card,new(18+i*66,y,60,64),new("e9f0dc"),8,Line,1);
                places.Add((story.Fresh[i],Add(card,new TextureRect { ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore },new(21+i*66,y+3,54,58))));
            }
            void Fill(){foreach(var (id,at) in places)if(GodotObject.IsInstanceValid(at) && pictures.TryGetValue(id,out var picture))at.Texture=picture;}
            Fill();PictureReady+=Fill;card.TreeExiting+=()=>PictureReady-=Fill;y+=74;
        }
        // The first time for a moment or a present.
        int extra=story.Stamps.Count+story.Gifts.Count;
        if(extra>0)
        {
            const float side=48;const int most=6;var presents=new List<(string Id,TextureRect At)>();int n=0;
            // At least one place is left for the presents.
            foreach(string id in story.Stamps.Take(most-Math.Min(2,story.Gifts.Count)))
                Add(card,new Stamp { Moment=ExpeditionMoments.Find(id)!,Seen=true,Scale=Vector2.One*(side/88),MouseFilter=Control.MouseFilterEnum.Ignore },new(18+n++*56,y,88,88));
            foreach(string id in story.Gifts.Take(most-n))
            {
                Box(card,new(18+n*56,y,side,side),new("e9f0dc"),8,Line,1);
                presents.Add((id,Add(card,new TextureRect { ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore },new(21+n++*56,y+3,side-6,side-6))));
            }
            void Wrap(){foreach(var (id,at) in presents)if(GodotObject.IsInstanceValid(at) && giftPictures.TryGetValue(id,out var picture))at.Texture=picture;}
            if(presents.Count>0){Wrap();GiftReady+=Wrap;card.TreeExiting+=()=>GiftReady-=Wrap;TakeGiftPictures();}
            string Count(int number,string what)=>number==0 ? "" : $"{number} new {what}{(number==1 ? "" : "s")}";
            Say(card,string.Join("  ·  ",new[]{Count(story.Stamps.Count,"moment"),Count(story.Gifts.Count,"gift")}.Where(s=>s!="")),14,new(18,y+side+3,340,22),Faint);y+=side+32;
        }
        foreach(var (_,name,taste) in story.Moments)
        {
            Add(card,new FeelingDot { Feeling=taste.Feeling,MouseFilter=Control.MouseFilterEnum.Ignore },new(18,y+2,20,20));
            string text=TamagochiFindReactions.Remembers(taste.Feeling,MeadowDiscoveries.Find(taste.Id)!.Title.ToLowerInvariant());
            var line=Wrapped(card,name+" "+char.ToLowerInvariant(text[0])+text[1..],15,new(46,y,312,42),Ink);y+=line.GetLineCount()>1 ? 46 : 27;
        }
        Say(card,"N · Journal",13,new(18,y+4,200,20),Faint);y+=32;
        card.SetAnchorsPreset(Control.LayoutPreset.CenterRight);card.OffsetLeft=-394;card.OffsetRight=-18;float low=Mathf.Min(y/2,146);card.OffsetTop=low-y;card.OffsetBottom=low;cardTime=0;card.Modulate=Colors.Transparent;
    }
    internal void HideStory(){if(card==null)return;RemoveChild(card);card.QueueFree();card=null;}
    private void ShowStory(float dt)
    {
        if(card==null)return;cardTime+=dt;
        if(Open || cardTime>StorySeconds){HideStory();return;}
        card.Modulate=new(1,1,1,Mathf.SmoothStep(.4f,.9f,cardTime)*(1-Mathf.SmoothStep(StorySeconds-1.2f,StorySeconds,cardTime)));
    }
}

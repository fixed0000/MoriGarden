using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.4: what a Tamagochi sings. Four original short themes (MoriGarden's own melodies, written for this game)
// and, for every mastery level, a variant of the same theme, so a listener hears the same tune get
// better: a short unsure motif (1), a longer phrase with small intonation slips (2), the whole tune
// with a steady beat (3), a clean, expressive tune with small ornaments (4), and the tune with its
// answering phrase, exact pitch, vibrato and a natural slowing ending (5). Slips on low levels are
// controlled (bounded and repeatable for one Tamagochi and one theme), never random noise.
// The voice is a soft hum built from the Tamagochi's own voice: the same harmonic colour as its calls
// (TamagochiSounds), its own pitch (TamagochiVoiceProfile), no consonant hiss and nothing above ~4 kHz.
// Pure code: no engine types, so the tests render and measure exactly what the game plays.

public sealed record SongNote(float Semitones,float Beats);
public sealed record SongTheme(string Id,string Title,float Bpm,SongNote[] Phrase,SongNote[] Answer);

// One sung note of a performance. CentsError: the deliberate slip from the written pitch; Scoop: the
// slide into the note from below; Gap: silence before the note (a hesitation or a breath).
public sealed record SungNote(float Start,float Seconds,float Semitones,float CentsError,float ScoopCents,float VibratoCents,
    float Loudness,bool Ornament,float Gap);

public sealed record SongPerformance(string ThemeId,int Level,float TonicHz,IReadOnlyList<SungNote> Notes,float Seconds,
    float Breathiness,float Legato,float Release,IReadOnlyList<float> Breaths)
{
    public float Hz(SungNote note,bool written=false)=>TonicHz*MathF.Pow(2,(note.Semitones+(written ? 0 : note.CentsError/100f))/12f);
    public string Describe()=>$"{ThemeId} L{Level}: {Notes.Count} notes, {Seconds:0.0} s, max slip {Notes.Max(n=>MathF.Abs(n.CentsError)):0} cents, "+
        $"legato {Legato:0.00}, vibrato {Notes.Max(n=>n.VibratoCents):0} cents, ornaments {Notes.Count(n=>n.Ornament)}";
}

// Rendered audio of one performance: mono PCM (−1..1) and the mouth opening per 1/60 s.
public sealed class SongAudio
{
    public const int Rate=22050, MouthRate=60;
    public required float[] Samples { get; init; }
    public required float[] Mouth { get; init; }
    public required SongPerformance Performance { get; init; }
    public float Seconds=>Samples.Length/(float)Rate;
    public float MouthAt(float seconds)
    {
        if(Mouth.Length==0 || !float.IsFinite(seconds) || seconds<0)return 0;
        float x=seconds*MouthRate;int i=(int)x;
        if(i>=Mouth.Length-1)return i>=Mouth.Length ? 0 : Mouth[^1];
        return Mouth[i]+(Mouth[i+1]-Mouth[i])*(x-i);
    }
    public byte[] Pcm16()
    {
        var data=new byte[Samples.Length*2];
        for(int i=0;i<Samples.Length;i++)
        {
            short v=(short)Math.Clamp(MathF.Round(Samples[i]*32767),-32767,32767);
            data[2*i]=(byte)v;data[2*i+1]=(byte)(v>>8);
        }
        return data;
    }
    public byte[] Wav()
    {
        var pcm=Pcm16();var file=new byte[44+pcm.Length];
        void Text(int at,string s){for(int i=0;i<4;i++)file[at+i]=(byte)s[i];}
        void Int(int at,int v){BitConverter.GetBytes(v).CopyTo(file,at);}
        void Short(int at,short v){BitConverter.GetBytes(v).CopyTo(file,at);}
        Text(0,"RIFF");Int(4,36+pcm.Length);Text(8,"WAVE");Text(12,"fmt ");Int(16,16);Short(20,1);Short(22,1);Int(24,Rate);Int(28,Rate*2);Short(32,2);Short(34,16);
        Text(36,"data");Int(40,pcm.Length);pcm.CopyTo(file,44);
        return file;
    }
}

// The colour of one Tamagochi's singing voice: its own pitch and a little brightness of its own.
public readonly record struct SongVoice(float PitchMultiplier,float Brightness)
{
    public static SongVoice For(string stableId,TamagochiPersonality? personality)
    {
        var profile=TamagochiVoiceProfile.For(stableId,personality);
        return new(profile.BasePitchMultiplier,.88f+.24f*TamagochiCreativeSkills.Individual(stableId,"song/brightness"));
    }
}

public static class TamagochiSongbook
{
    public const float TonicHz=523.25f; // C5 before the Tamagochi's own pitch
    static SongNote N(float s,float b)=>new(s,b);
    public static readonly IReadOnlyList<SongTheme> Themes=new[]
    {
        new SongTheme("meadow","Morning Meadow",112,
            new[]{N(0,1),N(4,1),N(7,1),N(9,.5f),N(7,.5f),N(4,1),N(2,1),N(4,.5f),N(2,.5f),N(0,2)},
            new[]{N(7,.5f),N(9,.5f),N(12,1),N(11,.5f),N(9,.5f),N(7,1),N(4,1),N(5,.5f),N(4,.5f),N(2,1),N(0,2)}),
        new SongTheme("ripples","Pond Ripples",120,
            new[]{N(7,.5f),N(4,.5f),N(7,.5f),N(9,.5f),N(7,1),N(4,1),N(5,.5f),N(4,.5f),N(2,1),N(0,2)},
            new[]{N(2,.5f),N(4,.5f),N(5,1),N(7,1),N(9,.5f),N(7,.5f),N(5,.5f),N(4,.5f),N(2,1),N(-1,.5f),N(0,2.5f)}),
        new SongTheme("cloud","Little Cloud",100,
            new[]{N(0,1),N(2,.5f),N(4,.5f),N(7,1.5f),N(4,.5f),N(5,1),N(4,.5f),N(2,.5f),N(0,2)},
            new[]{N(9,1),N(7,.5f),N(5,.5f),N(4,1),N(5,.5f),N(7,.5f),N(4,1),N(2,1),N(-1,.5f),N(2,.5f),N(0,2.5f)}),
        new SongTheme("sunny","Sunny Steps",126,
            new[]{N(4,.5f),N(5,.5f),N(7,1),N(12,1),N(11,.5f),N(9,.5f),N(7,1),N(5,.5f),N(4,.5f),N(2,.5f),N(4,.5f),N(0,2)},
            new[]{N(0,.5f),N(2,.5f),N(4,1),N(7,.5f),N(4,.5f),N(9,1),N(7,.5f),N(5,.5f),N(4,.5f),N(2,.5f),N(0,2.5f)})
    };
    public static SongTheme Theme(string id)=>Themes.FirstOrDefault(t=>t.Id==id) ?? Themes[0];

    // A Tamagochi has a favourite theme and moves on to the next one each time it sings, so nearby Tamagochi
    // seldom sing the same tune and one Tamagochi does not repeat itself.
    public static SongTheme ThemeFor(string stableId,int performance)
    {
        int favourite=(int)(TamagochiCreativeSkills.Individual(stableId,"song/favourite")*Themes.Count)%Themes.Count;
        return Themes[(favourite+Math.Max(0,performance))%Themes.Count];
    }

    // How each level sings (beyond the shared mastery table). Index = level.
    private static readonly float[] Tempo={1,.80f,.88f,.96f,1,1};
    private static readonly float[] TimingSlip={0,.20f,.11f,.04f,.02f,0};
    private static readonly float[] PitchSlip={0,55,32,11,5,0};
    private static readonly float[] Scoop={0,-90,-55,-25,-12,-8};
    private static readonly float[] Vibrato={0,0,0,6,18,26};
    private static readonly float[] LegatoOf={0,.15f,.35f,.60f,.78f,.86f};
    private static readonly float[] BreathOf={0,.10f,.07f,.04f,.025f,.02f};
    private static readonly float[] ReleaseOf={0,.09f,.12f,.20f,.26f,.32f};

    private static float Unit(uint seed,int i)
    {
        uint h=unchecked(seed*2654435761u+(uint)i*40503u+0x9E3779B9u);
        h^=h>>15;h=unchecked(h*2246822519u);h^=h>>13;h=unchecked(h*3266489917u);h^=h>>16;
        return (h%20001)/10000f-1; // −1..1
    }
    private static uint Seed(string text){uint h=2166136261;foreach(char c in text){h=unchecked((h^(byte)c)*16777619);h=unchecked((h^(byte)(c>>8))*16777619);}return h;}

    // The written notes this level sings of the theme.
    public static SongNote[] Score(SongTheme theme,int level)
    {
        level=Math.Clamp(level,1,TamagochiCreativeSkills.MaxLevel);
        var p=theme.Phrase;
        return level switch
        {
            1=>p.Take(4).ToArray(),
            2=>p.Take(6).Append(N(0,1.5f)).ToArray(),
            3=>p.ToArray(),
            // Level 4 adds a small echo of the cadence (a musical variation of its own).
            4=>Ornamented(p,1).Append(N(4,.5f)).Append(N(2,.5f)).Append(N(0,1.5f)).ToArray(),
            _=>Ornamented(p,1).Concat(Ornamented(theme.Answer,1)).ToArray()
        };
    }
    // A small turn on the longest inner note(s): an upper neighbour sung quickly before it.
    private static SongNote[] Ornamented(SongNote[] notes,int count)
    {
        var list=notes.ToList();
        var targets=Enumerable.Range(1,notes.Length-2).OrderByDescending(i=>notes[i].Beats).ThenBy(i=>i).Take(count).OrderByDescending(i=>i).ToArray();
        foreach(int i in targets)
        {
            var n=list[i];
            list[i]=n with{Beats=n.Beats-.25f};
            list.Insert(i,new SongNote(n.Semitones+2,.25f));
        }
        return list.ToArray();
    }
    // Ornament notes are the inserted quarter-beat upper neighbours.
    private static bool IsOrnament(SongNote[] score,int i)=>score[i].Beats==.25f && i+1<score.Length && Math.Abs(score[i].Semitones-score[i+1].Semitones-2)<.01f;

    // One performance of a theme at a level by one voice. variant: which repetition (the Tamagochi's own
    // performance counter): the slips move a little between performances but stay within the level.
    public static SongPerformance Perform(SongTheme theme,int level,SongVoice voice,string stableId,int variant=0)
    {
        level=Math.Clamp(level,1,TamagochiCreativeSkills.MaxLevel);
        var score=Score(theme,level);
        uint seed=Seed($"{stableId}/{theme.Id}/{level}/{variant}");
        float beat=60f/theme.Bpm/Tempo[level];
        int answerStart=level==5 ? Ornamented(theme.Phrase,1).Length : -1;
        var notes=new List<SungNote>();var breaths=new List<float>();
        float t=.06f;
        for(int i=0;i<score.Length;i++)
        {
            var n=score[i];
            float gap=0;
            // Hesitations of a beginner (always at the same places of the tune), the breath between the
            // phrase and its answer at the top level.
            if(level==1 && i==2)gap=.35f*beat;
            if(level==2 && i==3)gap=.15f*beat;
            if(i==answerStart){gap=.36f;breaths.Add(t+.18f);}
            t+=gap;
            float length=n.Beats*beat*(1+TimingSlip[level]*Unit(seed,i*7+1));
            // The top level slows down into its last notes (a natural ending).
            if(level==5 && i>=score.Length-3)length*=1+.12f*(i-(score.Length-4));
            float slip=PitchSlip[level];
            float error=0;
            if(slip>0)
            {
                float u=Unit(seed,i*7+2);
                // Controlled: on levels 1-2 every other note is clearly off (at least half the slip),
                // the rest a little; never more than the level's slip.
                error=level<=2 && i%2==1 ? MathF.Sign(u==0 ? 1 : u)*slip*(.5f+.5f*MathF.Abs(u)) : slip*.6f*u;
            }
            bool ornament=IsOrnament(score,i);
            float vibrato=length>=(level==5 ? .5f : .85f) ? Vibrato[level] : 0;
            float loud=level switch
            {
                1=>.70f+.15f*Unit(seed,i*7+3),
                2=>.80f+.10f*Unit(seed,i*7+3),
                3=>.86f+.06f*MathF.Sin(MathF.PI*i/Math.Max(1,score.Length-1)),
                _=>.80f+.20f*MathF.Sin(MathF.PI*Math.Min(1,(float)i/Math.Max(1,score.Length-1)*1.1f))+(n.Beats>=1 ? .04f : 0)
            };
            notes.Add(new(t,length,n.Semitones,error,ornament ? 0 : Scoop[level]*(level<=2 ? .7f+.3f*MathF.Abs(Unit(seed,i*7+4)) : 1),vibrato,
                Math.Clamp(loud,.5f,1),ornament,gap));
            t+=length;
        }
        float release=ReleaseOf[level];
        return new(theme.Id,level,TonicHz*voice.PitchMultiplier,notes,t+release+.05f,BreathOf[level],LegatoOf[level],release,breaths);
    }

    // The hum itself.
    public static SongAudio Render(SongPerformance song,SongVoice voice)
    {
        int count=(int)MathF.Ceiling(song.Seconds*SongAudio.Rate);
        var freq=new float[count];var amp=new float[count];
        var notes=song.Notes;
        float dip=song.Legato;                       // how much of the level stays between two notes
        float glide=.018f+.03f*song.Legato;          // seconds of portamento into a note
        for(int i=0;i<notes.Count;i++)
        {
            var n=notes[i];
            float target=song.Hz(n);
            float previous=i>0 && n.Gap<.01f ? song.Hz(notes[i-1]) : target;
            int from=(int)(n.Start*SongAudio.Rate),to=Math.Min(count,(int)((n.Start+n.Seconds)*SongAudio.Rate));
            bool last=i==notes.Count-1,joined=!last && notes[i+1].Gap<.01f;
            float attack=n.Ornament ? .012f : .035f;
            for(int s=from;s<to;s++)
            {
                float x=(s-from)/(float)SongAudio.Rate,left=(to-s)/(float)SongAudio.Rate;
                float f=target;
                // Into the note: a glide from the previous note (legato) or a scoop from below.
                float into=Smooth(0,glide,x);
                f=previous+(target-previous)*into;
                if(n.ScoopCents<0 && x<.075f)f*=MathF.Pow(2,n.ScoopCents/1200f*(1-Smooth(0,.075f,x)));
                // Vibrato blooms in the second half of a long note.
                if(n.VibratoCents>0)f*=MathF.Pow(2,n.VibratoCents/1200f*MathF.Sin(MathF.Tau*5.3f*x)*Smooth(n.Seconds*.35f,n.Seconds*.6f,x));
                float a=n.Loudness;
                float start=i>0 && n.Gap<.01f ? dip : 0;
                a*=start+(1-start)*Smooth(0,attack,x);
                float end=joined ? dip : 0;
                float fall=last ? song.Release : joined ? .05f : .06f;
                if(left<fall)a*=end+(1-end)*Smooth(0,fall,left);
                freq[s]=f;amp[s]=a;
            }
            // The release tail of the last note (a soft end, never a cut).
            if(last)
                for(int s=to;s<count;s++){freq[s]=target;amp[s]=0;}
        }
        // Smooth the loudness curve (no clicks) and synthesize.
        var smooth=new float[count];float level=0;
        for(int s=0;s<count;s++){level+=(amp[s]-level)*.02f;smooth[s]=level;}
        var samples=new float[count];
        double phase=0;var noise=new Random(5113);float breathLow=0,low=0;
        float h2=.30f*voice.Brightness,h3=.12f*voice.Brightness,h4=.045f*voice.Brightness;
        float lowpass=1-MathF.Exp(-MathF.Tau*3800f/SongAudio.Rate);
        float breathPass=1-MathF.Exp(-MathF.Tau*1400f/SongAudio.Rate);
        for(int s=0;s<count;s++)
        {
            float f=freq[s]<=0 ? song.TonicHz : freq[s];
            phase+=Math.Tau*f/SongAudio.Rate;if(phase>Math.Tau*1000)phase-=Math.Tau*1000;
            float p=(float)phase;
            float tone=MathF.Sin(p)+h2*MathF.Sin(2*p)+h3*MathF.Sin(3*p)+h4*MathF.Sin(4*p);
            breathLow+=((float)noise.NextDouble()*2-1-breathLow)*breathPass;
            float sample=smooth[s]*(tone*(1-song.Breathiness)+breathLow*song.Breathiness*2.2f);
            low+=(sample-low)*lowpass;
            samples[s]=low;
        }
        float peak=samples.Select(MathF.Abs).DefaultIfEmpty(0).Max();
        if(peak>0)for(int s=0;s<count;s++)samples[s]*=.55f/peak;
        // The mouth follows the loudness of the voice: open on the notes, nearly closed in breaths.
        int frames=(int)MathF.Ceiling(song.Seconds*SongAudio.MouthRate)+1;
        var mouth=new float[frames];float top=smooth.DefaultIfEmpty(0).Max();
        for(int k=0;k<frames;k++)
        {
            int s=Math.Min(count-1,(int)(k*(float)SongAudio.Rate/SongAudio.MouthRate));
            float open=top>0 ? smooth[Math.Max(0,s)]/top : 0;
            mouth[k]=MathF.Pow(Math.Clamp(open,0,1),.7f);
        }
        return new SongAudio{Samples=samples,Mouth=mouth,Performance=song};
    }

    private static float Smooth(float a,float b,float x)
    {
        if(b<=a)return x>=b ? 1 : 0;
        float t=Math.Clamp((x-a)/(b-a),0,1);
        return t*t*(3-2*t);
    }

    // A level a pupil uses in class while learning: between its own level and the booked one.
    public static int ClassAttemptLevel(int current,int booked,double progress)=>
        Math.Clamp(progress>=.5 ? booked : Math.Max(1,current),1,TamagochiCreativeSkills.MaxLevel);
}

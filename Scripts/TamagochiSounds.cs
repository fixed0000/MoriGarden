using Godot;

namespace Mori;

internal static class TamagochiSounds
{
    private static readonly AudioStreamWav Bite=Make(540,380,.12f,true);
    private static readonly AudioStreamWav Mood=Make(880,1440,.18f,false);
    private static readonly AudioStreamWav Rattle=Render(.19f,(t,noise)=>
    {
        float taps=0;
        for (int i=0;i<8;i++)
        {
            float after=t-i*.017f-(i%3)*.003f;
            if (after<0) continue;
            taps+=Mathf.Exp(-after*(150+i*12))*
                (.58f*noise+.42f*Mathf.Sin(Mathf.Tau*(2400+i*173)*after));
        }
        return taps*.42f;
    });
    private static readonly AudioStreamWav Flute=Render(.84f,(t,noise)=>
    {
        int note=Mathf.Min(2,(int)(t/.28f));
        float beat=t-note*.28f;
        float hz=note==0 ? 784 : note==1 ? 988 : 880;
        float envelope=Mathf.SmoothStep(0,.045f,beat)*(1-Mathf.SmoothStep(.17f,.28f,beat));
        return envelope*(.50f*Mathf.Sin(Mathf.Tau*hz*beat)+.10f*Mathf.Sin(Mathf.Tau*hz*beat*2)+.045f*noise);
    });
    internal static readonly AudioStreamWav Voice=Render(.36f,(t,noise)=>
    {
        float glide=Mathf.Tau*(410*t+330*t*t+Mathf.Sin(t*16)*.18f);
        float envelope=Mathf.SmoothStep(0,.038f,t)*(1-Mathf.SmoothStep(.19f,.36f,t));
        return envelope*(.45f*Mathf.Sin(glide)+.19f*Mathf.Sin(glide*2)+.11f*Mathf.Sin(glide*3)+.025f*noise);
    });
    private static readonly AudioStreamWav Guitar=Render(1.20f,(t,n)=>
    {
        float beat=t%.30f, hz=new float[]{164.81f,196,220,196}[(int)(t/.30f)%4];
        float pluck=0;
        for(int harmonic=1;harmonic<=12;harmonic++)
        {
            float pick=Mathf.Sin(harmonic*.72f);
            float detune=1+.0015f*Mathf.Sin(beat*31);
            pluck+=pick*Mathf.Sin(Mathf.Tau*hz*harmonic*detune*beat)*Mathf.Exp(-beat*(3.0f+harmonic*1.2f))/Mathf.Pow(harmonic,.82f);
        }
        float attack=1-Mathf.Exp(-beat*950);
        float amp=Mathf.Tanh((pluck+n*.13f*Mathf.Exp(-beat*130))*3.2f)*.52f;
        return attack*amp*(1-Mathf.SmoothStep(.25f,.30f,beat));
    });
    private static readonly AudioStreamWav Synth=Render(1.20f,(t,n)=>
    {
        // A struck-string piano envelope: bright hammer transient and decaying partials.
        float beat=t%.30f,hz=new float[]{523.25f,659.25f,783.99f,659.25f}[(int)(t/.30f)%4];
        float tone=0;
        for(int harmonic=1;harmonic<=9;harmonic++)
        {
            float inharmonic=Mathf.Sqrt(1+.00012f*harmonic*harmonic);
            tone+=Mathf.Cos(Mathf.Tau*hz*harmonic*inharmonic*beat)*Mathf.Exp(-beat*(2.4f+harmonic*2.8f))/Mathf.Pow(harmonic,1.6f);
        }
        return (1-Mathf.Exp(-beat*1400))*(tone*.46f+n*.08f*Mathf.Exp(-beat*150))*(1-Mathf.SmoothStep(.27f,.30f,beat));
    });
    private static readonly AudioStreamWav Ball=Render(.14f,(t,n)=>Mathf.Exp(-t*34)*(.7f*Mathf.Sin(Mathf.Tau*(170*t-230*t*t))+.30f*n));
    private static readonly AudioStreamWav Drums=Render(.23f,(t,n)=>
        Mathf.Exp(-t*19)*(.65f*Mathf.Sin(Mathf.Tau*(135*t+1.6f*(1-Mathf.Exp(-t*45))))+
            .22f*Mathf.Sin(Mathf.Tau*291*t))+.18f*n*Mathf.Exp(-t*95));
    private static readonly AudioStreamWav Angry=Render(.55f,(t,n)=>Mathf.Sin(Mathf.Pi*t/.55f)*(.38f*Mathf.Sin(Mathf.Tau*(350*t+10*Mathf.Sin(t*20)))+.08f*n));
    private static readonly AudioStreamWav Sniff=Render(.32f,(t,n)=>Mathf.Sin(Mathf.Pi*t/.32f)*(.45f*n+.18f*Mathf.Sin(Mathf.Tau*630*t)));
    private static readonly AudioStreamWav Breath=SleepSound();
    private static readonly AudioStreamWav Snore=SnoreSound();

    public static void Play(Node3D owner,string cue,float start=0)
    {
        if(owner is ImportedTamagochi model && cue is "voice" or "angry" or "sniff" or "breath" or "snore" or "grumble" or "scold" or "huff" or "yelp" or "coo" or "cheer" or "sigh" && model.PlayAnimationVoice(cue,start))return;
        var audio=owner.GetNodeOrNull<AudioStreamPlayer3D>(NodeNames.TamagochiCue);
        if (audio==null)
        {
            audio=new AudioStreamPlayer3D { Name="TamagochiCue",VolumeDb=-11,MaxDistance=15 };
            owner.AddChild(audio);
        }
        audio.Stream=cue switch
        {
            "drums"=>Drums,"guitar"=>Guitar,"synth"=>Synth,"ball"=>Ball,"angry"=>Angry,"sniff"=>Sniff,"bite"=>Bite,"rattle"=>Rattle,"flute"=>Flute,"voice"=>Voice,
            "breath"=>Breath,"snore"=>Snore,"stomp"=>Stomp,"grumble"=>Grumble,"scold"=>Scold,"huff"=>Huff,"yelp"=>Yelp,"coo"=>Coo,"cheer"=>Cheer,"sigh"=>Sigh,_=>Mood
        };
        audio.PitchScale=cue=="voice" ? Mathf.Lerp(.91f,1.23f,GD.Randf()) : 1;
        audio.VolumeDb=cue is "breath" or "snore" ? -19 : -11;
        audio.Play(start);
    }

    // Cached original procedural contours; no instrument stream or party is changed.
    private static readonly AudioStreamWav Happy=VocalContour(.36f,450,410,.02f);
    private static readonly AudioStreamWav Excited=VocalContour(.36f,460,780,.025f);
    private static readonly AudioStreamWav CuriousVoice=VocalContour(.36f,390,600,.015f);
    private static readonly AudioStreamWav SadVoice=VocalContour(.36f,430,-300,.014f);
    private static readonly AudioStreamWav Startled=VocalContour(.24f,570,-560,.025f);
    internal static AudioStreamWav VocalStream(TamagochiVocalKind kind,bool sniff=false)=>sniff ? Sniff : kind switch {
        TamagochiVocalKind.Happy=>Happy,TamagochiVocalKind.Excited=>Excited,TamagochiVocalKind.Curious=>CuriousVoice,TamagochiVocalKind.Sad=>SadVoice,
        TamagochiVocalKind.Frustrated=>Angry,TamagochiVocalKind.Startled=>Startled,TamagochiVocalKind.SleepBreath=>Breath,TamagochiVocalKind.Snore=>Snore,
        TamagochiVocalKind.Grumble=>Grumble,TamagochiVocalKind.Scold=>Scold,TamagochiVocalKind.Huff=>Huff,TamagochiVocalKind.Yelp=>Yelp,
        TamagochiVocalKind.Coo=>Coo,TamagochiVocalKind.Cheer=>Cheer,TamagochiVocalKind.Sigh=>Sigh,_=>Voice};
    private static AudioStreamWav VocalContour(float duration,float hz,float sweep,float noise)=>Render(duration,(t,n)=>
    {
        float envelope=Mathf.SmoothStep(0,.035f,t)*(1-Mathf.SmoothStep(duration*.62f,duration,t));
        float phase=Mathf.Tau*(hz*t+sweep*t*t*.5f);
        return envelope*(.45f*Mathf.Sin(phase)+.17f*Mathf.Sin(phase*2)+.08f*Mathf.Sin(phase*3)+noise*n);
    });

    // G.8, original procedural voices of a quarrel. A grumble is a low rolling mutter, a scolding three quick rising
    // syllables, a huff one breath through the nose, a yelp a short jump of the voice; a stomp is a soft foot on the ground.
    private static readonly AudioStreamWav Grumble=Render(.62f,(t,n)=>
    {
        float roll=.62f+.38f*Mathf.Sin(Mathf.Tau*13*t),bend=Mathf.Tau*(248*t-46*t*t+3.2f*Mathf.Sin(t*17)/17);
        float envelope=Mathf.SmoothStep(0,.06f,t)*(1-Mathf.SmoothStep(.44f,.62f,t));
        return envelope*roll*(.42f*Mathf.Sin(bend)+.24f*Mathf.Sin(bend*2)+.13f*Mathf.Sin(bend*3)+.05f*n);
    });
    private static readonly AudioStreamWav Scold=Render(.66f,(t,n)=>
    {
        int syllable=Mathf.Min(2,(int)(t/.20f));float beat=t-syllable*.20f,length=syllable==2 ? .25f : .16f;
        if(beat>length)return 0;
        float hz=430+70*syllable,phase=Mathf.Tau*(hz*beat+(syllable==2 ? -330 : 520)*beat*beat*.5f);
        float envelope=Mathf.SmoothStep(0,.018f,beat)*(1-Mathf.SmoothStep(length*.55f,length,beat));
        return envelope*(.44f*Mathf.Sin(phase)+.25f*Mathf.Sin(phase*2)+.15f*Mathf.Sin(phase*3)+.07f*Mathf.Sin(phase*5)+.05f*n);
    });
    private static readonly AudioStreamWav Huff=Render(.30f,(t,n)=>
    {
        float envelope=Mathf.SmoothStep(0,.03f,t)*Mathf.Pow(1-t/.30f,1.6f);
        return envelope*(.62f*n+.20f*Mathf.Sin(Mathf.Tau*(300*t-260*t*t)));
    });
    private static readonly AudioStreamWav Yelp=Render(.26f,(t,n)=>
    {
        float phase=Mathf.Tau*(520*t+(t<.07f ? 2600*t*t : 2600*.0049f+364*(t-.07f)-1500*(t-.07f)*(t-.07f)));
        float envelope=Mathf.SmoothStep(0,.012f,t)*(1-Mathf.SmoothStep(.13f,.26f,t));
        return envelope*(.46f*Mathf.Sin(phase)+.18f*Mathf.Sin(phase*2)+.03f*n);
    });
    // G.8A, original procedural voices of making up: a coo is two soft notes that ask, a cheer three light ones that climb,
    // a sigh a breath with a voice that sinks.
    private static readonly AudioStreamWav Coo=Render(.52f,(t,n)=>
    {
        bool second=t>=.24f;float beat=second ? t-.24f : t,length=second ? .28f : .19f;
        if(beat>length)return 0;
        float hz=second ? 455 : 390,phase=Mathf.Tau*(hz*beat+(second ? 240 : 60)*beat*beat*.5f+.8f*Mathf.Sin(beat*32)/32);
        float envelope=Mathf.SmoothStep(0,.05f,beat)*(1-Mathf.SmoothStep(length*.45f,length,beat));
        return envelope*(.46f*Mathf.Sin(phase)+.10f*Mathf.Sin(phase*2)+.03f*Mathf.Sin(phase*3)+.02f*n);
    });
    private static readonly AudioStreamWav Cheer=Render(.58f,(t,n)=>
    {
        int note=Mathf.Min(2,(int)(t/.15f));float beat=t-note*.15f,length=note==2 ? .28f : .13f;
        if(beat>length)return 0;
        float hz=note switch{0=>470,1=>590,_=>705},phase=Mathf.Tau*(hz*beat+(note==2 ? 330 : 180)*beat*beat*.5f);
        float envelope=Mathf.SmoothStep(0,.02f,beat)*(1-Mathf.SmoothStep(length*.5f,length,beat));
        return envelope*(.44f*Mathf.Sin(phase)+.17f*Mathf.Sin(phase*2)+.07f*Mathf.Sin(phase*3)+.02f*n);
    });
    private static readonly AudioStreamWav Sigh=Render(.60f,(t,n)=>
    {
        float envelope=Mathf.SmoothStep(0,.10f,t)*(1-Mathf.SmoothStep(.26f,.60f,t)),phase=Mathf.Tau*(365*t-190*t*t);
        return envelope*(.30f*Mathf.Sin(phase)+.10f*Mathf.Sin(phase*2)+.16f*n);
    });
    // Two soft paws together: a sound beside the voice, so it does not cut anybody short.
    private static readonly AudioStreamWav PawClap=Render(.11f,(t,n)=>Mathf.Exp(-t*62)*(.50f*n+.34f*Mathf.Sin(Mathf.Tau*(410*t-700*t*t))));
    internal static void Clap(Node3D owner)
    {
        if(owner.GetNodeOrNull<AudioStreamPlayer3D>("PawClap") is not {} audio){audio=new AudioStreamPlayer3D{Name="PawClap",VolumeDb=-13,MaxDistance=14,Stream=PawClap};owner.AddChild(audio);}
        audio.PitchScale=Mathf.Lerp(.94f,1.10f,GD.Randf());audio.Play();
    }
    private static readonly AudioStreamWav Stomp=Render(.16f,(t,n)=>Mathf.Exp(-t*38)*(.62f*Mathf.Sin(Mathf.Tau*(118*t-190*t*t))+.24f*n));

    private static AudioStreamWav SleepSound() => Render(.82f,(t,noise)=>Mathf.Pow(Mathf.Sin(Mathf.Pi*t/.82f),1.6f)*noise*.20f);
    // A small one snores: "khrrr" in, the palate fluttering faster and faster over a rising voice, a short stop, and a
    // thin whistle out, "fyuu".
    private const float SnoreSeconds=TamagochiVoicePolicy.SnoreSeconds;
    internal static AudioStreamWav SnoreSound()
    {
        float flutter=0,voice=0,whistle=0,last=0,low=0,band=0;
        return Render(SnoreSeconds,(t,noise)=>
        {
            float dt=t-last;last=t;const float inEnds=.86f,outBegins=.98f;
            if(t<inEnds)
            {
                float u=t/inEnds,loud=Mathf.SmoothStep(0,.22f,u)*(1-Mathf.SmoothStep(.86f,1,u))*(.55f+.45f*u);
                flutter+=dt*(24+13*u);voice+=dt*(235+95*u);
                // Every beat of the palate opens quickly and falls shut slowly; the rush of air is heard through it.
                float beat=flutter-Mathf.Floor(flutter),open=Mathf.Exp(-beat*4.2f)*Mathf.SmoothStep(0,.07f,beat);
                band+=dt*Mathf.Tau*1050*low;low+=dt*Mathf.Tau*1050*(noise*1.9f-band-.55f*low);
                float throat=Mathf.Sin(Mathf.Tau*voice)*.42f+Mathf.Sin(Mathf.Tau*voice*2)*.26f+Mathf.Sin(Mathf.Tau*voice*3)*.17f+Mathf.Sin(Mathf.Tau*voice*5)*.08f;
                return loud*(open*(throat*.95f+low*.85f)+noise*.05f);
            }
            if(t<outBegins)return 0;
            float v=(t-outBegins)/(SnoreSeconds-outBegins),soft=Mathf.SmoothStep(0,.18f,v)*(1-Mathf.SmoothStep(.45f,1,v));
            whistle+=dt*(1180-420*v+18*Mathf.Sin(t*38));
            return soft*(Mathf.Sin(Mathf.Tau*whistle)*.17f+noise*.13f);
        });
    }

    // A garden fountain: many small drops falling into a basin, each a short round "plip", over a light airy spray.
    internal static AudioStreamWav FountainLoop=>fountainLoop??=LoopFountain();
    private static AudioStreamWav? fountainLoop;
    private static AudioStreamWav LoopFountain()
    {
        const int rate=22050;const float length=9;int count=(int)(rate*length);var random=new System.Random(4242);var sound=new float[count];
        for(int d=0;d<1150;d++)
        {
            // A bubble closing under the water rings upwards; small ones are high and gone at once.
            float size=(float)System.Math.Pow(random.NextDouble(),2.2),hz=2900-2150*size+260*(float)random.NextDouble(),fade=62-36*size,loud=(.035f+.15f*size)*(.4f+.6f*(float)random.NextDouble());
            int at=random.Next(count),n=(int)(rate*.13f);float phase=0;
            for(int i=0;i<n;i++){float t=i/(float)rate;phase+=Mathf.Tau*hz*(1+2.6f*t)/rate;sound[(at+i)%count]+=loud*Mathf.Min(1,t*900)*Mathf.Exp(-t*fade)*Mathf.Sin(phase);}
        }
        // The spray: bright noise without any low rumble, breathing slowly; it is worked through twice, so the end meets the beginning.
        var noise=new float[count];for(int i=0;i<count;i++)noise[i]=(float)random.NextDouble()*2-1;
        float low=0,slow=0;for(int pass=0;pass<2;pass++)for(int i=0;i<count;i++)
        {
            low+=(noise[i]-low)*.62f;slow+=(low-slow)*.30f;if(pass==0)continue;
            float turn=i*Mathf.Tau/count;sound[i]+=(low-slow)*(.050f+.012f*Mathf.Sin(turn*3)+.008f*Mathf.Sin(turn*7+1));
        }
        var data=new byte[count*2];for(int i=0;i<count;i++){short v=(short)(Mathf.Clamp(sound[i],-1,1)*24000);data[2*i]=(byte)v;data[2*i+1]=(byte)(v>>8);}
        return new AudioStreamWav{MixRate=rate,Format=AudioStreamWav.FormatEnum.Format16Bits,Data=data,LoopMode=AudioStreamWav.LoopModeEnum.Forward,LoopEnd=count};
    }

    // A fire: a soft low rush and dry wood snapping now and then. The end runs into the beginning.
    internal static AudioStreamWav FireLoop=>fireLoop??=LoopFire();
    private static AudioStreamWav? fireLoop;
    private static AudioStreamWav LoopFire()
    {
        const float length=6;var random=new System.Random(77);var snaps=new (float At,float Loud,float Hz)[26];
        for(int i=0;i<snaps.Length;i++)snaps[i]=((float)random.NextDouble()*(length-.2f),.25f+.75f*(float)System.Math.Pow(random.NextDouble(),3),1300+2600*(float)random.NextDouble());
        float low=0;
        var stream=Render(length,(t,n)=>
        {
            low+=(n-low)*.05f;float edge=Mathf.Min(1,Mathf.Min(t,length-t)*12),sound=low*(.9f+.3f*Mathf.Sin(t*Mathf.Tau/length*5));
            foreach(var (at,loud,hz) in snaps){float after=t-at;if(after>=0 && after<.05f)sound+=loud*Mathf.Exp(-after*190)*(.75f*n+.25f*Mathf.Sin(Mathf.Tau*hz*after));}
            return sound*edge;
        });
        stream.LoopMode=AudioStreamWav.LoopModeEnum.Forward;stream.LoopEnd=stream.Data.Length/2;return stream;
    }
    private static AudioStreamWav Render(float duration,System.Func<float,float,float> signal)
    {
        const int rate=22050;
        byte[] data=new byte[(int)(rate*duration)*2];
        var random=new System.Random(911);
        float previous=0;
        for (int i=0;i<data.Length/2;i++)
        {
            float noise=(float)random.NextDouble()*2-1;
            float sample=signal((float)i/rate,(noise-previous)*.55f);
            previous=noise;
            short value=(short)(Mathf.Clamp(sample,-1,1)*13000);
            data[2*i]=(byte)value;
            data[2*i+1]=(byte)(value>>8);
        }
        return new AudioStreamWav { MixRate=rate,Format=AudioStreamWav.FormatEnum.Format16Bits,Data=data };
    }

    private static AudioStreamWav Make(float start,float end,float duration,bool noisy)
    {
        const int rate=22050;
        byte[] data=new byte[(int)(rate*duration)*2];
        var random=new System.Random(204);
        for (int i=0;i<data.Length/2;i++)
        {
            float t=(float)i/rate;
            float fade=Mathf.Min(1,t*250)*Mathf.Pow(Mathf.Max(0,1-t/duration),2);
            float tone=Mathf.Sin(Mathf.Tau*(start*t+(end-start)*t*t/(2*duration)));
            float noise=noisy ? ((float)random.NextDouble()*2-1)*.62f : 0;
            short sample=(short)((tone*.45f+noise)*fade*8400);
            data[2*i]=(byte)sample;
            data[2*i+1]=(byte)(sample>>8);
        }
        return new AudioStreamWav { MixRate=rate,Format=AudioStreamWav.FormatEnum.Format16Bits,Data=data };
    }
}

using System;
using Godot;

namespace Mori;

// What one hears in the drowned station: drops, still water, wind and the far sea, steps with their echo, cloth, wings.
// Everything is made here, nothing is a recording and there is no music.
internal sealed partial class FirstMeeting
{
    private const string Hall="StationHall";private const int Rate=22050;
    private static AudioEffectReverb? room;
    private static readonly Random Dice=new(41);
    private static AudioStreamWav? water,wind,sea,rustle,wing;private static AudioStreamWav[]? steps,drips,pads;
    private AudioStreamPlayer waterAir=null!,windAir=null!,seaAir=null!;private readonly AudioStreamPlayer3D[] voices=new AudioStreamPlayer3D[6];private int nextVoice;
    private float drop=2,flap,call=6;
    internal int Steps { get; private set; }

    private static AudioStreamWav Made(float seconds,Func<float,float,float> wave)
    {
        var data=new float[(int)(Rate*seconds)];var noise=new Random(data.Length);for(int i=0;i<data.Length;i++)data[i]=wave(i/(float)Rate,(float)noise.NextDouble()*2-1);return FoxfireMission.Tone(data);
    }
    // Noise through two soft filters, its end laid over its beginning so the loop has no seam.
    private static AudioStreamWav Loop(float seconds,float low,float high,Func<float,float> swell,int seed)
    {
        int n=(int)(Rate*seconds),over=Rate;var raw=new float[n+over];var noise=new Random(seed);float a=0,b=0,c=0;
        for(int i=0;i<raw.Length;i++){float v=(float)noise.NextDouble()*2-1;a+=(v-a)*low;b+=(a-b)*low;c+=(b-c)*high;raw[i]=(b-c)*swell(i/(float)Rate);}
        var data=new float[n];for(int i=0;i<n;i++)data[i]=i<over ? raw[i]*Mathf.Sqrt(i/(float)over)+raw[n+i]*Mathf.Sqrt(1-i/(float)over) : raw[i];
        float top=.001f;foreach(float v in data)top=Mathf.Max(top,Mathf.Abs(v));for(int i=0;i<n;i++)data[i]*=.8f/top;
        var tone=FoxfireMission.Tone(data);tone.LoopMode=AudioStreamWav.LoopModeEnum.Forward;tone.LoopBegin=0;tone.LoopEnd=n;return tone;
    }
    private void BuildSounds()
    {
        int bus=AudioServer.GetBusIndex(Hall);
        if(bus<0)
        {
            AudioServer.AddBus();bus=AudioServer.BusCount-1;AudioServer.SetBusName(bus,Hall);room=new AudioEffectReverb{RoomSize=.86f,Damping=.45f,Spread=.9f,Hipass=.12f,Dry=1,Wet=.30f,PredelayMsec=46,PredelayFeedback=.22f};AudioServer.AddBusEffect(bus,room);
        }
        water??=Loop(7,.16f,.02f,t=>.55f+.25f*Mathf.Sin(t*Mathf.Tau*3/7)+.2f*Mathf.Sin(t*Mathf.Tau*5/7+1),3);wind??=Loop(11,.035f,.004f,t=>.55f+.45f*Mathf.Sin(t*Mathf.Tau*2/11),5);sea??=Loop(13,.07f,.003f,t=>.25f+.75f*Mathf.Pow(.5f+.5f*Mathf.Sin(t*Mathf.Tau*2/13),2),7);
        rustle??=Made(.34f,(t,n)=>n*Mathf.Sin(Mathf.Pi*t/.34f)*Mathf.Sin(Mathf.Pi*t/.34f)*.20f*(.6f+.4f*Mathf.Sin(t*71)));
        wing??=Made(.16f,(t,n)=>(n*.34f+.3f*Mathf.Sin(Mathf.Tau*(95-130*t)*t))*Mathf.Sin(Mathf.Pi*t/.16f));
        if(steps==null)
        {
            steps=new AudioStreamWav[4];pads=new AudioStreamWav[3];drips=new AudioStreamWav[3];
            for(int i=0;i<4;i++){float hz=118+i*13,last=0;steps[i]=Made(.17f,(t,n)=>{last+=(n-last)*.34f;return Mathf.Exp(-t*52)*(.62f*last+.42f*Mathf.Sin(Mathf.Tau*hz*t))+.14f*last*Mathf.Exp(-Mathf.Abs(t-.055f)*70);});}
            for(int i=0;i<3;i++){float hz=230+i*36,last=0;pads[i]=Made(.07f,(t,n)=>{last+=(n-last)*.5f;return Mathf.Exp(-t*85)*(.34f*last+.3f*Mathf.Sin(Mathf.Tau*hz*t));});float high=980+i*260;drips[i]=Made(.22f,(t,n)=>Mathf.Exp(-t*27)*.5f*Mathf.Sin(Mathf.Tau*(high*t+1500*t*t))*Mathf.SmoothStep(0,.003f,t));}
        }
        AudioStreamPlayer Bed(AudioStreamWav stream,string name){var player=new AudioStreamPlayer{Name=name,Stream=stream,VolumeDb=-60,Bus=Hall};Root.AddChild(player);player.Play();return player;}
        waterAir=Bed(water,"StationWaterAir");windAir=Bed(wind,"StationWindAir");seaAir=Bed(sea,"StationSeaAir");
        for(int i=0;i<voices.Length;i++){voices[i]=new AudioStreamPlayer3D{Name="StationVoice"+i,Bus=Hall,UnitSize=5,MaxDistance=45};Root.AddChild(voices[i]);}
    }
    private void Sound(AudioStreamWav what,Vector3 at,float db,float pitch=1){var voice=voices[nextVoice++%voices.Length];voice.Stream=what;voice.Position=at;voice.VolumeDb=db;voice.PitchScale=pitch;voice.Play();}
    private static float Any(float from,float to)=>from+(float)Dice.NextDouble()*(to-from);
    private void Call(string cue)
    {
        TamagochiSounds.Play(Art,cue);if(Art.GetNodeOrNull<AudioStreamPlayer3D>(NodeNames.TamagochiCue) is {} voice){voice.Bus=Hall;voice.UnitSize=4;voice.MaxDistance=42;}
    }
    private void Flap()=>Sound(wing!,Body.Position,-7,Any(.92f,1.1f));
    private void Tread(Vector3 at,float loud)=>Sound(pads![Dice.Next(3)],at,-15+6*(loud-1),Any(.9f,1.15f));
    private void Cloth(float db=-15)=>Sound(rustle!,host.Hero.Position+Vector3.Up*.8f,db,Any(.85f,1.15f));
    // The feet of the hero, from the same contacts that leave rings in water.
    private void HearHero()
    {
        int contacts=host.Walk?.FootContacts ?? 0;if(contacts==0)return;Steps++;bool open=host.Hero.Position.X>33;Sound(steps![Dice.Next(4)],host.Hero.Position,open ? -17 : -9,Any(.9f,1.08f)*(open ? .8f : 1));
    }
    private static float Db(float share)=>share<=.001f ? -60 : Mathf.LinearToDb(share);
    private float padded;
    private void Air(float dt)
    {
        // Inside there is water and echo, the court lets the wind in, the sea grows towards the gate.
        var at=host.Hero.Position;float outside=Mathf.SmoothStep(20,35,at.X),court=Mathf.SmoothStep(-25,-28,at.X),near=1-Mathf.SmoothStep(4,15,Mathf.Min(Mathf.Abs(at.X-5.5f)+(at.Z>-40 ? 0 : 3),new Vector2(at.X,at.Z+52).Length()-6));
        float k=1-Mathf.Exp(-1.8f*dt);void To(AudioStreamPlayer bed,float share)=>bed.VolumeDb=Mathf.Lerp(bed.VolumeDb,Db(share),k);
        To(waterAir,.030f+.07f*near*(1-outside));To(windAir,.05f+.09f*court+.10f*outside);To(seaAir,.035f+.30f*outside*(1+.3f*Mathf.SmoothStep(36,50,at.X)));
        if(room!=null){room.Wet=Mathf.Lerp(room.Wet,.34f*(1-outside)-.14f*court*(1-outside),k);room.PredelayMsec=46;}
        if((drop-=dt)<=0 && outside<.5f){drop=Any(1.1f,4.6f);Sound(drips![Dice.Next(3)],at+new Vector3(Any(-7,7),Any(-.5f,1.5f),Any(-7,7)),-19+Any(-5,2),Any(.85f,1.2f));}
        if(State.Phase==FirstMeetingPhase.Explore && stage==null && (call-=dt)<=0){call=Any(7,11);Call("coo");}
        // The Pet: soft feet on the stone, wings in the air.
        if(Flying){if((flap-=dt)<=0){flap=.42f;Sound(wing!,Body.Position,-15,Any(.95f,1.12f));}}
        else if(speed>.5f){padded+=speed*dt;if(padded>.34f){padded=0;Tread(Body.Position,1);}}
    }
    // The sounds that belong to moments of the scene.
    private static readonly (float At,string What)[] Moments=
    {
        (1.9f,"coo"),(4.5f,"voice"),(5.35f,"pad"),(5.7f,"pad"),(6.05f,"pad"),(6.9f,"cloth"),(12.2f,"cloth"),(13.45f,"knee"),(14.7f,"cloth"),(17.1f,"pad"),(17.5f,"pad"),(18.0f,"sniff"),(18.7f,"pad"),(19.0f,"pad"),(20.25f,"pad"),(20.5f,"coo"),(24.5f,"voice"),(27.25f,"coo"),(29.7f,"cloth"),(31.6f,"drip"),(33.5f,"drip"),(38.7f,"cloth"),(40.9f,"huff"),(41.2f,"pad"),(41.6f,"pad"),
        (42.45f,"yelp"),(42.8f,"pad"),(43.3f,"cloth"),(46.2f,"cloth"),(46.9f,"foot")
    };
    private void Cues(float was,float now)
    {
        foreach(var (at,what) in Moments)
        {
            if(at<was || at>=now)continue;
            switch(what)
            {
                case "pad":Tread(Body.Position,1);break;case "cloth":Cloth();break;case "knee":Cloth(-13);Sound(steps![1],host.Hero.Position,-14,.72f);break;case "foot":Sound(steps![2],host.Hero.Position,-10,.9f);break;
                case "drip":Sound(drips![1],Emblem+new Vector3(-5,1,-3),-15);break;default:Call(what);break;
            }
        }
    }
}

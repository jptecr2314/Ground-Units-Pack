using System;
#if !AUDIO_PREVIEW
using UnityEngine;
using HarmonyLib;
#endif
namespace Japensou.NuclearOption.StrategicLaser300M {
 // Original authored PCM, embedded so NOMM needs no external sound paths.
 public static class StrategicSoundSynth {
  public const int Rate=44100;
  static readonly string[] Resources={"ignition","beam-roar","cooling","capacitor-loop","ready","windup","vent","strategic-report"};
  public static double Duration(int kind)=>Samples(kind).Length/(double)Rate;
  public static float[] Samples(int kind) {
   using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("SL300.audio."+Resources[kind]+".wav")) {
    if(stream==null)throw new System.IO.InvalidDataException("Missing embedded laser audio");
    using(var r=new System.IO.BinaryReader(stream)) {
     if(new string(r.ReadChars(4))!="RIFF")throw new System.IO.InvalidDataException("Invalid audio container");
     r.ReadInt32();if(new string(r.ReadChars(4))!="WAVE")throw new System.IO.InvalidDataException("Invalid WAV");
     bool format=false;
     while(stream.Position+8<=stream.Length){string tag=new string(r.ReadChars(4));int size=r.ReadInt32();long next=stream.Position+size+(size&1);
      if(size<0||next>stream.Length)throw new System.IO.InvalidDataException("Invalid audio chunk");
      if(tag=="fmt "){if(size<16||r.ReadInt16()!=1||r.ReadInt16()!=1||r.ReadInt32()!=Rate)throw new System.IO.InvalidDataException("Expected mono PCM44100");r.ReadInt32();r.ReadInt16();if(r.ReadInt16()!=16)throw new System.IO.InvalidDataException("Expected PCM16");format=true;}
      else if(tag=="data"){if(!format||(size&1)!=0)throw new System.IO.InvalidDataException("Missing audio format");var result=new float[size/2];for(int i=0;i<result.Length;i++)result[i]=r.ReadInt16()/32768f;return result;}
      stream.Position=next;
     }
     throw new System.IO.InvalidDataException("Missing audio samples");
    }
   }
  }
 }
#if !AUDIO_PREVIEW
 public sealed class StrategicLaserSound:MonoBehaviour {
  public StrategicLaserController controller;
  public static AudioClip[] Clips;
  public int FireTransitions{get;private set;}public int CoolingTransitions{get;private set;}
  public bool NativeSourcesConfigured{get;private set;}
  public float LastSoundDelay{get;private set;}
  public AudioSource ChargeSource=>null;
  public AudioSource WindupSource=>windup;public AudioSource VentSource=>vent;
  public bool ReleaseFading=>false;public bool BeamSoundPlaying=>report&&report.isPlaying;
  public bool IgnitionPlaying=>BeamSoundPlaying;public bool TailPlaying=>BeamSoundPlaying;
  AudioSource windup,vent,report;bool initialized;
  sealed class Voice {public AudioSource source;public AudioLowPassFilter filter;public float emitted,duration,gain;public bool active,logged;public int kind;}
  readonly Voice[] voices=new Voice[24];
  float nextFilter;float cutoff=18000;
  static float Master=>Mathf.Clamp(StrategicLaserPlugin.AudioLevel*StrategicLaserPlugin.Value(StrategicLaserPlugin.CinematicGain,1.25f),0,.9f);
  static readonly string[] Names={"SL300 atomic ignition","SL300 atomic breath","SL300 energy decay","SL300 capacitor","SL300 ready","SL300 rising charge","SL300 cooling vents","SL300 strategic report"};
  public static void Prepare(Laser laser){
   if(Clips==null){Clips=new AudioClip[8];for(int i=0;i<8;i++){var samples=StrategicSoundSynth.Samples(i);Clips[i]=AudioClip.Create(Names[i],samples.Length,1,StrategicSoundSynth.Rate,false);Clips[i].SetData(samples,0);}}
   AccessTools.Field(typeof(Laser),"fireStart").SetValue(laser,Clips[0]);AccessTools.Field(typeof(Laser),"fireSustained").SetValue(laser,Clips[1]);AccessTools.Field(typeof(Laser),"fireEnd").SetValue(laser,Clips[2]);AccessTools.Field(typeof(Laser),"modifyPitch").SetValue(laser,false);
  }
  void Start(){EnsureInitialized();}
  bool EnsureInitialized(){
   if(initialized)return true;if(!controller)controller=GetComponent<StrategicLaserController>();
   if(!controller||!controller.IsOwned||!controller.laser||!controller.muzzle)return false;
   Prepare(controller.laser);
   for(int i=0;i<voices.Length;i++){
    var g=new GameObject("SL300 timeline voice "+i);g.transform.SetParent(controller.muzzle,false);
    var a=g.AddComponent<AudioSource>();a.playOnAwake=false;a.loop=false;a.spatialBlend=1;a.dopplerLevel=0;a.spread=35;a.minDistance=40;a.maxDistance=80000;a.rolloffMode=AudioRolloffMode.Custom;
    a.SetCustomCurve(AudioSourceCurveType.CustomRolloff,new AnimationCurve(new Keyframe(0,1),new Keyframe(.00125f,.85f),new Keyframe(.0375f,.55f),new Keyframe(.125f,.24f),new Keyframe(.5f,.045f),new Keyframe(1,0)));
    if(SoundManager.i)a.outputAudioMixerGroup=SoundManager.i.HeavyEffectsMixer?SoundManager.i.HeavyEffectsMixer:SoundManager.i.EffectsMixer;
    a.priority=64;voices[i]=new Voice{source=a,filter=g.AddComponent<AudioLowPassFilter>()};
   }
   initialized=true;NativeSourcesConfigured=true;return true;
  }
  float Distance(){var m=CameraStateManager.i;return m?Vector3.Distance(m.transform.position,controller.muzzle.position):0;}
  AudioSource Emit(int kind,float duration,float gain){
   // BeginWindup can run before Unity calls Start. Initialise here, never drop it.
   if(!EnsureInitialized())return null;
   Voice v=null;foreach(var candidate in voices)if(!candidate.active){v=candidate;break;}
   if(v==null){v=voices[0];foreach(var candidate in voices)if(candidate.emitted<v.emitted)v=candidate;v.source.Stop();}
   v.kind=kind;v.emitted=Time.timeSinceLevelLoad;v.duration=duration;v.gain=gain;v.active=true;v.logged=false;v.source.clip=Clips[kind];
   LastSoundDelay=StrategicCinematicTiming.AcousticDelay(Distance());
   StrategicLaserPlugin.Log?.LogInfo("SL300 audio EMIT kind="+kind+" game_t="+v.emitted.ToString("F2")+" distance_m="+Distance().ToString("F0")+" travel_s="+LastSoundDelay.ToString("F2"));
   Tick();return v.source;
  }
  public void BeginWindup(float seconds){windup=Emit(5,Mathf.Max(.5f,seconds),.78f);}
  public void EndWindup(){if(!initialized)return;float now=Time.timeSinceLevelLoad;foreach(var v in voices)if(v.active&&v.kind==5){v.duration=Mathf.Min(v.duration,Mathf.Max(0,now-v.emitted));v.active=false;v.source.Stop();}}
  public void PlayVents(){if(!EnsureInitialized())return;vent=Emit(6,Clips[6].length,.5f);}
  public void BeginPulse(){FireTransitions++;float power=controller?controller.Cycle.ShotPowerFraction:1;report=Emit(7,5/Mathf.Lerp(1.35f,1,power),1);}
  public void EndPulse(){CoolingTransitions++;}
  public static bool NativeSoundAllowed(Laser __instance){var u=__instance.attachedUnit;return !StrategicLaserController.Owns(u);}
  void LateUpdate(){Tick();}
  void Tick(){
   if(!initialized)return;if(!controller||!controller.owner||controller.owner.disabled){StopAll();return;}
   float now=Time.timeSinceLevelLoad,metres=Distance();LastSoundDelay=StrategicCinematicTiming.AcousticDelay(metres);
   bool filters=Time.unscaledTime>=nextFilter;if(filters){nextFilter=Time.unscaledTime+.1f;cutoff=Mathf.Lerp(18000,500,Mathf.Clamp01(metres/4000));}
   foreach(var v in voices){if(!v.active)continue;var a=v.source;
    if(now-v.emitted>240+v.duration+1){v.active=false;a.Stop();continue;}
    if(Time.timeScale<=0){a.Pause();continue;}
    float position=StrategicCinematicTiming.AudiblePosition(now,v.emitted,metres,v.duration,a.clip.length);
    if(position<0||position>=a.clip.length){if(a.isPlaying)a.Stop();continue;}
    if(filters)v.filter.cutoffFrequency=cutoff;
    a.volume=Master*v.gain;a.pitch=Mathf.Clamp(a.clip.length/v.duration*Time.timeScale,.1f,3);
    // Seek on camera jumps, floating-origin changes or time acceleration. Normal
    // playback is continuous; no restarting/scheduling every frame.
    if(!a.isPlaying){a.time=Mathf.Clamp(position,0,a.clip.length-.001f);a.Play();}
    else if(Mathf.Abs(a.time-position)>.18f)a.time=Mathf.Clamp(position,0,a.clip.length-.001f);
    if(!v.logged){v.logged=true;StrategicLaserPlugin.Log?.LogInfo("SL300 audio HEARD kind="+v.kind+" game_t="+now.ToString("F2")+" distance_m="+metres.ToString("F0")+" clip_s="+position.ToString("F2"));}
   }
  }
  void StopAll(){if(!initialized)return;foreach(var v in voices){v.active=false;v.source.Stop();}}
  void OnDisable(){StopAll();}
 }
#endif
}

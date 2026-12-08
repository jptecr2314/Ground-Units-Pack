using System;
namespace Japensou.NuclearOption.StrategicLaser300M {
 public static class StrategicCinematicTiming {
  public static float Preparation(float power,float full){power=Math.Max(0,Math.Min(1,power));return 3+(Math.Max(3,full)-3)*(float)Math.Sqrt(power);}
  public static float Residual(float power){return .7f+1.1f*Math.Max(0,Math.Min(1,power));}
  public static float AcousticDelay(float metres){return Math.Max(0,Math.Min(240,metres/343f));}
  // Seconds in the sound clip at the listener's CURRENT position, in game time.
  // Negative/beyond clip length means that this emission is not audible now.
  public static float AudiblePosition(float now,float emitted,float metres,float duration,float clipLength){return (now-emitted-AcousticDelay(metres))*clipLength/Math.Max(.01f,duration);}
 }
}

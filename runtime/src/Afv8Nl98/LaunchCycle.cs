using System;
namespace JpT.Mods.NuclearOption.Nl98 {
    // Pure timing gate: gameplay resources and native ammunition stay with the launcher.
    public sealed class LaunchCycle {
        public const double Delay=.075, Opening=.350;
        public const float MinimumElevation=10f;
        public static bool AllowsElevation(float degrees) { return !float.IsNaN(degrees) && !float.IsInfinity(degrees) && degrees>=MinimumElevation; }
        // Initial launch attitude, not a ballistic intercept solver. Native ARH
        // guidance keeps responsibility for flight and interception afterwards.
        public static float LaunchElevation(double horizontalMetres,double heightMetres) {
            if(double.IsNaN(horizontalMetres)||double.IsNaN(heightMetres)||double.IsInfinity(horizontalMetres)||double.IsInfinity(heightMetres))return MinimumElevation;
            horizontalMetres=Math.Max(0,horizontalMetres);
            double loft=5+10*Math.Max(0,Math.Min(1,(horizontalMetres-2000)/28000));
            double los=Math.Atan2(heightMetres,horizontalMetres)*180/Math.PI;
            return (float)Math.Max(MinimumElevation,Math.Min(85,los+loft));
        }
        public bool Busy { get; private set; }
        public int Cell { get; private set; }
        public int NextCell { get; private set; }
        double started;
        public bool Begin(double now,int ammo) {
            if (Busy || ammo<=0) return false;
            Cell=NextCell;started=now;Busy=true;return true;
        }
        public float Open(double now) { return !Busy?0:(float)Math.Max(0,Math.Min(1,(now-started-Delay)/Opening)); }
        public bool Prepare(double now) { return Busy && now-started>=Delay-1e-9; }
        public bool Release(double now,bool ready) { return Busy && ready && now-started>=Delay+Opening-1e-9; }
        public void Complete(bool fired) { if(fired)NextCell=(Cell+1)%8;Busy=false; }
        public void Reset() { Busy=false;NextCell=0; }
    }
}

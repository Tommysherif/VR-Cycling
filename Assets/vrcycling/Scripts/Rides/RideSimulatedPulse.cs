using System;

// A synthetic value for the desktop free-ride HUD. Keep this per ride and
// separate from heart-rate sensors and the rider's speed model.
public sealed class RideSimulatedPulse
{
    const double Rest = 73;
    const double DisplayInterval = .5;
    double level = Rest;
    double elapsed;
    double nextDisplay = DisplayInterval;

    public int Bpm { get; private set; } = (int)Rest;

    public void Step(float dt, float speedMps, bool pedalling, float grade)
    {
        if (!(dt > 0) || float.IsInfinity(dt)) return;
        if (float.IsNaN(speedMps) || float.IsInfinity(speedMps)) speedMps = 0;
        if (float.IsNaN(grade) || float.IsInfinity(grade)) grade = 0;

        // The desktop bike tops out at 14 m/s. Coasting at high speed should
        // still allow recovery. Grade is the vertical component of forward.
        double speed = Math.Max(0, Math.Min(1, speedMps / 14.0));
        double hill = Math.Max(-.08, Math.Min(.08, grade));
        double target = pedalling ? Rest + 22 + 63 * speed + 220 * hill : Rest;
        double responseSeconds = target > level ? 14 : 30;
        level += (target - level) * (1 - Math.Exp(-dt / responseSeconds));

        // Vary the readout slightly even at rest, without per-frame random
        // noise or changes to Unity's global random state.
        elapsed += dt;
        if (elapsed < nextDisplay) return;
        double t = Math.Floor(elapsed / DisplayInterval) * DisplayInterval;
        nextDisplay = t + DisplayInterval;
        double sway = 1.7 * Math.Sin(t * 1.24) + 1.1 * Math.Sin(t * .47) + .5 * Math.Sin(t * 1.87);
        Bpm = (int)Math.Round(level + sway);
    }
}

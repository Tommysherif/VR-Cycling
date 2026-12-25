using System;
using UnityEngine;

// Separate from the live sensor receiver.
public sealed class RideMotion
{
    public double Metres { get; private set; }
    public float Speed { get; private set; }
    public float Offset { get; private set; }
    public float Steering { get; private set; }
    public RideMotion(float offset=0f) { Offset=offset; }
    public float Along(float length) => (float)(Metres % length);
    public long Lap(float length) => 1L+(long)(Metres/length);

    public void Pedal(float dt,bool throttle,bool brake,float turn,float halfWidth)
    {
        // Bicycle coast-down with quadratic drag. Down brakes to a full stop.
        dt=Mathf.Clamp(dt,0,.1f);
        float before=Speed;
        float force=brake ? -5.6f : throttle ? 2.85f : -.31f;
        Speed=Mathf.Clamp(before+(force-.012f*before*before)*dt,0,14);
        float ds=(Speed+before)*dt*.5f;
        float limit=halfWidth-.66f;
        float input=Mathf.Clamp(turn,-1,1);
        float space=limit-Mathf.Sign(input)*Offset;
        float desired=input*18*Mathf.Clamp01(space/.74f)*Mathf.Clamp01(Speed/.8f);
        Steering=Mathf.MoveTowards(Steering,desired,dt*84);
        float radians=Steering*Mathf.Deg2Rad;
        Offset=Mathf.Clamp(Offset+Mathf.Sin(radians)*ds,-limit,limit);
        Metres+=ds*Mathf.Cos(radians);
    }
    public void ReadBike(float dt,bool fresh,float kph)
    {
        Speed=fresh && DataManager.IsFinite(kph) ? Mathf.Max(0,kph)/3.6f : 0;
        Metres+=Speed*Mathf.Clamp(dt,0,.25f);
    }
}

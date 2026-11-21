using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using WrongWay;
var old=Object.FindFirstObjectByType<RaceSession>();old.Restart();
await Wait.Until(()=>Object.FindFirstObjectByType<RaceSession>()!=old);
var race=Object.FindFirstObjectByType<RaceSession>();
await Wait.Until(()=>race.State==RaceState.Running);
float maximumLateral=0;bool cueShown=false,cueHiddenAfter=false;float maxWheelRotation=0;
var cockpit=Object.FindFirstObjectByType<DriverCockpit>();var rest=cockpit.steeringWheel.localRotation;
var cue=Object.FindFirstObjectByType<TurnCue>();
try
{
    while(race.State==RaceState.Running)
    {
        var target=race.path.Point(Mathf.Min(race.Travelled+12,race.finishDistance+10));
        var forward=race.car.transform.forward;forward.y=0;var delta=target-race.car.transform.position;delta.y=0;
        float alpha=Vector3.SignedAngle(forward,delta,Vector3.up)*Mathf.Deg2Rad;
        float wheelAngle=Mathf.Atan(2*2.43f*Mathf.Sin(alpha)/12)*Mathf.Rad2Deg;
        float maximumAngle=Mathf.Lerp(28,10,race.car.SpeedKph/3.6f/race.car.maxSpeed);
        float wanted=Mathf.Clamp(wheelAngle/maximumAngle,-1,1);
        var keys=new System.Collections.Generic.List<Key>();
        if(race.car.SpeedKph<63)keys.Add(Key.W);
        if(wanted<-.015f&&race.car.Steering>wanted)keys.Add(Key.A);
        if(wanted>.015f&&race.car.Steering<wanted)keys.Add(Key.D);
        InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(keys.ToArray()));
        maximumLateral=Mathf.Max(maximumLateral,race.LateralDistance);
        maxWheelRotation=Mathf.Max(maxWheelRotation,Quaternion.Angle(rest,cockpit.steeringWheel.localRotation));
        if(cue.IsVisible)cueShown=true;
        if(race.Travelled>race.path.TurnEnd+15&&!cue.IsVisible)cueHiddenAfter=true;
        await System.Threading.Tasks.Task.Delay(25);
    }
}
finally { InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState()); }
return new { state=race.State.ToString(),reason=race.ResultReason,elapsed=race.Elapsed,maximumLateral,cueShown,cueHiddenAfter,maxWheelRotation,progress=race.Travelled,finishHeading=race.car.transform.eulerAngles.y };

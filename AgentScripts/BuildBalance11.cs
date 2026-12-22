// Copy as Assets/BuildCareer.cs for Unity -executeMethod BuildCareer.Build. Add -pair for QA only.
// Run two QA players with -driver and -navigator. Add -stage0 through -stage5 and optionally -blind.
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
public static class BuildCareer
{
    public static void Build()
    {
        bool test = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pair") >= 0;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] {"Assets/WrongWay/Scenes/MainMenu.unity","Assets/WrongWay/Scenes/StraightTrack.unity"},
            locationPathName = test ? "Builds/Balance11/WrongWay.exe" : "Builds/0.11.0/WrongWay.exe",
            target = BuildTarget.StandaloneWindows64,
            extraScriptingDefines = test ? new[] {"PAIR_CHECK"} : new string[0]
        });
        if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Player build failed");
    }
}
#endif
#if PAIR_CHECK
namespace WrongWay
{
    using UnityEngine;
    using System;
    using Unity.Netcode;
    using Object=UnityEngine.Object;
    using UnityEngine.InputSystem;
    using UnityEngine.InputSystem.LowLevel;
    public sealed partial class CoopSession
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void TestPair() => new GameObject("Pair").AddComponent<PairRunner>();
        class PairRunner : MonoBehaviour
        {
            System.Collections.IEnumerator Start()
            {
                DontDestroyOnLoad(gameObject);
                QualitySettings.vSyncCount=0;
                Application.targetFrameRate=60;
                yield return null;
                var args=System.Environment.GetCommandLineArgs();
                bool Has(string flag) => System.Array.IndexOf(args,flag)>=0;
                bool host=Has("-driver"), blind=Has("-blind");
                int stage=0;
                for(int i=0;i<6;i++) if(Has("-stage"+i)) stage=i;
                Career.TestReset();
                if(host)
                {
                    RallyStage.Select(stage);
                    Career.Vehicle=Has("-farm") || stage==0 ? 0 : stage<3 ? 1 : 2;
                }
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                var kb=InputSystem.AddDevice<Keyboard>();
                var mouse=InputSystem.AddDevice<Mouse>();
                Current.Begin(true,host ? null : "127.0.0.1");
                float next=0,send=0,cap=50,work=0,peak=0,worst=0,last=-1,stalled=0;
                int side=0,packets=0,lifts=0;
                bool registered=false,raised=false;
                const string cue="QA.Cue";
                while(Time.realtimeSinceStartup<220)
                {
                    yield return null;
                    var r=Object.FindFirstObjectByType<RaceSession>();
                    if(!r) continue;
                    var msg=Current.network.CustomMessagingManager;
                    if(host && !registered)
                    {
                        registered=true;
                        msg.RegisterNamedMessageHandler(cue,(ulong sender,Unity.Netcode.FastBufferReader reader)=>{
                            reader.ReadValueSafe(out cap);
                            reader.ReadValueSafe(out work);
                            reader.ReadValueSafe(out side);
                            packets++;
                        });
                    }
                    if(r.State==RaceState.Won || r.State==RaceState.Lost)
                    {
                        yield return new WaitForSecondsRealtime(host?1.6f:.7f);
                        Debug.Log(FormattableString.Invariant($"RESULT {RallyStage.Index} {Career.Vehicle} {r.State} {r.Elapsed:F3} {r.PenaltySeconds} {r.Remaining:F2} {r.Travelled:F1} {Career.Money} {peak:F1} {worst:F2} {packets} {lifts} {r.Wiping} {r.MapDown} {r.ResultReason}"));
                        break;
                    }
                    if(r.State!=RaceState.Running) continue;
                    if(r.Raised && !raised) lifts++;
                    raised=r.Raised;
                    float speed=r.car.SpeedKph, pos=r.Travelled;
                    peak=Mathf.Max(peak,speed);
                    worst=Mathf.Max(worst,r.LateralDistance);
                    if(r.Elapsed>=next)
                    {
                        Debug.Log(FormattableString.Invariant($"TRACE {r.Elapsed:F3} {pos:F2} {speed:F2} {r.LateralDistance:F2} {r.DropId} {r.Raised} {r.Wiping} {r.Lights} {cap:F1}"));
                        next=r.Elapsed+.1f;
                    }
                    if(!host)
                    {
                        InputSystem.QueueStateEvent(kb,new KeyboardState(r.MapDown?Key.E:Key.None));
                        InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right,r.Elapsed%7<1.2f));
                        if(!blind && r.Elapsed>=send)
                        {
                            send=r.Elapsed+.05f;
                            Plan(r,Mathf.Max(12,speed/3.6f*2.5f),out cap,out work,out side);
                            using var w=new Unity.Netcode.FastBufferWriter(16,Unity.Collections.Allocator.Temp);
                            w.WriteValueSafe(cap);
                            w.WriteValueSafe(work);
                            w.WriteValueSafe(side);
                            msg.SendNamedMessage(cue,Unity.Netcode.NetworkManager.ServerClientId,w,Unity.Netcode.NetworkDelivery.UnreliableSequenced);
                            packets++;
                        }
                        continue;
                    }
                    if(pos>last+1) { last=pos; stalled=r.Elapsed; }
                    if(r.Elapsed-stalled>12 && stalled>=0) { Debug.LogWarning("BLOCKED"); stalled=-1000; }
                    if(blind) Plan(r,10,out cap,out work,out side);
                    float d=pos+Mathf.Clamp(speed*.15f,4.2f,7.5f);
                    float shift=-side*1.95f*Mathf.Clamp01((18-Mathf.Abs(d-work))/10);
                    var target=r.path.Point(d)+Vector3.Cross(Vector3.up,r.path.Direction(d))*shift;
                    var delta=target-r.car.transform.position;
                    delta.y=0;
                    float alpha=Vector3.SignedAngle(r.car.transform.forward,delta,Vector3.up)*Mathf.Deg2Rad;
                    float angle=Mathf.Atan(4.86f*Mathf.Sin(alpha)/Mathf.Max(delta.magnitude,.1f))*Mathf.Rad2Deg;
                    float wanted=angle/Mathf.Lerp(28,10,speed/3.6f/r.car.maxSpeed);
                    var keys=new System.Collections.Generic.List<Key>();
                    if(!r.Wiping && r.Elapsed<1) keys.Add(Key.F);
                    if(speed<cap) keys.Add(Key.W);
                    if(speed>cap+4) keys.Add(Key.Space);
                    if(wanted<-.015f && r.car.Steering>wanted) keys.Add(Key.A);
                    if(wanted>.015f && r.car.Steering<wanted) keys.Add(Key.D);
                    InputSystem.QueueStateEvent(kb,new KeyboardState(keys.ToArray()));
                }
                Application.Quit();
            }

            // Only high-level advice travels on QA.Cue. Steering stays local to the driver.
            static void Plan(RaceSession r,float horizon,out float limit,out float marker,out int side)
            {
                float pos=r.Travelled;
                limit=50; marker=0; side=0;
                for(float s=pos-2;s<=pos+horizon-5;s+=2)
                {
                    float change=Vector3.Angle(r.path.Direction(s),r.path.Direction(s+5));
                    if(change>10) limit=Mathf.Min(limit,Mathf.Clamp(3.6f*Mathf.Sqrt(26/(change*Mathf.Deg2Rad)),23,46));
                }
                foreach(var (where,sign) in RallyStage.Current.Works)
                    if(where>=pos-14 && where<=pos+horizon)
                    {
                        marker=where;
                        side=sign;
                        limit=Mathf.Min(limit,35);
                    }
            }
        }
    }
}
#endif

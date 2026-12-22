// Copy as Assets/BuildCareer.cs for Unity -executeMethod BuildCareer.Build. Add -pair for QA only.
// Run two QA players with -driver and -navigator. Default route is Farm Lane. Add -slow for lower impact speed.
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
            locationPathName = test ? "Builds/Ragdoll13/WrongWay.exe" : "Builds/0.13.0/WrongWay.exe",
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

                bool slow=Has("-slow"), hit=false, restarting=false, recovered=false;
                float peak=0, gap=0, neckAngle=0, elbow=0;
                int joints=0, links=0;
                int original=0;
                while(Time.realtimeSinceStartup<95)
                {
                    yield return null;
                    var r=Object.FindFirstObjectByType<RaceSession>();
                    if(!r || r.State!=RaceState.Running) continue;
                    if(original==0) original=r.GetInstanceID();
                    var car=r.car;
                    var crew=car.transform.Find(host ? "Beaver(Clone)" : "Mole(Clone)");
                    if(r.GetInstanceID()!=original)
                    {
                        if(r.Elapsed<.6f) continue;
                        Debug.Log($"RESET id={r.DropId} damage={r.Damage} map={r.MapDown} cap={car.maxSpeed*3.6f} torque={car.motorTorque} penalty={r.PenaltySeconds}");
                        yield return new WaitForSecondsRealtime(host?.5f:1.2f);
                        break;
                    }
                    if(r.DropId>0)
                    {
                        float age=r.Elapsed-r.LastImpact;
                        if(!hit)
                        {
                            hit=true;
                            Debug.Log($"CRASH d={r.Travelled} id={r.DropId} damage={r.Damage} map={r.MapDown} cap={car.maxSpeed*3.6f} torque={car.motorTorque} penalty={r.PenaltySeconds} kick={r.Recoil}");
                        }
                        if(age<.9f)
                        {
                            int count=0, bodies=0;
                            foreach(var j in Object.FindObjectsByType<ConfigurableJoint>(FindObjectsSortMode.None))
                            {
                                if(!j.gameObject.scene.name.StartsWith("Seat physics")) continue;
                                count++;
                                if(j.connectedBody)
                                {
                                    var anchor=j.connectedBody.transform.TransformPoint(j.connectedAnchor);
                                    gap=Mathf.Max(gap,(j.transform.TransformPoint(j.anchor)-anchor).magnitude);
                                }
                                if(j.name=="Head") neckAngle=Mathf.Max(neckAngle,Quaternion.Angle(j.transform.rotation,j.connectedBody.rotation));
                                if(j.name=="Forearm") elbow=Mathf.Max(elbow,j.GetComponent<Rigidbody>().angularVelocity.magnitude);
                            }
                            foreach(var body in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
                                if(body.gameObject.scene.name.StartsWith("Seat physics") && !body.isKinematic) bodies++;
                            joints=Mathf.Max(count,joints);
                            links=Mathf.Max(bodies,links);
                        }
                        if(crew) peak=Mathf.Max(peak,Mathf.Abs(crew.localPosition.z+.53f));
                        if(!recovered && age>1.3f && !r.MapDown)
                        {
                            recovered=true;
                            Debug.Log($"JOINTS count={joints} links={links} maxGap={gap} neck={neckAngle} elbow={elbow} active={Object.FindObjectsByType<ConfigurableJoint>(FindObjectsSortMode.None).Length}");
                            int stars=0;
                            foreach(Transform child in car.transform)
                                if(child.name=="Glass fracture" && child.gameObject.activeSelf) stars++;
                            Debug.Log($"RECOVER id={r.DropId} map={r.MapDown} damage={r.Damage} peak={peak} stars={stars} rest={crew?.localPosition}");
                        }
                        if(host && age>2.4f && !restarting)
                        {
                            restarting=true;
                            r.Restart();
                        }
                        InputSystem.QueueStateEvent(kb,new KeyboardState(host ? Key.Space : age>.7f && r.MapDown ? Key.E : Key.None));
                        InputSystem.QueueStateEvent(mouse,new MouseState());
                        continue;
                    }
                    if(!host)
                    {
                        InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right,true));
                        continue;
                    }
                    float pos=r.Travelled, speed=car.SpeedKph;
                    float d=pos+Mathf.Clamp(speed*.15f,4.2f,7.5f);
                    var obstacle=RallyStage.Current.Works[0];
                    float shift=obstacle.side*2.35f*Mathf.Clamp01((d-obstacle.distance+30)/16);
                    var target=r.path.Point(d)+Vector3.Cross(Vector3.up,r.path.Direction(d))*shift;
                    var delta=target-r.car.transform.position;
                    delta.y=0;
                    float alpha=Vector3.SignedAngle(r.car.transform.forward,delta,Vector3.up)*Mathf.Deg2Rad;
                    float angle=Mathf.Atan(4.86f*Mathf.Sin(alpha)/Mathf.Max(delta.magnitude,.1f))*Mathf.Rad2Deg;
                    float wanted=angle/Mathf.Lerp(28,10,speed/3.6f/r.car.maxSpeed);
                    var keys=new System.Collections.Generic.List<Key>();
                    if(speed<(slow ? 30 : 58)) keys.Add(Key.W);
                    if(wanted<-.015f && r.car.Steering>wanted) keys.Add(Key.A);
                    if(wanted>.015f && r.car.Steering<wanted) keys.Add(Key.D);
                    InputSystem.QueueStateEvent(kb,new KeyboardState(keys.ToArray()));
                }
                Application.Quit();
            }

        }
    }
}
#endif

// Copy as Assets/BuildCareer.cs for Unity -executeMethod BuildCareer.Build. Add -pair for QA only.
// LAN QA: -driver hosts, -navigator joins. Add -swap on both players to drive as guest.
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
            locationPathName = test ? "Builds/Farm16/WrongWay.exe" : "Builds/0.16.1/WrongWay.exe",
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
        [DefaultExecutionOrder(800)]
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
                bool host=Has("-driver");
                Career.TestReset();
                Career.Complete(50);
                bool sport=Career.Choose(1);
                Career.Complete(50);
                Career.Complete(50);
                Career.TestReload();
                Debug.Log($"FARM sport={sport} rally={Career.Choose(2)} deliveries={Career.Deliveries} routes={RallyStage.All.Length}");
                Career.TestReset();
                Career.Vehicle=0;
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                var kb=InputSystem.AddDevice<Keyboard>();
                var mouse=InputSystem.AddDevice<Mouse>();
                Current.Begin(true,host ? null : "127.0.0.1");
                var c=Current;
                bool nav=host==Has("-swap");
                float deadline=Time.realtimeSinceStartup+55;
                bool conflict=false, selected=false, confirmed=false, tested=false;
                float changeAt=0;
                while(Time.realtimeSinceStartup<deadline)
                {
                    yield return null;
                    if(c.stageConfirmed && c.readyButton && !confirmed)
                    {
                        if(c.seat==Seat.None) c.driverButton.onClick.Invoke();
                        if(!conflict && c.partner==Seat.Driver && !c.readyButton.interactable)
                        {
                            conflict=true;
                            changeAt=Time.realtimeSinceStartup+1;
                            Debug.Log("ROLE conflict blocked");
                        }
                        if(conflict && !selected && Time.realtimeSinceStartup>changeAt)
                        {
                            if(nav) c.navigatorButton.onClick.Invoke();
                            selected=true;
                        }
                        if(selected && c.readyButton.interactable && (!host || c.partnerReady))
                        {
                            c.readyButton.onClick.Invoke();
                            if(!host && !tested)
                            {
                                c.readyButton.onClick.Invoke();
                                tested=true;
                            }
                            else confirmed=true;
                        }
                    }
                    var r=Object.FindFirstObjectByType<RaceSession>();
                    if(!r || r.State!=RaceState.Running) continue;
                    var car=r.car;
                    var wheel=car.GetComponentInChildren<DriverCockpit>().steeringWheel;
                    float left=0,right=0,error=0;
                    var paws=new System.Collections.Generic.List<Transform>();
                    foreach(Transform t in car.transform) if(t.name=="Paw") paws.Add(t);
                    float start=r.Elapsed;
                    while(r.Elapsed-start<2.8f)
                    {
                        if(!nav) InputSystem.QueueStateEvent(kb,new KeyboardState(r.Elapsed-start<1 ? Key.A : r.Elapsed-start<2 ? Key.D : Key.None));
                        yield return null;
                        left=Mathf.Min(left,car.Steering);
                        right=Mathf.Max(right,car.Steering);
                        for(int i=0;i<2;i++)
                            error=Mathf.Max(error,Vector3.Distance(wheel.InverseTransformPoint(paws[i].position),new Vector3(i==0?-.218f:.218f,.026f,-.025f)));
                    }
                    Debug.Log($"FARM steering={left}/{right} gripError={error} paws={paws.Count}");
                    if(host)
                    {
                        var probe=car.gameObject.AddComponent<Probe>();
                        var body=car.Body;
                        float y=body.position.y;
                        void Launch(Vector3 target, Vector3 dir, float speed)
                        {
                            var origin=target-dir*3.1f;
                            origin.y=y;
                            body.position=origin;
                            body.rotation=Quaternion.LookRotation(dir);
                            body.angularVelocity=Vector3.zero;
                            body.linearVelocity=dir*speed;
                        }
                        var post=r.path.Point(12)+Quaternion.LookRotation(r.path.Direction(12))*Vector3.right*5.2f;
                        Launch(post,Vector3.right,4);
                        yield return new WaitForSeconds(.9f);
                        Debug.Log($"FARM slow damage={r.Damage} map={r.MapDown}");
                        Launch(post,Vector3.right,15);
                        yield return new WaitForSeconds(1.35f);
                        Debug.Log($"FARM post hits={r.DropId} damage={r.Damage} penalty={r.PenaltySeconds} map={r.MapDown}");
                        for(int i=1;i<1000;i++)
                        {
                            var origin=r.path.Point(i*.1f)+Vector3.up*1.6f;
                            if(!Physics.Raycast(origin,Vector3.left,out var hit,10) || hit.transform.name!="Grove") continue;
                            Debug.Log("FARM trunk at "+hit.point);
                            Launch(hit.point,Vector3.left,16);
                            break;
                        }
                        yield return new WaitForSeconds(.85f);
                    }
                    else yield return new WaitForSeconds(3.35f);
                    Debug.Log($"FARM final hits={r.DropId} damage={r.Damage} penalty={r.PenaltySeconds} map={r.MapDown} state={r.State}");
                    yield return new WaitForSecondsRealtime(.8f);
                    Application.Quit();
                    yield break;
                }
                Debug.LogError("FARM timeout");
                Application.Quit();
            }
        }
        class Probe : MonoBehaviour
        {
            void OnCollisionEnter(Collision hit) => Debug.Log($"FARM contact {hit.transform.name} speed={hit.relativeVelocity.magnitude}");
        }
    }
}
#endif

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
            locationPathName = test ? "Builds/Roles15/WrongWay.exe" : "Builds/0.15.0/WrongWay.exe",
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
                var c=Current;
                bool nav=host==Has("-swap");
                float deadline=Time.realtimeSinceStartup+55;
                bool conflict=false, selected=false, confirmed=false, tested=false, retry=false, passed=false;
                float changeAt=0, finishAt=0;
                RaceSession first=null;
                int id=0;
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
                    if(!r) continue;
                    if(id!=0 && r.GetInstanceID()!=id && r.State==RaceState.Running)
                    {
                        Debug.Log("ROLE restart "+(passed && r.IsNavigator==nav ? "PASS":"FAIL"));
                        yield return new WaitForSecondsRealtime(1);
                        Application.Quit();
                        yield break;
                    }
                    if(r.State==RaceState.Running && !retry)
                    {
                        if(!first)
                        {
                            first=r;
                            id=r.GetInstanceID();
                            finishAt=Time.realtimeSinceStartup+3;
                            InputSystem.QueueStateEvent(kb,nav ? new KeyboardState(Key.S) : new KeyboardState(Key.W,Key.F,Key.L));
                            if(nav) InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right,true));
                        }
                        if(!passed && r.car.SpeedKph>4 && r.Wiping && r.Lights && r.Raised &&
                           r.IsNavigator==nav && r.car.Replica!=host && r.ui.restart.interactable!=nav && r.car.Throttle>0)
                        {
                            passed=true;
                            Debug.Log("ROLE controls PASS nav="+nav+" speed="+r.car.SpeedKph);
                        }
                        if(host && Time.realtimeSinceStartup>finishAt)
                        {
                            Debug.Log("ROLE finish speed="+r.car.SpeedKph+" wipers="+r.Wiping+" lights="+r.Lights+" map="+r.Raised);
                            r.Finish(true,"TEST");
                        }
                    }
                    if(r.State==RaceState.Won && !retry)
                    {
                        retry=true;
                        yield return new WaitForSecondsRealtime(.6f);
                        if(!nav && r) r.ui.restart.onClick.Invoke();
                    }
                }
                Debug.LogError("ROLE timeout "+c.seat+" partner="+c.partner+" ready="+c.ready+" linked="+c.stageConfirmed);
                Application.Quit();
            }
        }
    }
}
#endif

// Copy to Assets for Unity -executeMethod ReleaseSeven.Build. Add -pair for QA only.
// Run two QA players with -driver and -navigator. Add -impact to both for the crash test.
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
public static class ReleaseSeven
{
    public static void Build()
    {
        bool test = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pair") >= 0;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] {"Assets/WrongWay/Scenes/MainMenu.unity","Assets/WrongWay/Scenes/StraightTrack.unity"},
            locationPathName = test ? "Builds/Pair8/WrongWay.exe" : "Builds/0.8.0/WrongWay.exe",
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
                bool solo=System.Array.IndexOf(args,"-solo")>=0;
                bool host=solo || System.Array.IndexOf(args,"-driver")>=0;
                int route=4;
                for(int i=0;i<5;i++) if(System.Array.IndexOf(args,"-stage"+i)>=0) route=i;
                if(System.Array.IndexOf(args,"-photos")>=0)
                {
                    var ui=Object.FindFirstObjectByType<PrototypeUI>();
                    ui.play.onClick.Invoke();
                    yield return new WaitForSeconds(.65f);
                    ScreenCapture.CaptureScreenshot(Application.dataPath+"/../../Stages.png");
                    yield return new WaitForSeconds(.6f);
                    for(int i=0;i<5;i++)
                    {
                        if(i==0)
                            Current.panel.GetComponentsInChildren<UnityEngine.UI.Button>()[0].onClick.Invoke();
                        else
                        {
                            RallyStage.Select(i);
                            UnityEngine.SceneManagement.SceneManager.LoadScene("StraightTrack");
                        }
                        yield return new WaitForSeconds(3.2f);
                        var race=Object.FindFirstObjectByType<RaceSession>();
                        race.car.CanDrive=false;
                        yield return new WaitForSeconds(.2f);
                        ScreenCapture.CaptureScreenshot(Application.dataPath+"/../../Stage"+i+".png");
                        yield return new WaitForSeconds(.45f);
                        if(i==4)
                        {
                            race.ReadLights(false);
                            yield return new WaitForSeconds(.45f);
                            ScreenCapture.CaptureScreenshot(Application.dataPath+"/../../LightsOff.png");
                            yield return new WaitForSeconds(.7f);
                        }
                    }
                    Application.Quit();
                    yield break;
                }
                if(host) RallyStage.Select(route);
                if(solo) UnityEngine.SceneManagement.SceneManager.LoadScene("StraightTrack");
                else Current.Begin(true,host ? null : "127.0.0.1");
                var kb=InputSystem.AddDevice<Keyboard>();
                bool crash=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-impact")>=0;
                float next=0, end=0;
                bool dropped=false;
                while(Time.realtimeSinceStartup<(crash?70:180))
                {
                    yield return null;
                    var r=Object.FindFirstObjectByType<RaceSession>();
                    if(!r) continue;
                    if(crash && r.MapDown && !dropped)
                    {
                        dropped=true;
                        Debug.Log($"DROP {r.Elapsed} weather={r.Weather} lights={r.Lights} wipe={r.Wiping} hits={r.DropId} penalty={r.PenaltySeconds}");
                    }
                    if(crash && dropped && !r.MapDown && end==0)
                    {
                        Debug.Log($"RECOVER {r.Elapsed} weather={r.Weather} lights={r.Lights} wipe={r.Wiping} hits={r.DropId} penalty={r.PenaltySeconds} timer={r.ui.timer.text}");
                        end=Time.realtimeSinceStartup+(host?4:2);
                    }
                    if(r.Elapsed>=next || (end==0 && (r.State==RaceState.Won || r.State==RaceState.Lost)))
                    {
                        Debug.Log($"PAIR {r.State} t={r.Elapsed:F2} d={r.Travelled:F1} lateral={r.LateralDistance:F2} speed={r.car.SpeedKph:F1} weather={r.Weather} lights={r.Lights} wipe={r.Wiping} hits={r.DropId} map={r.MapDown} {r.ui.resultDetail.text}");
                        next=r.Elapsed+2;
                        if(r.State==RaceState.Won || r.State==RaceState.Lost) end=Time.realtimeSinceStartup+(host?4:2);
                    }
                    if(end>0 && Time.realtimeSinceStartup>end) break;
                    if(r.State!=RaceState.Running) continue;
                    if(!host) { InputSystem.QueueStateEvent(kb,new KeyboardState(r.MapDown?Key.E:Key.None)); continue; }
                    float d=r.Travelled+5;
                    float Offset(float s) => Mathf.Clamp01((13-Mathf.Abs(d-s))/8);
                    float shift=0;
                    foreach(var (marker,side) in RallyStage.Current.Works)
                        shift+=side*Offset(marker)*(crash ? 2.4f : -1.6f);
                    var target=r.path.Point(d)+Vector3.Cross(Vector3.up,r.path.Direction(d))*shift;
                    var delta=target-r.car.transform.position;
                    delta.y=0;
                    float alpha=Vector3.SignedAngle(r.car.transform.forward,delta,Vector3.up)*Mathf.Deg2Rad;
                    float angle=Mathf.Atan(4.86f*Mathf.Sin(alpha)/delta.magnitude)*Mathf.Rad2Deg;
                    float wanted=angle/Mathf.Lerp(28,10,r.car.SpeedKph/3.6f/r.car.maxSpeed);
                    var keys=new System.Collections.Generic.List<Key>();
                    if (r.Elapsed < 1 && !r.Wiping) keys.Add(Key.F);
                    if (r.Elapsed > 4 && r.Elapsed < 5 && r.Lights) keys.Add(Key.L);
                    if (r.Elapsed > 6 && !r.Lights) keys.Add(Key.L);
                    if(crash && dropped) keys.Add(Key.Space);
                    else if(r.car.SpeedKph<27) keys.Add(Key.W);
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

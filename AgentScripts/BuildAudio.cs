// Copy to Assets for Unity -executeMethod BuildCareer.Build. Add -pair for QA only.
// Run two QA players with -driver and -navigator. Add -impact to both for the crash test.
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
            locationPathName = test ? "Builds/PairAudio/WrongWay.exe" : "Builds/0.10.0/WrongWay.exe",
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
                Career.TestReset();
                int route=0;
                for(int i=0;i<RallyStage.All.Length;i++) if(System.Array.IndexOf(args,"-stage"+i)>=0) route=i;
                if(System.Array.IndexOf(args,"-photos")>=0)
                {
                    var ui=Object.FindFirstObjectByType<PrototypeUI>();
                    ui.play.onClick.Invoke();
                    yield return new WaitForSeconds(.65f);
                    ScreenCapture.CaptureScreenshot(Application.dataPath+"/../../FarmStart.png");
                    yield return new WaitForSeconds(.5f);
                    void Check(bool ok,string name) => Debug.Log($"CHECK {name} {ok}");
                    Check(!Career.Choose(1) && !Career.Expand() && Career.Money==0,"locked");
                    Check(Career.Payment(Career.Limit)==0 && Career.Payment(65)>Career.Payment(90),"payment");
                    for(int i=0;i<6;i++) { RallyStage.Select(i); Career.Complete(72); }
                    Check(Career.Choose(1) && Career.Choose(2) && Career.Expand() && Career.Expand() && !Career.Expand(),"market");
                    int saved=Career.Money;
                    Career.TestReload();
                    Check(Career.Money==saved && Career.Selected==2 && Career.Farm==2 && Career.Unlocked==5,"reload");
                    Current.SelectStage();
                    yield return new WaitForSeconds(.5f);
                    ScreenCapture.CaptureScreenshot(Application.dataPath+"/../../FarmComplete.png");
                    yield return new WaitForSeconds(.5f);
                    Career.TestReset();
                    Current.SelectStage();
                    Current.panel.Find("Stage 0").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    yield return new WaitForSeconds(3.4f);
                    var race=Object.FindFirstObjectByType<RaceSession>();
                    ScreenCapture.CaptureScreenshot(Application.dataPath+"/../../CareerDash.png");
                    yield return new WaitForSeconds(.5f);
                    typeof(RaceSession).GetProperty("Elapsed").SetValue(race,(float)Career.Limit);
                    yield return new WaitForSeconds(.5f);
                    Check(race.State==RaceState.Lost && Career.Money==0 && Career.Unlocked==0,"timeout");
                    ScreenCapture.CaptureScreenshot(Application.dataPath+"/../../CareerLoss.png");
                    yield return new WaitForSeconds(.5f);
                    race.Restart();
                    yield return new WaitForSeconds(3.5f);
                    race=Object.FindFirstObjectByType<RaceSession>();
                    race.Finish(true,"DONE");
                    race.Finish(true,"DONE");
                    yield return new WaitForSeconds(.5f);
                    Check(Career.Money==Career.Payment(race.DeliveryTime) && Career.Unlocked==1,"one payout");
                    ScreenCapture.CaptureScreenshot(Application.dataPath+"/../../CareerWin.png");
                    yield return new WaitForSeconds(.8f);
                    Application.Quit();
                    yield break;
                }
                if(host) { RallyStage.Select(route); Career.Vehicle=route==0 ? 0 : 2; }
                if(solo) UnityEngine.SceneManagement.SceneManager.LoadScene("StraightTrack");
                else Current.Begin(true,host ? null : "127.0.0.1");
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                var kb=InputSystem.AddDevice<Keyboard>();
                bool radio=System.Array.IndexOf(args,"-radio")>=0;
                bool photo=false;
                bool crash=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-impact")>=0;
                float next=0, end=0;
                bool dropped=false;
                while(Time.realtimeSinceStartup<(crash?70:180))
                {
                    yield return null;
                    var r=Object.FindFirstObjectByType<RaceSession>();
                    if(end>0 && Time.realtimeSinceStartup>end) break;
                    if(radio && Time.realtimeSinceStartup>45) break;
                    if(!r) continue;
                    if (radio && r.Elapsed>2 && !photo)
                    {
                        photo=true;
                        if (!Application.isBatchMode)
                            ScreenCapture.CaptureScreenshot(Application.dataPath+"/../../Radio"+(host?"Driver":"Navigator")+".png");
                    }
                    if (radio && r.Elapsed>6 && end==0) end=Time.realtimeSinceStartup+(host ? 2 : 1);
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
                        Debug.Log($"PAIR {r.State} car={Career.Vehicle} route={RallyStage.Index} t={r.Elapsed:F2} d={r.Travelled:F1} lateral={r.LateralDistance:F2} speed={r.car.SpeedKph:F1} weather={r.Weather} lights={r.Lights} wipe={r.Wiping} hits={r.DropId} map={r.MapDown} {r.ui.resultDetail.text}");
                        foreach(var src in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                            if (src.clip) Debug.Log($"AUDIO {src.clip.name} playing={src.isPlaying} volume={src.volume} pitch={src.pitch} time={src.time}");
                        next=r.Elapsed+.2f;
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
                    if (radio) {
                        if(r.Elapsed<1) keys.Add(Key.M);
                        if(r.Elapsed>2 && r.Elapsed<2.5f || r.Elapsed>4 && r.Elapsed<4.5f) keys.Add(Key.N);
                        if(r.Elapsed>5) keys.Add(Key.Space);
                    }
                    if (r.Elapsed < 1 && !r.Wiping) keys.Add(Key.F);
                    if (r.Elapsed > 4 && r.Elapsed < 5 && r.Lights) keys.Add(Key.L);
                    if (r.Elapsed > 6 && !r.Lights) keys.Add(Key.L);
                    if(crash && dropped) keys.Add(Key.Space);
                    else if(radio ? r.Elapsed<5 : r.car.SpeedKph<27) keys.Add(Key.W);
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

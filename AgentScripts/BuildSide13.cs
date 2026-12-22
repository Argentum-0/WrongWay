// Copy as Assets/BuildCareer.cs for Unity -executeMethod BuildCareer.Build. Add -pair for QA only.
// Run two QA players with -driver and -navigator. Default route is Farm Lane. Use -left or -right for side wall impacts.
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
            locationPathName = test ? "Builds/Side13/WrongWay.exe" : "Builds/Side13-NoQA/WrongWay.exe",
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
            int side;
            bool launched;
            Camera preview;
            RenderTexture rt;
            int last=-1;
            float prior=-1;
            string prefix;
            bool complete;
            void LateUpdate()
            {
                if(complete || prefix==null) return;
                var r=Object.FindFirstObjectByType<RaceSession>();
                if(!r || r.State!=RaceState.Running) return;
                var root=r.car.transform;
                if(!preview)
                {
                    preview=new GameObject("Passenger view").AddComponent<Camera>();
                    preview.CopyFrom(Camera.main);
                    preview.enabled=false;
                    preview.fieldOfView=73;
                    preview.nearClipPlane=.025f;
                    rt=new RenderTexture(720,480,24);
                    preview.targetTexture=rt;
                }
                bool nav=r.car.Replica;
                var partner=root.Find(nav ? "Mole(Clone)" : "Beaver(Clone)");
                float age=r.Elapsed-r.LastImpact;
                if(r.DropId==0)
                {
                    if(last>=0 || r.Elapsed<1.6f) return;
                    age=-1;
                }
                else if(age-prior<.039f || age>1.3f) return;
                prior=age;
                last++;
                preview.transform.position=Camera.main.transform.position;
                var target=root.TransformPoint(new Vector3(nav?-.38f:.43f,1.31f,-.37f));
                preview.transform.rotation=Quaternion.LookRotation(target-preview.transform.position,root.up);
                preview.Render();
                var prev=RenderTexture.active;
                RenderTexture.active=rt;
                var tex=new Texture2D(720,480,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,720,480),0,0);
                tex.Apply();
                RenderTexture.active=prev;
                string file=prefix+last.ToString("D2")+".jpg";
                System.IO.File.WriteAllBytes(Application.dataPath+"/../../SideFrames/"+file,tex.EncodeToJPG(90));
                Destroy(tex);
                var head=partner.Find("Head");
                var local=root.InverseTransformPoint(head.position);
                Debug.Log(FormattableString.Invariant($"FRAME {file} {age:F4} {partner.localPosition.x:F4} {local.x:F4} {local.y:F4} {r.MapDown} {r.Recoil.x:F3}"));
                if(age>1.05f)
                {
                    complete=true;
                    preview.targetTexture=null;
                    Destroy(rt);
                    Destroy(preview.gameObject);
                }
            }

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

                side=Has("-left") ? -1 : 1;
                prefix=(side<0?"left":"right")+(host?"-beaver-":"-mole-");
                System.IO.Directory.CreateDirectory(Application.dataPath+"/../../SideFrames");
                bool hit=false, restarting=false, recovered=false;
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
                        if(crew) peak=Mathf.Max(peak,Mathf.Abs(crew.localPosition.x-(host?.43f:-.38f)));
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
                    if(!launched && r.Elapsed>3)
                    {
                        launched=true;
                        var wall=new GameObject("Side test wall");
                        wall.transform.SetPositionAndRotation(car.transform.TransformPoint(new Vector3(side*2.7f,.9f,0)),car.transform.rotation);
                        wall.AddComponent<BoxCollider>().size=new Vector3(.35f,2,10);
                        car.Body.linearVelocity=car.transform.right*(side*15.5f);
                    }
                }
                Application.Quit();
            }
        }
    }
}
#endif

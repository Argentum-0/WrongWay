// Copy as Assets/BuildCareer.cs for Unity -executeMethod BuildCareer.Build. Add -pair for QA only.
// Run two QA players with -driver and -navigator. Default route is Farm Lane. Cases: -left, -right, -diagL, -diagR, -roof, -roll.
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
            locationPathName = test ? "Builds/Impact14/WrongWay.exe" : "Builds/0.14.0/WrongWay.exe",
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
            string mode;
            float minUp=1, minClear=10, maxUp=-1;
            bool summary;
            // Conservative test of the visible primitives, after blending.
            void Measure(Transform root)
            {
                float right=-10, left=10;
                int index=0;
                foreach(Transform t in root)
                {
                    if(t.name!="Upper arm" && t.name!="Forearm" && t.name!="Paw") continue;
                    float radius=t.name=="Paw" ? .086f : t.localScale.x*.5f;
                    if(t.name!="Paw") radius+=Mathf.Abs((t.localRotation*Vector3.up).x)*(t.localScale.y-radius);
                    if(index++<6) right=Mathf.Max(right,t.localPosition.x+radius);
                    else left=Mathf.Min(left,t.localPosition.x-radius);
                }
                if(index!=12) Debug.LogError("Unexpected arm count: "+index);
                minClear=Mathf.Min(minClear,left-right);
            }
            bool launched;
            Camera preview;
            RenderTexture rt;
            int last=-1;
            float prior=-1;
            string prefix;
            bool complete;
            void LateUpdate()
            {
                if(prefix==null) return;
                var r=Object.FindFirstObjectByType<RaceSession>();
                if(!r || r.State!=RaceState.Running) return;
                var root=r.car.transform;
                minUp=Mathf.Min(minUp,root.up.y);
                if(minUp<-.5f) maxUp=Mathf.Max(maxUp,root.up.y);
                if(r.DropId>0) Measure(root);
                if(complete) return;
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
                System.IO.File.WriteAllBytes(Application.dataPath+"/../../ImpactFrames14/"+file,tex.EncodeToJPG(90));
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

                mode=Has("-left")?"left":Has("-right")?"right":Has("-diagL")?"diagL":Has("-diagR")?"diagR":Has("-roof")?"roof":"roll";
                side=mode=="left" || mode=="diagL" ? -1 : 1;
                prefix=mode+(host?"-beaver-":"-mole-");
                System.IO.Directory.CreateDirectory(Application.dataPath+"/../../ImpactFrames14");
                bool hit=false, restarting=false, recovered=false;
                float peak=0, gap=0, neckAngle=0, elbow=0;
                int joints=0, links=0;
                int original=0;
                while(Time.realtimeSinceStartup<95)
                {
                    yield return null;
                    var r=Object.FindFirstObjectByType<RaceSession>();
                    if(!r || r.State==RaceState.Countdown) continue;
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
                    if(!summary && (r.Elapsed>8 || r.State==RaceState.Lost))
                    {
                        summary=true;
                        Debug.Log(FormattableString.Invariant($"FINAL mode={mode} minUp={minUp:F3} maxUp={maxUp:F3} up={car.transform.up.y:F3} clearance={minClear:F5} hits={r.DropId} damage={r.Damage} map={r.MapDown} state={r.State} reason={r.ResultReason}"));
                    }
                    if(host && summary && !restarting && (r.Elapsed>9 || r.State==RaceState.Lost))
                    {
                        restarting=true;
                        yield return new WaitForSecondsRealtime(.8f);
                        r.Restart();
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
                        if(mode=="roll" || mode=="roof")
                        {
                            // Drop onto the roof, or tumble through inverted to wheels.
                            car.Body.position+=Vector3.up*(mode=="roll"?5.5f:4.7f);
                            car.Body.rotation=Quaternion.AngleAxis(mode=="roll"?145:170,Vector3.forward);
                            car.Body.angularVelocity=Vector3.forward*(mode=="roll"?6.08f:.34f);
                            car.Body.linearVelocity=Vector3.zero;
                            continue;
                        }
                        bool diagonal=mode.StartsWith("diag");
                        var wall=new GameObject("Test wall");
                        var angle=Quaternion.Euler(0,diagonal?-side*40:0,0);
                        var normal=angle*Vector3.right*side;
                        wall.transform.SetPositionAndRotation(car.transform.TransformPoint(normal*(diagonal?3.9f:2.7f)+Vector3.up*.9f),car.transform.rotation*angle);
                        wall.AddComponent<BoxCollider>().size=new Vector3(.35f,2,12);
                        car.Body.linearVelocity=car.transform.TransformDirection(diagonal?new Vector3(side*6,0,14):normal*15.5f);
                    }
                }
                Application.Quit();
            }
        }
    }
}
#endif

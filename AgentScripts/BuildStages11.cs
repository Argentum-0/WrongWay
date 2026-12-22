// Copy to Assets for Unity -executeMethod BuildCareer.Build. Add -pair for QA only.
// QA automatically loads all stages, checks roadside clearance and renders previews.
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
            locationPathName = test ? "Builds/StageQA/WrongWay.exe" : "Builds/0.11.0/WrongWay.exe",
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
    using UnityEngine.SceneManagement;
    public class StageReview : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Run() => new GameObject("Review").AddComponent<StageReview>();
        System.Collections.IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            Application.runInBackground=true;
            yield return null;
            for(int stage=0; stage<RallyStage.All.Length; stage++)
            {
                RallyStage.Select(stage);
                SceneManager.LoadScene("StraightTrack");
                yield return null;
                yield return null;
                var race=FindFirstObjectByType<RaceSession>();
                var path=race.path;
                var stops=RallyStage.Current.Stops;
                Physics.SyncTransforms();
                int count=0;
                foreach(Transform node in path.transform)
                {
                    if(count>=stops.Length || Vector3.Distance(node.position,path.Point(stops[count]))>.01f) continue;
                    if(!node.GetComponentInChildren<TMPro.TextMeshPro>()) continue;
                    count++;
                    foreach(var col in node.GetComponentsInChildren<Collider>())
                    {
                        if(!col.enabled) continue;
                        for(float m=0;m<=600;m+=.5f)
                        {
                            var p=path.Point(m);
                            p.y=col.bounds.center.y;
                            if((col.ClosestPoint(p)-p).magnitude<4.5f)
                            {
                                Debug.LogError($"ROAD {stage} {node.name} {m}");
                                break;
                            }
                        }
                    }
                }
                Debug.Log($"REVIEW {stage} objects={count}/{stops.Length}");
                var cam=new GameObject("Preview").AddComponent<Camera>();
                cam.CopyFrom(Camera.main);
                cam.fieldOfView=65;
                cam.cullingMask=-1;
                float start=stops[0]-14;
                cam.transform.SetPositionAndRotation(path.Point(start)+Vector3.up*2.7f,Quaternion.LookRotation(path.Direction(start)));
                var rt=new RenderTexture(800,450,24);
                cam.targetTexture=rt;
                yield return null;
                yield return null;
                cam.enabled=false;
                cam.Render();
                RenderTexture.active=rt;
                var tex=new Texture2D(800,450,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,800,450),0,0);
                tex.Apply();
                System.IO.File.WriteAllBytes(Application.dataPath+"/../../Look"+stage+".png",tex.EncodeToPNG());
                RenderTexture.active=null;
                cam.targetTexture=null;
                Destroy(rt); Destroy(tex); Destroy(cam.gameObject);
            }
            Application.Quit();
        }
    }
}
#endif

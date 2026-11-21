using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using WrongWay;
public static class RefineCockpit
{
    public static string Apply()
    {
        var scene=EditorSceneManager.OpenScene("Assets/WrongWay/Scenes/StraightTrack.unity");
        var race=Object.FindFirstObjectByType<RaceSession>();
        var cockpit=race.car.GetComponentInChildren<DriverCockpit>();
        var readouts=cockpit.transform.Find("DashboardReadouts");readouts.localPosition=new Vector3(.08f,1.12f,.065f);readouts.localScale=Vector3.one*.00095f;
        var spokes=cockpit.steeringWheel.Cast<Transform>().Where(t=>t.name=="Spoke").ToArray();
        float[] angles={0,180,270};for(int i=0;i<spokes.Length;i++){spokes[i].localRotation=Quaternion.Euler(0,0,angles[i]);spokes[i].localPosition=spokes[i].localRotation*new Vector3(.105f,0,0);}
        race.ui.hudPanel.transform.Find("Stage").GetComponent<RectTransform>().anchoredPosition=new Vector2(0,280);
        race.ui.distance.rectTransform.anchoredPosition=new Vector2(0,240);
        race.ui.progress.GetComponent<RectTransform>().anchoredPosition=new Vector2(0,210);
        EditorSceneManager.SaveScene(scene);return "Dashboard fitted inside view, neutral wheel spokes corrected, header cleared from windshield frame.";
    }
}

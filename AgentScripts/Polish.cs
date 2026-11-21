using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
public static class Polish
{
    public static string Apply()
    {
        EditorSceneManager.OpenScene("Assets/WrongWay/Scenes/MainMenu.unity");
        GameObject.Find("KenneyHatchback").transform.position = new Vector3(-3,.02f,1);
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.63f,.75f,.8f); RenderSettings.ambientEquatorColor=new Color(.58f,.62f,.57f); RenderSettings.ambientGroundColor=new Color(.3f,.32f,.26f);
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.OpenScene("Assets/WrongWay/Scenes/StraightTrack.unity");
        Camera.main.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.63f,.75f,.8f); RenderSettings.ambientEquatorColor=new Color(.58f,.62f,.57f); RenderSettings.ambientGroundColor=new Color(.3f,.32f,.26f);
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.OpenScene("Assets/WrongWay/Scenes/MainMenu.unity");
        return "Menu car reframed; gradient ambient light; depth texture enabled for limited vision.";
    }
}

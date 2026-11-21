using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
public static class RepairVolume
{
    public static string Apply()
    {
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/WrongWay/Materials/DriverVision.asset");
        if(!profile.TryGet<DepthOfField>(out var d))
        {
            d=profile.Add<DepthOfField>(true);
            AssetDatabase.AddObjectToAsset(d,profile);
        }
        d.mode.Override(DepthOfFieldMode.Gaussian);d.gaussianStart.Override(15);d.gaussianEnd.Override(35);d.gaussianMaxRadius.Override(1.5f);d.highQualitySampling.Override(true);d.active=false;
        EditorUtility.SetDirty(d);EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
        return "DepthOfField persisted as VolumeProfile subasset.";
    }
}

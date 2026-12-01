using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;

/// <summary>Creates the URP asset (HDR, MSAA, soft shadows, AR camera background) and assigns it to every quality level.</summary>
public static class UrpSetup
{
    const string Folder = "Assets/Settings";
    const string AssetPath = Folder + "/URP.asset";

    public static void Configure()
    {
        System.IO.Directory.CreateDirectory(Folder);
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
        if (asset == null)
        {
            var create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
            var rendererData = (ScriptableRendererData)create.Invoke(null, new object[] { AssetPath, RendererType.UniversalRenderer, true, "Renderer" });
            asset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(asset, AssetPath);
        }
        AddArBackground(asset);
        asset.supportsHDR = true;
        asset.msaaSampleCount = 4;
        asset.shadowDistance = 3f;
        asset.shadowCascadeCount = 1;
        asset.shadowDepthBias = 0.5f;
        asset.shadowNormalBias = 0.5f;
        EditorUtility.SetDirty(asset);
        GraphicsSettings.defaultRenderPipeline = asset;
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = asset;
        }
        AssetDatabase.SaveAssets();
    }

    static void AddArBackground(UniversalRenderPipelineAsset asset)
    {
        var list = typeof(UniversalRenderPipelineAsset)
            .GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(asset) as ScriptableRendererData[];
        var data = list != null && list.Length > 0 ? list[0] : null;
        if (data == null || data.rendererFeatures.Exists(f => f is ARBackgroundRendererFeature)) return;
        var feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
        feature.name = "ARBackground";
        AssetDatabase.AddObjectToAsset(feature, data);
        data.rendererFeatures.Add(feature);
        data.SetDirty();
        EditorUtility.SetDirty(data);
    }
}

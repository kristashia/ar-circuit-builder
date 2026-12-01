using CircuitBuilder.Gameplay;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARKit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>Configures player/XR settings and generates the AR scene. Run from the menu or with -executeMethod.</summary>
public static class ProjectSetup
{
    const string ScenePath = "Assets/Scenes/ARCircuitBuilder.unity";
    const string CompanyName = "Kristashia";
    const string ProductName = "AR Circuit Builder";
    const string AppId = "com.kristashia.arcircuitbuilder";

    [MenuItem("Circuit Builder/Configure Project And Scene")]
    public static void Configure()
    {
        PlayerSettings.companyName = CompanyName;
        PlayerSettings.productName = ProductName;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, AppId);
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.cameraUsageDescription = "The camera is used to place the circuit board on your table.";
        ConfigureARKit();

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        SetupUtil.EnableXRLoader(BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
        SetupUtil.EnableXRLoader(BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");
        SetupUtil.UseInputSystemOnly();
        SetupUtil.AlwaysIncludeShaders("Standard", "Unlit/Color");
        CreateScene();
        AssetDatabase.SaveAssets();
        Debug.Log("[Setup] AR Circuit Builder configured");
    }

    static void ConfigureARKit()
    {
        var settings = ARKitSettings.GetOrCreateSettings();
        if (!AssetDatabase.Contains(settings))
        {
            System.IO.Directory.CreateDirectory("Assets/XR");
            AssetDatabase.CreateAsset(settings, "Assets/XR/ARKitSettings.asset");
        }
        settings.requirement = ARKitSettings.Requirement.Required;
        EditorUtility.SetDirty(settings);
        ARKitSettings.currentSettings = settings;
    }

    static void CreateScene()
    {
        System.IO.Directory.CreateDirectory("Assets/Scenes");
        System.IO.Directory.CreateDirectory("Assets/Prefabs");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var light = new GameObject("Directional Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(50, -30, 0);

        new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));

        var originGo = new GameObject("XR Origin", typeof(XROrigin), typeof(ARPlaneManager), typeof(ARRaycastManager));
        var offset = new GameObject("Camera Offset");
        offset.transform.SetParent(originGo.transform, false);
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.SetParent(offset.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 30f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<ARCameraManager>();
        camGo.AddComponent<ARCameraBackground>();
        var driver = camGo.AddComponent<TrackedPoseDriver>();
        driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
        driver.positionInput = new InputActionProperty(new InputAction("Position", binding: "<HandheldARInputDevice>/devicePosition", expectedControlType: "Vector3"));
        driver.rotationInput = new InputActionProperty(new InputAction("Rotation", binding: "<HandheldARInputDevice>/deviceRotation", expectedControlType: "Quaternion"));

        var origin = originGo.GetComponent<XROrigin>();
        origin.Camera = cam;
        origin.CameraFloorOffsetObject = offset;

        var planes = originGo.GetComponent<ARPlaneManager>();
        planes.planePrefab = CreatePlanePrefab();
        planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;

        new GameObject("Circuit App", typeof(CircuitApp));

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static GameObject CreatePlanePrefab()
    {
        System.IO.Directory.CreateDirectory("Assets/Materials");
        var mat = new Material(Shader.Find("Standard")) { color = new Color(0.3f, 0.8f, 1f, 0.25f) };
        mat.SetFloat("_Mode", 3);
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.renderQueue = 3000;
        AssetDatabase.CreateAsset(mat, "Assets/Materials/ARPlane.mat");

        var go = new GameObject("AR Plane", typeof(ARPlane), typeof(ARPlaneMeshVisualizer), typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/ARPlane.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    [MenuItem("Circuit Builder/Build Android APK")]
    public static void BuildAndroid() =>
        SetupUtil.Finish(SetupUtil.Build(ScenePath, "Builds/Android/ARCircuitBuilder.apk", BuildTarget.Android, BuildTargetGroup.Android));

    [MenuItem("Circuit Builder/Build iOS Xcode Project")]
    public static void BuildIos() =>
        SetupUtil.Finish(SetupUtil.Build(ScenePath, "Builds/iOS", BuildTarget.iOS, BuildTargetGroup.iOS));
}

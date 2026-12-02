#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine.XR.Management;

/// <summary>
/// Настройка проекта: URP, ввод, AR-плагины Android/iOS, параметры плеера.
/// Запускается из меню или в batch-режиме: -executeMethod ARLabProjectSetup.SetupAndBuildScene
/// </summary>
public static class ARLabProjectSetup
{
    const string SettingsFolder = "Assets/Settings";

    [MenuItem("AR Lab 3D/Настроить проект (URP + AR)")]
    public static void SetupProject()
    {
        if (!AssetDatabase.IsValidFolder(SettingsFolder)) AssetDatabase.CreateFolder("Assets", "Settings");

        SetupURP();
        SetupInputHandling();
        SetupPlayer();
        SetupXR(BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
        SetupXR(BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ARLab] Project setup complete.");
    }

    public static void SetupAndBuildScene()
    {
        SetupProject();
        ARLabOneClickSetup.BuildCompleteProject();
        AssetDatabase.SaveAssets();
        Debug.Log("[ARLab] Scene build complete.");
    }

    static void SetupURP()
    {
        const string rendererPath = SettingsFolder + "/ARLab_URP_Renderer.asset";
        const string assetPath = SettingsFolder + "/ARLab_URP_Asset.asset";

        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, rendererPath);

            try
            {
                var feature = ScriptableObject.CreateInstance<UnityEngine.XR.ARFoundation.ARBackgroundRendererFeature>();
                feature.name = "ARBackgroundRendererFeature";
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                rendererData.rendererFeatures.Add(feature);
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId))
                {
                    var so = new SerializedObject(rendererData);
                    var map = so.FindProperty("m_RendererFeatureMap");
                    if (map != null)
                    {
                        map.arraySize++;
                        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                EditorUtility.SetDirty(rendererData);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ARLab] Could not add AR background feature: " + e.Message);
            }
        }

        var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
        if (urpAsset == null)
        {
            urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(urpAsset, assetPath);
        }

        GraphicsSettings.defaultRenderPipeline = urpAsset;
        int current = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = urpAsset;
        }
        QualitySettings.SetQualityLevel(current, false);
    }

    static void SetupInputHandling()
    {
        // Скрипты используют классический UnityEngine.Input — включаем его (0 = Old, 2 = Both).
        var ps = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
        var so = new SerializedObject(ps);
        var prop = so.FindProperty("activeInputHandler");
        if (prop != null)
        {
            Debug.Log("[ARLab] activeInputHandler was " + prop.intValue);
            if (prop.intValue == 1)
            {
                prop.intValue = 2;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    static void SetupPlayer()
    {
        PlayerSettings.companyName = "ARLab";
        PlayerSettings.productName = "AR Lab 3D";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.arlab.ar3d");
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.arlab.ar3d");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.iOS.cameraUsageDescription = "Камера нужна для AR-режима";
    }

    static void SetupXR(BuildTargetGroup group, string loaderType)
    {
        try
        {
            if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");

            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }

            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

            var gs = perTarget.SettingsForBuildTarget(group);
            gs.InitManagerOnStart = true;
            bool ok = XRPackageMetadataStore.AssignLoader(gs.AssignedSettings, loaderType, group);
            Debug.Log($"[ARLab] XR loader {loaderType} for {group}: {ok}");
            EditorUtility.SetDirty(perTarget);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[ARLab] XR setup for {group} failed: {e.Message}");
        }
    }
}
#endif

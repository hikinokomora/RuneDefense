using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.OpenXR;

namespace RuneDefense.Editor
{
    /// <summary>
    /// Headless project configuration for Quest 3 MR: player settings, URP assets, XR loaders,
    /// Meta project config (hands / scene / passthrough) and Meta Project Setup fixes.
    /// Run via -executeMethod RuneDefense.Editor.ProjectSetup.Apply (no -quit: it exits by itself).
    /// </summary>
    public static class ProjectSetup
    {
        private const string AppId = "ru.mirea.runedefense";
        private const string OpenXrLoaderType = "UnityEngine.XR.OpenXR.OpenXRLoader";
        private const double TimeoutMinutes = 6;

        [MenuItem("Rune Defense/Setup/Switch to Android")]
        public static void SwitchToAndroid()
        {
            var switched = EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Android, BuildTarget.Android);
            Debug.Log($"[Setup] switch to Android: {switched}");
            if (Application.isBatchMode) EditorApplication.Exit(switched ? 0 : 1);
        }

        [MenuItem("Rune Defense/Setup/List OpenXR features")]
        public static void ListXrFeatures()
        {
            foreach (var group in new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone })
            {
                var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if (settings == null)
                {
                    Debug.Log($"[XR] {group}: no OpenXR settings");
                    continue;
                }

                var features = settings.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>();
                Debug.Log($"[XR] {group}: {features.Length} features");
                foreach (var feature in features)
                {
                    if (feature == null) continue;
                    Debug.Log($"[XR] {group} | {feature.GetType().FullName} | enabled={feature.enabled}");
                }
            }

            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        [MenuItem("Rune Defense/Setup/Enable required OpenXR features")]
        public static void EnableRequiredXrFeatures()
        {
            var wanted = new[]
            {
                "UnityEngine.XR.Hands.OpenXR.HandTracking",
                "UnityEngine.XR.Hands.OpenXR.MetaHandTrackingAim",
                "UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature",
                "UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile",
                "UnityEngine.XR.OpenXR.Features.Interactions.MetaQuestTouchPlusControllerProfile",
                "UnityEngine.XR.OpenXR.Features.Interactions.MetaQuestTouchProControllerProfile",
                "UnityEngine.XR.OpenXR.Features.Interactions.HandInteractionProfile",
                "UnityEngine.XR.OpenXR.Features.Interactions.PalmPoseInteraction"
            };

            // Meta's hand tracking data source already provides the joint motion range;
            // enabling Unity's own variant as well fails OpenXR build validation.
            var unwanted = new[]
            {
                "UnityEngine.XR.Hands.OpenXR.HandJointsMotionRangeFeature"
            };

            foreach (var group in new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone })
            {
                var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if (settings == null) continue;

                var features = settings.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>();
                foreach (var feature in features)
                {
                    if (feature == null) continue;
                    var name = feature.GetType().FullName;

                    if (Array.FindIndex(unwanted, w => w == name) >= 0)
                    {
                        if (feature.enabled)
                        {
                            feature.enabled = false;
                            EditorUtility.SetDirty(feature);
                            Debug.Log($"[XR] {group} disabled {name}");
                        }
                        continue;
                    }

                    var shouldEnable = Array.FindIndex(wanted, w => w == name) >= 0;
                    if (!shouldEnable) continue;

                    if (!feature.enabled)
                    {
                        feature.enabled = true;
                        EditorUtility.SetDirty(feature);
                    }

                    Debug.Log($"[XR] {group} enabled {name}");
                }

                FeatureHelpers.RefreshFeatures(group);
            }

            AssetDatabase.SaveAssets();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        [MenuItem("Rune Defense/Setup/Apply project settings")]
        public static void Apply()
        {
            var ok = ApplyPlayerSettings() & ApplyUrp() & ApplyMetaConfig() & ApplyOpenXr();
            AssetDatabase.SaveAssets();

            Task fix = null;
            try
            {
                fix = OVRProjectSetup.FixAllAsync(BuildTargetGroup.Android);
                Debug.Log("[Setup] OVRProjectSetup.FixAllAsync started");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Setup] FixAllAsync failed to start: {e}");
            }

            if (!Application.isBatchMode)
            {
                return;
            }

            if (fix == null)
            {
                EditorApplication.Exit(ok ? 0 : 1);
                return;
            }

            var deadline = DateTime.UtcNow.AddMinutes(TimeoutMinutes);
            EditorApplication.update += OnUpdate;

            void OnUpdate()
            {
                if (!fix.IsCompleted && DateTime.UtcNow < deadline) return;
                EditorApplication.update -= OnUpdate;
                Debug.Log($"[Setup] FixAllAsync completed={fix.IsCompleted} faulted={fix.IsFaulted}");
                if (fix.IsFaulted) Debug.LogError(fix.Exception);
                AssetDatabase.SaveAssets();
                EditorApplication.Exit(fix.IsCompleted && !fix.IsFaulted ? 0 : 1);
            }
        }

        private static bool ApplyPlayerSettings()
        {
            try
            {
                PlayerSettings.productName = "Rune Defense";
                PlayerSettings.companyName = "MIREA";
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
                PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
                PlayerSettings.Android.forceInternetPermission = false;
                PlayerSettings.Android.forceSDCardPermission = false;
                PlayerSettings.colorSpace = ColorSpace.Linear;

                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[]
                {
                    GraphicsDeviceType.Vulkan,
                    GraphicsDeviceType.OpenGLES3
                });

                Debug.Log("[Setup] player settings applied");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Setup] player settings failed: {e}");
                return false;
            }
        }

        private static bool ApplyUrp()
        {
            try
            {
                const string mobilePath = "Assets/Settings/Mobile_RPAsset.asset";
                var mobile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(mobilePath);
                if (mobile == null)
                {
                    Debug.LogError($"[Setup] missing {mobilePath}");
                    return false;
                }

                mobile.msaaSampleCount = 4;
                mobile.renderScale = 1.0f;
                mobile.supportsHDR = false;

                // Shadow toggles are read-only properties derived from serialized data.
                var so = new SerializedObject(mobile);
                var mainShadows = so.FindProperty("m_MainLightShadowsSupported");
                var additionalShadows = so.FindProperty("m_AdditionalLightShadowsSupported");
                if (mainShadows != null) mainShadows.boolValue = false;
                if (additionalShadows != null) additionalShadows.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mobile);

                GraphicsSettings.defaultRenderPipeline = mobile;

                var current = QualitySettings.GetQualityLevel();
                for (var i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = mobile;
                }
                QualitySettings.SetQualityLevel(current, false);

                Debug.Log("[Setup] URP mobile asset assigned, MSAA 4x, shadows off, HDR off");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Setup] URP configuration failed: {e}");
                return false;
            }
        }

        private static bool ApplyMetaConfig()
        {
            try
            {
                var cfg = OVRProjectConfig.CachedProjectConfig;
                if (cfg == null)
                {
                    Debug.LogWarning("[Setup] OVRProjectConfig is null, skipped");
                    return false;
                }

                cfg.handTrackingSupport = OVRProjectConfig.HandTrackingSupport.ControllersAndHands;
                cfg.sceneSupport = OVRProjectConfig.FeatureSupport.Supported;
                cfg.anchorSupport = OVRProjectConfig.AnchorSupport.Enabled;
                cfg.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Supported;
                OVRProjectConfig.CommitProjectConfig(cfg);
                Debug.Log("[Setup] OVRProjectConfig: hands+controllers, scene supported, anchors on, passthrough supported");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Setup] OVRProjectConfig failed: {e}");
                return false;
            }
        }

        private static bool ApplyOpenXr()
        {
            try
            {
                const string settingsPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
                var perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(settingsPath);
                if (perTarget == null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(settingsPath) ?? "Assets/XR");
                    perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(perTarget, settingsPath);
                    Debug.Log("[Setup] created XRGeneralSettingsPerBuildTarget asset");
                }

                foreach (var group in new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone })
                {
                    if (!perTarget.HasSettingsForBuildTarget(group))
                        perTarget.CreateDefaultSettingsForBuildTarget(group);
                    if (!perTarget.HasManagerSettingsForBuildTarget(group))
                        perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

                    var general = perTarget.SettingsForBuildTarget(group);
                    if (general == null || general.Manager == null)
                    {
                        Debug.LogWarning($"[Setup] no manager settings for {group}");
                        continue;
                    }

                    var assigned = XRPackageMetadataStore.AssignLoader(general.Manager, OpenXrLoaderType, group);
                    FeatureHelpers.RefreshFeatures(group);

                    var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                    Debug.Log($"[Setup] {group}: OpenXR loader assigned={assigned}, renderMode={settings?.renderMode.ToString() ?? "null"}");
                    if (settings != null)
                    {
                        settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                        EditorUtility.SetDirty(settings);
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Setup] OpenXR configuration failed: {e}");
                return false;
            }
        }
    }
}

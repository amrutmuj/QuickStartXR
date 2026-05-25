using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
#if UNITY_2023_1_OR_NEWER || UNITY_6000_0_OR_NEWER
using UnityEditor.Build;
#endif
using UnityEngine;
using UnityEngine.Rendering;

namespace QuickStartXR.Editor
{
    public static class QuickStartXRValidation
    {
        public enum RenderPipelineKind
        {
            BuiltIn,
            URP,
            HDRP,
            CustomSRP
        }

        public class Report
        {
            public readonly List<Item> Items = new List<Item>();
            public bool HasErrors { get { return Items.Exists(i => i.IsError); } }
            public bool HasWarnings { get { return Items.Exists(i => i.IsWarning); } }
        }

        public class Item
        {
            public string Id;
            public string Message;
            public bool IsError;
            public bool IsWarning;
            public bool AutoFixable;
        }

        public static Report Validate()
        {
            Report report = new Report();

            ValidateUnityVersion(report);
            ValidateRenderPipeline(report);
            ValidateAndroidModule(report);
            ValidateBuildTarget(report);
            ValidatePackages(report);
            ValidateInputHandling(report);
            ValidateAndroidSettings(report);
            ValidateXRSettings(report);
            ValidatePassthroughSamples(report);

            return report;
        }

        public static bool IsUnityVersionSupported()
        {
            int major;
            int minor;

            if (!TryParseUnityVersion(Application.unityVersion, out major, out minor))
            {
                return false;
            }

            if (major > 2022)
            {
                return true;
            }

            return major == 2022 && minor >= 3;
        }

        public static RenderPipelineKind GetRenderPipelineKind()
        {
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline == null)
            {
                return RenderPipelineKind.BuiltIn;
            }

            string typeName = pipeline.GetType().FullName ?? string.Empty;
            if (typeName.Contains("UniversalRenderPipelineAsset"))
            {
                return RenderPipelineKind.URP;
            }

            if (typeName.Contains("HighDefinition") || typeName.Contains("HDRenderPipeline"))
            {
                return RenderPipelineKind.HDRP;
            }

            return RenderPipelineKind.CustomSRP;
        }

        public static string GetRenderPipelineDisplayName()
        {
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline == null)
            {
                return "Built-in Render Pipeline";
            }

            string typeName = pipeline.GetType().FullName ?? pipeline.GetType().Name;
            return GetRenderPipelineKind() + " (" + typeName + ")";
        }

        private static void ValidateUnityVersion(Report report)
        {
            if (!IsUnityVersionSupported())
            {
                AddError(report, "UNITY_VERSION_UNSUPPORTED", "Unity " + Application.unityVersion + " is not supported. QuickStartXR requires Unity 2022.3 LTS or newer.", false);
                return;
            }

            AddInfo(report, "UNITY_VERSION_OK", "Unity version: " + Application.unityVersion + " (supported).");
        }

        private static void ValidateRenderPipeline(Report report)
        {
            RenderPipelineKind pipelineKind = GetRenderPipelineKind();
            if (pipelineKind == RenderPipelineKind.HDRP)
            {
                AddError(report, "HDRP_UNSUPPORTED", "HDRP is not supported by QuickStartXR Android OpenXR setup. Switch the project to URP or Built-in before running UnityInitialisation.", false);
                return;
            }

            if (pipelineKind == RenderPipelineKind.CustomSRP)
            {
                AddWarning(report, "CUSTOM_SRP_WARNING", "Render pipeline: " + GetRenderPipelineDisplayName() + ". Custom SRP may work, but URP is officially recommended for Quest/mobile VR.", false);
                return;
            }

            AddInfo(report, "RENDER_PIPELINE_OK", "Render pipeline: " + GetRenderPipelineDisplayName() + ".");
        }

        private static void ValidateAndroidModule(Report report)
        {
            bool supported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
            if (!supported)
            {
                AddError(report, "ANDROID_MODULE_MISSING", "Android Build Support is not installed for this Unity Editor. Install Android Build Support, Android SDK & NDK Tools, and OpenJDK from Unity Hub.", false);
                return;
            }

            AddInfo(report, "ANDROID_MODULE_OK", "Android Build Support module: available.");
        }

        private static void ValidateBuildTarget(Report report)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                AddError(report, "BUILD_TARGET_NOT_ANDROID", "Build target is " + EditorUserBuildSettings.activeBuildTarget + ". Switch to Android for Meta Quest OpenXR setup.", true);
                return;
            }

            AddInfo(report, "BUILD_TARGET_OK", "Build target: Android.");
        }

        private static void ValidatePackages(Report report)
        {
            ValidatePackage(report, "com.unity.xr.management", "XR Plug-in Management", "PACKAGE_XR_MANAGEMENT_MISSING");
            ValidatePackage(report, "com.unity.xr.openxr", "OpenXR", "PACKAGE_OPENXR_MISSING");
            ValidatePackage(report, "com.unity.inputsystem", "Input System", "PACKAGE_INPUT_SYSTEM_MISSING");
            ValidatePackage(report, "com.meta.xr.sdk.all", "Meta XR All-in-One SDK", "PACKAGE_META_XR_ALL_MISSING");
        }

        private static void ValidatePackage(Report report, string packageId, string displayName, string missingId)
        {
            if (!QuickStartXRPackageUtility.IsPackageInstalledOrListed(packageId))
            {
                AddError(report, missingId, displayName + " package is missing (" + packageId + ").", true);
                return;
            }

            AddInfo(report, missingId + "_OK", displayName + " package: installed/listed (" + packageId + ").");
        }

        private static void ValidateInputHandling(Report report)
        {
            string displayName;
            bool isBoth;
            bool known = QuickStartXRProjectSetup.TryGetActiveInputHandling(out displayName, out isBoth);
            if (!known)
            {
                AddWarning(report, "INPUT_HANDLING_UNKNOWN", "Active Input Handling could not be inspected automatically. ProjectSettings/Player > Active Input Handling should be Both.", false);
                return;
            }

            if (!isBoth)
            {
                AddError(report, "INPUT_HANDLING_NOT_BOTH", "Active Input Handling is " + displayName + ". Set it to Both.", true);
                return;
            }

            AddInfo(report, "INPUT_HANDLING_OK", "Active Input Handling: Both.");
        }

        private static void ValidateAndroidSettings(Report report)
        {
#if UNITY_2023_1_OR_NEWER || UNITY_6000_0_OR_NEWER
            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
#else
            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android);
#endif
            if (backend != ScriptingImplementation.IL2CPP)
            {
                AddError(report, "ANDROID_IL2CPP_REQUIRED", "Android scripting backend is " + backend + ". Quest/OpenXR setup requires IL2CPP.", true);
            }
            else
            {
                AddInfo(report, "ANDROID_IL2CPP_OK", "Android scripting backend: IL2CPP.");
            }

            AndroidArchitecture architectures = PlayerSettings.Android.targetArchitectures;
            if ((architectures & AndroidArchitecture.ARM64) != AndroidArchitecture.ARM64)
            {
                AddError(report, "ANDROID_ARM64_REQUIRED", "Android target architecture does not include ARM64.", true);
            }
            else
            {
                AddInfo(report, "ANDROID_ARM64_OK", "Android target architecture: ARM64 enabled.");
            }

            AndroidSdkVersions minSdkVersion = PlayerSettings.Android.minSdkVersion;
            if (Convert.ToInt32(minSdkVersion) < Convert.ToInt32(AndroidSdkVersions.AndroidApiLevel29))
            {
                AddError(report, "ANDROID_MIN_SDK_TOO_LOW", "Android min SDK is " + minSdkVersion + ". Set it to Android API Level 29 or newer.", true);
            }
            else
            {
                AddInfo(report, "ANDROID_MIN_SDK_OK", "Android min SDK: " + minSdkVersion + ".");
            }
        }

        private static void ValidateXRSettings(Report report)
        {
            if (!QuickStartXRPackageUtility.IsPackageInstalledOrListed("com.unity.xr.management") ||
                !QuickStartXRPackageUtility.IsPackageInstalledOrListed("com.unity.xr.openxr"))
            {
                AddError(report, "OPENXR_LOADER_NOT_ENABLED", "OpenXR loader cannot be validated until XR Plug-in Management and OpenXR packages are installed.", true);
                return;
            }

            bool enabled;
            string loaderDetail;
            if (!QuickStartXRProjectSetup.TryGetOpenXRLoaderEnabledForAndroid(out enabled, out loaderDetail))
            {
                AddWarning(report, "OPENXR_LOADER_NOT_ENABLED", "OpenXR package is installed, but QuickStartXR could not inspect the Android loader. Open Project Settings > XR Plug-in Management > Android and enable OpenXR manually.", false);
            }
            else if (!enabled)
            {
                AddError(report, "OPENXR_LOADER_NOT_ENABLED", "OpenXR loader is not enabled for Android. QuickStartXR will attempt to assign it automatically.", true);
            }
            else
            {
                AddInfo(report, "OPENXR_LOADER_OK", "XR Plug-in Management: OpenXR loader enabled for Android.");
            }

            bool featureEnabled;
            string featureDetail;
            if (!QuickStartXRProjectSetup.TryGetMetaOpenXRFeatureEnabled(out featureEnabled, out featureDetail))
            {
                AddWarning(report, "OPENXR_META_FEATURE_NOT_ENABLED", "Meta/OpenXR feature status could not be inspected. Open Project Settings > XR Plug-in Management > OpenXR > Android and enable Meta Quest Support / Meta XR feature group and Oculus Touch Controller Profile.", false);
            }
            else if (!featureEnabled)
            {
                AddWarning(report, "OPENXR_META_FEATURE_NOT_ENABLED", "Meta Quest/OpenXR support features were not detected as enabled. QuickStartXR will attempt a safe enable, but manual review may still be required.", false);
            }
            else
            {
                AddInfo(report, "OPENXR_META_FEATURE_OK", "Meta/OpenXR feature status: " + featureDetail + ".");
            }
        }

        private static void ValidatePassthroughSamples(Report report)
        {
            string samplePath = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "PassthroughCameraApiSamples");
            if (!Directory.Exists(samplePath))
            {
                AddWarning(report, "PASSTHROUGH_SAMPLES_NOT_IMPORTED", "Passthrough Camera API samples have not been imported yet.", false);
                return;
            }

            AddInfo(report, "PASSTHROUGH_SAMPLES_OK", "Passthrough Camera API samples: imported.");
        }

        private static bool TryParseUnityVersion(string unityVersion, out int major, out int minor)
        {
            major = 0;
            minor = 0;

            if (string.IsNullOrEmpty(unityVersion))
            {
                return false;
            }

            string[] parts = unityVersion.Split('.');
            if (parts.Length < 2)
            {
                return false;
            }

            return int.TryParse(parts[0], out major) && int.TryParse(parts[1], out minor);
        }

        private static void AddInfo(Report report, string id, string message)
        {
            report.Items.Add(new Item
            {
                Id = id,
                Message = message,
                IsError = false,
                IsWarning = false,
                AutoFixable = false
            });
        }

        private static void AddWarning(Report report, string id, string message, bool autoFixable)
        {
            report.Items.Add(new Item
            {
                Id = id,
                Message = message,
                IsError = false,
                IsWarning = true,
                AutoFixable = autoFixable
            });
        }

        private static void AddError(Report report, string id, string message, bool autoFixable)
        {
            report.Items.Add(new Item
            {
                Id = id,
                Message = message,
                IsError = true,
                IsWarning = false,
                AutoFixable = autoFixable
            });
        }
    }
}

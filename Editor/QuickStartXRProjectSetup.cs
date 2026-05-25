using System;
using System.Collections;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
#if UNITY_2023_1_OR_NEWER || UNITY_6000_0_OR_NEWER
using UnityEditor.Build;
#endif
using UnityEngine;
using UnityEngine.Rendering;

namespace QuickStartXR.Editor
{
    public static class QuickStartXRProjectSetup
    {
        private const string PendingInitialisationKey = "QuickStartXR.PendingInitialisationAfterBuildSwitch";
        private const string PendingFixErrorsKey = "QuickStartXR.PendingFixErrorsAfterBuildSwitch";
        private const string PendingPackageResumeKey = "QuickStartXR.PendingPackageInstallResume";
        private const string CompanyName = "XRGeek";
        private const string OpenXRLoaderTypeName = "UnityEngine.XR.OpenXR.OpenXRLoader";
        private const string XRRootAssetPath = "Assets/XR";

        public static async Task RunInitialisationAsync()
        {
            EnsureUnityVersionSupported();
            EnsureNotHDRP();
            EnsureAndroidModuleAvailable();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                QuickStartXRLog.Info("Switching build target to Android...");
                SessionState.SetBool(PendingInitialisationKey, true);
                bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                if (!switched)
                {
                    SessionState.EraseBool(PendingInitialisationKey);
                    throw new Exception("Unity could not switch the active build target to Android.");
                }

                return;
            }

            await ContinueAfterBuildTargetSwitchAsync();
        }

        public static async Task ContinueAfterBuildTargetSwitchAsync()
        {
            EnsureUnityVersionSupported();
            EnsureNotHDRP();
            EnsureAndroidModuleAvailable();
            EnsureAndroidPlayerSettings();
            EnsureXRAssetFolders();

            try
            {
                await QuickStartXRInstaller.InstallRequiredPackagesAsync();
            }
            finally
            {
                SetPackageResumePending(false);
            }

            EnsureInputHandlingBoth();
            EnsureXRAssetFolders();
            EnsureOpenXRAndroid();
            TryEnableMetaOpenXRFeatures();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            QuickStartXRLog.Info("UnityInitialisation completed.");
        }

        public static async Task FixErrorsAsync()
        {
            EnsureUnityVersionSupported();
            EnsureNotHDRP();
            EnsureAndroidModuleAvailable();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                QuickStartXRLog.Info("Switching build target to Android before fixing errors...");
                SessionState.SetBool(PendingFixErrorsKey, true);
                bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                if (!switched)
                {
                    SessionState.EraseBool(PendingFixErrorsKey);
                    throw new Exception("Unity could not switch the active build target to Android.");
                }

                return;
            }

            await ContinueAfterBuildTargetSwitchAsync();
        }

        public static void SetPackageResumePending(bool pending)
        {
            if (pending)
            {
                SessionState.SetBool(PendingPackageResumeKey, true);
            }
            else
            {
                SessionState.EraseBool(PendingPackageResumeKey);
            }
        }

        public static void EnsureUnityVersionSupported()
        {
            if (QuickStartXRValidation.IsUnityVersionSupported())
            {
                return;
            }

            throw new Exception("Unity " + Application.unityVersion + " is not supported. QuickStartXR requires Unity 2022.3 LTS or newer.");
        }

        public static void EnsureNotHDRP()
        {
            if (QuickStartXRValidation.GetRenderPipelineKind() != QuickStartXRValidation.RenderPipelineKind.HDRP)
            {
                return;
            }

            throw new Exception("QuickStartXR cannot continue because this project is using HDRP.\n\nAndroid OpenXR VR setup is supported only for URP, Built-in, or compatible SRP projects.\nSwitch the project to URP before running UnityInitialisation.");
        }

        public static void EnsureAndroidModuleAvailable()
        {
            if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                return;
            }

            throw new Exception("Android Build Support is not installed for this Unity Editor.\n\nOpen Unity Hub > Installs > Add modules and install Android Build Support, Android SDK & NDK Tools, and OpenJDK.");
        }

        public static void EnsureAndroidPlayerSettings()
        {
            QuickStartXRLog.Info("Configuring Android player settings...");
            PlayerSettings.companyName = CompanyName;
#if UNITY_2023_1_OR_NEWER || UNITY_6000_0_OR_NEWER
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
#else
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
#endif
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        }

        public static void EnsureInputHandlingBoth()
        {
            QuickStartXRLog.Info("Setting Active Input Handling to Both...");

            MethodInfo method = typeof(PlayerSettings).GetMethod("SetActiveInputHandling", BindingFlags.Public | BindingFlags.Static);
            if (method != null)
            {
                Type parameterType = method.GetParameters()[0].ParameterType;
                object bothValue = Enum.Parse(parameterType, "Both");
                method.Invoke(null, new[] { bothValue });
                return;
            }

            if (TrySetSerializedActiveInputHandlingBoth())
            {
                return;
            }

            throw new Exception("QuickStartXR could not set Active Input Handling automatically. Open Project Settings > Player > Other Settings and set Active Input Handling to Both.");
        }

        public static bool TryGetActiveInputHandling(out string displayName, out bool isBoth)
        {
            displayName = "Unknown";
            isBoth = false;

            MethodInfo method = typeof(PlayerSettings).GetMethod("GetActiveInputHandling", BindingFlags.Public | BindingFlags.Static);
            if (method != null)
            {
                object value = method.Invoke(null, null);
                displayName = value != null ? value.ToString() : "Unknown";
                isBoth = string.Equals(displayName, "Both", StringComparison.OrdinalIgnoreCase);
                return true;
            }

            int serializedValue;
            if (TryReadSerializedActiveInputHandling(out serializedValue))
            {
                displayName = serializedValue == 2 ? "Both" : "Serialized value " + serializedValue;
                isBoth = serializedValue == 2;
                return true;
            }

            return false;
        }

        public static void EnsureOpenXRAndroid()
        {
            QuickStartXRLog.Info("Assigning OpenXR loader for Android...");
            string detail;
            if (TryAssignOpenXRLoaderAndroid(out detail))
            {
                QuickStartXRLog.Info("OpenXR loader assignment satisfied. " + detail);
                return;
            }

            QuickStartXRLog.Warning("OpenXR loader assignment needs manual review. " + detail);
        }

        public static bool TryAssignOpenXRLoaderAndroid(out string detail)
        {
            detail = string.Empty;

            bool alreadyEnabled;
            string existingDetail;
            if (TryGetOpenXRLoaderEnabledForAndroid(out alreadyEnabled, out existingDetail) && alreadyEnabled)
            {
                detail = "OpenXRLoader is already enabled for Android.";
                return true;
            }

            EnsureXRAssetFolders();

            Type perBuildTargetType = FindType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget");
            if (perBuildTargetType == null)
            {
                detail = "XRGeneralSettingsPerBuildTarget is not available yet.";
                return false;
            }

            object perBuildTarget = GetOrCreateXRGeneralSettingsPerBuildTarget(perBuildTargetType);
            if (perBuildTarget == null)
            {
                detail = "Could not create XR general settings.";
                return false;
            }

            object generalSettings = GetSettingsForBuildTarget(perBuildTargetType, perBuildTarget, BuildTargetGroup.Android);
            if (generalSettings == null)
            {
                MethodInfo createSettingsMethod = perBuildTargetType.GetMethod("CreateDefaultSettingsForBuildTarget", BindingFlags.Public | BindingFlags.Instance);
                if (createSettingsMethod == null)
                {
                    detail = "CreateDefaultSettingsForBuildTarget was not found.";
                    return false;
                }

                createSettingsMethod.Invoke(perBuildTarget, new object[] { BuildTargetGroup.Android });
                generalSettings = GetSettingsForBuildTarget(perBuildTargetType, perBuildTarget, BuildTargetGroup.Android);
            }

            if (generalSettings == null)
            {
                detail = "Android XR general settings could not be created.";
                return false;
            }

            object managerSettings = GetXRManagerSettings(generalSettings);
            if (managerSettings == null)
            {
                MethodInfo createManagerMethod = perBuildTargetType.GetMethod("CreateDefaultManagerSettingsForBuildTarget", BindingFlags.Public | BindingFlags.Instance);
                if (createManagerMethod == null)
                {
                    detail = "CreateDefaultManagerSettingsForBuildTarget was not found.";
                    return false;
                }

                createManagerMethod.Invoke(perBuildTarget, new object[] { BuildTargetGroup.Android });
                generalSettings = GetSettingsForBuildTarget(perBuildTargetType, perBuildTarget, BuildTargetGroup.Android);
                managerSettings = GetXRManagerSettings(generalSettings);
            }

            if (managerSettings == null)
            {
                detail = "Android XR manager settings could not be created.";
                return false;
            }

            Type storeType = FindType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore");
            if (storeType == null)
            {
                detail = "XRPackageMetadataStore is not available yet.";
                return false;
            }

            MethodInfo[] methods = storeType.GetMethods(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                if (method.Name != "AssignLoader")
                {
                    continue;
                }

                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length != 3 ||
                    !parameters[0].ParameterType.IsInstanceOfType(managerSettings) ||
                    parameters[1].ParameterType != typeof(string) ||
                    parameters[2].ParameterType != typeof(BuildTargetGroup))
                {
                    continue;
                }

                try
                {
                    object result = method.Invoke(null, new[] { managerSettings, OpenXRLoaderTypeName, BuildTargetGroup.Android });
                    if (result is bool)
                    {
                        bool assigned = (bool)result;
                        if (!assigned)
                        {
                            detail = "XRPackageMetadataStore.AssignLoader returned false.";
                        }

                        return assigned;
                    }

                    return true;
                }
                catch (Exception ex)
                {
                    detail = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                }
            }

            if (string.IsNullOrEmpty(detail))
            {
                detail = "No compatible AssignLoader overload was found.";
            }

            return false;
        }

        private static void EnsureXRAssetFolders()
        {
            bool created = false;
            created |= EnsureAssetFolder("Assets", "XR");
            created |= EnsureAssetFolder(XRRootAssetPath, "Loaders");
            created |= EnsureAssetFolder(XRRootAssetPath, "Settings");

            if (!created)
            {
                return;
            }

            AssetDatabase.ImportAsset(XRRootAssetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ImportRecursive);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static bool EnsureAssetFolder(string parentPath, string folderName)
        {
            string assetPath = parentPath + "/" + folderName;
            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return false;
            }

            if (!AssetDatabase.IsValidFolder(parentPath))
            {
                throw new Exception("Asset folder does not exist: " + parentPath);
            }

            string guid = AssetDatabase.CreateFolder(parentPath, folderName);
            if (string.IsNullOrEmpty(guid) || !AssetDatabase.IsValidFolder(assetPath))
            {
                throw new Exception("Could not create asset folder: " + assetPath);
            }

            return true;
        }

        public static bool TryGetOpenXRLoaderEnabledForAndroid(out bool enabled, out string detail)
        {
            enabled = false;
            detail = string.Empty;

            Type perBuildTargetType = FindType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget");
            if (perBuildTargetType == null)
            {
                detail = "XRGeneralSettingsPerBuildTarget is not available.";
                return false;
            }

            MethodInfo perTargetMethod = perBuildTargetType.GetMethod("XRGeneralSettingsForBuildTarget", BindingFlags.Public | BindingFlags.Static);
            if (perTargetMethod == null)
            {
                detail = "Could not find XRGeneralSettingsForBuildTarget.";
                return false;
            }

            object perBuildTarget = perTargetMethod.Invoke(null, new object[] { BuildTargetGroup.Android });
            if (perBuildTarget == null)
            {
                detail = "XR general settings for Android do not exist.";
                return true;
            }

            MethodInfo settingsMethod = perBuildTargetType.GetMethod("SettingsForBuildTarget", BindingFlags.Public | BindingFlags.Instance);
            if (settingsMethod == null)
            {
                detail = "Could not find SettingsForBuildTarget.";
                return false;
            }

            object generalSettings = settingsMethod.Invoke(perBuildTarget, new object[] { BuildTargetGroup.Android });
            if (generalSettings == null)
            {
                detail = "Android XR general settings are not created yet.";
                return true;
            }

            PropertyInfo managerProperty = generalSettings.GetType().GetProperty("Manager", BindingFlags.Public | BindingFlags.Instance);
            object manager = managerProperty != null ? managerProperty.GetValue(generalSettings, null) : null;
            if (manager == null)
            {
                detail = "Android XR manager settings are not created yet.";
                return true;
            }

            PropertyInfo loadersProperty = manager.GetType().GetProperty("loaders", BindingFlags.Public | BindingFlags.Instance);
            IEnumerable loaders = loadersProperty != null ? loadersProperty.GetValue(manager, null) as IEnumerable : null;
            if (loaders == null)
            {
                detail = "Android XR loaders could not be inspected.";
                return false;
            }

            foreach (object loader in loaders)
            {
                if (loader == null)
                {
                    continue;
                }

                string typeName = loader.GetType().FullName ?? loader.GetType().Name;
                if (typeName.Contains("OpenXRLoader"))
                {
                    enabled = true;
                    detail = typeName;
                    return true;
                }
            }

            detail = "OpenXRLoader is not present in Android XR loaders.";
            return true;
        }

        public static void TryEnableMetaOpenXRFeatures()
        {
            QuickStartXRLog.Info("Attempting to enable Meta/OpenXR feature support...");

            TryCallOpenXRFeatureSetRefresh();

            int enabledCount = TryEnableMatchingOpenXRFeatures();
            if (enabledCount > 0)
            {
                QuickStartXRLog.Info("Enabled " + enabledCount + " matching OpenXR feature(s).");
                return;
            }

            QuickStartXRLog.Warning("Could not safely enable Meta Quest / Oculus Touch OpenXR features automatically. Review OpenXR Android feature settings manually.");
        }

        public static bool TryGetMetaOpenXRFeatureEnabled(out bool enabled, out string detail)
        {
            enabled = false;
            detail = string.Empty;

            IEnumerable features;
            if (!TryGetOpenXRFeatures(out features, out detail))
            {
                return false;
            }

            foreach (object feature in features)
            {
                if (feature == null)
                {
                    continue;
                }

                string identity = GetFeatureIdentity(feature);
                if (!LooksLikeMetaQuestFeature(identity))
                {
                    continue;
                }

                bool featureEnabled;
                if (TryGetBooleanProperty(feature, "enabled", out featureEnabled) && featureEnabled)
                {
                    enabled = true;
                    detail = identity;
                    return true;
                }
            }

            detail = "No enabled Meta Quest / Oculus Touch feature was found.";
            return true;
        }

        private static bool TrySetSerializedActiveInputHandlingBoth()
        {
            string projectSettingsPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "ProjectSettings", "ProjectSettings.asset");
            if (!System.IO.File.Exists(projectSettingsPath))
            {
                return false;
            }

            string text = System.IO.File.ReadAllText(projectSettingsPath);
            if (!text.Contains("activeInputHandler:"))
            {
                return false;
            }

            string updated = System.Text.RegularExpressions.Regex.Replace(text, @"activeInputHandler:\s*\d+", "activeInputHandler: 2");
            if (updated == text)
            {
                return false;
            }

            System.IO.File.WriteAllText(projectSettingsPath, updated);
            AssetDatabase.Refresh();
            return true;
        }

        private static bool TryReadSerializedActiveInputHandling(out int value)
        {
            value = -1;
            string projectSettingsPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "ProjectSettings", "ProjectSettings.asset");
            if (!System.IO.File.Exists(projectSettingsPath))
            {
                return false;
            }

            string text = System.IO.File.ReadAllText(projectSettingsPath);
            System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(text, @"activeInputHandler:\s*(\d+)");
            if (!match.Success)
            {
                return false;
            }

            return int.TryParse(match.Groups[1].Value, out value);
        }

        private static object GetOrCreateXRGeneralSettingsPerBuildTarget(Type perBuildTargetType)
        {
            MethodInfo getOrCreateMethod = perBuildTargetType.GetMethod("GetOrCreate", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (getOrCreateMethod != null)
            {
                return getOrCreateMethod.Invoke(null, null);
            }

            return null;
        }

        private static object GetSettingsForBuildTarget(Type perBuildTargetType, object perBuildTarget, BuildTargetGroup buildTargetGroup)
        {
            MethodInfo settingsMethod = perBuildTargetType.GetMethod("SettingsForBuildTarget", BindingFlags.Public | BindingFlags.Instance);
            if (settingsMethod == null || perBuildTarget == null)
            {
                return null;
            }

            return settingsMethod.Invoke(perBuildTarget, new object[] { buildTargetGroup });
        }

        private static object GetXRManagerSettings(object generalSettings)
        {
            if (generalSettings == null)
            {
                return null;
            }

            PropertyInfo managerProperty = generalSettings.GetType().GetProperty("Manager", BindingFlags.Public | BindingFlags.Instance);
            if (managerProperty != null)
            {
                object manager = managerProperty.GetValue(generalSettings, null);
                if (manager != null)
                {
                    return manager;
                }
            }

            PropertyInfo assignedSettingsProperty = generalSettings.GetType().GetProperty("AssignedSettings", BindingFlags.Public | BindingFlags.Instance);
            return assignedSettingsProperty != null ? assignedSettingsProperty.GetValue(generalSettings, null) : null;
        }

        private static void TryCallOpenXRFeatureSetRefresh()
        {
            Type featureSetManagerType = FindType("UnityEditor.XR.OpenXR.Features.OpenXRFeatureSetManager");
            if (featureSetManagerType == null)
            {
                return;
            }

            MethodInfo method = featureSetManagerType.GetMethod("SetFeaturesFromEnabledFeatureSets", BindingFlags.Public | BindingFlags.Static);
            if (method == null)
            {
                return;
            }

            ParameterInfo[] parameters = method.GetParameters();
            try
            {
                if (parameters.Length == 1 && parameters[0].ParameterType == typeof(BuildTargetGroup))
                {
                    method.Invoke(null, new object[] { BuildTargetGroup.Android });
                }
                else if (parameters.Length == 0)
                {
                    method.Invoke(null, null);
                }
            }
            catch (Exception ex)
            {
                QuickStartXRLog.Warning("OpenXR feature-set refresh failed: " + (ex.InnerException != null ? ex.InnerException.Message : ex.Message));
            }
        }

        private static int TryEnableMatchingOpenXRFeatures()
        {
            IEnumerable features;
            string detail;
            if (!TryGetOpenXRFeatures(out features, out detail))
            {
                QuickStartXRLog.Warning("OpenXR features could not be inspected: " + detail);
                return 0;
            }

            int enabledCount = 0;
            foreach (object feature in features)
            {
                if (feature == null)
                {
                    continue;
                }

                string identity = GetFeatureIdentity(feature);
                if (!LooksLikeMetaQuestFeature(identity))
                {
                    continue;
                }

                bool wasEnabled;
                if (!TryGetBooleanProperty(feature, "enabled", out wasEnabled) || wasEnabled)
                {
                    continue;
                }

                if (TrySetProperty(feature, "enabled", true))
                {
                    UnityEngine.Object unityObject = feature as UnityEngine.Object;
                    if (unityObject != null)
                    {
                        EditorUtility.SetDirty(unityObject);
                    }

                    enabledCount++;
                }
            }

            return enabledCount;
        }

        private static bool TryGetOpenXRFeatures(out IEnumerable features, out string detail)
        {
            features = null;
            detail = string.Empty;

            Type settingsType = FindType("UnityEngine.XR.OpenXR.OpenXRSettings");
            if (settingsType == null)
            {
                detail = "OpenXRSettings type is not available.";
                return false;
            }

            MethodInfo method = settingsType.GetMethod("GetSettingsForBuildTargetGroup", BindingFlags.Public | BindingFlags.Static);
            if (method == null)
            {
                detail = "GetSettingsForBuildTargetGroup was not found.";
                return false;
            }

            object settings = method.Invoke(null, new object[] { BuildTargetGroup.Android });
            if (settings == null)
            {
                detail = "OpenXR Android settings are not created yet.";
                return false;
            }

            FieldInfo featuresField = settingsType.GetField("features", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (featuresField != null)
            {
                features = featuresField.GetValue(settings) as IEnumerable;
            }

            if (features == null)
            {
                PropertyInfo featuresProperty = settingsType.GetProperty("features", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                features = featuresProperty != null ? featuresProperty.GetValue(settings, null) as IEnumerable : null;
            }

            if (features == null)
            {
                detail = "OpenXR feature list could not be read.";
                return false;
            }

            return true;
        }

        private static string GetFeatureIdentity(object feature)
        {
            Type type = feature.GetType();
            string identity = type.FullName ?? type.Name;

            identity += " " + TryGetStringProperty(feature, "featureId");
            identity += " " + TryGetStringProperty(feature, "nameUi");
            identity += " " + TryGetStringProperty(feature, "displayName");

            UnityEngine.Object unityObject = feature as UnityEngine.Object;
            if (unityObject != null)
            {
                identity += " " + unityObject.name;
            }

            return identity;
        }

        private static bool LooksLikeMetaQuestFeature(string identity)
        {
            if (string.IsNullOrEmpty(identity))
            {
                return false;
            }

            string lower = identity.ToLowerInvariant();
            return lower.Contains("meta") ||
                   lower.Contains("quest") ||
                   lower.Contains("oculus touch") ||
                   lower.Contains("oculustouch");
        }

        private static bool TryGetBooleanProperty(object target, string propertyName, out bool value)
        {
            value = false;
            PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property == null || property.PropertyType != typeof(bool))
            {
                return false;
            }

            value = (bool)property.GetValue(target, null);
            return true;
        }

        private static string TryGetStringProperty(object target, string propertyName)
        {
            PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property == null || property.PropertyType != typeof(string))
            {
                return string.Empty;
            }

            return property.GetValue(target, null) as string ?? string.Empty;
        }

        private static bool TrySetProperty(object target, string propertyName, object value)
        {
            if (target == null)
            {
                return false;
            }

            PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property == null || !property.CanWrite)
            {
                return false;
            }

            property.SetValue(target, value, null);
            return true;
        }

        private static Type FindType(string fullName)
        {
            Type direct = Type.GetType(fullName);
            if (direct != null)
            {
                return direct;
            }

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType(fullName);
                if (type != null)
                {
                    return type;
                }
            }

            return null;
        }

        [InitializeOnLoad]
        private static class QuickStartXRDomainReloadResume
        {
            static QuickStartXRDomainReloadResume()
            {
                EditorApplication.delayCall += ResumeIfNeeded;
            }

            private static async void ResumeIfNeeded()
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    EditorApplication.delayCall += ResumeIfNeeded;
                    return;
                }

                if (SessionState.GetBool(PendingInitialisationKey, false))
                {
                    SessionState.EraseBool(PendingInitialisationKey);
                    await ContinueAfterBuildTargetSwitchAsync();
                    return;
                }

                if (SessionState.GetBool(PendingFixErrorsKey, false))
                {
                    SessionState.EraseBool(PendingFixErrorsKey);
                    await FixErrorsAsync();
                    return;
                }

                if (SessionState.GetBool(PendingPackageResumeKey, false))
                {
                    SessionState.EraseBool(PendingPackageResumeKey);
                    await ContinueAfterBuildTargetSwitchAsync();
                }
            }
        }
    }
}

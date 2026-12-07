using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CargoFlow.Monetization.EditorTools
{
    /// <summary>
    /// Puts the right AdMob App ID into the Android build. The Google plugin writes the App ID from its settings asset into
    /// the Android manifest (its own build step, order 0); this step runs first and sets that field from
    /// <see cref="AdUnits"/>: the production App ID for a release build, Google's test App ID for a Development Build or
    /// a build with the CARGOFLOW_TEST_ADS define. After a successful build the asset goes back to the test App ID, so
    /// the project at rest (and the Editor) keeps the development configuration. Android only; other platforms are left
    /// alone.
    /// </summary>
    public sealed class CF_AdMobBuildConfig : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public const string SettingsPath = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
        private const string AppIdField = "adMobAndroidAppId";

        public int callbackOrder => -100; // before the plugin's ManifestProcessor (0)

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;
            bool development = (report.summary.options & BuildOptions.Development) != 0;
            AdConfig config = AdUnits.For(development, ForcedTestDefine());
            if (!SetAppId(config.AndroidAppId))
                throw new BuildFailedException("[Ads] Could not set the AdMob App ID in " + SettingsPath);
            Debug.Log("[Ads] Android build uses " + config.Name + ": App ID " + config.AndroidAppId);
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;
            SetAppId(AdUnits.Development.AndroidAppId);
        }

        /// <summary>True when the Android scripting defines force Google's test ads.</summary>
        public static bool ForcedTestDefine()
        {
            string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android) ?? string.Empty;
            return defines.Split(';').Select(d => d.Trim()).Contains(AdUnits.ForceTestDefine);
        }

        /// <summary>The App ID the plugin settings hold now, or null if the asset is missing.</summary>
        public static string CurrentAppId()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SettingsPath);
            if (settings == null) return null;
            return new SerializedObject(settings).FindProperty(AppIdField)?.stringValue;
        }

        private static bool SetAppId(string appId)
        {
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SettingsPath);
            if (settings == null) return false;
            var serialized = new SerializedObject(settings);
            SerializedProperty field = serialized.FindProperty(AppIdField);
            if (field == null) return false;
            if (field.stringValue == appId) return true;
            field.stringValue = appId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            return true;
        }
    }
}

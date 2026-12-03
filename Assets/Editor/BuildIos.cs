#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace UmaViewer.EditorTools
{
    public static class BuildIos
    {
        public const string BundleIdentifier = "com.yuweisha.umaviewerbv";
        public const string ShortVersion = "2.1.48";
        public const string BuildNumber = "17";
        public const string MinimumIosVersion = "15.0";

        [MenuItem("UmaViewer/iOS/Export Xcode Project")]
        public static void Export()
        {
            ConfigurePlayer();
            string outputDirectory = Path.Combine(ProjectRoot, "Builds", "iOS");
            Directory.CreateDirectory(outputDirectory);

            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled && !string.IsNullOrWhiteSpace(scene.path))
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
                throw new InvalidOperationException("No enabled scenes were found in EditorBuildSettings.");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputDirectory,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException(
                    $"iOS export failed: {summary.result}, errors={summary.totalErrors}, output={outputDirectory}");

            PatchInfoPlist(outputDirectory);
            Debug.Log($"iOS Xcode project exported to {outputDirectory}");
        }

        public static void ExportFromCommandLine()
        {
            Export();
        }

        private static string ProjectRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static void ConfigurePlayer()
        {
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS))
                throw new InvalidOperationException("Could not switch the active build target to iOS.");

            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, BundleIdentifier);
            PlayerSettings.bundleVersion = ShortVersion;
            PlayerSettings.iOS.buildNumber = BuildNumber;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(BuildTargetGroup.iOS, 1);

            PlayerSettings.iOS.targetOSVersionString = MinimumIosVersion;
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });

            AssetDatabase.SaveAssets();
        }

        private static void PatchInfoPlist(string outputDirectory)
        {
            string plistPath = Path.Combine(outputDirectory, "Info.plist");
            if (!File.Exists(plistPath))
                throw new FileNotFoundException("Generated iOS Info.plist was not found.", plistPath);

            var document = XDocument.Load(plistPath);
            var rootDict = document.Root?.Element("dict");
            if (rootDict == null)
                throw new InvalidDataException("Generated iOS Info.plist has no root dict.");

            var key = rootDict.Elements("key").FirstOrDefault(element => element.Value == "UIFileSharingEnabled");
            if (key == null)
            {
                rootDict.Add(new XElement("key", "UIFileSharingEnabled"), new XElement("true"));
            }
            else
            {
                var value = key.ElementsAfterSelf().FirstOrDefault();
                if (value == null)
                    key.AddAfterSelf(new XElement("true"));
                else
                    value.ReplaceWith(new XElement("true"));
            }

            var settings = new XmlWriterSettings
            {
                Indent = true,
                Encoding = new UTF8Encoding(false)
            };
            using (var writer = XmlWriter.Create(plistPath, settings))
                document.Save(writer);

            // CFPropertyList rejects the empty DTD internal subset emitted by XmlWriter.
            string plistText = File.ReadAllText(plistPath, Encoding.UTF8);
            plistText = plistText
                .Replace("encoding=\"utf-8\"?>", "encoding=\"UTF-8\"?>")
                .Replace("http://www.apple.com/DTDs/PropertyList-1.0.dtd\"[]>", "http://www.apple.com/DTDs/PropertyList-1.0.dtd\">");
            File.WriteAllText(plistPath, plistText + Environment.NewLine, new UTF8Encoding(false));

            Debug.Log("Enabled UIFileSharingEnabled in generated iOS Info.plist.");
        }
    }
}
#endif

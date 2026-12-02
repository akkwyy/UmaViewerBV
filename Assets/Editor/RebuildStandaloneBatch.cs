#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UmaViewer.EditorTools
{
    public static class RebuildStandaloneBatch
    {
        private static Stack<IEnumerator> operations;
        private static ManifestDB manifest;
        private static string dataPath;
        private static bool finished;

        public static void Run()
        {
            dataPath = GetArgument("-rebuildDataPath") ?? Path.Combine(Path.GetTempPath(), "UmaViewerBV-standalone-data");
            Directory.CreateDirectory(dataPath);
            Directory.CreateDirectory(Path.Combine(dataPath, "master"));

            Config.configPath = Path.Combine(dataPath, "Config.json");
            var config = new Config
            {
                MainPath = dataPath,
                WorkMode = WorkMode.Standalone,
                Region = Region.Jp,
                CdnMode = "CN",
                DownloadMissingResources = false,
                UseNetworkProxy = false,
                UseSystemNetworkProxy = false
            };
            Config.Instance = config;
            ManifestDB.PlatformOverride = "IOS";

            manifest = new ManifestDB();
            operations = new Stack<IEnumerator>();
            operations.Push(manifest.UpdateResourceVersion(Log));
            EditorApplication.update += Tick;
            Debug.Log("[RebuildStandaloneBatch] rebuilding into " + dataPath);
        }

        private static string GetArgument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }

        private static void Log(string message, UIMessageType type)
        {
            if (type == UIMessageType.Error) Debug.LogError("[RebuildStandaloneBatch] " + message);
            else Debug.Log("[RebuildStandaloneBatch] " + message);
        }

        private static void Tick()
        {
            if (finished) return;
            try
            {
                while (operations.Count > 0)
                {
                    IEnumerator current = operations.Peek();
                    if (!current.MoveNext())
                    {
                        operations.Pop();
                        continue;
                    }

                    if (current.Current is IEnumerator nested)
                    {
                        operations.Push(nested);
                        continue;
                    }

                    if (current.Current is CustomYieldInstruction wait && wait.keepWaiting)
                        return;

                    return;
                }

                Finish(manifest != null && manifest.Succeeded);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Finish(false);
            }
        }

        private static void Finish(bool success)
        {
            if (finished) return;
            finished = true;
            EditorApplication.update -= Tick;
            manifest?.Dispose();
            manifest = null;
            Debug.Log("[RebuildStandaloneBatch] " + (success ? "success" : "failed"));
            EditorApplication.Exit(success ? 0 : 1);
        }
    }
}
#endif

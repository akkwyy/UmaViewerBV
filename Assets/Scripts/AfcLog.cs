using System;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Lightweight runtime log stored under the app's Documents/Logs directory.
/// On iOS this directory is reachable through AFC/Files because the app enables UIFileSharing.
/// </summary>
public static class AfcLog
{
    private static readonly object Sync = new object();
    private static StreamWriter writer;
    private static string directory;
    private static string currentPath;
    private static bool initialized;

    public static string DirectoryPath { get { return directory; } }
    public static string CurrentPath { get { return currentPath; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Initialize()
    {
        if (initialized)
            return;
        initialized = true;
        try
        {
            directory = Path.Combine(Application.persistentDataPath, "Logs");
            Directory.CreateDirectory(directory);
            currentPath = Path.Combine(directory, "UmaViewerBV-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            FileStream stream = new FileStream(currentPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
            writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.AutoFlush = true;
            Application.logMessageReceivedThreaded += OnUnityLog;
            Application.quitting += Shutdown;

            GameObject heartbeat = new GameObject("AfcLogHeartbeat");
            UnityEngine.Object.DontDestroyOnLoad(heartbeat);
            heartbeat.AddComponent<AfcLogHeartbeat>();

            Mark("BOOT version=" + Application.version + " unity=" + Application.unityVersion +
                 " platform=" + Application.platform + " device=" + SystemInfo.deviceModel +
                 " os=" + SystemInfo.operatingSystem + " path=" + currentPath);
            Mark("MEMORY boot mono=" + (GC.GetTotalMemory(false) / (1024 * 1024)) + "MB");
        }
        catch (Exception exception)
        {
            // Never call Debug.Log here: the log handler itself is being initialized.
            initialized = false;
            writer = null;
            currentPath = null;
            try { Debug.LogException(exception); } catch { }
        }
    }

    public static void Mark(string message)
    {
        if (!initialized)
            return;
        Write("INFO", message, null);
    }

    private static void OnUnityLog(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Warning && type != LogType.Error &&
            type != LogType.Exception && type != LogType.Assert)
            return;
        Write(type.ToString().ToUpperInvariant(), condition, stackTrace);
    }

    private static void Write(string level, string message, string stackTrace)
    {
        if (!initialized || writer == null)
            return;
        lock (Sync)
        {
            try
            {
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") +
                    " [" + level + "] [T" + Thread.CurrentThread.ManagedThreadId + "] " + message;
                writer.WriteLine(line);
                if (!string.IsNullOrEmpty(stackTrace))
                    writer.WriteLine(stackTrace.TrimEnd());
                if (level != "INFO")
                    writer.Flush();
            }
            catch
            {
                // Logging must never crash the app or recurse through Debug.Log.
                writer = null;
            }
        }
    }

    private static void Shutdown()
    {
        lock (Sync)
        {
            try
            {
                if (writer != null)
                {
                    writer.Flush();
                    writer.Dispose();
                    writer = null;
                }
            }
            catch { }
        }
    }
}

public sealed class AfcLogHeartbeat : MonoBehaviour
{
    private float nextSample;

    private void Update()
    {
        if (Time.unscaledTime < nextSample)
            return;
        nextSample = Time.unscaledTime + 5f;

        Gallop.Live.Director director = Gallop.Live.Director.instance;
        string scene = SceneManager.GetActiveScene().IsValid() ? SceneManager.GetActiveScene().name : "?";
        float fps = Time.unscaledDeltaTime > 0f ? 1f / Time.unscaledDeltaTime : 0f;
        AfcLog.Mark("HEARTBEAT scene=" + scene +
            " live=" + (director != null && director._isLiveSetup) +
            " fps=" + fps.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
            " monoMB=" + (GC.GetTotalMemory(false) / (1024 * 1024)) +
            " bundles=" + UmaAssetManager.LoadedBundleCount +
            " pendingPreloads=" + UmaAssetManager.PendingPreloadCount);
    }
}

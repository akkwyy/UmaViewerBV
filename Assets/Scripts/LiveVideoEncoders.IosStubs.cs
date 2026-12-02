#if (UNITY_IOS || UNITY_IPHONE) && !UNITY_EDITOR
using System;
using UnityEngine;

internal sealed class LiveGpuVideoEncoder : IDisposable
{
    public int WrittenFrames => 0;

    public static bool TryCreate(RenderTexture source, LiveRenderSettings settings, string path,
        out LiveGpuVideoEncoder encoder, out string reason)
    {
        encoder = null;
        reason = "GPU video encoding is not available on iOS";
        return false;
    }

    public void Submit(RenderTexture source) { }
    public void Finish() { }
    public bool IsDone => true;
    public void ThrowIfFailed() { }
    public void Dispose() { }
}

internal sealed class LiveAndroidVideoEncoder : IDisposable
{
    public int WrittenFrames => 0;

    public static bool TryCreate(LiveRenderSettings settings, string path,
        out LiveAndroidVideoEncoder encoder, out string reason)
    {
        encoder = null;
        reason = "MediaCodec video encoding is not available on iOS";
        return false;
    }

    public void Submit(byte[] rgba) { }
    public void SubmitAudio(float[] interleaved, int sampleFrames, long timestampUs) { }
    public void Finish() { }
    public bool IsDone => true;
    public void ThrowIfFailed() { }
    public void Dispose() { }
}
#endif
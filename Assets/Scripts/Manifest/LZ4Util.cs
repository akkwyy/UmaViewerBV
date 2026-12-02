using K4os.Compression.LZ4;
using K4os.Compression.LZ4.Streams;
using System;
using System.IO;
using UnityEngine;

public static class LZ4Util
{


    public static byte[] DecompressFromFile(string path)
    {
        var decoder = LZ4Stream.Decode(File.OpenRead(path));
        var target = new MemoryStream();
        decoder.CopyTo(target);
        return target.ToArray();
    }

    public static byte[] DecompressFromBytesSafe(byte[] bytes)
    {
        if (bytes == null) throw new ArgumentNullException(nameof(bytes));
        if (bytes.Length < 4) throw new ArgumentException("LZ4 payload is missing its size prefix", nameof(bytes));

        int decodedLength = BitConverter.ToInt32(bytes, 0);
        if (decodedLength <= 0) throw new ArgumentException("LZ4 payload has an invalid decoded length", nameof(bytes));

        var output = new byte[decodedLength];
        int written = LZ4Codec.Decode(bytes, 4, bytes.Length - 4, output, 0, output.Length);
        if (written != decodedLength)
            throw new InvalidDataException($"LZ4 decoded {written} bytes, expected {decodedLength}");

        return output;
    }

    public static byte[] CompressFromBytes(byte[] bytes)
    {
        var source = new MemoryStream(bytes);
        var decoder = LZ4Stream.Encode(source);
        var target = new MemoryStream();
        decoder.CopyTo(target);
        return target.ToArray();
    }
}


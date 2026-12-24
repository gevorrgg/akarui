using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Akarui.Shared.Reading;

/// <summary>Raw DEFLATE and unsigned LEB128 numbers, the two encodings of the pack (see tools/reading/pipeline/pack.ts).</summary>
public static class PackDecoding
{
    public static byte[] Inflate(byte[]? data)
    {
        if (data is null || data.Length == 0)
        {
            return [];
        }

        using var input = new MemoryStream(data);
        using var inflater = new DeflateStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream(data.Length * 4);
        inflater.CopyTo(output);

        return output.ToArray();
    }

    /// <summary>N, then N × (id gap, count): the profiles and postings of the pack.</summary>
    public static List<(int Id, int Count)> Counts(byte[]? compressed)
    {
        var reader = new VarintReader(Inflate(compressed));
        var total = reader.Next();
        var pairs = new List<(int, int)>(total);
        var id = 0;

        for (var index = 0; index < total; index++)
        {
            id += reader.Next();
            pairs.Add((id, reader.Next()));
        }

        return pairs;
    }
}

/// <summary>Unsigned LEB128, seven bits at a time, lowest first.</summary>
public sealed class VarintReader(byte[] bytes)
{
    private int position;

    public int Next()
    {
        var value = 0;
        var shift = 0;

        while (position < bytes.Length)
        {
            var current = bytes[position];
            position += 1;
            value |= (current & 0x7F) << shift;

            if ((current & 0x80) == 0)
            {
                break;
            }

            shift += 7;
        }

        return value;
    }
}

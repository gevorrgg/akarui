// Turns 16-bit mono samples into Opus in a CAF file, the format every app reads the speech pack in:
//
//   SpeechEncoder <samples.pcm> <out.caf> <sample rate> <bits per second>
using System.Buffers.Binary;
using Concentus;
using Concentus.Enums;

var samplesPath = args[0];
var cafPath = args[1];
var sampleRate = int.Parse(args[2]);
var bitrate = int.Parse(args[3]);

var recording = ReadSamples(samplesPath);
var framesPerPacket = sampleRate / 50;

var encoder = OpusCodecFactory.CreateEncoder(sampleRate, 1, OpusApplication.OPUS_APPLICATION_AUDIO);
encoder.Bitrate = bitrate;
encoder.SignalType = OpusSignal.OPUS_SIGNAL_VOICE;
encoder.Complexity = 10;

// The decoder gives the sound this many samples late, so as many more are encoded at the end.
var primingFrames = encoder.Lookahead;
var packetCount = (recording.Length + primingFrames + framesPerPacket - 1) / framesPerPacket;
var remainderFrames = packetCount * framesPerPacket - primingFrames - recording.Length;

var packets = new List<byte[]>(packetCount);
var frame = new short[framesPerPacket];
var encoded = new byte[1500];

for (var packet = 0; packet < packetCount; packet++)
{
    var start = Math.Min(packet * framesPerPacket, recording.Length);
    var available = Math.Min(framesPerPacket, recording.Length - start);
    Array.Clear(frame);
    recording.AsSpan(start, available).CopyTo(frame);
    var size = encoder.Encode(frame, framesPerPacket, encoded, encoded.Length);
    packets.Add(encoded[..size]);
}

using var file = File.Create(cafPath);
file.Write("caff"u8);
WriteInt16(1);
WriteInt16(0);
WriteDescription();
WritePacketTable();
WriteData();

Console.WriteLine($"{packetCount} packets, {file.Length / 1e6:F1} MB");

static short[] ReadSamples(string path)
{
    var bytes = File.ReadAllBytes(path);
    var samples = new short[bytes.Length / 2];
    Buffer.BlockCopy(bytes, 0, samples, 0, samples.Length * 2);

    return samples;
}

void WriteDescription()
{
    file.Write("desc"u8);
    WriteInt64(32);
    WriteInt64(BitConverter.DoubleToInt64Bits(sampleRate));
    file.Write("opus"u8);
    WriteInt32(0); // format flags
    WriteInt32(0); // bytes per packet: they vary
    WriteInt32(framesPerPacket);
    WriteInt32(1); // channels
    WriteInt32(0); // bits per channel: compressed
}

void WritePacketTable()
{
    using var sizes = new MemoryStream();

    foreach (var packet in packets)
    {
        WriteVariableLength(sizes, packet.Length);
    }

    file.Write("pakt"u8);
    WriteInt64(24 + sizes.Length);
    WriteInt64(packetCount);
    WriteInt64(recording.Length);
    WriteInt32(primingFrames);
    WriteInt32(remainderFrames);
    sizes.WriteTo(file);
}

void WriteData()
{
    file.Write("data"u8);
    WriteInt64(4 + packets.Sum(packet => (long)packet.Length));
    WriteInt32(0); // edit count

    foreach (var packet in packets)
    {
        file.Write(packet);
    }
}

// Seven bits a byte, the high bit set while more follow. A packet is shorter than 16384 bytes.
static void WriteVariableLength(Stream stream, int value)
{
    if (value >= 128)
    {
        stream.WriteByte((byte)(0x80 | (value >> 7)));
    }

    stream.WriteByte((byte)(value & 0x7F));
}

void WriteInt16(short value)
{
    Span<byte> bytes = stackalloc byte[2];
    BinaryPrimitives.WriteInt16BigEndian(bytes, value);
    file.Write(bytes);
}

void WriteInt32(int value)
{
    Span<byte> bytes = stackalloc byte[4];
    BinaryPrimitives.WriteInt32BigEndian(bytes, value);
    file.Write(bytes);
}

void WriteInt64(long value)
{
    Span<byte> bytes = stackalloc byte[8];
    BinaryPrimitives.WriteInt64BigEndian(bytes, value);
    file.Write(bytes);
}

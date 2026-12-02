using System.Buffers.Binary;
using System.Text;

namespace FishAudioStudio.Services;

/// <summary>
/// Corrige les en-têtes WAV générés en streaming (où la taille RIFF/data vaut 0xFFFFFFFF / -1),
/// ce qui provoque une ArgumentOutOfRangeException dans NAudio.WaveFileReader.
/// </summary>
public static class WavHeaderSanitizer
{
    public static bool IsWav(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 12 &&
        bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F' &&
        bytes[8] == (byte)'W' && bytes[9] == (byte)'A' && bytes[10] == (byte)'V' && bytes[11] == (byte)'E';

    public static byte[] SanitizeIfNeeded(byte[] audioBytes)
    {
        if (audioBytes is null || audioBytes.Length < 44 || !IsWav(audioBytes))
        {
            return audioBytes ?? Array.Empty<byte>();
        }

        var buffer = (byte[])audioBytes.Clone();
        uint expectedRiffSize = (uint)(buffer.Length - 8);
        uint currentRiffSize = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4, 4));
        if (currentRiffSize == uint.MaxValue || currentRiffSize == 0 || currentRiffSize > expectedRiffSize)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4, 4), expectedRiffSize);
        }

        int offset = 12;
        while (offset + 8 <= buffer.Length)
        {
            var chunkId = Encoding.ASCII.GetString(buffer, offset, 4);
            uint chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(offset + 4, 4));
            uint maxRemaining = (uint)(buffer.Length - (offset + 8));

            if (chunkId == "data")
            {
                if (chunkSize == uint.MaxValue || chunkSize == 0 || chunkSize > maxRemaining)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(offset + 4, 4), maxRemaining);
                }
                break;
            }

            if (chunkSize > maxRemaining)
            {
                break;
            }

            int paddedSize = (int)chunkSize + ((chunkSize & 1) == 1 ? 1 : 0);
            offset += 8 + paddedSize;
        }

        return buffer;
    }
}

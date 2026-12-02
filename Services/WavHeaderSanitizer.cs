using System.Buffers.Binary;
using System.IO;
using System.Text;
using NAudio.Wave;

namespace FishAudioStudio.Services;

/// <summary>
/// Corrige et normalise les en-têtes WAV générés en streaming (RIFF/RF64, tailles 0xFFFFFFFF / -1,
/// chunks intermédiaires atypiques) pour éviter ArgumentOutOfRangeException dans NAudio.WaveFileReader.
/// </summary>
public static class WavHeaderSanitizer
{
    public static bool IsWav(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 12 &&
        ((bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F') ||
         (bytes[0] == (byte)'R' && bytes[1] == (byte)'F' && bytes[2] == (byte)'6' && bytes[3] == (byte)'4')) &&
        bytes[8] == (byte)'W' && bytes[9] == (byte)'A' && bytes[10] == (byte)'V' && bytes[11] == (byte)'E';

    public static bool IsMp3(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 3 &&
        ((bytes[0] == (byte)'I' && bytes[1] == (byte)'D' && bytes[2] == (byte)'3') ||
         (bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0));

    public static bool ShouldReadAsWav(ReadOnlySpan<byte> bytes, string? formatHint)
    {
        if (IsWav(bytes)) return true;
        if (IsMp3(bytes)) return false;
        return !string.Equals(formatHint, "mp3", StringComparison.OrdinalIgnoreCase) && bytes.Length >= 44;
    }

    public static byte[] SanitizeIfNeeded(byte[] audioBytes)
    {
        if (audioBytes is null || audioBytes.Length < 44 || !IsWav(audioBytes))
        {
            return audioBytes ?? Array.Empty<byte>();
        }

        bool isRf64 = audioBytes[0] == (byte)'R' && audioBytes[1] == (byte)'F';
        var buffer = (byte[])audioBytes.Clone();

        if (!isRf64)
        {
            uint expectedRiffSize = (uint)(buffer.Length - 8);
            uint currentRiffSize = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4, 4));
            if (currentRiffSize == uint.MaxValue || currentRiffSize == 0 || currentRiffSize > expectedRiffSize)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4, 4), expectedRiffSize);
            }

            if (TryPatchStandardChunks(buffer) && CanOpenWithWaveFileReader(buffer))
            {
                return buffer;
            }
        }

        // Fallback : reconstruction d'un WAV canonique RIFF + fmt + data
        return TryRebuildCanonicalWav(audioBytes) ?? buffer;
    }

    private static bool CanOpenWithWaveFileReader(byte[] wavBytes)
    {
        try
        {
            using var ms = new MemoryStream(wavBytes, writable: false);
            using var reader = new WaveFileReader(ms);
            return reader.WaveFormat.SampleRate > 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryPatchStandardChunks(byte[] buffer)
    {
        bool foundFmt = false;
        int offset = 12;

        while (offset + 8 <= buffer.Length)
        {
            var chunkId = Encoding.ASCII.GetString(buffer, offset, 4);
            uint chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(offset + 4, 4));
            uint maxRemaining = (uint)(buffer.Length - (offset + 8));

            if (chunkId == "fmt ")
            {
                if (chunkSize < 16 || chunkSize > maxRemaining || chunkSize > int.MaxValue)
                {
                    return false;
                }
                foundFmt = true;
            }
            else if (chunkId == "data")
            {
                if (!foundFmt)
                {
                    return false;
                }

                if (chunkSize == uint.MaxValue || chunkSize == 0 || chunkSize > maxRemaining || chunkSize > int.MaxValue)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(offset + 4, 4), maxRemaining);
                }
                return true;
            }
            else if (chunkSize > maxRemaining || chunkSize > int.MaxValue)
            {
                return false;
            }

            int nextOffset = offset + 8 + (int)chunkSize;
            if ((chunkSize & 1) == 1 && nextOffset < buffer.Length)
            {
                // NAudio ne saute l'octet de bourrage que si PeekChar() == 0
                if (buffer[nextOffset] == 0 && !IsAsciiFourCc(buffer, nextOffset))
                {
                    nextOffset++;
                }
                else if (!IsAsciiFourCc(buffer, nextOffset) && IsAsciiFourCc(buffer, nextOffset + 1))
                {
                    return false;
                }
            }

            offset = nextOffset;
        }

        return false;
    }

    private static byte[]? TryRebuildCanonicalWav(byte[] source)
    {
        int fmtOffset = FindFourCc(source, "fmt ", 12);
        if (fmtOffset < 0 || fmtOffset + 8 > source.Length)
        {
            return null;
        }

        uint rawFmtSize = BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(fmtOffset + 4, 4));
        if (rawFmtSize < 16 || rawFmtSize > 1024 || fmtOffset + 8 + (int)rawFmtSize > source.Length)
        {
            return null;
        }

        int fmtSize = (int)rawFmtSize;
        int searchDataFrom = fmtOffset + 8 + fmtSize;
        int dataOffset = FindFourCc(source, "data", searchDataFrom);
        if (dataOffset < 0 || dataOffset + 8 > source.Length)
        {
            return null;
        }

        int dataStart = dataOffset + 8;
        uint rawDataSize = BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(dataOffset + 4, 4));
        int maxData = source.Length - dataStart;
        int dataSize = (rawDataSize == uint.MaxValue || rawDataSize == 0 || rawDataSize > (uint)maxData || rawDataSize > int.MaxValue)
            ? maxData
            : (int)rawDataSize;

        int fmtPad = (fmtSize & 1) == 1 ? 1 : 0;
        int totalSize = 12 + 8 + fmtSize + fmtPad + 8 + dataSize;
        var clean = new byte[totalSize];

        Encoding.ASCII.GetBytes("RIFF", clean.AsSpan(0, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(clean.AsSpan(4, 4), (uint)(totalSize - 8));
        Encoding.ASCII.GetBytes("WAVE", clean.AsSpan(8, 4));

        int pos = 12;
        Encoding.ASCII.GetBytes("fmt ", clean.AsSpan(pos, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(clean.AsSpan(pos + 4, 4), (uint)fmtSize);
        Buffer.BlockCopy(source, fmtOffset + 8, clean, pos + 8, fmtSize);
        pos += 8 + fmtSize + fmtPad;

        Encoding.ASCII.GetBytes("data", clean.AsSpan(pos, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(clean.AsSpan(pos + 4, 4), (uint)dataSize);
        Buffer.BlockCopy(source, dataStart, clean, pos + 8, dataSize);

        return clean;
    }

    private static int FindFourCc(byte[] buffer, string fourCc, int startOffset)
    {
        byte b0 = (byte)fourCc[0];
        byte b1 = (byte)fourCc[1];
        byte b2 = (byte)fourCc[2];
        byte b3 = (byte)fourCc[3];

        for (int i = Math.Max(0, startOffset); i <= buffer.Length - 8; i++)
        {
            if (buffer[i] == b0 && buffer[i + 1] == b1 && buffer[i + 2] == b2 && buffer[i + 3] == b3)
            {
                return i;
            }
        }
        return -1;
    }

    private static bool IsAsciiFourCc(byte[] buffer, int offset)
    {
        if (offset < 0 || offset + 4 > buffer.Length) return false;
        for (int i = 0; i < 4; i++)
        {
            byte c = buffer[offset + i];
            if (c < 0x20 || c > 0x7E) return false;
        }
        return true;
    }
}

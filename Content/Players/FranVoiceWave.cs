using System;
using System.IO;

namespace FranMod.Content.Players;

internal static class FranVoiceWave
{
    internal const int SampleRate = 48000;
    private const int MaxPcmBytes = SampleRate * 2 * 3;

    internal static byte[] iHateAI_Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new BinaryReader(file);
        if (file.Length < 44 || file.Length > MaxPcmBytes + 16384 ||
            reader.ReadUInt32() != 0x46464952 || reader.ReadUInt32() != file.Length - 8 ||
            reader.ReadUInt32() != 0x45564157)
            throw new InvalidDataException("Expected a bounded RIFF WAVE file.");
        bool format = false;
        while (file.Length - file.Position >= 8) {
            uint tag = reader.ReadUInt32();
            uint daxiao = reader.ReadUInt32();
            long xia = file.Position + daxiao + (daxiao & 1);
            if (xia > file.Length) throw new InvalidDataException("Truncated WAVE chunk.");
            if (tag == 0x20746D66)
            {
                if (daxiao < 16 || reader.ReadUInt16() != 1 || reader.ReadUInt16() != 1 ||
                    reader.ReadUInt32() != SampleRate || reader.ReadUInt32() != 2 * SampleRate ||
                    reader.ReadUInt16() != 2 || reader.ReadUInt16() != 16)
                    throw new InvalidDataException("Convert to 48 kHz, 16-bit mono PCM.");
                format = true;
            }
            else if (tag == 0x61746164)
            {
                if (!format || daxiao < 9600 || daxiao > MaxPcmBytes || (daxiao & 1) != 0)
                    throw new InvalidDataException("Expected mono PCM lasting 0.10–3 seconds.");
                return reader.ReadBytes((int)daxiao);
            }
            file.Position = xia;
        }
        throw new InvalidDataException("No PCM payload found.");
    }
}
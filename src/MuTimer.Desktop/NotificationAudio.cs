using System;
using System.IO;
using System.Buffers.Binary;

namespace MuTimer;

public static class NotificationAudio
{
    public static void Validate(ReadOnlySpan<byte> bytes,string extension)=>Duration(bytes,extension);
    public static double Duration(ReadOnlySpan<byte> bytes, string extension)
    {
        if (extension == ".wav") { return NotificationWave.Duration(bytes); }
        if (extension != ".mp3" || bytes.Length is < 8 or > 10485760)
            throw new InvalidDataException("Choose a WAV or MP3 alert, up to 30 seconds and 10 MB.");
        int offset = 0, frames = 0; double seconds = 0;
        if (bytes.Length >= 10 && bytes[..3].SequenceEqual("ID3"u8))
        {
            if (bytes[3] is < 2 or > 4 || (bytes[6] | bytes[7] | bytes[8] | bytes[9]) >= 128)
                throw new InvalidDataException("Invalid MP3 metadata.");
            int size = bytes[6] << 21 | bytes[7] << 14 | bytes[8] << 7 | bytes[9];
            offset = checked(10 + size + (bytes[3] == 4 && (bytes[5] & 16) != 0 ? 10 : 0));
            if (offset > bytes.Length) throw new InvalidDataException("Incomplete MP3 metadata.");
        }
        int[] rates = { 44100, 48000, 32000 };
        int[] mpeg1 = { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320 };
        int[] mpeg2 = { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160 };
        while (offset < bytes.Length)
        {
            var remaining = bytes[offset..];
            if (remaining.Length == 128 && remaining[..3].SequenceEqual("TAG"u8)) break;
            if (remaining.Length <= 1024 && remaining.IndexOfAnyExcept((byte)0) < 0) break;
            if (remaining.Length < 4) throw new InvalidDataException("Incomplete MP3 frame.");
            uint header = BinaryPrimitives.ReadUInt32BigEndian(remaining);
            int version = (int)(header >> 19 & 3), layer = (int)(header >> 17 & 3), rateIndex = (int)(header >> 10 & 3), bitrateIndex = (int)(header >> 12 & 15);
            if ((header & 0xffe00000) != 0xffe00000 || version == 1 || layer != 1 || rateIndex == 3 || bitrateIndex is 0 or 15)
                throw new InvalidDataException("Use a standard MPEG Layer III MP3 alert.");
            int rate = rates[rateIndex] / (version == 3 ? 1 : version == 2 ? 2 : 4);
            int bitrate = (version == 3 ? mpeg1 : mpeg2)[bitrateIndex];
            int size = (version == 3 ? 144000 : 72000) * bitrate / rate + (int)(header >> 9 & 1);
            if (size < 4 || size > remaining.Length) throw new InvalidDataException("Incomplete MP3 audio frame.");
            seconds += (version == 3 ? 1152.0 : 576.0) / rate;
            if (seconds > 30) throw new InvalidDataException("Choose an alert no longer than 30 seconds.");
            offset += size; frames++;
        }
        if (frames < 2) throw new InvalidDataException("The MP3 contains too little audio.");
        return seconds;
    }
}

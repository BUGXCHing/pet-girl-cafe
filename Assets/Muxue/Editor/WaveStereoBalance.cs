using System;
using System.IO;
using System.Text;

namespace PetGirlClub.Editor
{
    public static class WaveStereoBalance
    {
        public static void Bake(string input, string output, double pan)
        {
            if (double.IsNaN(pan) || pan < -1 || pan > 1)
                throw new ArgumentOutOfRangeException(nameof(pan), "Use a balance from -1 (left) to 1 (right).");
            if (Path.GetFullPath(input) == Path.GetFullPath(output))
                throw new ArgumentException("The dry WAV and output WAV need different paths.");

            byte[] dry = File.ReadAllBytes(input);
            ReadLayout(dry, out int channels, out int sampleRate, out int formatOffset, out int dataOffset, out int dataLength);
            if (channels == 2 && pan == 0)
            {
                File.WriteAllBytes(output, dry);
                return;
            }

            // Preserve each independent channel and keep the farther channel audible.
            double position = Math.Max(-.98, Math.Min(.98, pan));
            double leftGain = Math.Sqrt(1 - position);
            double rightGain = Math.Sqrt(1 + position);
            int frames = dataLength / (channels * 2);
            int stride = channels * 2;
            int rightOffset = channels == 2 ? 2 : 0;
            double peak = 0;
            for (int i = 0; i < frames; i++)
            {
                int offset = dataOffset + i * stride;
                double left = Sample(dry, offset) * leftGain;
                double right = Sample(dry, offset + rightOffset) * rightGain;
                peak = Math.Max(peak, Math.Max(Math.Abs(left), Math.Abs(right)));
            }

            // Reserve PCM headroom with a single correction shared by both channels.
            double headroom = peak > short.MaxValue ? short.MaxValue / peak : 1;
            leftGain *= headroom;
            rightGain *= headroom;

            if (channels == 2)
            {
                for (int i = 0; i < frames; i++)
                {
                    int index = dataOffset + i * stride;
                    WriteSample(dry, index, ScaledSample(dry, index, leftGain));
                    WriteSample(dry, index + 2, ScaledSample(dry, index + 2, rightGain));
                }
                File.WriteAllBytes(output, dry);
                return;
            }

            // Keep every ancillary chunk, including sample-based loop points in "smpl".
            WriteInteger(dry, 4, checked(Integer(dry, 4) + dataLength));
            WriteSample(dry, formatOffset + 2, 2);
            WriteInteger(dry, formatOffset + 8, checked(sampleRate * 4));
            WriteSample(dry, formatOffset + 12, 4);
            if (UnsignedShort(dry, formatOffset) == 0xfffe)
                WriteInteger(dry, formatOffset + 20, 3); // SPEAKER_FRONT_LEFT | SPEAKER_FRONT_RIGHT
            WriteInteger(dry, dataOffset - 4, checked(dataLength * 2));

            using (var writer = new BinaryWriter(File.Create(output)))
            {
                writer.Write(dry, 0, dataOffset);
                for (int i = 0; i < frames; i++)
                {
                    int index = dataOffset + i * stride;
                    writer.Write(ScaledSample(dry, index, leftGain));
                    writer.Write(ScaledSample(dry, index, rightGain));
                }

                int dataEnd = dataOffset + dataLength;
                writer.Write(dry, dataEnd, dry.Length - dataEnd);
            }
        }

        internal static void ReadLayout(byte[] wave, out int channels, out int sampleRate,
                                        out int formatOffset, out int dataOffset, out int dataLength)
        {
            if (!FindChunk(wave, "fmt ", out formatOffset, out int formatLength) || formatLength < 16)
                throw new InvalidDataException("The WAV format chunk is incomplete.");

            int format = UnsignedShort(wave, formatOffset);
            if (format == 0xfffe && formatLength >= 40) format = Integer(wave, formatOffset + 24);
            channels = UnsignedShort(wave, formatOffset + 2);
            sampleRate = Integer(wave, formatOffset + 4);
            if (format != 1 || (channels != 1 && channels != 2) || sampleRate <= 0 ||
                UnsignedShort(wave, formatOffset + 12) != channels * 2 ||
                UnsignedShort(wave, formatOffset + 14) != 16)
                throw new InvalidDataException("Use a mono or stereo signed 16-bit PCM WAV.");

            if (!FindChunk(wave, "data", out dataOffset, out dataLength) ||
                dataLength == 0 || dataLength % (channels * 2) != 0)
                throw new InvalidDataException("The WAV has no complete PCM frames.");
        }

        internal static bool FindChunk(byte[] wave, string tag, out int content, out int length)
        {
            if (wave.Length < 12 || FourCC(wave, 0) != "RIFF" || FourCC(wave, 8) != "WAVE")
                throw new InvalidDataException("The input must be a little-endian RIFF WAV.");

            for (int offset = 12; offset <= wave.Length - 8;)
            {
                length = Integer(wave, offset + 4);
                content = offset + 8;
                if (length < 0 || length > wave.Length - content)
                    throw new InvalidDataException("A WAV chunk is incomplete.");
                if (FourCC(wave, offset) == tag) return true;
                offset = content + length + (length & 1);
            }

            content = length = 0;
            return false;
        }

        static string FourCC(byte[] wave, int offset) => Encoding.ASCII.GetString(wave, offset, 4);
        static int UnsignedShort(byte[] wave, int offset) => wave[offset] | (wave[offset + 1] << 8);
        internal static int Integer(byte[] wave, int offset) => UnsignedShort(wave, offset) | (UnsignedShort(wave, offset + 2) << 16);
        internal static short Sample(byte[] wave, int offset) => unchecked((short)UnsignedShort(wave, offset));
        static short ScaledSample(byte[] wave, int offset, double gain) =>
            checked((short)Math.Round(Sample(wave, offset) * gain, MidpointRounding.AwayFromZero));

        static void WriteInteger(byte[] wave, int offset, int value)
        {
            WriteSample(wave, offset, unchecked((short)value));
            WriteSample(wave, offset + 2, unchecked((short)(value >> 16)));
        }

        internal static void WriteSample(byte[] wave, int offset, short sample)
        {
            wave[offset] = unchecked((byte)sample);
            wave[offset + 1] = unchecked((byte)(sample >> 8));
        }
    }
}

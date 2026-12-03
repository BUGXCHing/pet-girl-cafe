using System;
using System.IO;

namespace PetGirlClub.Editor
{
    internal static class RoomLoopWave
    {
        const int OutputRate = 24000;
        const int KernelRadius = 32;
        const int KernelPhases = 256;

        internal static void Export(string input, string output)
        {
            byte[] wave = File.ReadAllBytes(input);
            WaveStereoBalance.ReadLayout(wave, out int channels, out int rate, out _, out int data, out int dataBytes);
            int stride = channels * 2;
            int sourceFrames = dataBytes / stride;
            ReadLoop(wave, sourceFrames, out int start, out int length);
            int frames = Math.Max(1, checked((int)Math.Round(length * (double)OutputRate / rate)));
            byte[] samples = new byte[checked(frames * 4)];

            if (rate == OutputRate && channels == 2)
                Buffer.BlockCopy(wave, data + start * stride, samples, 0, samples.Length);
            else
                Resample(wave, data + start * stride, stride, length, rate, samples, frames);

            using (var writer = new BinaryWriter(File.Create(output)))
            {
                writer.Write(0x46464952); // RIFF
                writer.Write(checked(36 + samples.Length));
                writer.Write(0x45564157); // WAVE
                writer.Write(0x20746d66); // fmt
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)2);
                writer.Write(OutputRate);
                writer.Write(OutputRate * 4);
                writer.Write((short)4);
                writer.Write((short)16);
                writer.Write(0x61746164); // data
                writer.Write(samples.Length);
                writer.Write(samples);
            }
        }

        static void ReadLoop(byte[] wave, int sourceFrames, out int start, out int length)
        {
            if (!WaveStereoBalance.FindChunk(wave, "smpl", out int chunk, out int size))
                throw new InvalidDataException("The approved WAV needs an smpl loop.");
            if (size < 36) throw new InvalidDataException("The smpl block is incomplete.");
            int count = WaveStereoBalance.Integer(wave, chunk + 28);
            if (count < 1 || count > (size - 36) / 24)
                throw new InvalidDataException("The smpl block has no complete loop.");

            for (int i = 0; i < count; i++)
            {
                int loop = chunk + 36 + 24 * i;
                if (WaveStereoBalance.Integer(wave, loop + 4) != 0) continue;
                start = WaveStereoBalance.Integer(wave, loop + 8);
                int end = WaveStereoBalance.Integer(wave, loop + 12);
                if (start < 0 || end < start || end >= sourceFrames)
                    throw new InvalidDataException("The smpl loop points exceed the WAV sample range.");
                length = end - start + 1;
                return;
            }
            throw new InvalidDataException("The approved WAV needs a forward smpl loop.");
        }

        static void Resample(byte[] source, int start, int stride, int length, int rate, byte[] output, int frames)
        {
            var kernels = MakeKernels(rate);
            int right = stride - 2;
            for (int frame = 0; frame < frames; frame++)
            {
                // Map a complete output cycle to exactly one source cycle, including at the seam.
                double position = (double)frame * length / frames;
                int center = (int)position;
                int phase = (int)((position - center) * KernelPhases + .5);
                double[] kernel = kernels[phase];
                double leftSample = 0, rightSample = 0;
                for (int tap = 0; tap < kernel.Length; tap++)
                {
                    int index = center + tap + 1 - KernelRadius;
                    if (index < 0 || index >= length) index = (index % length + length) % length;
                    int offset = start + stride * index;
                    leftSample += kernel[tap] * WaveStereoBalance.Sample(source, offset);
                    rightSample += kernel[tap] * WaveStereoBalance.Sample(source, offset + right);
                }
                WaveStereoBalance.WriteSample(output, 4 * frame, ToSample(leftSample));
                WaveStereoBalance.WriteSample(output, 4 * frame + 2, ToSample(rightSample));
            }
        }

        static double[][] MakeKernels(int sourceRate)
        {
            double cutoff = .44 * Math.Min(1, (double)OutputRate / sourceRate);
            var phases = new double[KernelPhases + 1][];
            for (int phase = 0; phase <= KernelPhases; phase++)
            {
                var kernel = new double[2 * KernelRadius];
                double fraction = (double)phase / KernelPhases;
                double weight = 0;
                for (int tap = 0; tap < kernel.Length; tap++)
                {
                    double x = tap + 1 - KernelRadius - fraction;
                    double angle = Math.PI * x / KernelRadius;
                    double window = .42 + .5 * Math.Cos(angle) + .08 * Math.Cos(2 * angle);
                    double sinc = x == 0 ? 2 * cutoff : Math.Sin(2 * Math.PI * cutoff * x) / (Math.PI * x);
                    kernel[tap] = window * sinc;
                    weight += kernel[tap];
                }
                for (int tap = 0; tap < kernel.Length; tap++) kernel[tap] /= weight;
                phases[phase] = kernel;
            }
            return phases;
        }

        static short ToSample(double value) => (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(value)));
    }
}

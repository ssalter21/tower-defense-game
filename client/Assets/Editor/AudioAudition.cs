using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace View.Editor
{
    public readonly struct AudioStats
    {
        public readonly float Seconds;

        public readonly float PeakDb;

        public readonly float RmsDb;

        public readonly float LoudestDb;

        public readonly float CentroidHz;

        public readonly float DcOffset;

        public readonly int Clipped;

        public readonly float LowShare;

        public AudioStats(float seconds, float peakDb, float rmsDb, float loudestDb, float centroidHz, float dcOffset, int clipped, float lowShare)
        {
            Seconds = seconds;
            PeakDb = peakDb;
            RmsDb = rmsDb;
            LoudestDb = loudestDb;
            CentroidHz = centroidHz;
            DcOffset = dcOffset;
            Clipped = clipped;
            LowShare = lowShare;
        }
    }

    public static class AudioAudition
    {
        public const string Header = "index,name,seconds,peak_db,rms_db,loudest_50ms_db,centroid_hz,low_share_below_200hz,dc_offset,clipped";

        public static IEnumerable<KeyValuePair<string, float[]>> Everything(float musicSeconds)
        {
            for (int index = 1; index < SoundRecipes.Count; index++)
            {
                var sound = (Sound)index;

                for (int variant = 0; variant < SoundRecipes.VariantsOf(sound); variant++)
                {
                    string name = SoundRecipes.VariantsOf(sound) > 1 ? sound + "-" + (variant + 1) : sound.ToString();

                    yield return new KeyValuePair<string, float[]>(name, SoundRecipes.Render(sound, variant));
                }
            }

            foreach (MusicBed bed in Enum.GetValues(typeof(MusicBed)))
            {
                float[] loop = MusicScore.Render(bed);
                int length = Math.Min(Dsp.Samples(musicSeconds), loop.Length);
                var excerpt = new float[length];
                Array.Copy(loop, excerpt, length);

                yield return new KeyValuePair<string, float[]>("Music-" + bed, excerpt);
            }
        }

        public static string Run(string folder, float musicSeconds = 20f)
        {
            Directory.CreateDirectory(folder);
            var table = new StringBuilder();
            table.AppendLine(Header);
            var clips = new List<KeyValuePair<string, float[]>>();
            int index = 0;

            foreach (KeyValuePair<string, float[]> clip in Everything(musicSeconds))
            {
                index++;
                WriteWav(Path.Combine(folder, index.ToString("00", CultureInfo.InvariantCulture) + "-" + clip.Key + ".wav"), clip.Value);
                AudioStats stats = Analyse(clip.Value);
                table.AppendLine(string.Join(
                    ",",
                    index.ToString(CultureInfo.InvariantCulture),
                    clip.Key,
                    F(stats.Seconds, "0.000"),
                    F(stats.PeakDb, "0.0"),
                    F(stats.RmsDb, "0.0"),
                    F(stats.LoudestDb, "0.0"),
                    F(stats.CentroidHz, "0"),
                    F(stats.LowShare, "0.00"),
                    F(stats.DcOffset, "0.00000"),
                    stats.Clipped.ToString(CultureInfo.InvariantCulture)));
                clips.Add(clip);
            }

            File.WriteAllText(Path.Combine(folder, "analysis.csv"), table.ToString());
            File.WriteAllBytes(Path.Combine(folder, "spectrograms.png"), ContactSheet(clips));
            int music = Enum.GetValues(typeof(MusicBed)).Length;
            File.WriteAllBytes(
                Path.Combine(folder, "music.png"),
                ContactSheet(clips.GetRange(clips.Count - music, music), 1, 1200, 260, clips.Count - music + 1));

            return table.ToString();
        }

        private static string F(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

        public static void WriteWav(string path, float[] samples)
        {
            using (var stream = new FileStream(path, FileMode.Create))
            using (var writer = new BinaryWriter(stream))
            {
                int bytes = samples.Length * 2;
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + bytes);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(Dsp.Rate);
                writer.Write(Dsp.Rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(bytes);

                foreach (float sample in samples)
                {
                    writer.Write((short)Math.Round(Math.Max(-1f, Math.Min(1f, sample)) * 32767f));
                }
            }
        }

        public static AudioStats Analyse(float[] x)
        {
            double sum = 0;
            int clipped = 0;

            foreach (float sample in x)
            {
                sum += sample;

                if (Math.Abs(sample) >= 0.999f)
                {
                    clipped++;
                }
            }

            const int size = 2048;
            var power = new double[(size / 2) + 1];
            var re = new double[size];
            var im = new double[size];

            for (int start = 0; start + size <= Math.Max(x.Length, size); start += size / 2)
            {
                for (int i = 0; i < size; i++)
                {
                    double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * i / (size - 1)));
                    re[i] = (start + i < x.Length ? x[start + i] : 0f) * window;
                    im[i] = 0;
                }

                Fft(re, im);

                for (int bin = 0; bin < power.Length; bin++)
                {
                    power[bin] += (re[bin] * re[bin]) + (im[bin] * im[bin]);
                }
            }

            double weighted = 0;
            double total = 0;
            double low = 0;

            for (int bin = 1; bin < power.Length; bin++)
            {
                double hz = bin * (double)Dsp.Rate / size;
                weighted += hz * power[bin];
                total += power[bin];

                if (hz < 200)
                {
                    low += power[bin];
                }
            }

            float peak = Dsp.Peak(x);

            return new AudioStats(
                x.Length / (float)Dsp.Rate,
                peak <= 0f ? -120f : 20f * (float)Math.Log10(peak),
                Dsp.RmsDb(x),
                Dsp.LoudestWindowDb(x),
                total > 0 ? (float)(weighted / total) : 0f,
                x.Length > 0 ? (float)(sum / x.Length) : 0f,
                clipped,
                total > 0 ? (float)(low / total) : 0f);
        }

        public static void Fft(double[] re, double[] im)
        {
            int n = re.Length;

            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;

                for (; (j & bit) != 0; bit >>= 1)
                {
                    j ^= bit;
                }

                j ^= bit;

                if (i < j)
                {
                    (re[i], re[j]) = (re[j], re[i]);
                    (im[i], im[j]) = (im[j], im[i]);
                }
            }

            for (int length = 2; length <= n; length <<= 1)
            {
                double angle = -2.0 * Math.PI / length;
                double wr = Math.Cos(angle);
                double wi = Math.Sin(angle);

                for (int i = 0; i < n; i += length)
                {
                    double cr = 1;
                    double ci = 0;

                    for (int k = 0; k < length / 2; k++)
                    {
                        int a = i + k;
                        int b = a + (length / 2);
                        double tr = (re[b] * cr) - (im[b] * ci);
                        double ti = (re[b] * ci) + (im[b] * cr);
                        re[b] = re[a] - tr;
                        im[b] = im[a] - ti;
                        re[a] += tr;
                        im[a] += ti;
                        double next = (cr * wr) - (ci * wi);
                        ci = (cr * wi) + (ci * wr);
                        cr = next;
                    }
                }
            }
        }

        private const int LabelHeight = 14;

        public static byte[] ContactSheet(List<KeyValuePair<string, float[]>> clips, int columns = 8, int tileWidth = 240, int tileHeight = 120, int firstNumber = 1)
        {
            int rows = (clips.Count + columns - 1) / columns;
            int width = columns * (tileWidth + 4);
            int height = rows * (tileHeight + LabelHeight + 4);
            var pixels = new byte[width * height * 3];

            for (int index = 0; index < clips.Count; index++)
            {
                int left = (index % columns) * (tileWidth + 4);
                int top = (index / columns) * (tileHeight + LabelHeight + 4);
                DrawNumber(pixels, width, left + 2, top + 2, index + firstNumber);
                Spectrogram(pixels, width, left, top + LabelHeight, tileWidth, tileHeight, clips[index].Value);
            }

            return Png(width, height, pixels);
        }

        private static void Spectrogram(byte[] pixels, int width, int left, int top, int tileWidth, int tileHeight, float[] x)
        {
            const int size = 1024;
            var re = new double[size];
            var im = new double[size];
            double lowHz = 30;
            double highHz = 18000;

            for (int column = 0; column < tileWidth; column++)
            {
                int centre = (int)((column + 0.5) * x.Length / tileWidth);

                for (int i = 0; i < size; i++)
                {
                    int at = centre - (size / 2) + i;
                    double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * i / (size - 1)));
                    re[i] = at >= 0 && at < x.Length ? x[at] * window : 0;
                    im[i] = 0;
                }

                Fft(re, im);

                for (int row = 0; row < tileHeight; row++)
                {
                    double hz = lowHz * Math.Pow(highHz / lowHz, (tileHeight - 1 - row) / (double)(tileHeight - 1));
                    int bin = Math.Max(1, Math.Min((size / 2) - 1, (int)Math.Round(hz * size / Dsp.Rate)));
                    double magnitude = Math.Sqrt((re[bin] * re[bin]) + (im[bin] * im[bin])) / (size / 4.0);
                    double db = 20 * Math.Log10(magnitude + 1e-9);
                    double level = Math.Max(0, Math.Min(1, (db + 75) / 75));
                    Heat(level, out byte r, out byte g, out byte b);
                    int p = (((top + row) * width) + left + column) * 3;
                    pixels[p] = r;
                    pixels[p + 1] = g;
                    pixels[p + 2] = b;
                }
            }
        }

        private static void Heat(double level, out byte r, out byte g, out byte b)
        {
            double red = Math.Min(1, level * 1.8);
            double green = Math.Max(0, Math.Min(1, (level - 0.45) * 2));
            double blue = level < 0.35 ? level * 1.6 : Math.Max(0, 0.56 - ((level - 0.35) * 1.2)) + Math.Max(0, (level - 0.85) * 4);
            r = (byte)(red * 255);
            g = (byte)(green * 255);
            b = (byte)(Math.Min(1, blue) * 255);
        }

        private static readonly string[] Digits =
        {
            "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001",
            "111100111001111", "111100111101111", "111001001001001", "111101111101111", "111101111001111",
        };

        private static void DrawNumber(byte[] pixels, int width, int left, int top, int number)
        {
            string text = number.ToString(CultureInfo.InvariantCulture);

            for (int c = 0; c < text.Length; c++)
            {
                string glyph = Digits[text[c] - '0'];

                for (int gy = 0; gy < 5; gy++)
                {
                    for (int gx = 0; gx < 3; gx++)
                    {
                        if (glyph[(gy * 3) + gx] != '1')
                        {
                            continue;
                        }

                        for (int sy = 0; sy < 2; sy++)
                        {
                            for (int sx = 0; sx < 2; sx++)
                            {
                                int px = left + (c * 8) + (gx * 2) + sx;
                                int py = top + (gy * 2) + sy;
                                int p = ((py * width) + px) * 3;
                                pixels[p] = 255;
                                pixels[p + 1] = 255;
                                pixels[p + 2] = 255;
                            }
                        }
                    }
                }
            }
        }

        public static byte[] Png(int width, int height, byte[] rgb)
        {
            var raw = new byte[height * ((width * 3) + 1)];

            for (int y = 0; y < height; y++)
            {
                Array.Copy(rgb, y * width * 3, raw, (y * ((width * 3) + 1)) + 1, width * 3);
            }

            byte[] deflated;

            using (var memory = new MemoryStream())
            {
                using (var deflate = new DeflateStream(memory, CompressionLevel.Optimal, true))
                {
                    deflate.Write(raw, 0, raw.Length);
                }

                deflated = memory.ToArray();
            }

            uint a = 1;
            uint b = 0;

            foreach (byte value in raw)
            {
                a = (a + value) % 65521;
                b = (b + a) % 65521;
            }

            var zlib = new byte[deflated.Length + 6];
            zlib[0] = 0x78;
            zlib[1] = 0x9C;
            Array.Copy(deflated, 0, zlib, 2, deflated.Length);
            uint adler = (b << 16) | a;
            zlib[zlib.Length - 4] = (byte)(adler >> 24);
            zlib[zlib.Length - 3] = (byte)(adler >> 16);
            zlib[zlib.Length - 2] = (byte)(adler >> 8);
            zlib[zlib.Length - 1] = (byte)adler;

            using (var png = new MemoryStream())
            {
                png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
                var header = new byte[13];
                BigEndian(header, 0, (uint)width);
                BigEndian(header, 4, (uint)height);
                header[8] = 8;
                header[9] = 2;
                Chunk(png, "IHDR", header);
                Chunk(png, "IDAT", zlib);
                Chunk(png, "IEND", new byte[0]);

                return png.ToArray();
            }
        }

        private static void BigEndian(byte[] into, int at, uint value)
        {
            into[at] = (byte)(value >> 24);
            into[at + 1] = (byte)(value >> 16);
            into[at + 2] = (byte)(value >> 8);
            into[at + 3] = (byte)value;
        }

        private static void Chunk(Stream stream, string type, byte[] data)
        {
            var length = new byte[4];
            BigEndian(length, 0, (uint)data.Length);
            stream.Write(length, 0, 4);
            byte[] name = Encoding.ASCII.GetBytes(type);
            stream.Write(name, 0, 4);
            stream.Write(data, 0, data.Length);
            uint crc = Crc(name, 0xFFFFFFFFu);
            crc = Crc(data, crc) ^ 0xFFFFFFFFu;
            var tail = new byte[4];
            BigEndian(tail, 0, crc);
            stream.Write(tail, 0, 4);
        }

        private static uint Crc(byte[] data, uint crc)
        {
            foreach (byte value in data)
            {
                crc ^= value;

                for (int k = 0; k < 8; k++)
                {
                    crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
                }
            }

            return crc;
        }
    }
}

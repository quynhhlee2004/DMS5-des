using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace DMS5.Tho
{
    /// <summary>GIF89a encoder with refined, per-frame adaptive 256-color palettes.</summary>
    public static class ThoGifEncoder
    {
        public sealed class Result
        {
            public byte[] bytes;
            public int width, height;
            // The actual GIF palette colors, top-down RGB, for the gallery preview.
            public byte[][] previewRgb;
        }

        private readonly struct Rgb
        {
            public readonly byte r, g, b;
            public Rgb(byte r, byte g, byte b) { this.r = r; this.g = g; this.b = b; }
        }

        private readonly struct Bin
        {
            public readonly byte r, g, b;
            public readonly int count;
            public Bin(byte r, byte g, byte b, int count)
            { this.r = r; this.g = g; this.b = b; this.count = count; }
            public int Channel(int axis) => axis == 0 ? r : axis == 1 ? g : b;
        }

        private sealed class PngFrame
        {
            public int width, height;
            public byte[] rgb; // Top-down PNG scanline order, R-G-B.
        }

        private sealed class PaletteTree
        {
            private sealed class Node
            {
                public int index, axis;
                public Node left, right;
            }
            private readonly Rgb[] palette;
            private readonly Node root;

            public PaletteTree(Rgb[] colors)
            {
                palette = colors;
                root = Build(Enumerable.Range(0, colors.Length).ToArray(), 0);
            }

            private Node Build(int[] indices, int depth)
            {
                if (indices.Length == 0) return null;
                int axis = depth % 3;
                Array.Sort(indices, (a, b) => Channel(palette[a], axis).CompareTo(Channel(palette[b], axis)));
                int middle = indices.Length / 2;
                return new Node {
                    index = indices[middle], axis = axis,
                    left = Build(indices.Take(middle).ToArray(), depth + 1),
                    right = Build(indices.Skip(middle + 1).ToArray(), depth + 1)
                };
            }

            public int Nearest(float r, float g, float b)
            {
                int best = 0;
                float distance = float.MaxValue;
                Search(root, r, g, b, ref best, ref distance);
                return best;
            }

            private void Search(Node node, float r, float g, float b, ref int best, ref float distance)
            {
                if (node == null) return;
                Rgb color = palette[node.index];
                float trial = Distance(r, g, b, color);
                if (trial < distance) { best = node.index; distance = trial; }
                float delta = node.axis == 0 ? r - color.r : node.axis == 1 ? g - color.g : b - color.b;
                Search(delta < 0 ? node.left : node.right, r, g, b, ref best, ref distance);
                float axisWeight = node.axis == 0 ? 3f : node.axis == 1 ? 4f : 2f;
                if (delta * delta * axisWeight < distance)
                    Search(delta < 0 ? node.right : node.left, r, g, b, ref best, ref distance);
            }
        }

        private static readonly float[] SrgbToLinear = MakeSrgbToLinear();
        private static readonly byte[] LinearToSrgb = MakeLinearToSrgb();

        /// <summary>Reads the clean saved PNGs on a worker thread; no Unity API is used.</summary>
        public static Result EncodePngFiles(IReadOnlyList<string> paths, int maximumWidth = 960,
            int delayHundredths = 70, float dithering = 0.45f)
        {
            if (paths == null || paths.Count == 0) throw new ArgumentException("No souvenir PNG frames");
            if (delayHundredths < 1 || delayHundredths > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(delayHundredths));
            PngFrame first = DecodePng(File.ReadAllBytes(paths[0]));
            int width = Math.Min(Math.Max(1, maximumWidth), first.width);
            int height = Math.Max(1, (int)Math.Round(first.height * (double)width / first.width));
            if (width > ushort.MaxValue || height > ushort.MaxValue)
                throw new InvalidDataException("GIF dimensions exceed the format limit");
            var previews = new byte[paths.Count][];
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("GIF89a"));
                writer.Write((ushort)width); writer.Write((ushort)height);
                writer.Write((byte)0x70); // 8-bit color resolution, no global palette.
                writer.Write((byte)0); writer.Write((byte)0);
                writer.Write(new byte[] { 0x21, 0xFF, 0x0B });
                writer.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
                writer.Write(new byte[] { 3, 1, 0, 0, 0 }); // infinite loop
                for (int frameIndex = 0; frameIndex < paths.Count; frameIndex++)
                {
                    PngFrame frame = frameIndex == 0 ? first : DecodePng(File.ReadAllBytes(paths[frameIndex]));
                    byte[] rgb = Fit(frame, width, height);
                    Rgb[] palette = CreatePalette(rgb);
                    byte[] preview;
                    byte[] indexed = MapPixels(rgb, width, height, palette, dithering, out preview);
                    previews[frameIndex] = preview;
                    writer.Write(new byte[] { 0x21, 0xF9, 4, 0 });
                    writer.Write((ushort)delayHundredths);
                    writer.Write(new byte[] { 0, 0 });
                    writer.Write((byte)0x2C);
                    writer.Write((ushort)0); writer.Write((ushort)0);
                    writer.Write((ushort)width); writer.Write((ushort)height);
                    writer.Write((byte)0x87); // 256-entry local color table
                    for (int i = 0; i < 256; i++)
                    {
                        Rgb color = palette[Math.Min(i, palette.Length - 1)];
                        writer.Write(color.r); writer.Write(color.g); writer.Write(color.b);
                    }
                    writer.Write((byte)8);
                    WritePixels(writer, indexed);
                }
                writer.Write((byte)0x3B);
                return new Result { bytes = stream.ToArray(), width = width, height = height, previewRgb = previews };
            }
        }

        private static Rgb[] CreatePalette(byte[] rgb)
        {
            const int binCount = 32 * 32 * 32;
            var counts = new int[binCount];
            var sumsR = new long[binCount];
            var sumsG = new long[binCount];
            var sumsB = new long[binCount];
            for (int i = 0; i < rgb.Length; i += 3)
            {
                int bin = ((rgb[i] >> 3) << 10) | ((rgb[i + 1] >> 3) << 5) | (rgb[i + 2] >> 3);
                counts[bin]++;
                sumsR[bin] += rgb[i]; sumsG[bin] += rgb[i + 1]; sumsB[bin] += rgb[i + 2];
            }
            var bins = new List<Bin>();
            for (int i = 0; i < binCount; i++)
                if (counts[i] > 0)
                    bins.Add(new Bin((byte)(sumsR[i] / counts[i]), (byte)(sumsG[i] / counts[i]),
                        (byte)(sumsB[i] / counts[i]), counts[i]));
            var boxes = new List<List<Bin>> { bins };
            while (boxes.Count < 256)
            {
                int selected = -1, axis = 0;
                double best = -1;
                for (int i = 0; i < boxes.Count; i++)
                {
                    if (boxes[i].Count < 2) continue;
                    int minR = 255, minG = 255, minB = 255, maxR = 0, maxG = 0, maxB = 0, population = 0;
                    foreach (Bin bin in boxes[i])
                    {
                        minR = Math.Min(minR, bin.r); minG = Math.Min(minG, bin.g); minB = Math.Min(minB, bin.b);
                        maxR = Math.Max(maxR, bin.r); maxG = Math.Max(maxG, bin.g); maxB = Math.Max(maxB, bin.b);
                        population += bin.count;
                    }
                    double red = (maxR - minR) * 1.73, green = (maxG - minG) * 2,
                        blue = (maxB - minB) * 1.41;
                    double span = Math.Max(red, Math.Max(green, blue));
                    double priority = span * Math.Sqrt(population);
                    if (priority <= best) continue;
                    best = priority; selected = i;
                    axis = green >= red && green >= blue ? 1 : blue >= red ? 2 : 0;
                }
                if (selected < 0) break;
                var box = boxes[selected];
                box.Sort((a, b) => a.Channel(axis).CompareTo(b.Channel(axis)));
                int half = box.Sum(item => item.count) / 2, count = 0, split = 0;
                while (split < box.Count - 1 && count < half) count += box[split++].count;
                split = Math.Max(1, Math.Min(split, box.Count - 1));
                boxes[selected] = box.GetRange(0, split);
                boxes.Add(box.GetRange(split, box.Count - split));
            }
            var palette = new Rgb[boxes.Count];
            for (int i = 0; i < boxes.Count; i++) palette[i] = Mean(boxes[i]);
            // Lloyd refinement reduces median-cut errors in gradients and skin colors.
            for (int iteration = 0; iteration < 4; iteration++)
            {
                var weight = new long[palette.Length];
                var red = new long[palette.Length]; var green = new long[palette.Length];
                var blue = new long[palette.Length];
                foreach (Bin bin in bins)
                {
                    int nearest = NearestLinear(bin.r, bin.g, bin.b, palette);
                    weight[nearest] += bin.count;
                    red[nearest] += (long)bin.r * bin.count;
                    green[nearest] += (long)bin.g * bin.count;
                    blue[nearest] += (long)bin.b * bin.count;
                }
                for (int i = 0; i < palette.Length; i++)
                    if (weight[i] > 0)
                        palette[i] = new Rgb((byte)(red[i] / weight[i]),
                            (byte)(green[i] / weight[i]), (byte)(blue[i] / weight[i]));
            }
            return palette;
        }

        private static Rgb Mean(List<Bin> bins)
        {
            long n = 0, r = 0, g = 0, b = 0;
            foreach (Bin bin in bins)
            {
                n += bin.count;
                r += (long)bin.r * bin.count; g += (long)bin.g * bin.count; b += (long)bin.b * bin.count;
            }
            return new Rgb((byte)(r / n), (byte)(g / n), (byte)(b / n));
        }

        private static int NearestLinear(float r, float g, float b, Rgb[] palette)
        {
            int best = 0;
            float distance = float.MaxValue;
            for (int i = 0; i < palette.Length; i++)
            {
                float trial = Distance(r, g, b, palette[i]);
                if (trial < distance) { best = i; distance = trial; }
            }
            return best;
        }

        private static float Distance(float r, float g, float b, Rgb color)
        {
            float dr = r - color.r, dg = g - color.g, db = b - color.b;
            return 3f * dr * dr + 4f * dg * dg + 2f * db * db;
        }

        private static int Channel(Rgb color, int axis) => axis == 0 ? color.r : axis == 1 ? color.g : color.b;

        private static byte[] MapPixels(byte[] rgb, int width, int height, Rgb[] palette,
            float strength, out byte[] preview)
        {
            var indices = new byte[width * height];
            preview = new byte[rgb.Length];
            var tree = new PaletteTree(palette);
            float[] r0 = new float[width + 2], g0 = new float[width + 2], b0 = new float[width + 2];
            float[] r1 = new float[width + 2], g1 = new float[width + 2], b1 = new float[width + 2];
            strength = Math.Max(0f, Math.Min(1f, strength));
            for (int y = 0; y < height; y++)
            {
                bool reverse = (y & 1) != 0;
                for (int step = 0; step < width; step++)
                {
                    int x = reverse ? width - 1 - step : step;
                    int offset = (y * width + x) * 3;
                    float r = ClampByte(rgb[offset] + r0[x + 1]);
                    float g = ClampByte(rgb[offset + 1] + g0[x + 1]);
                    float b = ClampByte(rgb[offset + 2] + b0[x + 1]);
                    int nearest = tree.Nearest(r, g, b);
                    Rgb color = palette[nearest];
                    indices[y * width + x] = (byte)nearest;
                    preview[offset] = color.r; preview[offset + 1] = color.g; preview[offset + 2] = color.b;
                    float er = (r - color.r) * strength, eg = (g - color.g) * strength,
                        eb = (b - color.b) * strength;
                    int ahead = reverse ? x : x + 2;
                    int behindNext = reverse ? x + 2 : x;
                    r0[ahead] += er * 7f / 16f; g0[ahead] += eg * 7f / 16f; b0[ahead] += eb * 7f / 16f;
                    r1[behindNext] += er * 3f / 16f; g1[behindNext] += eg * 3f / 16f; b1[behindNext] += eb * 3f / 16f;
                    r1[x + 1] += er * 5f / 16f; g1[x + 1] += eg * 5f / 16f; b1[x + 1] += eb * 5f / 16f;
                    r1[ahead] += er / 16f; g1[ahead] += eg / 16f; b1[ahead] += eb / 16f;
                }
                (r0, r1) = (r1, r0); (g0, g1) = (g1, g0); (b0, b1) = (b1, b0);
                Array.Clear(r1, 0, r1.Length); Array.Clear(g1, 0, g1.Length); Array.Clear(b1, 0, b1.Length);
            }
            return indices;
        }

        private static float ClampByte(float value) => Math.Max(0f, Math.Min(255f, value));

        private static byte[] Fit(PngFrame frame, int width, int height)
        {
            if (frame.width == width && frame.height == height) return frame.rgb;
            var result = new byte[width * height * 3];
            double scale = Math.Min(width / (double)frame.width, height / (double)frame.height);
            int fitWidth = Math.Max(1, (int)Math.Round(frame.width * scale));
            int fitHeight = Math.Max(1, (int)Math.Round(frame.height * scale));
            int left = (width - fitWidth) / 2, top = (height - fitHeight) / 2;
            for (int y = 0; y < fitHeight; y++)
            {
                double fy = (y + 0.5) * frame.height / fitHeight - 0.5;
                int y0 = Math.Max(0, Math.Min(frame.height - 1, (int)Math.Floor(fy)));
                int y1 = Math.Min(frame.height - 1, y0 + 1);
                float wy = (float)Math.Max(0, Math.Min(1, fy - y0));
                for (int x = 0; x < fitWidth; x++)
                {
                    double fx = (x + 0.5) * frame.width / fitWidth - 0.5;
                    int x0 = Math.Max(0, Math.Min(frame.width - 1, (int)Math.Floor(fx)));
                    int x1 = Math.Min(frame.width - 1, x0 + 1);
                    float wx = (float)Math.Max(0, Math.Min(1, fx - x0));
                    int dst = ((y + top) * width + x + left) * 3;
                    int a = (y0 * frame.width + x0) * 3, b = (y0 * frame.width + x1) * 3;
                    int c = (y1 * frame.width + x0) * 3, d = (y1 * frame.width + x1) * 3;
                    for (int channel = 0; channel < 3; channel++)
                    {
                        float linear = (SrgbToLinear[frame.rgb[a + channel]] * (1f - wx) +
                            SrgbToLinear[frame.rgb[b + channel]] * wx) * (1f - wy) +
                            (SrgbToLinear[frame.rgb[c + channel]] * (1f - wx) +
                            SrgbToLinear[frame.rgb[d + channel]] * wx) * wy;
                        result[dst + channel] = LinearToSrgb[Math.Max(0, Math.Min(4095,
                            (int)Math.Round(linear * 4095)))];
                    }
                }
            }
            return result;
        }

        private static float[] MakeSrgbToLinear()
        {
            var table = new float[256];
            for (int i = 0; i < table.Length; i++)
            {
                double s = i / 255.0;
                table[i] = (float)(s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4));
            }
            return table;
        }

        private static byte[] MakeLinearToSrgb()
        {
            var table = new byte[4096];
            for (int i = 0; i < table.Length; i++)
            {
                double linear = i / 4095.0;
                double srgb = linear <= 0.0031308 ? linear * 12.92 :
                    1.055 * Math.Pow(linear, 1.0 / 2.4) - 0.055;
                table[i] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(srgb * 255)));
            }
            return table;
        }

        private static PngFrame DecodePng(byte[] png)
        {
            byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (png.Length < 33 || !signature.SequenceEqual(png.Take(8)))
                throw new InvalidDataException("Souvenir is not a PNG file");
            int width = 0, height = 0, channels = 0;
            using (var idat = new MemoryStream())
            {
                int offset = 8;
                while (offset + 12 <= png.Length)
                {
                    int length = ReadBigEndian(png, offset);
                    if (length < 0 || length > png.Length - offset - 12)
                        throw new InvalidDataException("Invalid PNG chunk length");
                    string type = Encoding.ASCII.GetString(png, offset + 4, 4);
                    int data = offset + 8;
                    if (type == "IHDR")
                    {
                        width = ReadBigEndian(png, data); height = ReadBigEndian(png, data + 4);
                        if (width <= 0 || height <= 0 || width > 8192 || height > 8192 ||
                            png[data + 8] != 8 || (png[data + 9] != 2 && png[data + 9] != 6) ||
                            png[data + 10] != 0 || png[data + 11] != 0 || png[data + 12] != 0)
                            throw new InvalidDataException("Unsupported souvenir PNG format");
                        channels = png[data + 9] == 6 ? 4 : 3;
                    }
                    else if (type == "IDAT") idat.Write(png, data, length);
                    else if (type == "IEND") break;
                    offset += length + 12;
                }
                if (channels == 0 || idat.Length < 6) throw new InvalidDataException("PNG image data is missing");
                byte[] zlib = idat.ToArray();
                if ((zlib[0] & 15) != 8 || ((zlib[0] << 8) | zlib[1]) % 31 != 0 ||
                    (zlib[1] & 32) != 0) throw new InvalidDataException("Invalid PNG compression stream");
                int stride = checked(width * channels);
                int expected = checked(height * (stride + 1));
                var scanlines = new byte[expected];
                using (var input = new MemoryStream(zlib, 2, zlib.Length - 6, false))
                using (var inflater = new DeflateStream(input, CompressionMode.Decompress))
                {
                    int read = 0, got;
                    while (read < expected && (got = inflater.Read(scanlines, read, expected - read)) > 0)
                        read += got;
                    if (read != expected) throw new InvalidDataException("Truncated PNG scanlines");
                }
                var reconstructed = new byte[stride * height];
                for (int y = 0; y < height; y++)
                {
                    int filter = scanlines[y * (stride + 1)];
                    if (filter > 4) throw new InvalidDataException("Unsupported PNG scanline filter");
                    for (int x = 0; x < stride; x++)
                    {
                        int left = x >= channels ? reconstructed[y * stride + x - channels] : 0;
                        int above = y > 0 ? reconstructed[(y - 1) * stride + x] : 0;
                        int upperLeft = y > 0 && x >= channels ?
                            reconstructed[(y - 1) * stride + x - channels] : 0;
                        int predictor = filter == 1 ? left : filter == 2 ? above :
                            filter == 3 ? (left + above) / 2 : filter == 4 ?
                            Paeth(left, above, upperLeft) : 0;
                        reconstructed[y * stride + x] = (byte)(scanlines[y * (stride + 1) + x + 1] + predictor);
                    }
                }
                var rgb = new byte[checked(width * height * 3)];
                for (int pixel = 0; pixel < width * height; pixel++)
                {
                    int source = pixel * channels, destination = pixel * 3;
                    if (channels == 4 && reconstructed[source + 3] != 255)
                    {
                        int alpha = reconstructed[source + 3];
                        for (int c = 0; c < 3; c++)
                            rgb[destination + c] = (byte)((reconstructed[source + c] * alpha +
                                255 * (255 - alpha)) / 255);
                    }
                    else
                    {
                        rgb[destination] = reconstructed[source];
                        rgb[destination + 1] = reconstructed[source + 1];
                        rgb[destination + 2] = reconstructed[source + 2];
                    }
                }
                return new PngFrame { width = width, height = height, rgb = rgb };
            }
        }

        private static int ReadBigEndian(byte[] data, int offset) =>
            (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];

        private static int Paeth(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        private static void WritePixels(BinaryWriter writer, byte[] pixels)
        {
            using (var bits = new MemoryStream())
            {
                int buffer = 0, count = 0, sinceClear = 0;
                void Code(int value)
                {
                    buffer |= value << count; count += 9;
                    while (count >= 8)
                    {
                        bits.WriteByte((byte)(buffer & 255));
                        buffer >>= 8; count -= 8;
                    }
                }
                Code(256);
                foreach (byte pixel in pixels)
                {
                    if (sinceClear == 200) { Code(256); sinceClear = 0; }
                    Code(pixel); sinceClear++;
                }
                Code(257);
                if (count > 0) bits.WriteByte((byte)(buffer & 255));
                byte[] data = bits.ToArray();
                for (int offset = 0; offset < data.Length; offset += 255)
                {
                    int length = Math.Min(255, data.Length - offset);
                    writer.Write((byte)length);
                    writer.Write(data, offset, length);
                }
                writer.Write((byte)0);
            }
        }
    }
}

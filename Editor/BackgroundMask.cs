using System;
using UnityEngine;

namespace GrokImagine
{
    public static class BackgroundMask
    {
        public static readonly float[] ImageNetMean = { 0.485f, 0.456f, 0.406f };
        public static readonly float[] ImageNetStd = { 0.229f, 0.224f, 0.225f };

        public static Color32[] FlipVertical(Color32[] pixels, int width, int height)
        {
            if (pixels == null)
            {
                throw new ArgumentNullException(nameof(pixels));
            }

            if (width <= 0 || height <= 0 || pixels.Length != width * height)
            {
                throw new ArgumentException("Pixel buffer does not match the image size.");
            }

            var flipped = new Color32[pixels.Length];
            for (var y = 0; y < height; y++)
            {
                Array.Copy(pixels, y * width, flipped, (height - 1 - y) * width, width);
            }

            return flipped;
        }

        // Top-down pixels, NCHW, ImageNet normalized. Row 0 is the top of the image.
        public static float[] BuildNormalizedInput(Color32[] topDown, int width, int height, int size)
        {
            if (topDown == null)
            {
                throw new ArgumentNullException(nameof(topDown));
            }

            if (width <= 0 || height <= 0 || size <= 0 || topDown.Length != width * height)
            {
                throw new ArgumentException("Cannot build a model input from this image.");
            }

            var plane = size * size;
            var data = new float[3 * plane];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    SampleBilinear(width, height, size, size, x, y, out var x0, out var x1, out var y0, out var y1, out var tx, out var ty);
                    var c00 = topDown[y0 * width + x0];
                    var c10 = topDown[y0 * width + x1];
                    var c01 = topDown[y1 * width + x0];
                    var c11 = topDown[y1 * width + x1];
                    var index = y * size + x;
                    data[index] = Normalize(Lerp(Lerp(c00.r, c10.r, tx), Lerp(c01.r, c11.r, tx), ty) / 255f, 0);
                    data[plane + index] = Normalize(Lerp(Lerp(c00.g, c10.g, tx), Lerp(c01.g, c11.g, tx), ty) / 255f, 1);
                    data[2 * plane + index] = Normalize(Lerp(Lerp(c00.b, c10.b, tx), Lerp(c01.b, c11.b, tx), ty) / 255f, 2);
                }
            }

            return data;
        }

        public static bool RequiresSigmoid(float[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            for (var i = 0; i < values.Length; i++)
            {
                var value = values[i];
                if (value < 0f || value > 1f)
                {
                    return true;
                }
            }

            return false;
        }

        public static float[] PrepareMask(float[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            var copy = (float[])values.Clone();
            if (!RequiresSigmoid(copy))
            {
                return copy;
            }

            for (var i = 0; i < copy.Length; i++)
            {
                copy[i] = Sigmoid(copy[i]);
            }

            return copy;
        }

        public static float[] ResizeBilinear(float[] source, int sourceWidth, int sourceHeight, int width, int height)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (sourceWidth <= 0 || sourceHeight <= 0 || width <= 0 || height <= 0 || source.Length < sourceWidth * sourceHeight)
            {
                throw new ArgumentException("Cannot resize this mask.");
            }

            if (sourceWidth == width && sourceHeight == height)
            {
                var same = new float[width * height];
                Array.Copy(source, same, same.Length);
                return same;
            }

            var resized = new float[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    SampleBilinear(sourceWidth, sourceHeight, width, height, x, y, out var x0, out var x1, out var y0, out var y1, out var tx, out var ty);
                    var v00 = source[y0 * sourceWidth + x0];
                    var v10 = source[y0 * sourceWidth + x1];
                    var v01 = source[y1 * sourceWidth + x0];
                    var v11 = source[y1 * sourceWidth + x1];
                    resized[y * width + x] = Lerp(Lerp(v00, v10, tx), Lerp(v01, v11, tx), ty);
                }
            }

            return resized;
        }

        // bottomUp is Unity pixel order. maskTopDown row 0 is the top of the image.
        public static Color32[] ApplyAlpha(Color32[] bottomUp, int width, int height, float[] maskTopDown, int maskWidth, int maskHeight)
        {
            if (bottomUp == null)
            {
                throw new ArgumentNullException(nameof(bottomUp));
            }

            if (width <= 0 || height <= 0 || bottomUp.Length != width * height)
            {
                throw new ArgumentException("Pixel buffer does not match the image size.");
            }

            var mask = ResizeBilinear(maskTopDown, maskWidth, maskHeight, width, height);
            var result = new Color32[bottomUp.Length];
            for (var y = 0; y < height; y++)
            {
                var pixelRow = y * width;
                var maskRow = (height - 1 - y) * width;
                for (var x = 0; x < width; x++)
                {
                    var pixel = bottomUp[pixelRow + x];
                    pixel.a = ToByte(mask[maskRow + x]);
                    result[pixelRow + x] = pixel;
                }
            }

            return result;
        }

        public static float Sigmoid(float value)
        {
            if (value >= 0f)
            {
                return 1f / (1f + Mathf.Exp(-value));
            }

            var exp = Mathf.Exp(value);
            return exp / (1f + exp);
        }

        static float Normalize(float value, int channel)
        {
            return (value - ImageNetMean[channel]) / ImageNetStd[channel];
        }

        static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        static void SampleBilinear(
            int sourceWidth,
            int sourceHeight,
            int destWidth,
            int destHeight,
            int x,
            int y,
            out int x0,
            out int x1,
            out int y0,
            out int y1,
            out float tx,
            out float ty)
        {
            var sx = (x + 0.5f) * sourceWidth / destWidth - 0.5f;
            var sy = (y + 0.5f) * sourceHeight / destHeight - 0.5f;
            if (sx < 0f)
            {
                sx = 0f;
            }
            else if (sx > sourceWidth - 1)
            {
                sx = sourceWidth - 1;
            }

            if (sy < 0f)
            {
                sy = 0f;
            }
            else if (sy > sourceHeight - 1)
            {
                sy = sourceHeight - 1;
            }

            x0 = (int)sx;
            y0 = (int)sy;
            x1 = x0 + 1 < sourceWidth ? x0 + 1 : x0;
            y1 = y0 + 1 < sourceHeight ? y0 + 1 : y0;
            tx = sx - x0;
            ty = sy - y0;
        }

        static byte ToByte(float value)
        {
            if (value <= 0f)
            {
                return 0;
            }

            if (value >= 1f)
            {
                return 255;
            }

            return (byte)(value * 255f + 0.5f);
        }
    }
}

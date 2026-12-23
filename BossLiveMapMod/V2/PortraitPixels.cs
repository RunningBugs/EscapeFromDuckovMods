using System;
using UnityEngine;

namespace BossLiveMapMod.V2
{
    internal static class PortraitPixels
    {
        // Color32 is straight alpha. Coverage comes from the camera's RGBA
        // target, not from the color of the sky, clothing or a corner pixel.
        internal static void ImproveContrast(Color32[] pixels, int width)
        {
            var histogram = new int[256];
            int foreground = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                if (c.a == 0)
                {
                    pixels[i] = default;
                    continue;
                }
                histogram[Math.Max(c.r, Math.Max(c.g, c.b))]++;
                foreground++;
            }
            if (foreground < 40) throw new InvalidOperationException("no preview geometry");
            if (foreground == pixels.Length) throw new InvalidOperationException("no transparent background");
            int high = 255, remaining = Math.Max(1, foreground / 32);
            while (high > 1 && (remaining -= histogram[high]) > 0) high--;
            float gain = Math.Max(1f, Math.Min(2.8f, 226f / high));
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                if (c.a == 0) continue;
                c = new Color32(Channel(c.r), Channel(c.g), Channel(c.b), c.a);
                pixels[i] = c;

                // The map downsamples these sprites. Extend edge RGB by one
                // texel so bilinear filtering doesn't add a dark fringe.
                // Transparent texels stay invisible and cannot spread further.
                c.a = 0;
                int x = i % width;
                if (x > 0 && pixels[i - 1].a == 0) pixels[i - 1] = c;
                if (x + 1 < width && pixels[i + 1].a == 0) pixels[i + 1] = c;
                if (i >= width && pixels[i - width].a == 0) pixels[i - width] = c;
                if (i + width < pixels.Length && pixels[i + width].a == 0) pixels[i + width] = c;
            }

            byte Channel(byte v) => (byte)Math.Max(0, Math.Min(255, (v - 12) * gain * 1.08f + 10));
        }
    }
}

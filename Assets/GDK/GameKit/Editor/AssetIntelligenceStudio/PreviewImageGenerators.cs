#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    static class PreviewPixels
    {
        public static Vector2Int Fit(float w, float h, int max)
        {
            float scale = Mathf.Min(1, max / Mathf.Max(w, h));
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(w * scale)), Mathf.Max(1, Mathf.RoundToInt(h * scale)));
        }
        public static void Render(PreviewContext ctx, int width, int height, string label, Action draw)
        {
            var old = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D pixels = null;
            bool oldSrgb = GL.sRGBWrite;
            try
            {
                RenderTexture.active = target;
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                GL.Clear(true, true, Color.clear);
                draw();
                RenderTexture.active = target;
                pixels = new Texture2D(width, height, TextureFormat.RGBA32, false);
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                ctx.Save(pixels, label, true);
            }
            finally
            {
                GL.sRGBWrite = oldSrgb;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(target);
                if (pixels != null) Object.DestroyImmediate(pixels);
            }
        }
        public static Material CopyMaterial(Texture texture)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/GDK/GameKit/Editor/AssetIntelligenceStudio/PreviewCopy.shader");
            if (shader == null || !shader.isSupported) throw new PreviewUnsupportedException("Preview copy shader unavailable.");
            return new Material(shader) { hideFlags = HideFlags.HideAndDontSave, mainTexture = texture };
        }
    }

    public sealed class SpriteImageGenerator : IAssetPreviewGenerator
    {
        public string Id => "sprite-uv-alpha";
        public bool CanGenerate(Object asset) => asset is Sprite;
        public void Generate(PreviewContext ctx)
        {
            var sprite = (Sprite)ctx.asset;
            if (sprite.texture == null || sprite.rect.width <= 0 || sprite.rect.height <= 0)
                throw new PreviewUnsupportedException("Sprite pixels not available.");
            var dim = PreviewPixels.Fit(sprite.rect.width, sprite.rect.height, ctx.settings.imageSize);
            var vertices = sprite.vertices; var uv = sprite.uv; var triangles = sprite.triangles;
            if (vertices.Length == 0 || triangles.Length == 0 || vertices.Length != uv.Length)
                throw new PreviewUnsupportedException("Sprite mesh unavailable.");
            var mat = PreviewPixels.CopyMaterial(sprite.texture);
            try
            {
                if (sprite.associatedAlphaSplitTexture != null) {
                    mat.SetTexture("_AlphaTex", sprite.associatedAlphaSplitTexture);
                    mat.SetFloat("_UseAlphaTex", 1);
                }
                PreviewPixels.Render(ctx, dim.x, dim.y, "Sprite · source mesh UV", () => {
                    // UV geometry supports packed, rotated and tight sprites without reading the whole atlas on CPU.
                    GL.PushMatrix();
                    try {
                        GL.LoadOrtho();
                        if (!mat.SetPass(0)) throw new InvalidOperationException("Sprite copy pass unavailable.");
                        GL.Begin(GL.TRIANGLES);
                        try {
                            foreach (ushort index in triangles) {
                                Vector2 p = vertices[index] * sprite.pixelsPerUnit + sprite.pivot;
                                GL.TexCoord2(uv[index].x, uv[index].y);
                                GL.Vertex3(p.x / sprite.rect.width, p.y / sprite.rect.height, 0);
                            }
                        } finally { GL.End(); }
                    } finally { GL.PopMatrix(); }
                });
                ctx.receipt.evidence = "Source sprite mesh UV and texture pixels; alpha preserved.";
                ctx.receipt.message = "Exact sprite sub-asset; pixels outside tight mesh are transparent. No original file or importer changed.";
            } finally { Object.DestroyImmediate(mat); }
        }
    }

    public sealed class TextureImageGenerator : IAssetPreviewGenerator
    {
        public string Id => "texture-2d-alpha";
        public bool CanGenerate(Object asset) => asset is Texture2D;
        public void Generate(PreviewContext ctx)
        {
            var texture = (Texture2D)ctx.asset;
            var dim = PreviewPixels.Fit(texture.width, texture.height, ctx.settings.imageSize);
            var mat = PreviewPixels.CopyMaterial(texture);
            try {
                PreviewPixels.Render(ctx, dim.x, dim.y, "Texture · imported pixels", () =>
                    Graphics.Blit(texture, RenderTexture.active, mat, 0));
                ctx.receipt.evidence = "Imported Texture2D pixel preview, not source-file bytes.";
                ctx.receipt.message = "For sprite sheets this is the full texture. Select the individual Sprite records for individual crops.";
            } finally { Object.DestroyImmediate(mat); }
        }
    }

    public sealed class AudioImageGenerator : IAssetPreviewGenerator, IIncrementalPreviewGenerator
    {
        public string Id => "audio-sampled-waveform-stft";
        public bool CanGenerate(Object asset) => asset is AudioClip;
        public void Generate(PreviewContext ctx)
        {
            foreach (var _ in Steps(ctx)) { }
        }
        public IEnumerable<object> Steps(PreviewContext ctx)
        {
            var clip = (AudioClip)ctx.asset;
            if (clip.samples < 1 || clip.channels < 1 || clip.channels > 16 || clip.frequency < 1)
                throw new PreviewUnsupportedException("Invalid audio metadata.");
            const int fftSize = 512;
            int width = Mathf.Min(512, ctx.settings.imageSize), height = 256;
            int actual = Mathf.Min(clip.samples, fftSize);
            int channels = clip.channels;
            // PCM reads are Unity APIs and stay on the main thread. The expensive FFT and
            // spectrogram rasterization below are pure data work and run on the thread pool
            // while other active previews continue rendering.
            var windows = new float[width][];
            for (int x = 0; x < width; x++)
            {
                if (x % 16 == 0) ctx.Check("Sampling audio windows", (float)x / width * .35f);
                int start = (int)Math.Round((clip.samples - actual) * (double)x / Math.Max(1, width - 1));
                var buffer = new float[actual * channels];
                if (!clip.GetData(buffer, start)) throw new PreviewUnsupportedException("PCM inaccessible (e.g. compressed/streaming clip). No importer settings changed.");
                windows[x] = buffer;
                if (x % 16 == 15) yield return null;
            }
            var task = Task.Run(() => Compute(windows, width, height, channels, actual, fftSize));
            task.ContinueWith(t => { var ignored = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            while (!task.IsCompleted)
            {
                ctx.Check("Audio analysis", .35f);
                yield return null;
            }
            var plots = task.GetAwaiter().GetResult();
            Save(ctx, plots.wave, width, height, "Waveform · sampled PCM window peaks");
            ctx.Check("Audio waveform", .75f);
            yield return null;
            Save(ctx, plots.spectrogram, width, height, "Spectrogram · mono STFT, 0–" + clip.frequency / 2 + " Hz, -80–0 dBFS approx.");
            ctx.receipt.evidence = "Sampled PCM windows across duration; Hann FFT 512, channel-average spectrum.";
            ctx.receipt.message = "Approximate sampled waveform/spectrogram, not audio semantics. Short transients between windows can be missed; no playback, importer changes or AI.";
        }
        static AudioPlots Compute(float[][] windows, int width, int height, int channels, int actual, int fftSize)
        {
            var wave = new Color32[width * height]; var spec = new Color32[width * height];
            var bg = new Color32(18, 24, 34, 255);
            for (int i = 0; i < wave.Length; i++) wave[i] = bg;
            var re = new double[fftSize]; var im = new double[fftSize];
            for (int x = 0; x < width; x++)
            {
                var buffer = windows[x];
                float min = 0, max = 0;
                Array.Clear(re, 0, re.Length); Array.Clear(im, 0, im.Length);
                for (int i = 0; i < actual; i++)
                {
                    double mono = 0;
                    for (int ch = 0; ch < channels; ch++)
                    {
                        float value = buffer[i * channels + ch];
                        if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidOperationException("Invalid PCM sample.");
                        if (value < min) min = value; if (value > max) max = value;
                        mono += value / channels;
                    }
                    re[i] = mono * (.5 - .5 * Math.Cos(2 * Math.PI * i / (fftSize - 1)));
                }
                int lo = Clamp((int)Math.Round((min + 1) * (height - 1) * .5), 0, height - 1);
                int hi = Clamp((int)Math.Round((max + 1) * (height - 1) * .5), 0, height - 1);
                wave[(height / 2) * width + x] = new Color32(70, 90, 100, 255);
                for (int y = lo; y <= hi; y++) wave[y * width + x] = new Color32(89, 215, 178, 255);
                Spectrum(re, im);
                for (int y = 0; y < height; y++)
                {
                    int bin = y;
                    double amp = 2 * Math.Sqrt(re[bin] * re[bin] + im[bin] * im[bin]) / fftSize;
                    double db = 20 * Math.Log10(Math.Max(1e-8, amp));
                    double v = Clamp01((db + 80) / 80);
                    spec[y * width + x] = new Color32(
                        (byte)Math.Round((.04 + (1 - .04) * v) * 255),
                        (byte)Math.Round((.05 + (.78 - .05) * v) * 255),
                        (byte)Math.Round((.12 + (.2 - .12) * v) * 255), 255);
                }
            }
            return new AudioPlots { wave = wave, spectrogram = spec };
        }
        static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
        static double Clamp01(double value) => value < 0 ? 0 : value > 1 ? 1 : value;
        sealed class AudioPlots
        {
            public Color32[] wave, spectrogram;
        }
        static void Save(PreviewContext ctx, Color32[] data, int w, int h, string label)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try { tex.SetPixels32(data); tex.Apply(); ctx.Save(tex, label); }
            finally { Object.DestroyImmediate(tex); }
        }
        // In-place radix-2 FFT, power-of-two inputs.
        internal static void Spectrum(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++) {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { double a = re[i], b = im[i]; re[i] = re[j]; im[i] = im[j]; re[j] = a; im[j] = b; }
            }
            for (int len = 2; len <= n; len <<= 1)
                for (int i = 0; i < n; i += len)
                    for (int j = 0; j < len / 2; j++) {
                        double angle = -2 * Math.PI * j / len, c = Math.Cos(angle), s = Math.Sin(angle);
                        int a = i + j, b = a + len / 2;
                        double r = re[b] * c - im[b] * s, m = re[b] * s + im[b] * c;
                        re[b] = re[a] - r; im[b] = im[a] - m; re[a] += r; im[a] += m;
                    }
        }
    }
}
#endif

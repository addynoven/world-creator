using System.IO;
using UnityEngine;

namespace WorldCreator.Studio
{
    /// <summary>Renders one camera into a picture, with or without a window on screen.</summary>
    internal sealed class Snapshot
    {
        public readonly int Width, Height;
        private readonly RenderTexture target;
        private readonly Texture2D image;

        public Snapshot(int width, int height)
        {
            Width = width;
            Height = height;
            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            image = new Texture2D(width, height, TextureFormat.RGB24, false);
        }

        /// <summary>The pixels, bottom row first. Valid until the next call.</summary>
        public Texture2D Take(Camera camera)
        {
            camera.targetTexture = target;
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            return image;
        }

        public void Save(Camera camera, string path)
        {
            File.WriteAllBytes(path, Take(camera).EncodeToPNG());
            camera.targetTexture = null;
        }
    }
}

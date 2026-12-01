#if UNITY_EDITOR
using System.IO;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Renders the board from a seated player's eye (42 cm above the table, ~30 cm behind the near edge)
    /// at about 20 pixels per degree, below Quest 3 density, so readable text here is readable in the headset.
    /// </summary>
    public static class EyeCapture
    {
        private const int Width = 1600;
        private const int Height = 1200;
        private const float VerticalFov = 60f;

        public static void Capture(Transform board, string path, Vector3? localEye = null, Vector3? localTarget = null)
        {
            var go = new GameObject("EyeCamera");
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
            camera.nearClipPlane = 0.02f;
            camera.fieldOfView = VerticalFov;
            go.transform.position = board.TransformPoint(localEye ?? new Vector3(0f, 0.42f, 0.62f));
            go.transform.LookAt(board.TransformPoint(localTarget ?? new Vector3(0f, 0f, -0.02f)), board.up);

            // No MSAA: URP tile-only mode rejects the resolve blit into a temporary target.
            var rt = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            texture.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllBytes(path, texture.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(texture);
            Object.Destroy(go);
        }
    }
}
#endif

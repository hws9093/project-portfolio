using System.IO;
using UnityEditor;
using UnityEngine;

namespace Claw.EditorTools
{
    /// <summary>
    /// HUD용 둥근 사각형(9-slice)과 원 스프라이트를 코드로 만들어 에셋으로 저장한다(외부 에셋 없음).
    /// </summary>
    public static class ClawUiSprites
    {
        const string Dir = "Assets/_Claw/UI";
        public const string RoundPath = Dir + "/ui_round.png";
        public const string CirclePath = Dir + "/ui_circle.png";
        const int RoundSize = 64, RoundRadius = 26;
        const int CircleSize = 256;

        public static Sprite Round => Ensure(RoundPath, () => RoundRect(RoundSize, RoundRadius), new Vector4(RoundRadius, RoundRadius, RoundRadius, RoundRadius));
        public static Sprite Circle => Ensure(CirclePath, () => RoundRect(CircleSize, CircleSize / 2), Vector4.zero);

        static Sprite Ensure(string path, System.Func<Texture2D> make, Vector4 border)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;
            Directory.CreateDirectory(Dir);
            var tex = make();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>흰색 둥근 사각형(가장자리 1px 안티에일리어싱). radius = size/2면 원.</summary>
        static Texture2D RoundRect(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float cx = Mathf.Clamp(fx, radius, size - radius);
                float cy = Mathf.Clamp(fy, radius, size - radius);
                float dist = Mathf.Sqrt((fx - cx) * (fx - cx) + (fy - cy) * (fy - cy));
                float a = Mathf.Clamp01(radius - dist + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}

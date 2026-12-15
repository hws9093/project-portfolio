using Claw.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Claw.Tests
{
    public class ClawVisualAssetsTests
    {
        [Test]
        public void PackToyMaterialUsesUrpEvenWhenActivePipelineTagIsUnavailable()
        {
            const string path = "Assets/ithappy/Claw_Machine_Free/Materials/Color_Toys.mat";
            var original = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (original == null) Assert.Ignore("Claw Machine Free toy material has not been imported.");

            var material = new Material(original);
            try
            {
                material.SetOverrideTag("RenderPipeline", "Unavailable");
                Assert.That(material.GetTag("RenderPipeline", false), Is.Not.EqualTo("UniversalPipeline"));
                Assert.That(new ClawVisualAssets().ResolveMaterial(material, null), Is.SameAs(material));
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }
    }
}

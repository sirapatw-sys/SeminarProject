using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// PR #9 playtest: portraits looked broken in UI windows. Large portraits
    /// are drawn several times smaller than their source, which aliases
    /// without mipmaps; emotion faces must keep a clear background.
    /// </summary>
    public class PortraitImportTests
    {
        [Test]
        public void LargePortraitsAndFacesHaveMipmapsAndAlpha()
        {
            int checkedCount = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Portraits" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (importer == null || texture == null || Mathf.Max(texture.width, texture.height) < 512) continue;
                checkedCount++;
                Assert.That(importer.mipmapEnabled, Is.True, path + " needs mipmaps to stay clean when shrunk");
                Assert.That(importer.alphaIsTransparency, Is.True, path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
            }
            Assert.That(checkedCount, Is.GreaterThanOrEqualTo(37), "5 portraits and 32 faces");
        }
    }
}

using NUnit.Framework;
using Sim;
using Tests.Fixtures;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UIElements;
using View;

namespace Tests.EditMode
{
    public class PortraitTests
    {
        [Test]
        public void EveryLiveRowCarriesASquareTransparentPortraitInTheArtAsset()
        {
            var asset = AssetDatabase.LoadAssetAtPath<MatchArtAsset>(GeneratedTestAssets.ManifestPath);

            Assert.That(asset, Is.Not.Null,
                "No manifest at " + GeneratedTestAssets.ManifestPath + ". Run tools/build-test-assets.ps1.");

            foreach (UnitType type in StreamingContent.ReadUnitTypes().Types)
            {
                string row = "unit " + type.Id + " (" + type.Label + ")";
                Texture2D portrait = asset.Art.ArtFor(type.Id).Portrait;

                Assert.That(portrait, Is.Not.Null,
                    row + " has no portrait in the art asset. Run tools/bake-portraits.ps1, then "
                    + "tools/build-test-assets.ps1, and commit what they write.");

                Assert.That(AssetDatabase.GetAssetPath(portrait), Is.EqualTo(RosterThumbnails.AssetPath(type.Id)), row);
                Assert.That(portrait.width, Is.EqualTo(RosterThumbnails.Size), row);
                Assert.That(portrait.height, Is.EqualTo(RosterThumbnails.Size), row);
                Assert.That(GraphicsFormatUtility.HasAlphaChannel(portrait.graphicsFormat), Is.True, row);
                Assert.That(portrait.mipmapCount, Is.EqualTo(1), row);

                var importer = (TextureImporter)AssetImporter.GetAtPath(RosterThumbnails.AssetPath(type.Id));

                Assert.That(importer.DoesSourceTextureHaveAlpha(), Is.True, row);
                Assert.That(importer.alphaIsTransparency, Is.True, row);
                Assert.That(importer.sRGBTexture, Is.True, row);
                Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp), row);
            }
        }

        [Test]
        public void EveryLiveRowIsDrawnAsAPictureThatTakesNoClicks()
        {
            foreach (UnitType type in StreamingContent.ReadUnitTypes().Types)
            {
                VisualElement picture = RosterThumbnails.Of(type);

                Assert.That(picture, Is.Not.Null, "unit " + type.Id);
                Assert.That(picture.pickingMode, Is.EqualTo(PickingMode.Ignore), "unit " + type.Id);
                Assert.That(picture.style.backgroundImage.value.texture,
                    Is.SameAs(RosterThumbnails.Texture(type)), "unit " + type.Id);
            }
        }
    }
}

using System;
using UnityEditor;

namespace MiniHelldivers.Editor
{
    internal sealed class PlayerAssetImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Resources/Player/TokaiTeio/refined/";
        private void OnPreprocessModel()
        {
            if (assetPath.StartsWith("Assets/Animations/Player/TokaiTeio/Source/", StringComparison.Ordinal))
            {
                ModelImporter animation = (ModelImporter)assetImporter;
                animation.animationType = ModelImporterAnimationType.Generic;
                animation.optimizeGameObjects = false;
                animation.importAnimation = true;
                animation.animationCompression = ModelImporterAnimationCompression.Off;
                animation.resampleCurves = true;
                animation.materialImportMode = ModelImporterMaterialImportMode.None;
                return;
            }
            if (assetPath != Folder + "TokaiTeio_Refined.fbx") return;
            ModelImporter model = (ModelImporter)assetImporter;
            model.animationType = ModelImporterAnimationType.Generic;
            model.optimizeGameObjects = false;
            model.importAnimation = false;
            model.isReadable = true;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
            TextureImporter texture = (TextureImporter)assetImporter;
            texture.textureType = assetPath.EndsWith("_Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = false;
            texture.mipmapEnabled = true;
            texture.maxTextureSize = 2048;
        }
    }
}

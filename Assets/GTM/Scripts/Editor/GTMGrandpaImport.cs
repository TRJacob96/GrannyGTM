using UnityEditor;
using UnityEngine;

namespace GTM
{
    // Import settings for Grandpa's files: the model keeps its clips as legacy animations (they are played by
    // name from code), and the textures are shrunk and compressed so that the headset does not run out of memory.
    public class GTMGrandpaImport : AssetPostprocessor
    {
        const string Folder = "Assets/GTM/Resources/GTM/Grandpa/";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder))
            {
                return;
            }
            ModelImporter importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            importer.isReadable = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder))
            {
                return;
            }
            TextureImporter importer = (TextureImporter)assetImporter;
            bool body = assetPath.EndsWith("body.png");
            importer.maxTextureSize = body ? 1024 : 512;
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;

            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = importer.maxTextureSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);
        }
    }
}

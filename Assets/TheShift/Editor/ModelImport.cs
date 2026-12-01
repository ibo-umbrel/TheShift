using UnityEditor;

namespace TheShift.EditorTools
{
    /// <summary>Import settings for the Blender-made voxel models: vertex colours only, no materials or animation.</summary>
    public sealed class ModelImport : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.Contains("TheShift/Resources/Models"))
            {
                return;
            }
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.bakeAxisConversion = true;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.globalScale = 1f;
            importer.useFileScale = true;
        }
    }
}

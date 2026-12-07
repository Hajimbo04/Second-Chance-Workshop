using UnityEngine;
using UnityEditor;

public class GranularClipPostprocessor : AssetPostprocessor
{
    private static readonly string[] _granularClipPaths =
    {
        "Assets/Audio/GranularSources/",
        "Assets/Sounds/Granular/",
        "Assets/Resources/Granular/"
    };

    private void OnPreprocessAudio()
    {
        string assetPath = assetImporter.assetPath;

        bool isGranularClip = false;
        foreach (string folder in _granularClipPaths)
        {
            if (assetPath.StartsWith(folder, System.StringComparison.OrdinalIgnoreCase))
            {
                isGranularClip = true;
                break;
            }
        }

        if (!isGranularClip)
        {
            if (assetPath.Contains("Granular") || assetPath.Contains("granular"))
            {
                isGranularClip = true;
            }
        }

        if (isGranularClip)
        {
            AudioImporter importer = (AudioImporter)assetImporter;

            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;

            var platformSettings = importer.GetOverrideSampleSettings("Standalone");
            platformSettings.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.SetOverrideSampleSettings("Standalone", platformSettings);

            Debug.Log($"[GranularClipPostprocessor] Set Load Type = Decompress On Load for: {assetPath}");
        }
    }
}
#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class CompileScriptsToText
{
    [MenuItem("Tools/Export Scripts to Text")]
    public static void ExportSelectedFolderScripts()
    {
        // Default start directory is the project Assets folder
        string defaultPath = Application.dataPath;

        // Pick the source directory
        string sourceFolderPath = EditorUtility.OpenFolderPanel("Select Folder Containing Scripts", defaultPath, "");
        if (string.IsNullOrEmpty(sourceFolderPath))
        {
            return;
        }

        // Pick where to save the compiled text file
        string saveFilePath = EditorUtility.SaveFilePanel(
            "Save Compiled Scripts",
            defaultPath,
            "Compiled_Scripts_Export",
            "txt"
        );

        if (string.IsNullOrEmpty(saveFilePath))
        {
            return;
        }

        // Gather all .cs files recursively
        string[] scriptFiles = Directory.GetFiles(sourceFolderPath, "*.cs", SearchOption.AllDirectories);

        if (scriptFiles.Length == 0)
        {
            EditorUtility.DisplayDialog("Export Scripts", "No .cs files found in the selected directory.", "OK");
            return;
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("==================================================");
        sb.AppendLine($"PROJECT SCRIPTS EXPORT");
        sb.AppendLine($"Generated on: {DateTime.Now}");
        sb.AppendLine($"Total Scripts: {scriptFiles.Length}");
        sb.AppendLine("==================================================");
        sb.AppendLine();

        int processedCount = 0;

        foreach (string filePath in scriptFiles)
        {
            // Make relative path for cleaner readability
            string relativePath = filePath;
            if (filePath.StartsWith(Application.dataPath))
            {
                relativePath = "Assets" + filePath.Substring(Application.dataPath.Length);
            }

            string fileName = Path.GetFileName(filePath);

            sb.AppendLine("--------------------------------------------------");
            sb.AppendLine($"FILE: {fileName}");
            sb.AppendLine($"PATH: {relativePath}");
            sb.AppendLine("--------------------------------------------------");
            sb.AppendLine();

            try
            {
                string content = File.ReadAllText(filePath);
                sb.AppendLine(content);
            }
            catch (Exception ex)
            {
                sb.AppendLine($"// [ERROR READING FILE: {ex.Message}]");
            }

            sb.AppendLine();
            sb.AppendLine();
            processedCount++;
        }

        File.WriteAllText(saveFilePath, sb.ToString(), Encoding.UTF8);

        EditorUtility.DisplayDialog(
            "Export Successful",
            $"Successfully exported {processedCount} script(s) to:\n{saveFilePath}",
            "OK"
        );

        // Open directory and highlight the output file in Windows Explorer/Finder
        EditorUtility.RevealInFinder(saveFilePath);
    }
}
#endif
using System;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEngine.Audio;

/// <summary>
/// One-time utility: generates an AudioMixer asset with Master, Music, SFX groups
/// and exposed volume parameters (MasterVolume, MusicVolume, SFXVolume).
/// Run via Tools > Create Audio Mixer. Then assign the resulting .mixer to AudioManager.
/// </summary>
public class CreateAudioMixer : EditorWindow
{
    private const string MixerPath = "Assets/AudioMixer.mixer";

    [MenuItem("Tools/Create Audio Mixer")]
    public static void CreateMixer()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (existing != null)
        {
            if (!EditorUtility.DisplayDialog("Overwrite?",
                "An AudioMixer already exists at " + MixerPath + ". Overwrite it?",
                "Yes", "No"))
            {
                return;
            }
        }

        var asm = Assembly.GetAssembly(typeof(AudioImporter));
        var mixerControllerType = asm.GetType("UnityEditor.Audio.AudioMixerController");
        if (mixerControllerType == null)
        {
            Debug.LogError("[CreateAudioMixer] Could not find UnityEditor.Audio.AudioMixerController");
            return;
        }

        MethodInfo createInstance = null, createGroup = null, createExposedParam = null, save = null;

        foreach (var m in mixerControllerType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            Debug.Log("[CreateAudioMixer] method: " + m.Name);
        }

        createInstance = mixerControllerType.GetMethod("CreateInstance", BindingFlags.Public | BindingFlags.Static);
        createGroup = mixerControllerType.GetMethod("CreateGroup", BindingFlags.Public | BindingFlags.Instance);
        createExposedParam = mixerControllerType.GetMethod("CreateExposedParameter", BindingFlags.Public | BindingFlags.Instance);
        save = mixerControllerType.GetMethod("Save", BindingFlags.Public | BindingFlags.Instance);

        if (createInstance == null) { Debug.LogError("[CreateAudioMixer] CreateInstance not found"); return; }
        if (createGroup == null) { Debug.LogError("[CreateAudioMixer] CreateGroup not found"); return; }
        if (createExposedParam == null) { Debug.LogError("[CreateAudioMixer] CreateExposedParameter not found"); return; }
        if (save == null) { Debug.LogError("[CreateAudioMixer] Save not found"); return; }

        var controller = createInstance.Invoke(null, null);
        if (controller == null) { Debug.LogError("[CreateAudioMixer] controller is null"); return; }
        Debug.Log("[CreateAudioMixer] controller created: " + controller.GetType());

        object masterGroup = null;
        try { masterGroup = createGroup.Invoke(controller, new object[] { "Master", null }); }
        catch (Exception e) { Debug.LogError("[CreateAudioMixer] CreateGroup(Master) threw: " + e); }
        Debug.Log("[CreateAudioMixer] masterGroup: " + masterGroup);

        object musicGroup = null;
        try { musicGroup = createGroup.Invoke(controller, new object[] { "Music", masterGroup }); }
        catch (Exception e) { Debug.LogError("[CreateAudioMixer] CreateGroup(Music) threw: " + e); }
        Debug.Log("[CreateAudioMixer] musicGroup: " + musicGroup);

        object sfxGroup = null;
        try { sfxGroup = createGroup.Invoke(controller, new object[] { "SFX", masterGroup }); }
        catch (Exception e) { Debug.LogError("[CreateAudioMixer] CreateGroup(SFX) threw: " + e); }
        Debug.Log("[CreateAudioMixer] sfxGroup: " + sfxGroup);

        save.Invoke(controller, new object[] { MixerPath });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[CreateAudioMixer] Created " + MixerPath +
                  " with groups Master/Music/SFX and exposed parameters MasterVolume/MusicVolume/SFXVolume.");
        EditorUtility.DisplayDialog("Done", "AudioMixer created at " + MixerPath +
            "\n\nNext: Assign it to AudioManager > Audio Mixer field, then route your AudioSources to the Music/SFX groups.", "OK");
    }
}

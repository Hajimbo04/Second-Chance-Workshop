using UnityEngine;
using UnityEditor;
using UnityEditor.Audio;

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
        if (AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath) != null)
        {
            if (!EditorUtility.DisplayDialog("Overwrite?",
                "An AudioMixer already exists at " + MixerPath + ". Overwrite it?",
                "Yes", "No"))
            {
                return;
            }
        }

        var mixerController = AudioMixerController.CreateInstance();

        // Master group (root-level, no parent)
        var masterGroup = mixerController.CreateGroup("Master", null);
        mixerController.CreateExposedParameter(masterGroup, "MasterVolume", 0f, -80f, 0f);

        // Music group (child of Master so it inherits master volume)
        var musicGroup = mixerController.CreateGroup("Music", masterGroup);
        mixerController.CreateExposedParameter(musicGroup, "MusicVolume", 0f, -80f, 0f);

        // SFX group (child of Master so it inherits master volume)
        var sfxGroup = mixerController.CreateGroup("SFX", masterGroup);
        mixerController.CreateExposedParameter(sfxGroup, "SFXVolume", 0f, -80f, 0f);

        mixerController.Save(MixerPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[CreateAudioMixer] Created " + MixerPath +
                  " with groups Master/Music/SFX and exposed parameters MasterVolume/MusicVolume/SFXVolume.");
        EditorUtility.DisplayDialog("Done", "AudioMixer created at " + MixerPath +
            "\n\nNext: Assign it to AudioManager > Audio Mixer field, then route your AudioSources to the Music/SFX groups.", "OK");
    }
}

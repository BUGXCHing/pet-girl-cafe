using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PetGirlClub.Editor
{
    public static class RoomStereoBake
    {
        const string Prefabs = "Assets/Muxue/Prefabs";
        const string DryAudio = "Assets/Muxue/Editor/DryAudio";
        const string PlaybackAudio = "Assets/Muxue/Audio/";

        [MenuItem("Pet Girl Club/Bake Stereo Balance")]
        public static void BakeAll()
        {
            var tracks = new Dictionary<string, float>();
            var modules = new List<AmbientSound>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Prefabs }))
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                var module = prefab.GetComponent<AmbientSound>();
                if (!module) continue;

                var properties = new SerializedObject(module);
                float pan = properties.FindProperty("stereoPan").floatValue;
                AudioClip light = properties.FindProperty("approvedClip").objectReferenceValue as AudioClip;
                AudioClip strong = properties.FindProperty("approvedLoudClip").objectReferenceValue as AudioClip;
                if (!light && !strong) continue;
                // Binaural recordings carry their original stereo field in the MP3.
                if (module.InteractionId == "girl" && light && strong &&
                    AssetDatabase.GetAssetPath(light).EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) &&
                    AssetDatabase.GetAssetPath(strong).EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                    continue;
                Collect(light, pan, tracks);
                Collect(strong, pan, tracks);
                modules.Add(module);
            }

            string staging = Path.Combine("Library", "MuxueStereo-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                // Validate and process every input before replacing any approved playback asset.
                foreach (var track in tracks)
                {
                    string name = Path.GetFileName(track.Key);
                    WaveStereoBalance.Bake(Path.Combine(DryAudio, name), Path.Combine(staging, name), track.Value);
                }

                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (var track in tracks)
                    {
                        File.Copy(Path.Combine(staging, Path.GetFileName(track.Key)), track.Key, true);
                        AssetDatabase.ImportAsset(track.Key, ImportAssetOptions.ForceUpdate);
                    }

                    foreach (AmbientSound module in modules)
                    {
                        var properties = new SerializedObject(module);
                        properties.FindProperty("stereoPanBakedIntoClips").boolValue = true;
                        if (properties.ApplyModifiedPropertiesWithoutUndo())
                            AssetDatabase.SaveAssetIfDirty(module.gameObject);
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }
            }
            finally
            {
                Directory.Delete(staging, true);
            }

            Debug.Log($"Baked stereo balance for {tracks.Count} approved clips.");
        }

        static void Collect(AudioClip clip, float pan, Dictionary<string, float> tracks)
        {
            if (!clip) return;
            string path = AssetDatabase.GetAssetPath(clip);
            if (!path.StartsWith(PlaybackAudio, StringComparison.Ordinal) ||
                !path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Approved clip '{clip.name}' must be a WAV in {PlaybackAudio}.");
            if (!File.Exists(Path.Combine(DryAudio, Path.GetFileName(path))))
                throw new FileNotFoundException($"Add the original WAV to {DryAudio} for '{clip.name}'.");
            if (tracks.TryGetValue(path, out float existing) && !Mathf.Approximately(existing, pan))
                throw new InvalidOperationException($"'{clip.name}' is shared by modules with different stereo balances. Give each module its own WAV.");
            tracks[path] = pan;
        }
    }
}

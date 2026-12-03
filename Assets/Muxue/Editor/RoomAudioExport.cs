using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PetGirlClub.Editor
{
    public sealed class RoomAudioExport : IPostprocessBuildWithReport, IProcessSceneWithReport
    {
        const string PrefabFolder = "Assets/Muxue/Prefabs";
        const string PlaybackFolder = "Assets/Muxue/Audio/";

        public int callbackOrder => 0;

        // The Web player reads long recordings from its local media cache. Drop their
        // references in the build's scene copy so Unity does not bundle them a second time.
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.WebGL) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var sound in root.GetComponentsInChildren<AmbientSound>(true))
                {
                    if (sound.InteractionId != "girl") continue;
                    var settings = new SerializedObject(sound);
                    foreach (string key in new[] { "approvedClip", "approvedLoudClip" })
                    {
                        var property = settings.FindProperty(key);
                        if (property.objectReferenceValue && IsMp3(AssetDatabase.GetAssetPath(property.objectReferenceValue)))
                            property.objectReferenceValue = null;
                    }
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
        }

        static bool IsMp3(string path) => !string.IsNullOrEmpty(path) &&
            path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase);

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.WebGL) Export(report.summary.outputPath);
        }

        public static void ExportFromEnvironment()
        {
            string webRoot = Environment.GetEnvironmentVariable("MUXUE_WEB_OUTPUT");
            Export(string.IsNullOrEmpty(webRoot) ? Path.GetFullPath("Builds/Web") : webRoot);
        }

        public static void Export(string webRoot)
        {
            if (!Directory.Exists(webRoot))
                throw new DirectoryNotFoundException($"The Web build directory does not exist: {webRoot}");

            var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var modules = new SortedDictionary<string, Module>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                var sound = prefab.GetComponent<AmbientSound>();
                if (!sound) continue;

                var properties = new SerializedObject(sound);
                AudioClip quiet = properties.FindProperty("approvedClip").objectReferenceValue as AudioClip;
                AudioClip loud = properties.FindProperty("approvedLoudClip").objectReferenceValue as AudioClip;
                if (!quiet && !loud) continue;
                if (string.IsNullOrEmpty(sound.InteractionId))
                    throw new InvalidDataException($"An approved audio prefab has no interactionId: {prefabPath}");

                modules.Add(sound.InteractionId, new Module
                {
                    quiet = AddTrack(quiet, sound.quiet, files),
                    loud = AddTrack(loud ? loud : quiet, sound.loud, files)
                });
            }

            string staging = Path.Combine(webRoot, ".room-audio-" + Guid.NewGuid().ToString("N"));
            string destination = Path.Combine(webRoot, "RoomAudio");
            string backup = staging + "-previous";
            Directory.CreateDirectory(staging);
            try
            {
                foreach (var track in files)
                {
                    try
                    {
                        string target = Path.Combine(staging, track.Key);
                        if (IsMp3(track.Value)) File.Copy(track.Value, target);
                        else RoomLoopWave.Export(track.Value, target);
                    }
                    catch (InvalidDataException error)
                    {
                        throw new InvalidDataException($"{track.Value}: {error.Message}", error);
                    }
                }
                var manifest = new StringBuilder("{\"version\":1,\"revision\":\"")
                    .Append(AudioRevision(staging, files.Keys)).Append("\",\"modules\":{");
                bool appendComma = false;
                foreach (var module in modules)
                {
                    if (appendComma) manifest.Append(',');
                    AppendKey(manifest, module.Key);
                    manifest.Append(':').Append(JsonUtility.ToJson(module.Value));
                    appendComma = true;
                }
                manifest.Append("}}\n");
                File.WriteAllText(Path.Combine(staging, "manifest.json"), manifest.ToString());

                File.Copy("Assets/Muxue/Editor/AudioCredits.html", Path.Combine(staging, "credits.html"));

                if (Directory.Exists(destination)) Directory.Move(destination, backup);
                try
                {
                    Directory.Move(staging, destination);
                }
                catch
                {
                    if (Directory.Exists(backup)) Directory.Move(backup, destination);
                    throw;
                }
                if (Directory.Exists(backup)) Directory.Delete(backup, true);
            }
            finally
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
            }
            Debug.Log($"Exported {files.Count} approved native audio loops to {destination}.");
        }

        static string AudioRevision(string folder, IEnumerable<string> files)
        {
            var entries = new StringBuilder();
            using (var hash = SHA256.Create())
            {
                foreach (string name in files)
                {
                    using (var stream = File.OpenRead(Path.Combine(folder, name)))
                        entries.Append(name).Append('=').Append(BitConverter.ToString(hash.ComputeHash(stream))).Append('\n');
                }
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(entries.ToString())))
                    .Replace("-", "").ToLowerInvariant();
            }
        }

        static Track AddTrack(AudioClip clip, float gain, IDictionary<string, string> files)
        {
            if (!clip) return null;
            string asset = AssetDatabase.GetAssetPath(clip);
            if (!asset.StartsWith(PlaybackFolder, StringComparison.Ordinal) ||
                (!asset.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && !IsMp3(asset)))
                throw new InvalidDataException($"Approved clip '{clip.name}' must be a WAV or MP3 in {PlaybackFolder}.");

            string file = Path.GetFileName(asset);
            if (files.TryGetValue(file, out string existing) && existing != asset)
                throw new InvalidDataException($"Two approved audio assets have the same filename: {file}");
            files[file] = asset;
            return new Track { file = file, gain = gain };
        }

        static void AppendKey(StringBuilder json, string value)
        {
            json.Append('"');
            foreach (char c in value)
            {
                if (c == '"' || c == '\\') json.Append('\\').Append(c);
                else if (c < ' ') json.Append("\\u").Append(((int)c).ToString("x4"));
                else json.Append(c);
            }
            json.Append('"');
        }

        [Serializable]
        sealed class Module
        {
            public Track quiet;
            public Track loud;
        }

        [Serializable]
        sealed class Track
        {
            public string file;
            public float gain;
        }
    }
}

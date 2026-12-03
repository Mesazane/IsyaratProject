using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Isyarat
{
    /// <summary>
    /// A reference sign recorded with hand tracking by a team member (README: "Fake" column).
    /// Joints are stored in sign space, so one recording plays for right- and left-handed learners.
    /// </summary>
    [Serializable]
    public class ReferenceClip
    {
        public string signId;
        public string recordedBy = "team member";
        public string recordedOn;
        public string status = SignLibrary.ReferenceStatus; // "unchecked" until an ASL-fluent reviewer checks it
        public float[] times = new float[0];
        public Vector3[] joints = new Vector3[0];             // times.Length × 26

        public float Length => times.Length > 0 ? times[times.Length - 1] : 0f;

        public void Add(float time, HandFrame signSpace)
        {
            int n = times.Length;
            Array.Resize(ref times, n + 1);
            Array.Resize(ref joints, (n + 1) * HandFrame.JointCount);
            times[n] = time;
            Array.Copy(signSpace.joints, 0, joints, n * HandFrame.JointCount, HandFrame.JointCount);
        }

        public void Sample(float t, HandFrame result)
        {
            result.tracked = times.Length > 0;
            result.side = Side.Right;
            if (times.Length == 0) return;
            int i = 0;
            while (i < times.Length - 1 && times[i + 1] < t) i++;
            int j = Mathf.Min(i + 1, times.Length - 1);
            float span = times[j] - times[i];
            float k = span > 1e-5f ? Mathf.Clamp01((t - times[i]) / span) : 0f;
            for (int q = 0; q < HandFrame.JointCount; q++)
                result.joints[q] = Vector3.Lerp(joints[i * HandFrame.JointCount + q], joints[j * HandFrame.JointCount + q], k);
        }
    }

    public static class ReferenceStore
    {
        static readonly Dictionary<string, ReferenceClip> s_Clips = new Dictionary<string, ReferenceClip>();

        /// <summary>New recordings are saved here on the headset (copy them into Assets/StreamingAssets/References to ship them).</summary>
        public static string UserFolder => Path.Combine(Application.persistentDataPath, "references");

        public static ReferenceClip Get(string signId) => s_Clips.TryGetValue(signId, out var c) ? c : null;

        public static int Count => s_Clips.Count;

        public static IEnumerator LoadAll()
        {
            foreach (var sign in SignLibrary.Lesson)
            {
                string file = sign.id + ".json";
                string user = Path.Combine(UserFolder, file);
                string json = null;
                if (File.Exists(user))
                {
                    json = File.ReadAllText(user);
                }
                else
                {
                    string shipped = Path.Combine(Application.streamingAssetsPath, "References", file);
                    if (!shipped.Contains("://")) shipped = "file://" + shipped;
                    using (var req = UnityWebRequest.Get(shipped))
                    {
                        yield return req.SendWebRequest();
                        if (req.result == UnityWebRequest.Result.Success) json = req.downloadHandler.text;
                    }
                }
                if (string.IsNullOrEmpty(json)) continue;
                try
                {
                    var clip = JsonUtility.FromJson<ReferenceClip>(json);
                    if (clip != null && clip.times.Length > 1) s_Clips[sign.id] = clip;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Isyarat] Could not read reference {file}: {e.Message}");
                }
            }
            Debug.Log($"[Isyarat] Loaded {s_Clips.Count} recorded reference sign(s); the rest use procedural demonstrations.");
        }

        public static string Save(ReferenceClip clip)
        {
            Directory.CreateDirectory(UserFolder);
            string path = Path.Combine(UserFolder, clip.signId + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(clip, true));
            s_Clips[clip.signId] = clip;
            return path;
        }
    }
}

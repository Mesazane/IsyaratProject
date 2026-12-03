using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Isyarat
{
    /// <summary>
    /// Mode tim: menyimpan setiap percobaan lengkap (sendi tangan dalam ruang isyarat per frame) ke
    /// persistentDataPath/attempts, untuk dianalisis di PC (adb pull). Tetap di headset; tidak diunggah.
    /// </summary>
    public static class AttemptRecorder
    {
        [Serializable]
        class Dump
        {
            public string sign, when, hand, result, failed, hint, detail, summary;
            public float trackedRatio;
            public float[] t;
            public bool[] tracked;
            public Vector3[] joints; // t.Length × 26, ruang isyarat (x = sisi tangan isyarat, y = atas, z = depan, 0 = mata)
        }

        public static string Folder => Path.Combine(Application.persistentDataPath, "attempts");

        public static string Save(SignDefinition sign, AttemptResult r, IList<Sample> samples, Side dominant)
        {
            try
            {
                var d = new Dump
                {
                    sign = sign.id, when = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    hand = dominant.ToString(), result = r.pass ? "benar" : "hampir", failed = r.failed.ToString(),
                    hint = r.hint, detail = r.detail, summary = r.Summary(sign), trackedRatio = r.trackedRatio,
                    t = new float[samples.Count], tracked = new bool[samples.Count],
                    joints = new Vector3[samples.Count * HandFrame.JointCount],
                };
                var sf = new HandFrame();
                for (int i = 0; i < samples.Count; i++)
                {
                    d.t[i] = samples[i].time;
                    d.tracked[i] = samples[i].hand.tracked;
                    if (!d.tracked[i]) continue;
                    SignSpace.FrameFromWorld(samples[i].hand, samples[i].head, dominant, sf);
                    Array.Copy(sf.joints, 0, d.joints, i * HandFrame.JointCount, HandFrame.JointCount);
                }
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, $"attempt_{DateTime.Now:yyyyMMdd_HHmmss}_{sign.id}.json");
                File.WriteAllText(path, JsonUtility.ToJson(d));
                return path;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[IsyaratDiag] Gagal menyimpan percobaan: " + e.Message);
                return null;
            }
        }
    }
}

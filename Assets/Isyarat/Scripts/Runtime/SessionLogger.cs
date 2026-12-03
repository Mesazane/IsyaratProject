using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Isyarat
{
    /// <summary>
    /// Writes one CSV row per attempt on the headset (persistentDataPath/logs). Nothing is uploaded.
    /// Used for the Week 12 tracking-accuracy test and the Week 14 first-try measure.
    /// </summary>
    public class SessionLogger
    {
        readonly string m_Path;

        public string FilePath => m_Path;

        public SessionLogger()
        {
            string dir = Path.Combine(Application.persistentDataPath, "logs");
            Directory.CreateDirectory(dir);
            m_Path = Path.Combine(dir, "session_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".csv");
            File.WriteAllText(m_Path, "time,round,sign,attempt,first_try,result,failed_part,handshape,orientation,location,movement,tracked_ratio,hint,detail,signing_hand,reference,input\n");
        }

        public void Log(string round, SignDefinition sign, int attempt, AttemptResult r, Side hand, bool reference, bool simulator)
        {
            string B(bool checkedIt, bool ok) => !checkedIt ? "" : ok ? "1" : "0";
            string line = string.Join(",",
                DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                round, sign.id, attempt.ToString(CultureInfo.InvariantCulture), attempt == 1 ? "1" : "0",
                r.pass ? "correct" : "almost", r.failed.ToString(),
                r.failed == SignParam.Tracking ? "" : (r.handshapeOk ? "1" : "0"),
                B(r.orientationChecked, r.orientationOk), B(r.locationChecked, r.locationOk), B(r.movementChecked, r.movementOk),
                r.trackedRatio.ToString("0.00", CultureInfo.InvariantCulture),
                "\"" + r.hint.Replace("\"", "'") + "\"",
                "\"" + (r.detail ?? "").Replace("\"", "'") + "\"",
                hand.ToString(), reference ? "recorded" : "procedural", simulator ? "simulator" : "hand_tracking");
            try { File.AppendAllText(m_Path, line + "\n"); }
            catch (Exception e) { Debug.LogWarning("[Isyarat] Could not write log: " + e.Message); }
        }
    }
}

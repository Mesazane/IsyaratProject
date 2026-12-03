// Isyarat · pemeriksa isyarat.
// Mengambil rekaman satu percobaan dan menilai, parameter demi parameter, apakah isyarat sudah benar;
// kalau belum, SATU bagian mana yang perlu diperbaiki (Dr. Lintang menyebut satu bagian setiap kali).
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Isyarat
{
    /// <summary>Ambang pemeriksa. Nilai bawaan sengaja longgar (sensitivitas tinggi) untuk pemula.</summary>
    [System.Serializable]
    public class CheckerSettings
    {
        [Tooltip("Jari dianggap lurus di bawah nilai tekukan ini (0 = lurus, 1 = mengepal).")]
        public float extendedBelow = 0.40f;
        [Tooltip("Jari dianggap menekuk di atas nilai tekukan ini.")]
        public float curledAbove = 0.50f;
        [Tooltip("Kepalan yang menempel di badan sering terbaca setengah menekuk oleh PICO (data asli: 0,23–0,9, jari lurus ≤0,17). Jari-jari yang harus menekuk dianggap menekuk bila RATA-RATA tekukannya di atas nilai ini …")]
        public float curledMeanAbove = 0.50f;
        [Tooltip("… dan tidak ada satu pun yang terbaca lurus (di bawah nilai ini).")]
        public float curledEachAbove = 0.20f;
        [Tooltip("Jempol dianggap 'keluar' bila ujungnya lebih jauh dari ini (× ukuran tangan) dari semua sendi jari dan telapak.")]
        public float thumbOutDistance = 0.45f;
        [Tooltip("Jempol dianggap MENEMPEL TELAPAK bila ujungnya sedekat ini (× ukuran tangan) dari bidang telapak dan berada di atas telapak.")]
        public float thumbOnPalmDistance = 0.45f;
        [Tooltip("Jempol yang menekuk sebanyak ini (derajat, jumlah tekukan dua sendinya) tidak pernah dianggap 'keluar'.")]
        public float thumbBentDegrees = 50f;
        [Tooltip("Posisi samping ujung jempol (0 = buku telunjuk, 1 = buku kelingking) mulai dari mana jempol dianggap 'melintang'.")]
        public float thumbAcrossFrom = 0.15f;
        [Tooltip("Sudut minimum antara telunjuk dan jari tengah untuk bentuk V (renggang), derajat.")]
        public float spreadMinDegrees = 10f;
        [Tooltip("Arah telapak dianggap benar bila menyimpang paling banyak sekian derajat dari arah yang diminta.")]
        public float orientationToleranceDegrees = 65f;
        [Tooltip("Bagian minimum dari isyarat (frame) yang arah telapaknya harus benar.")]
        public float orientationMinShare = 0.3f;
        [Tooltip("Bagian rekaman minimum saat tangan harus terlacak.")]
        public float minTrackedRatio = 0.3f;
        [Tooltip("Lama minimum bentuk tangan harus ditahan, detik.")]
        public float minHoldSeconds = 0.2f;
        [Tooltip("Celah yang masih diterima di tengah bentuk tangan (pelacakan sempat hilang), detik.")]
        public float gapTolerance = 0.2f;
        [Tooltip("Jarak tempuh minimum untuk gerakan berarah, meter.")]
        public float minTravel = 0.045f;
        [Tooltip("Isyarat tanpa gerakan: berapa lama tangan harus diam setelah sampai di tempatnya, detik.")]
        public float stillSeconds = 1.0f;
        [Tooltip("Isyarat tanpa gerakan: pergeseran terbesar yang masih dianggap 'diam', meter.")]
        public float stillMaxDrift = 0.07f;
        [Tooltip("Lebar dan tinggi minimum gerakan memutar, meter.")]
        public float circleMinExtent = 0.025f;
        [Tooltip("Ayunan pergelangan minimum untuk mengangguk, derajat.")]
        public float nodMinDegrees = 12f;
        [Tooltip("Dahi/dagu/dada: seberapa jauh di depan wajah/badan tangan masih dihitung, meter. PICO baru melacak tangan pada jarak tertentu dari headset.")]
        public float faceZoneReach = 0.45f;
        [Tooltip("Kelonggaran tambahan di semua sisi zona lokasi, meter (0 = bawaan).")]
        public float locationExtraMargin = 0.05f;
    }

    public struct HandFeatures
    {
        public float[] curl;        // per finger (index 1..4 used)
        public ThumbState thumb;
        public bool thumbOnPalm;    // ujung jempol menempel/menekan telapak
        public float thumbBend;     // derajat tekukan jempol (sendi pangkal + sendi ujung)
        public float thumbGap;      // jarak ujung jempol ke titik tangan terdekat, cm
        public float spreadDegrees;
        public Vector3 palmNormal;  // sign space
        public float handSize;
    }

    public sealed class AttemptResult
    {
        public bool pass;
        public SignParam failed = SignParam.None;
        public string hint = "";
        public Finger? highlightFinger;
        public bool handshapeOk, orientationOk, locationOk, movementOk;
        public bool orientationChecked, locationChecked, movementChecked;
        public float trackedRatio;
        public string detail = ""; // e.g. "thumb", "telapak ke Anda"

        /// <summary>Ringkasan teks pendek untuk model bahasa (tidak pernah sendi tangan atau video).</summary>
        public string Summary(SignDefinition s)
        {
            string P(bool checkedIt, bool ok) => !checkedIt ? "belum diperiksa" : ok ? "benar" : "perlu diperbaiki";
            var sb = new StringBuilder();
            sb.Append(s.word).Append(": ");
            if (failed == SignParam.Tracking) { sb.Append("tangan tidak cukup terlacak untuk diperiksa"); return sb.ToString(); }
            sb.Append("bentuk tangan ").Append(handshapeOk ? "benar" : "perlu diperbaiki");
            sb.Append(", arah telapak ").Append(P(orientationChecked, orientationOk));
            sb.Append(", lokasi ").Append(P(locationChecked, locationOk));
            sb.Append(", gerakan ").Append(P(movementChecked, movementOk));
            if (!string.IsNullOrEmpty(detail)) sb.Append(" (").Append(detail).Append(')');
            return sb.ToString();
        }
    }

    public static class SignChecker
    {
        public static CheckerSettings Settings = new CheckerSettings();

        // ---------- features ----------

        public static float FingerCurl(HandFrame h, Finger f)
        {
            J m = HandFrame.FirstJoint(f);
            Vector3 a = h[m + 1] - h[m];
            Vector3 b = h[m + 2] - h[m + 1];
            Vector3 c = h[m + 3] - h[m + 2];
            Vector3 d = h[m + 4] - h[m + 3];
            float sum = Vector3.Angle(a, b) + Vector3.Angle(b, c) + Vector3.Angle(c, d);
            return Mathf.Clamp01(sum / 200f);
        }

        /// <summary>Palm normal for right-hand geometry (sign space is always right-hand-like).</summary>
        public static Vector3 PalmNormal(HandFrame h)
        {
            Vector3 toIndex = h[J.IndexProx] - h[J.Wrist];
            Vector3 toLittle = h[J.LittleProx] - h[J.Wrist];
            return Vector3.Cross(toLittle, toIndex).normalized;
        }

        public static HandFeatures Features(HandFrame h)
        {
            var f = new HandFeatures { curl = new float[5] };
            f.handSize = Mathf.Max(0.05f, Vector3.Distance(h[J.Wrist], h[J.MiddleProx]));
            for (int i = 1; i <= 4; i++) f.curl[i] = FingerCurl(h, (Finger)i);
            f.palmNormal = PalmNormal(h);

            Vector3 tip = h[J.ThumbTip];
            Vector3 across = h[J.LittleProx] - h[J.IndexProx];
            float acrossLen = Mathf.Max(0.01f, across.magnitude);
            float u = Vector3.Dot(tip - h[J.IndexProx], across / acrossLen) / acrossLen;   // 0 = sisi telunjuk, 1 = sisi kelingking
            Vector3 up = (h[J.MiddleProx] - h[J.Wrist]) / f.handSize;
            float v = Vector3.Dot(tip - h[J.Wrist], up.normalized) / f.handSize;         // 0 = pergelangan, 1 = buku jari
            float abovePalm = Vector3.Dot(tip - h[J.Palm], f.palmNormal);                   // + = di sisi telapak

            // Jempol menempel/menekan telapak: dekat bidang telapak dan berada di atas telapak.
            f.thumbOnPalm = abovePalm > -0.015f && abovePalm < Settings.thumbOnPalmDistance * f.handSize
                            && u >= 0f && u <= 1.15f && v >= 0.1f && v <= 1.1f;

            float minD = Vector3.Distance(tip, h[J.Palm]);
            for (int i = 1; i <= 4; i++)
            {
                J m = HandFrame.FirstJoint((Finger)i);
                for (int k = 0; k <= 3; k++) minD = Mathf.Min(minD, Vector3.Distance(tip, h[m + k]));
            }
            Vector3 t1 = h[J.ThumbProx] - h[J.ThumbMeta], t2 = h[J.ThumbDist] - h[J.ThumbProx], t3 = h[J.ThumbTip] - h[J.ThumbDist];
            f.thumbBend = Vector3.Angle(t1, t2) + Vector3.Angle(t2, t3);
            f.thumbGap = minD * 100f;
            bool clearlyBent = f.thumbBend >= Settings.thumbBentDegrees;

            if (f.thumbOnPalm) f.thumb = ThumbState.Across;
            else if (!clearlyBent && minD > Settings.thumbOutDistance * f.handSize) f.thumb = ThumbState.Out;
            else f.thumb = u < Settings.thumbAcrossFrom ? ThumbState.Side : ThumbState.Across;

            Vector3 idx = Vector3.ProjectOnPlane(h[J.IndexInter] - h[J.IndexProx], f.palmNormal);
            Vector3 mid = Vector3.ProjectOnPlane(h[J.MiddleInter] - h[J.MiddleProx], f.palmNormal);
            f.spreadDegrees = Vector3.Angle(idx, mid);
            return f;
        }

        public static PalmDir Classify(Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (az >= ax && az >= ay) return n.z >= 0 ? PalmDir.Forward : PalmDir.Back;
            if (ay >= ax) return n.y >= 0 ? PalmDir.Up : PalmDir.Down;
            return n.x >= 0 ? PalmDir.Outward : PalmDir.Inward;
        }

        static bool ThumbAllowed(ThumbMask mask, ThumbState s)
        {
            switch (s)
            {
                case ThumbState.Out: return (mask & ThumbMask.Out) != 0;
                case ThumbState.Side: return (mask & ThumbMask.Side) != 0;
                default: return (mask & ThumbMask.Across) != 0;
            }
        }

        /// <summary>The first handshape problem in a frame, or null if the handshape matches.</summary>
        public static (string hint, Finger finger, string detail)? HandshapeIssue(in HandFeatures f, Handshape hs)
        {
            if (!ThumbAllowed(hs.thumbAllowed, f.thumb))
            {
                string h;
                if (hs.thumbAllowed == ThumbMask.Out) h = "Hampir! Jempol keluar ke samping.";
                else if (hs.thumbAllowed == ThumbMask.Side) h = "Hampir! Jempol tegak di samping kepalan.";
                else if (hs.thumbAllowed == ThumbMask.Across) h = "Hampir! Jempol melintang di depan jari.";
                else h = "Hampir! Tekuk jempol ke telapak.";
                return (h, Finger.Thumb, $"jempol {ThumbWords(f)} (tekuk {f.thumbBend:0}°, jarak {f.thumbGap:0.0} cm)");
            }
            // Jari yang harus menekuk dinilai bersama: rata-rata cukup tinggi dan tidak ada yang lurus.
            float curledSum = 0f; int curledN = 0; bool noneStraight = true;
            for (int i = 1; i <= 4; i++)
            {
                if (hs.Get((Finger)i) != FingerState.Curled) continue;
                curledSum += f.curl[i]; curledN++;
                if (f.curl[i] <= Settings.curledEachAbove) noneStraight = false;
            }
            bool curledGroupOk = curledN > 0 && noneStraight && curledSum / curledN > Settings.curledMeanAbove;
            for (int i = 1; i <= 4; i++)
            {
                var finger = (Finger)i;
                FingerState want = hs.Get(finger);
                float c = f.curl[i];
                if (want == FingerState.Curled && curledGroupOk) continue;
                if (want == FingerState.Extended && c >= Settings.extendedBelow)
                {
                    // Jari yang tegak sering "hilang" bagi kamera PICO bila tertutup punggung tangan.
                    var dir = Classify(f.palmNormal);
                    string tip = dir == PalmDir.Back || dir == PalmDir.Up ? "" : " Miringkan telapak sedikit ke arah Anda agar headset melihatnya.";
                    return ($"Hampir! Luruskan {FingerName(finger)}.{tip}", finger, FingerName(finger) + " menekuk");
                }
                if (want == FingerState.Curled && c <= Settings.curledAbove)
                    return ($"Hampir! Tekuk {FingerName(finger)}.", finger, FingerName(finger) + " belum menekuk");
            }
            if (hs.spread && f.spreadDegrees < Settings.spreadMinDegrees)
                return ("Hampir! Renggangkan kedua jari.", Finger.Middle, "jari belum renggang");
            return null;
        }

        public static string FingerName(Finger f)
        {
            switch (f)
            {
                case Finger.Index: return "telunjuk";
                case Finger.Middle: return "jari tengah";
                case Finger.Ring: return "jari manis";
                case Finger.Little: return "kelingking";
                default: return "jempol";
            }
        }

        public static string ThumbWords(in HandFeatures f)
        {
            if (f.thumbOnPalm) return "menempel telapak";
            switch (f.thumb)
            {
                case ThumbState.Out: return "keluar";
                case ThumbState.Side: return "di samping";
                default: return "melintang";
            }
        }

        static string PalmHint(PalmDir want)
        {
            switch (want)
            {
                case PalmDir.Forward: return "Hampir! Telapak menghadap ke depan.";
                case PalmDir.Back: return "Hampir! Telapak menghadap ke Anda.";
                case PalmDir.Up: return "Hampir! Telapak menghadap ke atas.";
                case PalmDir.Down: return "Hampir! Telapak menghadap ke bawah.";
                case PalmDir.Outward: return "Hampir! Telapak menghadap ke samping luar.";
                default: return "Hampir! Telapak menghadap ke dalam.";
            }
        }

        static string PalmWords(PalmDir d)
        {
            switch (d)
            {
                case PalmDir.Forward: return "telapak ke depan";
                case PalmDir.Back: return "palm faces you";
                case PalmDir.Up: return "telapak ke atas";
                case PalmDir.Down: return "telapak ke bawah";
                case PalmDir.Outward: return "telapak ke samping luar";
                default: return "telapak ke dalam";
            }
        }

        public static Vector3 DirectionOf(PalmDir d)
        {
            switch (d)
            {
                case PalmDir.Forward: return new Vector3(0f, 0f, 1f);
                case PalmDir.Back: return new Vector3(0f, 0f, -1f);
                case PalmDir.Up: return new Vector3(0f, 1f, 0f);
                case PalmDir.Down: return new Vector3(0f, -1f, 0f);
                case PalmDir.Outward: return new Vector3(1f, 0f, 0f);
                default: return new Vector3(-1f, 0f, 0f);
            }
        }

        static string LocationWords(Location l)
        {
            switch (l)
            {
                case Location.Forehead: return "dahi";
                case Location.Chin: return "dagu";
                case Location.Chest: return "dada";
                default: return "depan bahu";
            }
        }

        static string LocationHint(Location l)
        {
            switch (l)
            {
                case Location.Forehead: return "Hampir! Angkat tangan setinggi dahi.";
                case Location.Chin: return "Hampir! Mulai setinggi dagu.";
                case Location.Chest: return "Hampir! Turunkan tangan setinggi dada.";
                default: return "Hampir! Tangan di depan bahu.";
            }
        }

        static string MovementHint(Movement m)
        {
            switch (m)
            {
                case Movement.AwayFromHead: return "Hampir! Gerakkan keluar dan menjauh.";
                case Movement.ForwardDown: return "Hampir! Gerakkan maju dari dagu.";
                case Movement.Circle: return "Hampir! Putar tangan di dada.";
                case Movement.Nod: return "Hampir! Anggukkan kepalan naik-turun.";
                default: return "Hampir! Tahan tangan tetap diam.";
            }
        }

        // ---------- evaluation ----------

        sealed class F
        {
            public float t;
            public bool tracked;
            public HandFrame sign;
            public HandFeatures feat;
            public (string hint, Finger finger, string detail)? issue;
        }

        public static AttemptResult Evaluate(IList<Sample> samples, SignDefinition sign, Side dominant)
        {
            var S = Settings;
            var r = new AttemptResult();
            var frames = new List<F>(samples.Count);
            int trackedCount = 0;
            foreach (var s in samples)
            {
                var f = new F { t = s.time, tracked = s.hand != null && s.hand.tracked };
                if (f.tracked)
                {
                    trackedCount++;
                    f.sign = new HandFrame();
                    SignSpace.FrameFromWorld(s.hand, s.head, dominant, f.sign);
                    f.feat = Features(f.sign);
                    f.issue = HandshapeIssue(f.feat, sign.shape);
                }
                frames.Add(f);
            }
            r.trackedRatio = samples.Count == 0 ? 0f : trackedCount / (float)samples.Count;
            if (samples.Count == 0 || r.trackedRatio < S.minTrackedRatio)
            {
                r.failed = SignParam.Tracking;
                r.hint = "Tangan tidak terlihat. Jaga di depan mata.";
                return r;
            }

            // 1 · Handshape: the longest stretch where the handshape matches.
            int bestStart = -1, bestEnd = -1; float bestLen = 0f;
            int runStart = -1, lastGood = -1;
            for (int i = 0; i < frames.Count; i++)
            {
                bool good = frames[i].tracked && frames[i].issue == null;
                if (good)
                {
                    if (runStart < 0 || frames[i].t - frames[lastGood].t > S.gapTolerance) runStart = i;
                    lastGood = i;
                    float len = frames[i].t - frames[runStart].t;
                    if (len > bestLen || bestStart < 0) { bestLen = len; bestStart = runStart; bestEnd = i; }
                }
            }
            if (bestStart < 0 || bestLen < S.minHoldSeconds)
            {
                // Report the problem of the frame that came closest.
                F closest = null; int closestScore = int.MaxValue;
                foreach (var f in frames)
                {
                    if (!f.tracked || f.issue == null) continue;
                    int score = ShapeDistance(f.feat, sign.shape);
                    if (score < closestScore) { closestScore = score; closest = f; }
                }
                r.failed = SignParam.Handshape;
                if (closest != null)
                {
                    r.hint = closest.issue.Value.hint;
                    r.highlightFinger = closest.issue.Value.finger;
                    r.detail = closest.issue.Value.detail;
                }
                else
                {
                    r.hint = "Hampir! Tahan bentuk tangan lebih lama.";
                    r.detail = "bentuk tangan ditahan terlalu singkat";
                }
                return r;
            }
            r.handshapeOk = true;

            var run = new List<F>();
            for (int i = bestStart; i <= bestEnd; i++) if (frames[i].tracked && frames[i].issue == null) run.Add(frames[i]);

            // 2 · Location: the contact point must reach the zone early in the sign.
            int searchEnd = Mathf.Max(1, Mathf.CeilToInt(run.Count * 0.4f));
            // Lokasi lulus bila titik kontak masuk zona di awal isyarat. Titik jangkar (awal gerakan) adalah saat tangan
            // paling dekat ke posisi awal contoh, di antara saat-saat yang masuk zona (atau yang paling dekat zona).
            float bestDist = float.MaxValue;
            for (int i = 0; i < searchEnd; i++)
                bestDist = Mathf.Min(bestDist, SignLibrary.DistanceToZone(run[i].sign[sign.contactJoint], sign.location, S.faceZoneReach, S.locationExtraMargin));
            int anchor = 0; float bestToStart = float.MaxValue;
            for (int i = 0; i < searchEnd; i++)
            {
                Vector3 c = run[i].sign[sign.contactJoint];
                if (SignLibrary.DistanceToZone(c, sign.location, S.faceZoneReach, S.locationExtraMargin) > bestDist + 0.0001f) continue;
                float toStart = Vector3.Distance(c, sign.contactStart);
                if (toStart < bestToStart) { bestToStart = toStart; anchor = i; }
            }

            // 3 · Arah telapak: benar bila cukup banyak frame (orientationMinShare) menghadap ke arah yang diminta,
            //     dengan toleransi orientationToleranceDegrees. Tangan yang berputar saat diturunkan tidak lagi menggagalkan.
            Vector3 meanNormal = Vector3.zero;
            int goodOrient = 0;
            for (int i = anchor; i < run.Count; i++)
            {
                Vector3 n = run[i].feat.palmNormal;
                meanNormal += n;
                foreach (var allowed in sign.allowedPalm)
                    if (Vector3.Angle(n, DirectionOf(allowed)) <= S.orientationToleranceDegrees) { goodOrient++; break; }
            }
            meanNormal = meanNormal.normalized;
            int orientFrames = Mathf.Max(1, run.Count - anchor);
            r.orientationChecked = true;
            r.orientationOk = goodOrient >= S.orientationMinShare * orientFrames;
            if (!r.orientationOk)
            {
                r.failed = SignParam.Orientation;
                r.hint = PalmHint(sign.allowedPalm[0]);
                r.detail = PalmWords(Classify(meanNormal));
                return r;
            }

            r.locationChecked = true;
            r.locationOk = bestDist <= 0.0001f;
            if (!r.locationOk)
            {
                r.failed = SignParam.Location;
                r.hint = LocationHint(sign.location);
                r.detail = $"tangan {bestDist * 100f:0} cm di luar area {LocationWords(sign.location)}";
                return r;
            }

            // 4 · Movement, from the anchor to the end of the held handshape.
            r.movementChecked = true;
            // Gerakan dinilai dari SEMUA frame terlacak (bukan hanya yang bentuk tangannya cocok), agar bacaan jari yang
            // naik-turun tidak memotong putaran atau anggukan.
            float moveStart = run[anchor].t, moveEnd = run[run.Count - 1].t + 0.3f;
            var moveFrames = new List<F>();
            foreach (var f in frames)
                if (f.tracked && f.t >= moveStart && f.t <= moveEnd) moveFrames.Add(f);
            r.movementOk = MovementMatches(moveFrames, 0, sign, out string moveDetail);
            r.detail = moveDetail;
            if (!r.movementOk)
            {
                r.failed = SignParam.Movement;
                r.hint = MovementHint(sign.movement);
                return r;
            }

            r.pass = true;
            r.detail = "";
            r.hint = $"Bagus! Itu isyarat {sign.word}.";
            return r;
        }

        static int ShapeDistance(in HandFeatures f, Handshape hs)
        {
            int n = ThumbAllowed(hs.thumbAllowed, f.thumb) ? 0 : 1;
            for (int i = 1; i <= 4; i++)
            {
                FingerState want = hs.Get((Finger)i);
                if (want == FingerState.Extended && f.curl[i] >= Settings.extendedBelow) n++;
                if (want == FingerState.Curled && f.curl[i] <= Settings.curledAbove) n++;
            }
            return n;
        }

        /// <summary>Palm positions averaged in short time bins, so tracking jitter does not add fake travel.</summary>
        static List<Vector3> SmoothedPath(List<F> run, int from, float until, float bin, out List<int> binStarts)
        {
            var result = new List<Vector3>();
            binStarts = new List<int>();
            int i = from;
            while (i < run.Count && run[i].t <= until)
            {
                float binEnd = run[i].t + bin;
                Vector3 sum = Vector3.zero; int n = 0; int first = i;
                while (i < run.Count && run[i].t < binEnd && run[i].t <= until) { sum += run[i].sign[J.Palm]; n++; i++; }
                result.Add(sum * (1f / n));
                binStarts.Add(first);
            }
            return result;
        }

        static bool MovementMatches(List<F> run, int anchor, SignDefinition sign, out string detail)
        {
            var S = Settings;
            Movement want = sign.movement;
            detail = "";
            float t0 = run[anchor].t;
            // Look only at the time the sign itself takes (plus slack), not at the hand dropping afterwards.
            float window = want == Movement.None ? S.stillSeconds : sign.moveDuration * 1.5f + 0.4f;
            var path = SmoothedPath(run, anchor, t0 + window, 0.1f, out var binStarts);
            if (path.Count < 2) { detail = "terlalu singkat untuk dinilai"; return want == Movement.None; }

            Vector3 p0 = path[0];
            float length = 0f;
            Vector3 min = p0, max = p0;
            for (int i = 1; i < path.Count; i++)
            {
                length += Vector3.Distance(path[i], path[i - 1]);
                min = Vector3.Min(min, path[i]);
                max = Vector3.Max(max, path[i]);
            }

            switch (want)
            {
                case Movement.None:
                {
                    // Still right after reaching the place...
                    float dev = 0f;
                    foreach (var p in path) dev = Mathf.Max(dev, Vector3.Distance(p, p0));
                    // ...and no sideways or forward travel a bit longer (dropping the hand afterwards is fine).
                    var longer = SmoothedPath(run, anchor, t0 + sign.moveDuration * 1.5f + 0.4f, 0.1f, out _);
                    float sideways = 0f;
                    foreach (var p in longer) { Vector3 d = p - p0; d.y = 0f; sideways = Mathf.Max(sideways, d.magnitude); }
                    bool ok = dev <= S.stillMaxDrift && sideways <= S.stillMaxDrift * 1.6f;
                    if (!ok) detail = $"tangan bergeser {Mathf.Max(dev, sideways) * 100f:0} cm";
                    return ok;
                }
                case Movement.AwayFromHead:
                {
                    Vector3 dir = new Vector3(1f, 0f, 1.4f).normalized;
                    float best = 0f;
                    foreach (var p in path)
                    {
                        Vector3 d = p - p0;
                        float along = Vector3.Dot(d, dir);
                        if (along > best && Mathf.Abs(d.y) <= Mathf.Max(0.05f, along)) best = along;
                    }
                    if (best < S.minTravel) detail = $"bergerak keluar {best * 100f:0} cm";
                    return best >= S.minTravel;
                }
                case Movement.ForwardDown:
                {
                    float best = 0f;
                    foreach (var p in path)
                    {
                        Vector3 d = p - p0;
                        if (d.z > best && d.y <= 0.02f && -d.y <= Mathf.Max(0.05f, 1.5f * d.z)) best = d.z;
                    }
                    if (best < S.minTravel) detail = $"bergerak maju {best * 100f:0} cm";
                    return best >= S.minTravel;
                }
                case Movement.Circle:
                {
                    Vector3 ext = max - min;
                    float biggest = Mathf.Max(ext.x, ext.y);
                    // Putaran bersih di bidang depan (x-y) mengelilingi titik tengah jalur. Getaran pelacakan saling
                    // meniadakan, sedangkan putaran sungguhan terus bertambah (data asli: memutar 200–1500°, diam ~0°). Dua pertiga putaran sudah cukup.
                    Vector3 c = Vector3.zero; foreach (var p in path) c += p; c /= path.Count;
                    float winding = 0f; float prevA = float.NaN;
                    foreach (var p in path)
                    {
                        float dx = p.x - c.x, dy = p.y - c.y;
                        if (dx * dx + dy * dy < 0.012f * 0.012f) { prevA = float.NaN; continue; }
                        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                        if (!float.IsNaN(prevA)) { float da = ang - prevA; while (da > 180f) da -= 360f; while (da < -180f) da += 360f; winding += da; }
                        prevA = ang;
                    }
                    bool moved = length >= 0.12f && length >= 1.8f * biggest;
                    bool round = (ext.x >= S.circleMinExtent && ext.y >= S.circleMinExtent && Mathf.Abs(winding) >= 240f)
                                 || (ext.x >= 2f * S.circleMinExtent && ext.y >= 2f * S.circleMinExtent);
                    bool ok = moved && round;
                    if (!ok) detail = $"belum memutar (putaran {Mathf.Abs(winding):0}°, lebar {ext.x * 100f:0}×{ext.y * 100f:0} cm)";
                    return ok;
                }
                case Movement.Nod:
                {
                    // Wrist bend in the vertical plane: angle of (knuckle − wrist).
                    var angles = new List<float>();
                    for (int i = anchor; i < run.Count && run[i].t <= t0 + window; i++)
                    {
                        Vector3 k = run[i].sign[J.MiddleProx] - run[i].sign[J.Wrist];
                        angles.Add(Mathf.Atan2(k.z, k.y) * Mathf.Rad2Deg);
                    }
                    int reversals = CountReversals(angles, 6f, out float range);
                    bool ok = reversals >= 2 && range >= S.nodMinDegrees;
                    if (!ok) detail = $"{reversals} anggukan, ayunan {range:0} derajat";
                    return ok;
                }
            }
            return false;
        }

        static int CountReversals(List<float> a, float hysteresis, out float range)
        {
            int rev = 0, dir = 0;
            float ext = a[0], lo = a[0], hi = a[0];
            foreach (float v in a)
            {
                lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v);
                if (dir == 0)
                {
                    if (v - ext > hysteresis) { dir = 1; ext = v; }
                    else if (ext - v > hysteresis) { dir = -1; ext = v; }
                }
                else if (dir == 1)
                {
                    if (v > ext) ext = v;
                    else if (ext - v > hysteresis) { dir = -1; ext = v; rev++; }
                }
                else
                {
                    if (v < ext) ext = v;
                    else if (v - ext > hysteresis) { dir = 1; ext = v; rev++; }
                }
            }
            range = hi - lo;
            return rev;
        }
    }
}

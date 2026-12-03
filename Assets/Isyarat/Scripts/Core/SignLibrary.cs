using System.Linq;
// Isyarat · pelajaran pemula: sepuluh isyarat SIBI (Sistem Isyarat Bahasa Indonesia) satu tangan,
// masing-masing dijelaskan dengan empat parameter (bentuk tangan, arah telapak, lokasi, gerakan).
//
// PENTING (README kontrak bagian 9 dan 11): definisi ini ditulis tim dari deskripsi publik. Abjad jari SIBI
// satu tangan dan diadopsi dari ASL, sehingga huruf A, B, I, L, V, Y cukup pasti. Kosakata (HALO, TERIMA KASIH,
// MAAF, YA) harus dicocokkan dengan Kamus SIBI Kemendikbud (pmpk.kemdikbud.go.id/sibi) oleh peninjau yang fasih
// SIBI. Semua ditandai "belum diperiksa" sampai itu dilakukan; ubah ReferenceStatus setelah diperiksa.
using System.Collections.Generic;
using UnityEngine;

namespace Isyarat
{
    public enum FingerState { Extended, Curled, Relaxed }

    public enum ThumbState { Out, Side, Across }

    [System.Flags]
    public enum ThumbMask { Out = 1, Side = 2, Across = 4, Tucked = Side | Across, Any = Out | Side | Across }

    /// <summary>Arah telapak dalam ruang isyarat (dari sudut pandang orang yang berisyarat).</summary>
    public enum PalmDir { Forward, Back, Up, Down, Outward, Inward }

    public enum Location { Forehead, Chin, Chest, Neutral }

    public enum Movement { None, AwayFromHead, ForwardDown, Circle, Nod }

    public enum SignParam { None, Tracking, Handshape, Orientation, Location, Movement }

    public sealed class Handshape
    {
        public string name;
        public FingerState index, middle, ring, little;
        public ThumbMask thumbAllowed;
        public ThumbState thumbDemo;   // posisi jempol pada tangan contoh
        public bool spread;            // telunjuk dan jari tengah renggang (V)

        public FingerState Get(Finger f)
        {
            switch (f)
            {
                case Finger.Index: return index;
                case Finger.Middle: return middle;
                case Finger.Ring: return ring;
                case Finger.Little: return little;
                default: return FingerState.Extended;
            }
        }

        public void Set(Finger f, FingerState s)
        {
            switch (f)
            {
                case Finger.Index: index = s; break;
                case Finger.Middle: middle = s; break;
                case Finger.Ring: ring = s; break;
                case Finger.Little: little = s; break;
            }
        }

        public Handshape Copy() => (Handshape)MemberwiseClone();

        static Handshape Make(string n, FingerState i, FingerState m, FingerState r, FingerState l, ThumbMask allowed, ThumbState demo, bool spread = false)
            => new Handshape { name = n, index = i, middle = m, ring = r, little = l, thumbAllowed = allowed, thumbDemo = demo, spread = spread };

        const FingerState E = FingerState.Extended, C = FingerState.Curled;

        // Abjad jari SIBI (satu tangan, sama dengan ASL)
        public static readonly Handshape A = Make("A", C, C, C, C, ThumbMask.Side, ThumbState.Side);
        public static readonly Handshape S = Make("S", C, C, C, C, ThumbMask.Across, ThumbState.Across);
        public static readonly Handshape AorS = Make("A atau S", C, C, C, C, ThumbMask.Tucked, ThumbState.Side);
        public static readonly Handshape B = Make("B", E, E, E, E, ThumbMask.Tucked, ThumbState.Across);
        public static readonly Handshape OpenB = Make("B terbuka", E, E, E, E, ThumbMask.Any, ThumbState.Side);
        public static readonly Handshape I = Make("I", C, C, C, E, ThumbMask.Tucked, ThumbState.Across);
        public static readonly Handshape L = Make("L", E, C, C, C, ThumbMask.Out, ThumbState.Out);
        public static readonly Handshape V = Make("V", E, E, C, C, ThumbMask.Tucked, ThumbState.Across, spread: true);
        public static readonly Handshape Y = Make("Y", C, C, C, E, ThumbMask.Out, ThumbState.Out);
        /// <summary>Tangan santai setengah menekuk. Tidak cocok dengan bentuk tangan pelajaran mana pun.</summary>
        public static readonly Handshape Rest = Make("santai", FingerState.Relaxed, FingerState.Relaxed, FingerState.Relaxed, FingerState.Relaxed, ThumbMask.Any, ThumbState.Side);
    }

    public sealed class SignDefinition
    {
        public string id;              // kunci tetap, dipakai untuk nama file
        public string word;            // kata yang tampil di papan tulis
        public string howTo;           // penjelasan satu baris di papan tulis
        public bool fingerspelled;
        public Handshape shape;
        public PalmDir[] allowedPalm;
        public Location location;
        public J contactJoint;         // bagian tangan yang harus berada di lokasi
        public Movement movement;

        // Pose contoh, dalam ruang isyarat (meter; x = sisi tangan isyarat, y = atas, z = depan).
        public Vector3 contactStart;
        public Vector3 palmStart;      // arah telapak di awal
        public Vector3 palmEnd;        // arah telapak di akhir (sama dengan awal bila tidak berputar)
        public Vector3 fingerDir;      // arah jari-jari
        public float moveDuration;     // detik bagian gerakan

        public float RecordSeconds => movement == Movement.None ? 3.0f : 4.0f;
    }

    public static class SignLibrary
    {
        /// <summary>"belum diperiksa" sampai peninjau yang fasih SIBI memeriksa definisinya (README bagian 11).</summary>
        public const string ReferenceStatus = "belum diperiksa";

        public const string SystemName = "SIBI";

        /// <summary>
        /// Zona lokasi dalam ruang isyarat (meter, tinggi mata = 0, x = sisi tangan isyarat, z = ke depan).
        /// Dahi, dagu, dan dada adalah "pita ketinggian" di depan tubuh, bukan titik sentuh: kamera headset tidak bisa
        /// melacak tangan yang menempel di wajah, jadi tangan boleh berada sampai beberapa puluh cm di depan
        /// (lihat CheckerSettings.faceZoneReach). Depan bahu (abjad jari) tetap berupa bola.
        /// </summary>
        public static readonly Dictionary<Location, (Vector3 min, Vector3 max)> Bands = new Dictionary<Location, (Vector3, Vector3)>
        {
            { Location.Forehead, (new Vector3(-0.15f, -0.03f, -0.10f), new Vector3(0.35f, 0.35f, 0f)) },
            { Location.Chin,     (new Vector3(-0.20f, -0.24f, -0.05f), new Vector3(0.25f, 0.00f, 0f)) },
            { Location.Chest,    (new Vector3(-0.25f, -0.58f, -0.05f), new Vector3(0.30f, -0.18f, 0f)) },
        };

        public static readonly (Vector3 centre, float radius) NeutralZone = (new Vector3(0.15f, -0.22f, 0.32f), 0.28f);

        /// <summary>
        /// Jarak (meter) titik p ke zona lokasi; 0 bila di dalam. reach = seberapa jauh ke depan wajah/badan yang masih
        /// dihitung; extra = kelonggaran tambahan di semua sisi.
        /// </summary>
        public static float DistanceToZone(Vector3 p, Location l, float reach, float extra)
        {
            if (l == Location.Neutral)
                return Mathf.Max(0f, Vector3.Distance(p, NeutralZone.centre) - NeutralZone.radius - extra);
            var b = Bands[l];
            Vector3 min = b.min - new Vector3(extra, extra, extra);
            Vector3 max = new Vector3(b.max.x + extra, b.max.y + extra, reach + extra);
            float dx = Mathf.Max(0f, Mathf.Max(min.x - p.x, p.x - max.x));
            float dy = Mathf.Max(0f, Mathf.Max(min.y - p.y, p.y - max.y));
            float dz = Mathf.Max(0f, Mathf.Max(min.z - p.z, p.z - max.z));
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        static readonly Vector3 Fwd = new Vector3(0, 0, 1), Back = new Vector3(0, 0, -1);

        public static readonly List<SignDefinition> Lesson = new List<SignDefinition>
        {
            new SignDefinition
            {
                id = "HALO", word = "HALO", howTo = "Tangan B (jempol menempel telapak) setinggi dahi, gerakkan ke depan.",
                shape = Handshape.B, allowedPalm = new[] { PalmDir.Forward, PalmDir.Outward },
                location = Location.Forehead, contactJoint = J.IndexTip, movement = Movement.AwayFromHead,
                contactStart = new Vector3(0.07f, 0.08f, 0.22f),   // agak di depan dahi: kamera PICO tidak melacak tangan yang menempel headset
                palmStart = new Vector3(0.3f, 0f, 1f), palmEnd = new Vector3(0.3f, 0f, 1f),
                fingerDir = new Vector3(-0.2f, 1f, 0f), moveDuration = 0.9f,
            },
            new SignDefinition
            {
                id = "TERIMA_KASIH", word = "TERIMA KASIH", howTo = "Ujung jari setinggi dagu, gerakkan ke depan dan sedikit ke bawah.",
                shape = Handshape.OpenB, allowedPalm = new[] { PalmDir.Back, PalmDir.Up },
                location = Location.Chin, contactJoint = J.MiddleTip, movement = Movement.ForwardDown,
                contactStart = new Vector3(0f, -0.10f, 0.20f),     // agak di depan dagu, agar terlacak
                palmStart = new Vector3(0f, 0.3f, -1f), palmEnd = new Vector3(0f, 1f, -0.3f),
                fingerDir = new Vector3(0f, 1f, 0.3f), moveDuration = 1.0f,
            },
            new SignDefinition
            {
                id = "MAAF", word = "MAAF", howTo = "Kepalan tangan di dada, gerakkan memutar.",
                shape = Handshape.AorS, allowedPalm = new[] { PalmDir.Back, PalmDir.Outward }, // kepalan di dada: PICO membaca telapak ke dalam/serong
                location = Location.Chest, contactJoint = J.Palm, movement = Movement.Circle,
                contactStart = new Vector3(0.03f, -0.36f, 0.12f),
                palmStart = Back, palmEnd = Back, fingerDir = new Vector3(-0.3f, 1f, 0f), moveDuration = 2.0f,
            },
            new SignDefinition
            {
                id = "YA", word = "YA", howTo = "Kepalan di depan badan, anggukkan seperti kepala.",
                shape = Handshape.S, allowedPalm = new[] { PalmDir.Forward, PalmDir.Down },
                location = Location.Neutral, contactJoint = J.Palm, movement = Movement.Nod,
                contactStart = new Vector3(0.15f, -0.22f, 0.32f),
                palmStart = new Vector3(0f, -0.4f, 1f), palmEnd = new Vector3(0f, -0.4f, 1f),
                fingerDir = new Vector3(0f, 1f, 0.4f), moveDuration = 1.6f,
            },
            Letter("A", Handshape.A, "Kepalan, jempol tegak di samping telunjuk."),
            Letter("B", Handshape.B, "Empat jari lurus rapat, jempol menempel telapak."),
            Letter("I", Handshape.I, "Kelingking tegak, jari lain dan jempol menekuk.", PalmDir.Up),
            Letter("L", Handshape.L, "Jempol dan telunjuk membentuk huruf L."),
            Letter("V", Handshape.V, "Telunjuk dan jari tengah tegak, renggang."),
            Letter("Y", Handshape.Y, "Jempol dan kelingking keluar.", PalmDir.Up),
        };

        // extraPalm: arah tambahan yang diterima. Untuk huruf dengan kelingking tegak (I, Y), PICO baru melihat kelingking
        // bila telapak sedikit menghadap ke atas/ke pengguna (data percobaan asli), jadi arah itu juga diterima.
        static SignDefinition Letter(string letter, Handshape shape, string how, params PalmDir[] extraPalm) => new SignDefinition
        {
            id = "HURUF_" + letter, word = "huruf " + letter, howTo = how, fingerspelled = true,
            shape = shape, allowedPalm = new[] { PalmDir.Forward, PalmDir.Inward }.Concat(extraPalm).ToArray(), // abjad jari: ke depan, boleh miring ke dalam
            location = Location.Neutral, contactJoint = J.Palm, movement = Movement.None,
            contactStart = new Vector3(0.15f, -0.18f, 0.32f),
            palmStart = Fwd, palmEnd = Fwd, fingerDir = Vector3.up, moveDuration = 1.2f,
        };

        public static SignDefinition Find(string id) => Lesson.Find(s => s.id == id);
    }
}

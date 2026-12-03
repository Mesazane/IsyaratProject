using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Isyarat
{
    /// <summary>
    /// Draws a hand with a rigged hand model (made for "Free Pack - VR Hands" by PolyOne, which has both hands in
    /// one mesh). Each bone is turned to point at the next tracked joint, so the model follows real hand tracking,
    /// the desktop simulator and the demonstration poses. The hand that is not shown is shrunk to nothing.
    ///
    /// Bone names expected: J_Left / J_Left_Hand / J_Left_Hand{Thumb,Index,Middle,Ring,Pinky}{1..4} (and J_Right...).
    /// Bone 1 of each finger sits at the knuckle (thumb: at its base near the wrist), bone 4 at the fingertip.
    /// </summary>
    public class RiggedHandView : HandView
    {
        [Tooltip("The 'Free Pack - VR Hands ( Rigged )' prefab.")]
        public GameObject handPrefab;
        [Tooltip("Optional: replaces the model's material (e.g. a see-through material for the ghost hand).")]
        public Material overrideMaterial;
        [Tooltip("Material of the small markers on a highlighted finger.")]
        public Material highlightMaterial;
        [Tooltip("Scale the model to the size of the tracked hand.")]
        public bool matchHandSize = true;
        public string leftBonePrefix = "J_Left";
        public string rightBonePrefix = "J_Right";

        static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        /// <summary>Tracked joints that each finger's bones 1..4 sit on.</summary>
        static readonly J[][] Chains =
        {
            new[] { J.ThumbMeta, J.ThumbProx, J.ThumbDist, J.ThumbTip },
            new[] { J.IndexProx, J.IndexInter, J.IndexDist, J.IndexTip },
            new[] { J.MiddleProx, J.MiddleInter, J.MiddleDist, J.MiddleTip },
            new[] { J.RingProx, J.RingInter, J.RingDist, J.RingTip },
            new[] { J.LittleProx, J.LittleInter, J.LittleDist, J.LittleTip },
        };

        sealed class Half
        {
            public bool ok;
            public Transform arm, hand;
            public readonly Transform[,] bones = new Transform[5, 4];
            public Quaternion handOffset;
            public readonly Quaternion[,] boneOffset = new Quaternion[5, 3];
            public float bindSize;
            public Vector3 armScale;
        }

        readonly Half[] m_Halves = new Half[2];
        GameObject m_Instance;
        Side? m_Shown;
        Transform[] m_Marks;
        Finger? m_Highlight;
        float m_HighlightUntil;

        void Awake()
        {
            if (handPrefab == null)
            {
                Debug.LogWarning($"[Isyarat] {name}: no hand model assigned.", this);
                enabled = false;
                return;
            }
            m_Instance = Instantiate(handPrefab, transform);
            m_Instance.name = handPrefab.name;
            m_Instance.transform.localPosition = Vector3.zero;
            m_Instance.transform.localRotation = Quaternion.identity;
            m_Instance.transform.localScale = Vector3.one;

            // The pack's idle animation would fight the tracked pose.
            foreach (var animator in m_Instance.GetComponentsInChildren<Animator>(true)) Destroy(animator);
            foreach (var r in m_Instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.updateWhenOffscreen = true; // bones move far from the bind pose
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (overrideMaterial != null) r.sharedMaterials = Enumerable.Repeat(overrideMaterial, r.sharedMaterials.Length).ToArray();
            }

            m_Halves[(int)Side.Left] = Bind(Side.Left, leftBonePrefix);
            m_Halves[(int)Side.Right] = Bind(Side.Right, rightBonePrefix);
            m_Instance.SetActive(false);
        }

        static Vector3 PalmNormal(Side side, Vector3 wrist, Vector3 index, Vector3 little)
            => side == Side.Right ? Vector3.Cross(little - wrist, index - wrist).normalized
                                  : Vector3.Cross(index - wrist, little - wrist).normalized;

        /// <summary>Rotation that turns "a frame looking along dir with up" into the bone's bind rotation.</summary>
        static Quaternion Offset(Quaternion bindRotation, Vector3 dir, Vector3 up)
            => Quaternion.Inverse(Quaternion.LookRotation(dir, up)) * bindRotation;

        Half Bind(Side side, string prefix)
        {
            var h = new Half();
            var all = m_Instance.GetComponentsInChildren<Transform>(true);
            Transform Find(string n) => all.FirstOrDefault(t => t.name == n);

            h.arm = Find(prefix);
            h.hand = Find(prefix + "_Hand");
            var missing = new List<string>();
            if (h.arm == null) missing.Add(prefix);
            if (h.hand == null) missing.Add(prefix + "_Hand");
            for (int f = 0; f < 5; f++)
                for (int k = 0; k < 4; k++)
                {
                    string n = $"{prefix}_Hand{FingerNames[f]}{k + 1}";
                    h.bones[f, k] = Find(n);
                    if (h.bones[f, k] == null) missing.Add(n);
                }
            if (missing.Count > 0)
            {
                Debug.LogWarning($"[Isyarat] {name}: hand model is missing bones {string.Join(", ", missing)}; the {side} hand will not be drawn.", this);
                return h;
            }

            // Bind pose, measured in the model's own space.
            Transform root = m_Instance.transform;
            Vector3 P(Transform t) => root.InverseTransformPoint(t.position);
            Quaternion R(Transform t) => Quaternion.Inverse(root.rotation) * t.rotation;

            Vector3 w = P(h.hand), i = P(h.bones[1, 0]), m = P(h.bones[2, 0]), l = P(h.bones[4, 0]);
            Vector3 palm = PalmNormal(side, w, i, l);
            Vector3 across = (l - i).normalized;
            h.handOffset = Offset(R(h.hand), m - w, palm);
            for (int f = 0; f < 5; f++)
                for (int k = 0; k < 3; k++)
                    h.boneOffset[f, k] = Offset(R(h.bones[f, k]), P(h.bones[f, k + 1]) - P(h.bones[f, k]), f == 0 ? palm : across);
            h.bindSize = (m - w).magnitude;
            h.armScale = h.arm.localScale;
            h.ok = true;
            return h;
        }

        public override void Hide()
        {
            if (m_Instance != null) m_Instance.SetActive(false);
            SetMarks(false);
        }

        public override void Highlight(Finger? finger, float seconds = 3f)
        {
            m_Highlight = finger;
            m_HighlightUntil = Time.time + seconds;
        }

        public override void Show(HandFrame frame)
        {
            if (m_Instance == null) return;
            if (frame == null || !frame.tracked) { Hide(); return; }
            Half h = m_Halves[(int)frame.side];
            if (h == null || !h.ok) { Hide(); return; }

            m_Instance.SetActive(true);
            if (m_Shown != frame.side)
            {
                Half other = m_Halves[1 - (int)frame.side];
                if (other != null && other.ok) other.arm.localScale = Vector3.zero;
                m_Shown = frame.side;
            }

            Vector3 w = frame[J.Wrist], i = frame[J.IndexProx], m = frame[J.MiddleProx], l = frame[J.LittleProx];
            Vector3 palm = PalmNormal(frame.side, w, i, l);
            Vector3 across = (l - i).normalized;
            if (palm.sqrMagnitude < 1e-6f || (m - w).sqrMagnitude < 1e-6f) return;

            float size = matchHandSize && h.bindSize > 1e-4f ? Mathf.Clamp((m - w).magnitude / h.bindSize, 0.6f, 1.6f) : 1f;
            h.arm.localScale = h.armScale * size;

            // Wrist: place and turn the whole hand.
            Quaternion handRotation = Quaternion.LookRotation(m - w, palm) * h.handOffset;
            h.arm.rotation = handRotation * Quaternion.Inverse(h.hand.localRotation);
            h.arm.position += w - h.hand.position;

            // Fingers: each bone points at the next tracked joint.
            for (int f = 0; f < 5; f++)
            {
                J[] chain = Chains[f];
                Vector3 up = f == 0 ? palm : across;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 d = frame[chain[k + 1]] - frame[chain[k]];
                    if (d.sqrMagnitude < 1e-8f) continue;
                    h.bones[f, k].rotation = Quaternion.LookRotation(d, up) * h.boneOffset[f, k];
                }
            }

            UpdateMarks(frame);
        }

        // A rigged mesh has one material, so a highlighted finger gets small markers on its joints instead.
        void UpdateMarks(HandFrame frame)
        {
            bool on = m_Highlight.HasValue && Time.time < m_HighlightUntil && highlightMaterial != null;
            if (!on) { SetMarks(false); return; }
            if (m_Marks == null)
            {
                m_Marks = new Transform[4];
                for (int k = 0; k < 4; k++)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = "Highlight " + k;
                    Destroy(go.GetComponent<Collider>());
                    go.transform.SetParent(transform, false);
                    go.transform.localScale = Vector3.one * 0.014f;
                    var r = go.GetComponent<Renderer>();
                    r.sharedMaterial = highlightMaterial;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    m_Marks[k] = go.transform;
                }
            }
            J[] chain = Chains[(int)m_Highlight.Value];
            for (int k = 0; k < 4; k++)
            {
                m_Marks[k].gameObject.SetActive(true);
                m_Marks[k].position = frame[chain[k]];
            }
        }

        void SetMarks(bool on)
        {
            if (m_Marks == null) return;
            foreach (var t in m_Marks) if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }
    }
}

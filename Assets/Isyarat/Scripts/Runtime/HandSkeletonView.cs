using UnityEngine;

namespace Isyarat
{
    /// <summary>Draws a hand as joint spheres and bone sticks. Used for the learner's hands and the demonstration hands.</summary>
    public class HandSkeletonView : HandView
    {
        public Material jointMaterial;
        public Material boneMaterial;
        public Material highlightMaterial;
        public float jointRadius = 0.008f;
        public float boneRadius = 0.0055f;

        Transform[] m_Joints;
        Renderer[] m_JointRenderers;
        Transform[] m_Bones;
        Renderer[] m_BoneRenderers;
        bool m_Visible = true;
        Finger? m_Highlight;
        float m_HighlightUntil;

        void Awake()
        {
            m_Joints = new Transform[HandFrame.JointCount];
            m_JointRenderers = new Renderer[HandFrame.JointCount];
            for (int i = 0; i < HandFrame.JointCount; i++)
            {
                if (i == (int)J.Palm) continue;
                var go = Primitive(PrimitiveType.Sphere, ((J)i).ToString());
                go.transform.localScale = Vector3.one * (jointRadius * 2f * (i == 0 ? 1.4f : 1f));
                m_Joints[i] = go.transform;
                m_JointRenderers[i] = go.GetComponent<Renderer>();
                m_JointRenderers[i].sharedMaterial = jointMaterial;
            }
            int n = HandFrame.Bones.Length;
            m_Bones = new Transform[n];
            m_BoneRenderers = new Renderer[n];
            for (int i = 0; i < n; i++)
            {
                var go = Primitive(PrimitiveType.Cylinder, "Bone " + i);
                m_Bones[i] = go.transform;
                m_BoneRenderers[i] = go.GetComponent<Renderer>();
                m_BoneRenderers[i].sharedMaterial = boneMaterial;
            }
            SetVisible(false);
        }

        GameObject Primitive(PrimitiveType type, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        public override void Hide() => SetVisible(false);

        void SetVisible(bool v)
        {
            if (m_Visible == v || m_Joints == null) return;
            m_Visible = v;
            foreach (var t in m_Joints) if (t != null) t.gameObject.SetActive(v);
            foreach (var t in m_Bones) t.gameObject.SetActive(v);
        }

        /// <summary>Colour one finger (or none) with the highlight material for a few seconds.</summary>
        public override void Highlight(Finger? finger, float seconds = 3f)
        {
            m_Highlight = finger;
            m_HighlightUntil = Time.time + seconds;
            ApplyMaterials();
        }

        void ApplyMaterials()
        {
            if (m_Joints == null) return;
            Finger? h = Time.time < m_HighlightUntil ? m_Highlight : null;
            for (int i = 2; i < HandFrame.JointCount; i++)
                m_JointRenderers[i].sharedMaterial = h.HasValue && HandFrame.FingerOf((J)i) == h.Value && highlightMaterial ? highlightMaterial : jointMaterial;
            for (int i = 0; i < HandFrame.Bones.Length; i++)
                m_BoneRenderers[i].sharedMaterial = h.HasValue && HandFrame.FingerOf(HandFrame.Bones[i].b) == h.Value && highlightMaterial ? highlightMaterial : boneMaterial;
        }

        public override void Show(HandFrame frame)
        {
            if (m_Joints == null) return;
            if (frame == null || !frame.tracked) { SetVisible(false); return; }
            SetVisible(true);
            if (m_Highlight.HasValue && Time.time >= m_HighlightUntil) { m_Highlight = null; ApplyMaterials(); }

            for (int i = 0; i < HandFrame.JointCount; i++)
                if (m_Joints[i] != null) m_Joints[i].position = frame.joints[i];

            for (int i = 0; i < HandFrame.Bones.Length; i++)
            {
                Vector3 a = frame[HandFrame.Bones[i].a];
                Vector3 b = frame[HandFrame.Bones[i].b];
                Vector3 d = b - a;
                float len = d.magnitude;
                Transform t = m_Bones[i];
                if (len < 1e-4f) { t.localScale = Vector3.zero; continue; }
                t.position = (a + b) * 0.5f;
                t.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
                t.localScale = new Vector3(boneRadius * 2f, len * 0.5f, boneRadius * 2f);
            }
        }
    }
}

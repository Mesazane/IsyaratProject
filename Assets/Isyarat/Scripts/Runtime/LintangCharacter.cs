using UnityEngine;
using UnityEngine.UI;

namespace Isyarat
{
    /// <summary>Dr. Lintang's body and caption panel. She turns to face the learner and shows one short caption at a time.</summary>
    public class LintangCharacter : MonoBehaviour
    {
        public Text caption;
        public Transform body;
        [Tooltip("Her eyes: the demonstration hands are placed relative to this point.")]
        public Transform eyes;
        public DemoHandPlayer demonstration;
        public float turnSpeed = 2f;

        Vector3 m_BodyRest;
        float m_Pulse;

        public string CurrentCaption => caption ? caption.text : "";

        void Awake()
        {
            if (body) m_BodyRest = body.localPosition;
        }

        public void Say(string text)
        {
            if (caption) caption.text = text;
            m_Pulse = 1f;
            Debug.Log("[Dr. Lintang] " + text);
        }

        void Update()
        {
            var rig = HandRig.Instance;
            if (rig != null)
            {
                Vector3 to = rig.Head.origin - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                {
                    Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
                }
            }
            if (body)
            {
                m_Pulse = Mathf.Max(0f, m_Pulse - Time.deltaTime * 2f);
                body.localPosition = m_BodyRest + Vector3.up * (0.008f * Mathf.Sin(Time.time * 1.3f) + 0.015f * m_Pulse);
            }
        }
    }
}

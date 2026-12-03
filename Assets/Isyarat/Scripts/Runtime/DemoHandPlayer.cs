using UnityEngine;

namespace Isyarat
{
    /// <summary>
    /// Plays the demonstration of a sign on a skeleton hand, looping. Either from Dr. Lintang's point of view
    /// (signerHead set: she signs with her right hand, facing the learner) or as a "ghost hand" placed beside
    /// the learner's own hand, from the learner's point of view.
    /// </summary>
    public class DemoHandPlayer : MonoBehaviour
    {
        public HandView view;
        [Tooltip("Dr. Lintang's eyes. Leave empty for the learner's ghost hand.")]
        public Transform signerHead;
        [Tooltip("Ghost hand only: offset in sign space (x = toward the signing hand's side).")]
        public Vector3 ghostOffset = new Vector3(0.22f, 0f, 0.05f);
        public float pauseBetweenLoops = 0.7f;

        [HideInInspector] public Side learnerHand = Side.Right;

        SignDefinition m_Sign;
        ReferenceClip m_Clip;
        float m_Start;
        bool m_Playing;
        HeadFrame m_SmoothedHead;
        bool m_HasHead;
        readonly HandFrame m_Sign0 = new HandFrame();
        readonly HandFrame m_World = new HandFrame();

        public bool IsPlaying => m_Playing;
        public bool UsingRecording => m_Clip != null;

        public float LoopLength => (m_Clip != null ? m_Clip.Length : m_Sign != null ? HandPoser.Duration(m_Sign) : 1f) + pauseBetweenLoops;

        public void Play(SignDefinition sign)
        {
            m_Sign = sign;
            m_Clip = ReferenceStore.Get(sign.id);
            m_Start = Time.time;
            m_Playing = true;
        }

        public void Stop()
        {
            m_Playing = false;
            if (view != null) view.Hide();
        }

        void LateUpdate()
        {
            if (!m_Playing || m_Sign == null || view == null) { if (view != null) view.Hide(); return; }

            float loop = LoopLength;
            float t = (Time.time - m_Start) % loop;
            if (t > loop - pauseBetweenLoops) { view.Hide(); return; }

            if (m_Clip != null) m_Clip.Sample(t, m_Sign0);
            else HandPoser.PoseSignSpace(m_Sign, t, m_Sign0);

            HeadFrame head;
            Side side;
            if (signerHead != null)
            {
                head = HeadFrame.FromPose(signerHead.position, signerHead.rotation);
                side = Side.Right;
            }
            else
            {
                var rig = HandRig.Instance;
                if (rig == null) return;
                HeadFrame live = rig.Head;
                if (!m_HasHead) { m_SmoothedHead = live; m_HasHead = true; }
                float k = 1f - Mathf.Exp(-2.5f * Time.deltaTime);
                m_SmoothedHead.origin = Vector3.Lerp(m_SmoothedHead.origin, live.origin, k);
                m_SmoothedHead.forward = Vector3.Slerp(m_SmoothedHead.forward, live.forward, k).normalized;
                m_SmoothedHead.up = Vector3.up;
                m_SmoothedHead.right = Vector3.Cross(Vector3.up, m_SmoothedHead.forward).normalized;
                head = m_SmoothedHead;
                side = learnerHand;
                for (int i = 0; i < HandFrame.JointCount; i++) m_Sign0.joints[i] += ghostOffset;
            }
            SignSpace.FrameToWorld(m_Sign0, head, side, m_World);
            view.Show(m_World);
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

namespace Isyarat
{
    /// <summary>
    /// Desktop simulator (no headset needed). The signing hand performs the current sign when you press a key:
    /// Space = correct, 1 = wrong handshape, 2 = wrong palm orientation, 3 = wrong location, 4 = wrong movement,
    /// H = hide the hand (tracking lost), L / R = sign with the left / right hand.
    /// </summary>
    public class SimulatedHandSource : HandSource
    {
        public LessonController lesson;
        [Tooltip("Perform the sign correctly by itself whenever the lesson starts recording.")]
        public bool autoPerform;
        public Side signingHand = Side.Right;

        SimPerformance m_Performance;
        float m_PerformanceStart;
        bool m_Hidden;
        int m_LastAutoRecord = -1;
        readonly HandFrame m_Sign = new HandFrame();
        readonly HandFrame m_Rest = new HandFrame();

        public string LastAction { get; private set; } = "";

        void Awake() => HandPoser.RestPose(m_Rest);

        void Update()
        {
            var kb = Keyboard.current;
            SignDefinition sign = lesson != null ? lesson.CurrentSign : null;
            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame) Perform(sign, InjectedError.None);
                if (kb.digit1Key.wasPressedThisFrame) Perform(sign, InjectedError.Handshape);
                if (kb.digit2Key.wasPressedThisFrame) Perform(sign, InjectedError.Orientation);
                if (kb.digit3Key.wasPressedThisFrame) Perform(sign, InjectedError.Location);
                if (kb.digit4Key.wasPressedThisFrame) Perform(sign, InjectedError.Movement);
                if (kb.hKey.wasPressedThisFrame) m_Hidden = !m_Hidden;
                if (kb.lKey.wasPressedThisFrame) signingHand = Side.Left;
                if (kb.rKey.wasPressedThisFrame) signingHand = Side.Right;
            }
            if (autoPerform && lesson != null && lesson.Phase == LessonPhase.Record && lesson.RecordSerial != m_LastAutoRecord)
            {
                m_LastAutoRecord = lesson.RecordSerial;
                Perform(sign, InjectedError.None);
            }
        }

        public void Perform(SignDefinition sign, InjectedError error)
        {
            if (sign == null) return;
            m_Performance = new SimPerformance(sign, error);
            m_PerformanceStart = Time.time;
            LastAction = error == InjectedError.None ? $"memperagakan {sign.word} dengan benar" : $"memperagakan {sign.word} dengan {ErrorWords(error)} keliru";
        }

        static string ErrorWords(InjectedError e)
        {
            switch (e)
            {
                case InjectedError.Handshape: return "bentuk tangan";
                case InjectedError.Orientation: return "arah telapak";
                case InjectedError.Location: return "lokasi";
                default: return "gerakan";
            }
        }

        public override bool TryGetHand(Side side, HandFrame result)
        {
            result.side = side;
            result.tracked = false;
            var rig = HandRig.Instance;
            if (rig == null || m_Hidden) return false;
            HeadFrame head = rig.Head;

            if (side != signingHand)
            {
                // The other hand rests at its own side.
                SignSpace.FrameToWorld(m_Rest, head, side, result);
                return true;
            }

            if (lesson != null && lesson.Phase == LessonPhase.Calibrate)
            {
                HandPoser.PoseSignSpace(SignLibrary.Find("HURUF_L"), 0f, m_Sign);
                for (int i = 0; i < HandFrame.JointCount; i++) m_Sign.joints[i] += new Vector3(0f, 0.2f, 0f);
            }
            else if (m_Performance != null)
            {
                float t = Time.time - m_PerformanceStart;
                m_Performance.Pose(t, m_Sign);
                if (m_Performance.Finished(t)) { m_Performance = null; LastAction = ""; }
            }
            else
            {
                m_Sign.CopyFrom(m_Rest);
            }
            SignSpace.FrameToWorld(m_Sign, head, signingHand, result);
            return true;
        }
    }
}

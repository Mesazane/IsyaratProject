using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace Isyarat
{
    /// <summary>Pelacakan tangan asli lewat Unity XR Hands (pelacakan tangan OpenXR di PICO).</summary>
    public class XRHandsSource : HandSource
    {
        [Tooltip("Joint poses from XR Hands are relative to the XR Origin.")]
        public XROrigin origin;

        static readonly List<XRHandSubsystem> s_Subsystems = new List<XRHandSubsystem>();
        XRHandSubsystem m_Subsystem;
        readonly HandFrame[] m_Last = { new HandFrame(), new HandFrame() };

        public bool HasSubsystem => m_Subsystem != null && m_Subsystem.running;

        void Update()
        {
            if (HasSubsystem) return;
            m_Subsystem = null;
            s_Subsystems.Clear();
            SubsystemManager.GetSubsystems(s_Subsystems);
            foreach (var s in s_Subsystems)
            {
                if (s.running) { m_Subsystem = s; break; }
            }
        }

        public override bool TryGetHand(Side side, HandFrame result)
        {
            result.side = side;
            result.tracked = false;
            if (!HasSubsystem) return false;

            XRHand hand = side == Side.Left ? m_Subsystem.leftHand : m_Subsystem.rightHand;
            if (!hand.isTracked) return false;

            Transform root = origin != null ? origin.transform : null;
            HandFrame last = m_Last[(int)side];
            bool palmMissing = false;
            for (int i = 0; i < HandFrame.JointCount; i++)
            {
                XRHandJoint joint = hand.GetJoint(XRHandJointIDUtility.FromIndex(i));
                if (joint.TryGetPose(out Pose pose))
                    last.joints[i] = root != null ? root.TransformPoint(pose.position) : pose.position;
                else if (i == (int)J.Palm)
                    palmMissing = true;
                // other missing joints keep their last known position
            }
            if (palmMissing) last[J.Palm] = (last[J.Wrist] + last[J.MiddleProx]) * 0.5f;
            last.tracked = true;
            last.side = side;
            result.CopyFrom(last);
            return true;
        }
    }
}

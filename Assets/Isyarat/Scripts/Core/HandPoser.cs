// Isyarat · procedural hand poses.
// Builds a plausible hand skeleton for any lesson sign, so that:
//  - Dr. Lintang and the "ghost hand" can demonstrate a sign before any reference is recorded;
//  - the desktop simulator can perform signs (correctly or with one chosen mistake) for testing.
using UnityEngine;

namespace Isyarat
{
    public enum InjectedError { None, Handshape, Orientation, Location, Movement }

    public static class HandPoser
    {
        public const float HoldBefore = 0.5f;
        public const float HoldAfter = 0.5f;

        // Right-hand local frame: x = toward the little finger, y = toward the fingertips, z = out of the palm.
        struct FingerSpec { public Vector3 meta, prox; public float l1, l2, l3; }

        static readonly FingerSpec[] Fingers =
        {
            default, // thumb handled separately
            new FingerSpec { meta = new Vector3(-0.020f, 0.020f, 0f), prox = new Vector3(-0.025f, 0.090f, 0f), l1 = 0.040f, l2 = 0.024f, l3 = 0.020f },
            new FingerSpec { meta = new Vector3(-0.005f, 0.022f, 0f), prox = new Vector3(-0.005f, 0.095f, 0f), l1 = 0.045f, l2 = 0.028f, l3 = 0.021f },
            new FingerSpec { meta = new Vector3(0.010f, 0.020f, 0f),  prox = new Vector3(0.014f, 0.090f, 0f),  l1 = 0.042f, l2 = 0.027f, l3 = 0.020f },
            new FingerSpec { meta = new Vector3(0.022f, 0.018f, 0f),  prox = new Vector3(0.030f, 0.080f, 0f),  l1 = 0.033f, l2 = 0.019f, l3 = 0.018f },
        };

        static Vector3 FlexAngles(FingerState s)
        {
            switch (s)
            {
                case FingerState.Curled: return new Vector3(80f, 100f, 60f);
                case FingerState.Relaxed: return new Vector3(35f, 35f, 20f);
                default: return new Vector3(4f, 4f, 2f);
            }
        }

        /// <summary>Hand-local joints (right hand) for a handshape.</summary>
        public static void BuildLocal(Handshape hs, ThumbState thumb, HandFrame result)
        {
            result[J.Wrist] = Vector3.zero;
            for (int f = 1; f <= 4; f++)
            {
                var spec = Fingers[f];
                var finger = (Finger)f;
                J first = HandFrame.FirstJoint(finger);
                Vector3 flex = FlexAngles(hs.Get(finger));
                float spreadDeg = 0f;
                if (hs.spread && finger == Finger.Index) spreadDeg = -11f;
                if (hs.spread && finger == Finger.Middle) spreadDeg = 11f;
                float s = spreadDeg * Mathf.Deg2Rad;

                result[first] = spec.meta;
                result[first + 1] = spec.prox;
                float a = 0f;
                Vector3 p = spec.prox;
                float[] lengths = { spec.l1, spec.l2, spec.l3 };
                float[] angles = { flex.x, flex.y, flex.z };
                for (int k = 0; k < 3; k++)
                {
                    a += angles[k] * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Sin(s) * Mathf.Cos(a), Mathf.Cos(s) * Mathf.Cos(a), Mathf.Sin(a));
                    p += dir * lengths[k];
                    result[first + 2 + k] = p;
                }
            }

            bool fist = hs.ring == FingerState.Curled;
            result[J.ThumbMeta] = new Vector3(-0.022f, 0.025f, 0.012f);
            switch (thumb)
            {
                case ThumbState.Out:
                    result[J.ThumbProx] = new Vector3(-0.050f, 0.045f, 0.022f);
                    result[J.ThumbDist] = new Vector3(-0.078f, 0.060f, 0.025f);
                    result[J.ThumbTip] = new Vector3(-0.100f, 0.072f, 0.025f);
                    break;
                case ThumbState.Side:
                    result[J.ThumbProx] = new Vector3(-0.042f, 0.050f, 0.022f);
                    result[J.ThumbDist] = new Vector3(-0.046f, 0.075f, 0.022f);
                    result[J.ThumbTip] = new Vector3(-0.042f, 0.095f, 0.020f);
                    break;
                default: // Across
                    if (fist)
                    {
                        // over the front of the curled fingers
                        result[J.ThumbProx] = new Vector3(-0.035f, 0.050f, 0.035f);
                        result[J.ThumbDist] = new Vector3(-0.020f, 0.070f, 0.050f);
                        result[J.ThumbTip] = new Vector3(0.000f, 0.083f, 0.054f);
                    }
                    else
                    {
                        // folded across the palm
                        result[J.ThumbProx] = new Vector3(-0.030f, 0.045f, 0.030f);
                        result[J.ThumbDist] = new Vector3(-0.012f, 0.062f, 0.030f);
                        result[J.ThumbTip] = new Vector3(0.005f, 0.075f, 0.022f);
                    }
                    break;
            }
            result[J.Palm] = (result[J.Wrist] + result[J.MiddleProx]) * 0.5f + new Vector3(0f, 0f, 0.005f);
            result.tracked = true;
            result.side = Side.Right;
        }

        public static float Duration(SignDefinition s) => HoldBefore + s.moveDuration + HoldAfter;

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Movement offset (sign space) at phase t in [0,1].</summary>
        static Vector3 MovementOffset(Movement m, float t, float seconds)
        {
            switch (m)
            {
                case Movement.AwayFromHead: return new Vector3(0.10f, -0.01f, 0.14f) * Smooth(t);
                case Movement.ForwardDown: return new Vector3(0f, -0.08f, 0.17f) * Smooth(t);
                case Movement.Circle:
                {
                    float a = 2f * Mathf.PI * 2f * t; // two circles
                    const float r = 0.05f;
                    return new Vector3(r * (Mathf.Cos(a) - 1f), r * Mathf.Sin(a), 0f);
                }
                default: return new Vector3(0f, 0.003f * Mathf.Sin(t * seconds * 5f), 0f);
            }
        }

        static float NodAngle(float t, float seconds)
        {
            if (t <= 0f || t >= 1f) return 0f;
            return 25f * Mathf.Sin(2f * Mathf.PI * 2.5f * t * seconds / 1.0f);
        }

        static readonly HandFrame s_Local = new HandFrame();
        static readonly HandFrame s_Base = new HandFrame();

        /// <summary>
        /// The dominant hand in sign space, <paramref name="time"/> seconds after the sign starts
        /// (clamped to the hold at either end).
        /// </summary>
        public static void PoseSignSpace(SignDefinition s, float time, HandFrame result, InjectedError error = InjectedError.None)
        {
            Handshape hs = s.shape;
            ThumbState thumb = hs.thumbDemo;
            if (error == InjectedError.Handshape)
            {
                hs = hs.Copy();
                Finger? firstExtended = null;
                for (int f = 1; f <= 4 && firstExtended == null; f++)
                    if (hs.Get((Finger)f) == FingerState.Extended) firstExtended = (Finger)f;
                if (firstExtended != null) hs.Set(firstExtended.Value, FingerState.Curled);
                else thumb = ThumbState.Out;
            }

            BuildLocal(hs, thumb, s_Base);
            s_Local.CopyFrom(s_Base);

            Movement movement = s.movement;
            if (error == InjectedError.Movement)
                movement = movement == Movement.None ? Movement.AwayFromHead : Movement.None;

            float t = Mathf.Clamp01((time - HoldBefore) / Mathf.Max(0.01f, s.moveDuration));

            if (movement == Movement.Nod)
            {
                Quaternion q = Quaternion.AngleAxis(NodAngle(t, s.moveDuration), Vector3.right);
                for (int i = 0; i < HandFrame.JointCount; i++) s_Local.joints[i] = q * s_Local.joints[i];
            }

            Vector3 palm = Vector3.Slerp(s.palmStart.normalized, s.palmEnd.normalized, Smooth(t));
            if (error == InjectedError.Orientation) palm = -palm;
            Vector3 fingers = Vector3.ProjectOnPlane(s.fingerDir, palm).normalized;
            Vector3 pinkySide = Vector3.Cross(fingers, palm).normalized;

            Vector3 target = s.contactStart + MovementOffset(movement, t, s.moveDuration);
            if (error == InjectedError.Location) target += new Vector3(0f, -0.40f, 0.25f);

            Vector3 contactLocal = s_Base[s.contactJoint];
            Vector3 contactRotated = pinkySide * contactLocal.x + fingers * contactLocal.y + palm * contactLocal.z;
            Vector3 translation = target - contactRotated;

            for (int i = 0; i < HandFrame.JointCount; i++)
            {
                Vector3 l = s_Local.joints[i];
                result.joints[i] = translation + pinkySide * l.x + fingers * l.y + palm * l.z;
            }
            result.tracked = true;
            result.side = Side.Right;
        }

        /// <summary>A relaxed hand resting low at the signer's dominant side (sign space).</summary>
        public static void RestPose(HandFrame result)
        {
            BuildLocal(Handshape.Rest, ThumbState.Side, s_Local);
            Vector3 palm = new Vector3(-1f, 0f, 0.2f).normalized;
            Vector3 fingers = Vector3.ProjectOnPlane(new Vector3(0f, -0.3f, 1f), palm).normalized;
            Vector3 pinkySide = Vector3.Cross(fingers, palm).normalized;
            Vector3 wrist = new Vector3(0.22f, -0.65f, 0.20f);
            for (int i = 0; i < HandFrame.JointCount; i++)
            {
                Vector3 l = s_Local.joints[i];
                result.joints[i] = wrist + pinkySide * l.x + fingers * l.y + palm * l.z;
            }
            result.tracked = true;
            result.side = Side.Right;
        }
    }

    /// <summary>
    /// A simulated performance of a sign: rest → move into the sign → sign → move back to rest.
    /// Shared by the desktop simulator and the tests.
    /// </summary>
    public sealed class SimPerformance
    {
        public const float Transition = 0.35f;
        readonly SignDefinition m_Sign;
        readonly InjectedError m_Error;
        readonly HandFrame m_Rest = new HandFrame();
        readonly HandFrame m_A = new HandFrame();
        readonly HandFrame m_B = new HandFrame();

        public SimPerformance(SignDefinition sign, InjectedError error)
        {
            m_Sign = sign;
            m_Error = error;
            HandPoser.RestPose(m_Rest);
        }

        public float Length => Transition * 2f + HandPoser.Duration(m_Sign);

        public bool Finished(float t) => t >= Length;

        /// <summary>Pose in sign space at t seconds after the performance began.</summary>
        public void Pose(float t, HandFrame result)
        {
            float signLen = HandPoser.Duration(m_Sign);
            if (t <= 0f || t >= Length) { result.CopyFrom(m_Rest); return; }
            if (t < Transition)
            {
                HandPoser.PoseSignSpace(m_Sign, 0f, m_B, m_Error);
                Lerp(m_Rest, m_B, t / Transition, result);
            }
            else if (t < Transition + signLen)
            {
                HandPoser.PoseSignSpace(m_Sign, t - Transition, result, m_Error);
            }
            else
            {
                HandPoser.PoseSignSpace(m_Sign, signLen, m_A, m_Error);
                Lerp(m_A, m_Rest, (t - Transition - signLen) / Transition, result);
            }
        }

        static void Lerp(HandFrame a, HandFrame b, float k, HandFrame result)
        {
            for (int i = 0; i < HandFrame.JointCount; i++) result.joints[i] = Vector3.Lerp(a.joints[i], b.joints[i], k);
            result.tracked = true;
            result.side = Side.Right;
        }
    }
}

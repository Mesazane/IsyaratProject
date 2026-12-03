// Isyarat · core hand data types.
// Pure C# (only UnityEngine math types), so the sign check can be unit-tested outside Unity.
using System;
using UnityEngine;

namespace Isyarat
{
    /// <summary>The 26 hand joints, in the same order as XR Hands (XRHandJointIDUtility.ToIndex).</summary>
    public enum J
    {
        Wrist = 0, Palm,
        ThumbMeta, ThumbProx, ThumbDist, ThumbTip,
        IndexMeta, IndexProx, IndexInter, IndexDist, IndexTip,
        MiddleMeta, MiddleProx, MiddleInter, MiddleDist, MiddleTip,
        RingMeta, RingProx, RingInter, RingDist, RingTip,
        LittleMeta, LittleProx, LittleInter, LittleDist, LittleTip,
    }

    public enum Side { Left, Right }

    public enum Finger { Thumb, Index, Middle, Ring, Little }

    /// <summary>One snapshot of one hand: 26 joint positions (world space or sign space).</summary>
    [Serializable]
    public sealed class HandFrame
    {
        public const int JointCount = 26;

        public Vector3[] joints = new Vector3[JointCount];
        public bool tracked;
        public Side side;

        public Vector3 this[J j]
        {
            get => joints[(int)j];
            set => joints[(int)j] = value;
        }

        public void CopyFrom(HandFrame other)
        {
            Array.Copy(other.joints, joints, JointCount);
            tracked = other.tracked;
            side = other.side;
        }

        public HandFrame Clone()
        {
            var c = new HandFrame();
            c.CopyFrom(this);
            return c;
        }

        /// <summary>First joint of a finger chain (thumb: ThumbMeta, others: *Meta).</summary>
        public static J FirstJoint(Finger f) => f == Finger.Thumb ? J.ThumbMeta : (J)(6 + ((int)f - 1) * 5);

        public static J Tip(Finger f) => f == Finger.Thumb ? J.ThumbTip : (J)(10 + ((int)f - 1) * 5);

        public static Finger FingerOf(J j)
        {
            int i = (int)j;
            if (i < 2) return Finger.Middle; // wrist / palm: not a finger, callers ignore
            if (i < 6) return Finger.Thumb;
            return (Finger)(1 + (i - 6) / 5);
        }

        /// <summary>Bones used for drawing a skeleton hand.</summary>
        public static readonly (J a, J b)[] Bones =
        {
            (J.Wrist, J.ThumbMeta), (J.ThumbMeta, J.ThumbProx), (J.ThumbProx, J.ThumbDist), (J.ThumbDist, J.ThumbTip),
            (J.Wrist, J.IndexMeta), (J.IndexMeta, J.IndexProx), (J.IndexProx, J.IndexInter), (J.IndexInter, J.IndexDist), (J.IndexDist, J.IndexTip),
            (J.Wrist, J.MiddleMeta), (J.MiddleMeta, J.MiddleProx), (J.MiddleProx, J.MiddleInter), (J.MiddleInter, J.MiddleDist), (J.MiddleDist, J.MiddleTip),
            (J.Wrist, J.RingMeta), (J.RingMeta, J.RingProx), (J.RingProx, J.RingInter), (J.RingInter, J.RingDist), (J.RingDist, J.RingTip),
            (J.Wrist, J.LittleMeta), (J.LittleMeta, J.LittleProx), (J.LittleProx, J.LittleInter), (J.LittleInter, J.LittleDist), (J.LittleDist, J.LittleTip),
            (J.IndexProx, J.MiddleProx), (J.MiddleProx, J.RingProx), (J.RingProx, J.LittleProx),
        };
    }

    /// <summary>
    /// A body-anchored frame built from the head pose: origin at the eyes, forward is the
    /// head's yaw only (so nodding does not tilt the frame), up is world up.
    /// </summary>
    [Serializable]
    public struct HeadFrame
    {
        public Vector3 origin;
        public Vector3 forward;
        public Vector3 up;
        public Vector3 right;

        public static HeadFrame FromPose(Vector3 position, Quaternion rotation)
        {
            Vector3 look = rotation * Vector3.forward;
            Vector3 f = new Vector3(look.x, 0f, look.z);
            if (f.sqrMagnitude < 1e-6f)
            {
                // Looking straight up or down: use the head's up vector to recover yaw.
                Vector3 headUp = rotation * Vector3.up;
                f = look.y > 0f ? -headUp : headUp;
                f.y = 0f;
            }
            f.Normalize();
            var h = new HeadFrame { origin = position, forward = f, up = Vector3.up };
            h.right = Vector3.Cross(h.up, h.forward).normalized;
            return h;
        }

        public Vector3 ToLocal(Vector3 world)
        {
            Vector3 d = world - origin;
            return new Vector3(Vector3.Dot(d, right), Vector3.Dot(d, up), Vector3.Dot(d, forward));
        }

        public Vector3 ToWorld(Vector3 local) => origin + right * local.x + up * local.y + forward * local.z;

        public Vector3 DirToWorld(Vector3 local) => right * local.x + up * local.y + forward * local.z;

        public Quaternion Rotation => Quaternion.LookRotation(forward, up);
    }

    /// <summary>
    /// "Sign space": head frame with x mirrored for left-handed signers, so x always points to the
    /// signer's dominant side. A mirrored left hand has the same geometry as a right hand, so one
    /// set of sign definitions serves both.
    /// </summary>
    public static class SignSpace
    {
        public static Vector3 FromWorld(Vector3 world, in HeadFrame head, Side dominant)
        {
            Vector3 l = head.ToLocal(world);
            if (dominant == Side.Left) l.x = -l.x;
            return l;
        }

        public static Vector3 ToWorld(Vector3 signLocal, in HeadFrame head, Side dominant)
        {
            if (dominant == Side.Left) signLocal.x = -signLocal.x;
            return head.ToWorld(signLocal);
        }

        public static void FrameFromWorld(HandFrame world, in HeadFrame head, Side dominant, HandFrame result)
        {
            for (int i = 0; i < HandFrame.JointCount; i++)
                result.joints[i] = FromWorld(world.joints[i], head, dominant);
            result.tracked = world.tracked;
            result.side = Side.Right; // geometry is now right-hand-like
        }

        public static void FrameToWorld(HandFrame sign, in HeadFrame head, Side dominant, HandFrame result)
        {
            for (int i = 0; i < HandFrame.JointCount; i++)
                result.joints[i] = ToWorld(sign.joints[i], head, dominant);
            result.tracked = sign.tracked;
            result.side = dominant;
        }
    }

    /// <summary>One recorded moment of an attempt: the hand in world space plus where the head was.</summary>
    public sealed class Sample
    {
        public float time;
        public HandFrame hand;
        public HeadFrame head;
    }
}

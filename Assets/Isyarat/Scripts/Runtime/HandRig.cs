using UnityEngine;
using UnityEngine.XR;

namespace Isyarat
{
    /// <summary>
    /// One place to read the learner's head and hands each frame. Uses real hand tracking when a headset is
    /// running, otherwise the desktop simulator.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class HandRig : MonoBehaviour
    {
        public static HandRig Instance { get; private set; }

        public Camera headCamera;
        public XRHandsSource xrHands;
        public SimulatedHandSource simulator;
        [Tooltip("Use the keyboard simulator even when a headset is connected.")]
        public bool forceSimulator;

        public HandFrame Left { get; } = new HandFrame { side = Side.Left };
        public HandFrame Right { get; } = new HandFrame { side = Side.Right };
        public HeadFrame Head { get; private set; }
        public bool UsingSimulator { get; private set; }

        /// <summary>Counts frames in which hand tracking was expected but the hand was not seen (for the Week 12 test).</summary>
        public int FramesLeftLost { get; private set; }
        public int FramesRightLost { get; private set; }

        public HandFrame Get(Side side) => side == Side.Left ? Left : Right;

        void Awake()
        {
            Instance = this;
            if (headCamera == null) headCamera = Camera.main;
            UpdateHead();
        }

        void Update()
        {
            UsingSimulator = forceSimulator || !XRSettings.isDeviceActive || xrHands == null;
            UpdateHead();
            HandSource source = UsingSimulator ? (HandSource)simulator : xrHands;
            if (source == null) { Left.tracked = Right.tracked = false; return; }
            if (!source.TryGetHand(Side.Left, Left)) FramesLeftLost++;
            if (!source.TryGetHand(Side.Right, Right)) FramesRightLost++;
        }

        void UpdateHead()
        {
            if (headCamera == null) return;
            Transform t = headCamera.transform;
            Head = HeadFrame.FromPose(t.position, t.rotation);
        }
    }
}

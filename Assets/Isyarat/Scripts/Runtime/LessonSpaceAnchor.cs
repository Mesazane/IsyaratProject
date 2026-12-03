using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Isyarat
{
    /// <summary>
    /// Places the whole study corner (Dr. Lintang, whiteboard, buttons) relative to where the learner stands
    /// and looks when the lesson starts, so it works in any room. Press the "Recenter" button (or C) to move it again.
    /// </summary>
    public class LessonSpaceAnchor : MonoBehaviour
    {
        public float delaySeconds = 0.6f;

        IEnumerator Start()
        {
            yield return new WaitForSeconds(delaySeconds);
            Recenter();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame) Recenter();
        }

        public void Recenter()
        {
            var rig = HandRig.Instance;
            if (rig == null) return;
            HeadFrame h = rig.Head;
            float floorY = rig.UsingSimulator ? 0f : rig.transform.position.y; // XR Origin sits on the floor
            transform.SetPositionAndRotation(new Vector3(h.origin.x, floorY, h.origin.z), Quaternion.LookRotation(h.forward, Vector3.up));
        }
    }
}

using UnityEngine;

namespace Isyarat
{
    /// <summary>Anything that can draw a hand from tracked joints: the stick-and-ball skeleton or a rigged hand model.</summary>
    public abstract class HandView : MonoBehaviour
    {
        /// <summary>Draws the hand (world-space joints). Hides it when the frame is null or not tracked.</summary>
        public abstract void Show(HandFrame frame);

        public abstract void Hide();

        /// <summary>Marks one finger (or none) for a few seconds, e.g. the finger Dr. Lintang asks to change.</summary>
        public abstract void Highlight(Finger? finger, float seconds = 3f);
    }
}

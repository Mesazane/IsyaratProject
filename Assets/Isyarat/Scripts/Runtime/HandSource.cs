using UnityEngine;

namespace Isyarat
{
    /// <summary>Something that can give us hand joints in world space (real hand tracking or the simulator).</summary>
    public abstract class HandSource : MonoBehaviour
    {
        /// <summary>Fills <paramref name="result"/> with world-space joints. Returns false (and tracked = false) when the hand is not seen.</summary>
        public abstract bool TryGetHand(Side side, HandFrame result);
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace Isyarat
{
    /// <summary>
    /// Tombol yang ditekan dengan ujung telunjuk (tanpa kontroler). A button you press with your index fingertip (no controllers). The button's +z points away from the
    /// learner; the fingertip has to touch the front face. In the desktop simulator, click it with the mouse.
    /// </summary>
    public class PokeButton : MonoBehaviour
    {
        public string id;
        public Text label;
        public Renderer face;
        public Vector2 size = new Vector2(0.12f, 0.05f);
        public Color idleColor = new Color(0.16f, 0.27f, 0.45f);
        public Color hoverColor = new Color(0.25f, 0.42f, 0.68f);
        public Color pressedColor = new Color(0.95f, 0.65f, 0.2f);

        public event Action<PokeButton> Pressed;

        bool m_Armed = true;
        float m_CooldownUntil;
        float m_FlashUntil;

        public void SetLabel(string text)
        {
            if (!label) return;
            label.text = text;
            // Teks panjang mengecil sendiri agar muat di tombol.
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 30;
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        void Update()
        {
            var rig = HandRig.Instance;
            bool inside = false;
            float nearest = float.MaxValue;
            if (rig != null)
            {
                Check(rig.Left, ref inside, ref nearest);
                Check(rig.Right, ref inside, ref nearest);
            }

            if (inside && nearest < 0.012f && nearest > -0.05f && m_Armed && Time.time > m_CooldownUntil) Press();
            if (!inside || nearest > 0.03f) m_Armed = true;

            if (face != null)
            {
                Color c = Time.time < m_FlashUntil ? pressedColor : inside && nearest < 0.08f ? hoverColor : idleColor;
                face.material.color = c;
            }
        }

        void Check(HandFrame hand, ref bool inside, ref float nearest)
        {
            if (hand == null || !hand.tracked) return;
            Vector3 local = transform.InverseTransformPoint(hand[J.IndexTip]);
            if (Mathf.Abs(local.x) > size.x * 0.5f || Mathf.Abs(local.y) > size.y * 0.5f) return;
            inside = true;
            nearest = Mathf.Min(nearest, -local.z); // distance in front of the face (learner side is -z)
        }

        public void Press()
        {
            m_Armed = false;
            m_CooldownUntil = Time.time + 0.6f;
            m_FlashUntil = Time.time + 0.25f;
            Pressed?.Invoke(this);
        }
    }
}

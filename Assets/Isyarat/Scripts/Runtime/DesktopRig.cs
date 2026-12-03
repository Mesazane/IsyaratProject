using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Isyarat
{
    /// <summary>
    /// Lets you run the lesson without a headset: hold the right mouse button to look around, WASD to move,
    /// left-click a button to press it. Shows the simulator keys on screen.
    /// </summary>
    public class DesktopRig : MonoBehaviour
    {
        public Camera cam;
        public SimulatedHandSource simulator;
        public float eyeHeight = 1.6f;
        public float lookSpeed = 0.15f;
        public float moveSpeed = 1.2f;
        public bool showHelp = true;

        float m_Yaw, m_Pitch = 8f;
        bool m_Placed;

        void Update()
        {
            if (XRSettings.isDeviceActive || cam == null) return;
            if (!m_Placed)
            {
                cam.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
                m_Placed = true;
            }
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    m_Yaw += d.x * lookSpeed;
                    m_Pitch = Mathf.Clamp(m_Pitch - d.y * lookSpeed, -80f, 80f);
                }
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                    if (Physics.Raycast(ray, out RaycastHit hit, 10f))
                    {
                        var button = hit.collider.GetComponentInParent<PokeButton>();
                        if (button != null) button.Press();
                    }
                }
            }
            cam.transform.localRotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            if (kb != null)
            {
                Vector3 move = Vector3.zero;
                if (kb.wKey.isPressed) move += Vector3.forward;
                if (kb.sKey.isPressed) move += Vector3.back;
                if (kb.aKey.isPressed) move += Vector3.left;
                if (kb.dKey.isPressed) move += Vector3.right;
                if (move != Vector3.zero)
                {
                    Vector3 world = Quaternion.Euler(0f, m_Yaw, 0f) * move.normalized * (moveSpeed * Time.deltaTime);
                    cam.transform.localPosition += world;
                }
                if (kb.f1Key.wasPressedThisFrame) showHelp = !showHelp;
            }
        }

        void OnGUI()
        {
            if (XRSettings.isDeviceActive || !showHelp) return;
            const int w = 330;
            GUILayout.BeginArea(new Rect(10, 10, w, 250), GUI.skin.box);
            GUILayout.Label("<b>Isyarat · simulator desktop</b>  (F1 menyembunyikan)", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.Label("Mouse kanan: melihat   WASD: bergerak   Klik kiri: tekan tombol");
            GUILayout.Label("Spasi: peragakan isyarat dengan benar");
            GUILayout.Label("1 / 2 / 3 / 4: bentuk tangan / telapak / lokasi / gerakan keliru");
            GUILayout.Label("H: sembunyikan tangan   L / R: tangan isyarat kiri / kanan");
            GUILayout.Label("C: posisikan ulang ruang belajar");
            if (simulator != null)
            {
                GUILayout.Label("Tangan isyarat: " + (simulator.signingHand == Side.Right ? "kanan" : "kiri"));
                if (!string.IsNullOrEmpty(simulator.LastAction)) GUILayout.Label("Sekarang: " + simulator.LastAction);
            }
            GUILayout.EndArea();
        }
    }
}

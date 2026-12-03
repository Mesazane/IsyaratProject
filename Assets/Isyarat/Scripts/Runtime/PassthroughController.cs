using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.XR;

namespace Isyarat
{
    /// <summary>
    /// Mixed reality di PICO 4 Ultra (passthrough berwarna lewat fitur "OpenXR Passthrough" dari PICO Unity OpenXR SDK).
    /// Memakai ruang belajar virtual bila passthrough tidak dipakai: PICO 4 (bawaan, lihat README bagian 5),
    /// streaming ke PC, atau simulator desktop.
    /// </summary>
    public class PassthroughController : MonoBehaviour
    {
        public Camera xrCamera;
        public GameObject virtualRoom;
        [Tooltip("Selalu pakai ruang virtual, juga di PICO 4 Ultra.")]
        public bool forceVirtualRoom;
        [Tooltip("PICO 4 (bukan Ultra) tidak punya passthrough berwarna dengan kedalaman; bawaannya memakai ruang virtual. Centang untuk tetap mencoba passthrough.")]
        public bool passthroughOnPico4;
        public Color virtualBackground = new Color(0.80f, 0.86f, 0.92f);

        public bool PassthroughOn { get; private set; }

        /// <summary>PICO 4 Ultra melapor sebagai model A9210.</summary>
        public static bool IsPico4Ultra => (SystemInfo.deviceModel ?? "").ToUpperInvariant().Contains("A9210");

        public static bool IsPico
        {
            get
            {
                string m = ((SystemInfo.deviceModel ?? "") + " " + (SystemInfo.deviceName ?? "")).ToLowerInvariant();
                return Application.platform == RuntimePlatform.Android && m.Contains("pico");
            }
        }

        IEnumerator Start()
        {
            if (xrCamera == null) xrCamera = Camera.main;
            UseVirtualRoom(); // sampai kita tahu lebih baik

            if (forceVirtualRoom || !XRSettings.isDeviceActive || !IsPico) yield break;
            if (!IsPico4Ultra && !passthroughOnPico4) yield break;

            yield return null; // beri waktu sesi OpenXR untuk mulai
            if (PicoSeeThrough(true)) ApplyPassthroughCamera();
            else Debug.Log("[Isyarat] Passthrough PICO tidak tersedia (fitur 'OpenXR Passthrough' sudah dicentang?). Memakai ruang virtual.");
        }

        void OnDestroy()
        {
            if (PassthroughOn) PicoSeeThrough(false);
        }

        public void UsePassthrough()
        {
            if (PicoSeeThrough(true)) ApplyPassthroughCamera();
        }

        void ApplyPassthroughCamera()
        {
            PassthroughOn = true;
            if (xrCamera)
            {
                xrCamera.clearFlags = CameraClearFlags.SolidColor;
                xrCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }
            if (virtualRoom) virtualRoom.SetActive(false);
        }

        public void UseVirtualRoom()
        {
            if (PassthroughOn) PicoSeeThrough(false);
            PassthroughOn = false;
            if (xrCamera)
            {
                xrCamera.clearFlags = CameraClearFlags.SolidColor;
                xrCamera.backgroundColor = virtualBackground;
            }
            if (virtualRoom) virtualRoom.SetActive(true);
        }

        // ---------------------------------------------------------------- PICO

        static MethodInfo s_PicoSeeThrough;
        static bool s_PicoLookedUp;

        /// <summary>
        /// Memanggil PassthroughFeature.EnableSeeThroughManual(bool) milik PICO lewat refleksi, supaya skrip ini tetap
        /// terkompilasi walaupun paket PICO belum terpasang (misalnya di PC rekan tim).
        /// </summary>
        static bool PicoSeeThrough(bool on)
        {
            if (!s_PicoLookedUp)
            {
                s_PicoLookedUp = true;
#pragma warning disable UAC0005 // pencarian saat runtime untuk paket opsional; TypeCache tidak ada di player
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
#pragma warning restore UAC0005
                {
                    var t = asm.GetType("Unity.XR.OpenXR.Features.PICOSupport.PassthroughFeature", false);
                    if (t == null) continue;
                    s_PicoSeeThrough = t.GetMethod("EnableSeeThroughManual", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(bool) }, null);
                    break;
                }
            }
            if (s_PicoSeeThrough == null) return false;
            try { s_PicoSeeThrough.Invoke(null, new object[] { on }); return true; }
            catch (Exception e) { Debug.LogWarning("[Isyarat] Panggilan passthrough PICO gagal: " + (e.InnerException ?? e).Message); return false; }
        }
    }
}

// Isyarat · ambil data percobaan dan log dari PICO lewat adb bawaan Unity.
// Menu: Isyarat > Ambil data percobaan dari PICO (adb). Hasilnya di <proyek>/Diagnostics/<waktu>/.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Isyarat.EditorTools
{
    public static class PicoDiagnostics
    {
        static string AdbPath()
        {
            // 1 · SDK yang dipilih di Preferences > External Tools (lewat refleksi: modul Android mungkin belum aktif)
            try
            {
                Type t = Type.GetType("UnityEditor.Android.AndroidExternalToolsSettings, UnityEditor.Android.Extensions");
                string root = t?.GetProperty("sdkRootPath")?.GetValue(null) as string;
                if (!string.IsNullOrEmpty(root))
                {
                    string p = Path.Combine(root, "platform-tools", Application.platform == RuntimePlatform.WindowsEditor ? "adb.exe" : "adb");
                    if (File.Exists(p)) return p;
                }
            }
            catch { }
            // 2 · SDK bawaan Unity
            string builtIn = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "SDK", "platform-tools",
                Application.platform == RuntimePlatform.WindowsEditor ? "adb.exe" : "adb");
            return File.Exists(builtIn) ? builtIn : "adb";
        }

        static string Run(string exe, string args, int timeoutMs = 60000)
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using (var p = Process.Start(psi))
            {
                var output = new StringBuilder();
                p.OutputDataReceived += (_, e) => { if (e.Data != null) output.AppendLine(e.Data); };
                p.ErrorDataReceived += (_, e) => { if (e.Data != null) output.AppendLine(e.Data); };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } output.AppendLine("(waktu habis)"); }
                else p.WaitForExit();
                return output.ToString();
            }
        }

        [MenuItem("Isyarat/Ambil data percobaan dari PICO (adb)", priority = 41)]
        public static void Pull()
        {
            string adb = AdbPath();
            string project = Path.GetDirectoryName(Application.dataPath);
            string outDir = Path.Combine(project, "Diagnostics", DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(outDir);
            string app = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            string remote = $"/sdcard/Android/data/{app}/files";

            var report = new StringBuilder();
            try
            {
                EditorUtility.DisplayProgressBar("Isyarat", "Mencari headset…", 0.1f);
                string devices = Run(adb, "devices -l");
                report.AppendLine("adb: " + adb).AppendLine(devices);
                if (!devices.Split('\n').Skip(1).Any(l => l.Contains("\tdevice") || l.Contains(" device ")))
                {
                    File.WriteAllText(Path.Combine(outDir, "laporan.txt"), report.ToString());
                    EditorUtility.DisplayDialog("Isyarat", "Headset tidak terdeteksi oleh adb.\n\nSambungkan PICO dengan kabel USB dan izinkan USB debugging di headset, lalu coba lagi.", "OK");
                    return;
                }

                EditorUtility.DisplayProgressBar("Isyarat", "Mengambil data percobaan…", 0.4f);
                report.AppendLine(Run(adb, $"pull \"{remote}/attempts\" \"{outDir}\"", 180000));
                report.AppendLine(Run(adb, $"pull \"{remote}/logs\" \"{outDir}\"", 60000));

                EditorUtility.DisplayProgressBar("Isyarat", "Mengambil log…", 0.8f);
                string logcat = Run(adb, "logcat -d -v time -s Unity", 60000);
                File.WriteAllText(Path.Combine(outDir, "logcat_unity.txt"), logcat);
                File.WriteAllLines(Path.Combine(outDir, "logcat_isyarat.txt"),
                    logcat.Split('\n').Where(l => l.Contains("Isyarat") || l.Contains("Lintang") || l.Contains("Exception") || l.Contains("Error")));
                report.AppendLine("model: " + Run(adb, "shell getprop ro.product.model").Trim());
                report.AppendLine("os: " + Run(adb, "shell getprop ro.build.display.id").Trim());
                File.WriteAllText(Path.Combine(outDir, "laporan.txt"), report.ToString());

                int attempts = Directory.Exists(Path.Combine(outDir, "attempts")) ? Directory.GetFiles(Path.Combine(outDir, "attempts")).Length : 0;
                Debug.Log($"[Isyarat] Data PICO diambil ke {outDir} ({attempts} percobaan).");
                EditorUtility.RevealInFinder(outDir);
            }
            catch (Exception e)
            {
                Debug.LogError("[Isyarat] Gagal menjalankan adb: " + e.Message);
                File.WriteAllText(Path.Combine(outDir, "laporan.txt"), report + "\n" + e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Isyarat/Hapus data percobaan lama di PICO (adb)", priority = 42)]
        public static void ClearRemote()
        {
            if (!EditorUtility.DisplayDialog("Isyarat", "Hapus semua data percobaan dan log sesi di headset? (Data yang sudah diambil ke PC tidak terhapus.)", "Hapus", "Batal")) return;
            string app = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            string result = Run(AdbPath(), $"shell rm -rf /sdcard/Android/data/{app}/files/attempts /sdcard/Android/data/{app}/files/logs");
            Debug.Log("[Isyarat] Data di headset dihapus. " + result);
        }
    }
}

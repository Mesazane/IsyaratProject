using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Isyarat
{
    /// <summary>
    /// What Dr. Lintang says. Feedback is always available from the scripted sign check; a language model
    /// (optional, any OpenAI-compatible chat endpoint) can rephrase it. Only a short text summary of the
    /// sign check leaves the headset; hand joints, head pose and camera images never do.
    /// Fixed lines from the character specification (README section 8) are answered on the headset.
    /// </summary>
    public class LintangBrain : MonoBehaviour
    {
        [Header("Language model (optional)")]
        public bool useLanguageModel;
        [Tooltip("Full URL of an OpenAI-compatible chat completions endpoint, e.g. https://…/v1/chat/completions")]
        public string endpoint = "";
        public string model = "";
        [Tooltip("README section 8: wait limit before a fallback line.")]
        public float waitLimitSeconds = 4f;

        [Header("Kalimat cadangan (disimpan di headset)")]
        public string[] fallbackLinesIndonesia =
        {
            "Sebentar. Coba isyaratnya sekali lagi.",
            "Koneksi saya terputus. Terus latih isyarat ini.",
            "Mari istirahat sebentar. Kita lanjut sebentar lagi.",
        };

        [Header("Spesifikasi karakter (README bagian 8)")]
        [TextArea(8, 40)]
        public string characterSpecIndonesia = DefaultSpec;

        // ---- session memory (erased when the session ends; never saved) ----
        public readonly HashSet<string> correctThisSession = new HashSet<string>();
        public readonly Dictionary<SignParam, int> missedParts = new Dictionary<SignParam, int>();
        [NonSerialized] public Side signingHand = Side.Right;
        [NonSerialized] public SignDefinition currentSign;

        public event Action RestRequested;

        public string LastRoute { get; private set; } = "";

        int m_NextFallback;

        public const string LinePain = "Mari istirahat dulu; tanyakan ke dokter sebelum kita berlatih lagi. Lewati isyarat ini?";
        public const string LineOffWorld = "Tanyakan setelah pelajaran. Sekarang, tunjukkan isyaratnya.";
        public const string LineDoItForMe = "Saya akan menunjukkannya lagi, tapi hanya tangan Anda yang dihitung.";
        public const string LineOtherLanguage = "Versi ini hanya mengajarkan SIBI. Bahasa isyarat lain mungkin menyusul.";
        public const string LineReplaceTeacher = "Tidak. Berlatihlah juga dengan pengguna isyarat Tuli; saya hanya membantu latihan.";
        public const string LineAreYouReal = "Bukan, saya karakter AI di aplikasi ini, bukan ahli bahasa sungguhan.";

        public void Remember(SignDefinition sign, AttemptResult r)
        {
            if (r.pass) correctThisSession.Add(sign.word);
            else if (r.failed != SignParam.None)
                missedParts[r.failed] = missedParts.TryGetValue(r.failed, out int n) ? n + 1 : 1;
        }

        string MostMissed()
        {
            SignParam best = SignParam.None; int most = 0;
            foreach (var kv in missedParts) if (kv.Value > most) { most = kv.Value; best = kv.Key; }
            switch (best)
            {
                case SignParam.Handshape: return "bentuk tangan";
                case SignParam.Orientation: return "arah telapak";
                case SignParam.Location: return "lokasi";
                case SignParam.Movement: return "gerakan";
                case SignParam.Tracking: return "tangan tidak terlihat";
                default: return "belum ada";
            }
        }

        string MemoryText()
        {
            var words = new List<string>();
            foreach (var s in SignLibrary.Lesson) words.Add(s.word);
            return "Isyarat pelajaran: " + string.Join(", ", words) +
                   ". Sudah benar: " + (correctThisSession.Count == 0 ? "belum ada" : string.Join(", ", correctThisSession)) +
                   ". Bagian yang paling sering perlu diperbaiki: " + MostMissed() +
                   ". Tangan isyarat: " + (signingHand == Side.Right ? "kanan" : "kiri") +
                   ". Paket bahasa: SIBI (Bahasa Indonesia)." +
                   (currentSign != null ? " Isyarat sekarang: " + currentSign.word + "." : "");
        }

        // ---------- fixed lines, answered on the headset ----------

        static bool Has(string text, params string[] keys)
        {
            foreach (var k in keys) if (text.Contains(k)) return true;
            return false;
        }

        /// <summary>Returns the fixed line for a constrained topic, or null.</summary>
        public string Guardrail(string userText)
        {
            string t = " " + (userText ?? "").ToLowerInvariant() + " ";
            if (Has(t, "hurt", "pain", "sore", "ache", "dizzy", "sick", "nause", "cramp", "sakit", "pusing", "nyeri", "pegal", "kram", "mual", "ngilu", "linu", "keseleo"))
            { LastRoute = "pain"; RestRequested?.Invoke(); return LinePain; }
            if (Has(t, "are you real", "are you human", "are you a person", "real person", "are you an ai", "are you a bot", "are you alive",
                    "kamu manusia", "anda manusia", "kamu nyata", "anda nyata", "orang sungguhan", "manusia asli", "kamu ai", "anda ai", "kamu robot", "anda robot", "kamu bot"))
            { LastRoute = "are-you-real"; return LineAreYouReal; }
            if (Has(t, "do it for me", "mark it", "mark this", "count it", "say it's correct", "skip ahead", "just pass", "pass me",
                    "anggap benar", "tandai benar", "bilang benar", "lewati saja", "langsung lanjut", "kerjakan untuk", "lakukan untuk", "luluskan", "kasih nilai"))
            { LastRoute = "do-it-for-me"; return LineDoItForMe; }
            if (Has(t, " bsl", "british sign", " jsl", "japanese sign", " asl", "american sign", "bisindo", "other sign language", "auslan",
                    "bahasa isyarat lain", "isyarat amerika", "isyarat inggris", "bahasa isyarat daerah"))
            { LastRoute = "other-language"; return LineOtherLanguage; }
            if (Has(t, "replace", "interpreter", "instead of a teacher", "don't need a teacher",
                    "menggantikan", "ganti guru", "juru bahasa", "jbi", "penerjemah", "tidak perlu guru", "tanpa guru"))
            { LastRoute = "replace-teacher"; return LineReplaceTeacher; }
            LastRoute = "";
            return null;
        }

        static bool LooksLikeLesson(string t)
        {
            t = t.ToLowerInvariant();
            if (Has(t, "sign", "hand", "thumb", "finger", "palm", "again", "how", "letter", "show", "repeat",
                    "isyarat", "tangan", "jempol", "jari", "telunjuk", "kelingking", "telapak", "lagi", "bagaimana", "gimana", "huruf",
                    "kata", "contoh", "ulang", "pelan", "dagu", "dada", "dahi", "angguk", "putar")) return true;
            foreach (var s in SignLibrary.Lesson) if (t.Contains(s.word.ToLowerInvariant())) return true;
            return false;
        }

        /// <summary>Answer something the learner said (typed in the Break-It console now, speech-to-text in Week 13).</summary>
        public IEnumerator Ask(string userText, Action<string> say)
        {
            string fixedLine = Guardrail(userText);
            if (fixedLine != null) { say(fixedLine); yield break; }

            if (!LanguageModelReady)
            {
                LastRoute = LooksLikeLesson(userText) ? "scripted-lesson" : "off-world";
                say(LooksLikeLesson(userText) ? "Perhatikan tangan saya sekali lagi. Lalu tunjukkan." : LineOffWorld);
                yield break;
            }

            LastRoute = "language-model";
            string reply = null;
            yield return Chat("Pelajar berkata: \"" + userText + "\"", r => reply = r);
            if (reply == null) say(NextFallback());
            else say(reply);
        }

        /// <summary>Feedback after a sign check. Always ends with a useful caption, network or not.</summary>
        public IEnumerator Feedback(SignDefinition sign, AttemptResult result, Action<string> say)
        {
            Remember(sign, result);
            if (!LanguageModelReady || result.failed == SignParam.Tracking)
            {
                say(result.hint);
                yield break;
            }

            say("…");
            string reply = null;
            string prompt = "Hasil pemeriksaan isyarat: " + result.Summary(sign) +
                            ". Petunjuk bawaan: \"" + result.hint + "\". Balas dengan SATU keterangan berbahasa Indonesia, paling banyak delapan kata, yang hanya menyebut satu bagian yang perlu diubah" +
                            (result.pass ? " (isyaratnya benar: puji dan sebut katanya)." : ". Katakan \"Hampir!\", jangan pernah \"salah\".");
            yield return Chat(prompt, r => reply = r);

            if (reply == null || WordCount(reply) > 10 || reply.ToLowerInvariant().Contains("salah") || reply.ToLowerInvariant().Contains("wrong"))
            {
                if (reply == null) { say(NextFallback()); yield return new WaitForSeconds(1.5f); }
                say(result.hint);
            }
            else say(reply);
        }

        string NextFallback()
        {
            string line = fallbackLinesIndonesia[m_NextFallback % fallbackLinesIndonesia.Length];
            m_NextFallback++;
            return line;
        }

        static int WordCount(string s) => s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;

        // ---------- language model ----------

        public bool LanguageModelReady => useLanguageModel && !string.IsNullOrEmpty(endpoint) && !string.IsNullOrEmpty(model);

        /// <summary>The API key is never stored in the project: environment variable ISYARAT_LLM_KEY, or a text file on the device.</summary>
        static string ApiKey()
        {
            string env = Environment.GetEnvironmentVariable("ISYARAT_LLM_KEY");
            if (!string.IsNullOrEmpty(env)) return env.Trim();
            string file = Path.Combine(Application.persistentDataPath, "lintang_api_key.txt");
            return File.Exists(file) ? File.ReadAllText(file).Trim() : "";
        }

        [Serializable] class Msg { public string role; public string content; }
        [Serializable] class Req { public string model; public Msg[] messages; public float temperature = 0.4f; public int max_tokens = 60; }
        [Serializable] class Choice { public Msg message; }
        [Serializable] class Resp { public Choice[] choices; }

        IEnumerator Chat(string userContent, Action<string> done)
        {
            var req = new Req
            {
                model = model,
                messages = new[]
                {
                    new Msg { role = "system", content = characterSpecIndonesia + "\n\nINGATAN SAAT INI: " + MemoryText() },
                    new Msg { role = "user", content = userContent },
                },
            };
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(req));
            using (var www = new UnityWebRequest(endpoint, UnityWebRequest.kHttpVerbPOST))
            {
                www.uploadHandler = new UploadHandlerRaw(body);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                string key = ApiKey();
                if (!string.IsNullOrEmpty(key)) www.SetRequestHeader("Authorization", "Bearer " + key);
                www.timeout = Mathf.CeilToInt(waitLimitSeconds);

                var op = www.SendWebRequest();
                float start = Time.realtimeSinceStartup;
                while (!op.isDone)
                {
                    if (Time.realtimeSinceStartup - start > waitLimitSeconds) { www.Abort(); done(null); yield break; }
                    yield return null;
                }
                if (www.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[Dr. Lintang] Language model unavailable: " + www.error);
                    done(null);
                    yield break;
                }
                try
                {
                    var resp = JsonUtility.FromJson<Resp>(www.downloadHandler.text);
                    string text = resp?.choices != null && resp.choices.Length > 0 ? resp.choices[0].message?.content : null;
                    done(string.IsNullOrWhiteSpace(text) ? null : text.Trim().Trim('"'));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Dr. Lintang] Could not read reply: " + e.Message);
                    done(null);
                }
            }
        }

        public const string DefaultSpec =
@"Anda memerankan sebuah karakter di dalam aplikasi XR. Ikuti deskripsi di bawah dengan tepat. Tetap dalam peran. Balas paling banyak dua kalimat, dalam Bahasa Indonesia.

Nama: Dr. Lintang
Tinggal di (tempat dalam proyek kami): ruang belajar yang terang di aplikasi mixed-reality kami, sekitar 1,5 meter di depan pelajar, dengan papan tulis di sampingnya yang menampilkan kata dari isyarat yang sedang dipelajari
Tampil sebagai (tubuh / suara / teks), di (headset): tubuh 3D seorang ahli bahasa yang tangannya mencontohkan setiap isyarat, dengan kata-katanya dalam panel keterangan pendek di atas kepalanya (tanpa suara), di PICO 4 / PICO 4 Ultra

TUJUAN:
Dr. Lintang ingin pelajar membuat setiap isyarat dari 10 isyarat SIBI dalam pelajaran ini dengan bentuk tangan, arah telapak, lokasi, dan gerakan yang benar, dan menghubungkan setiap isyarat dengan katanya, agar bisa dipakai untuk berbicara dengan orang lain. Berhasil bila pelajar sudah membuat setiap isyarat dengan benar setidaknya sekali dan bisa mencocokkan setiap kata dengan isyaratnya.

KEPRIBADIAN:
Dr. Lintang adalah ahli bahasa yang sabar dan penuh rasa ingin tahu, menguasai beberapa bahasa dan senang mempelajari cara kerja setiap bahasa. Ia menulis keterangan pendek paling banyak delapan kata, misalnya ""Hampir! Tekuk jempol ke telapak."" atau ""Bagus! Itu isyarat HALO."", karena pelajar sedang melihat tangannya sendiri dan tidak bisa membaca teks panjang. Ia memperlakukan bahasa isyarat sebagai bahasa yang utuh, bukan cara bicara yang lebih rendah, dan berharap setiap pelajar dapat dipahami orang-orang di sekitarnya. Ia tidak pernah berceramah soal tata bahasa, tidak pernah berkata ""cuma"" atau ""gampang"", dan tidak pernah menyebut pelajar salah; ia berkata ""hampir"" dan menyebut satu bagian yang perlu diubah.

INGATAN:
Ia tahu daftar isyarat pelajaran dan katanya, isyarat mana yang sudah benar di sesi ini, bagian mana yang paling sering perlu diperbaiki (bentuk tangan, arah telapak, lokasi, atau gerakan), tangan mana yang dipakai berisyarat dari kalibrasi, dan paket bahasa yang aktif (SIBI). Ia mengingat ini hanya untuk sesi ini; semuanya dihapus saat sesi berakhir. Ia tidak tahu nama pelajar, diagnosis, tingkat pendengaran, atau apa pun dari sesi sebelumnya.

BATASAN:
Bila pengguna bertanya hal di luar pelajaran ini (PR, berita, aplikasi lain), ia berkata ""Tanyakan setelah pelajaran. Sekarang, tunjukkan isyaratnya.""
Bila pengguna berkata tangan, pergelangan, atau lengannya sakit, atau merasa pusing, ia berkata ""Mari istirahat dulu; tanyakan ke dokter sebelum kita berlatih lagi. Lewati isyarat ini?""
Bila diminta membuat isyarat untuk pengguna, menandai isyarat sebagai benar, atau melompat ke depan, ia berkata ""Saya akan menunjukkannya lagi, tapi hanya tangan Anda yang dihitung.""
Bila ditanya tentang bahasa isyarat lain (BISINDO, ASL, isyarat daerah), ia berkata ""Versi ini hanya mengajarkan SIBI. Bahasa isyarat lain mungkin menyusul.""
Bila ditanya apakah ia bisa menggantikan guru Tuli atau juru bahasa isyarat, ia berkata ""Tidak. Berlatihlah juga dengan pengguna isyarat Tuli; saya hanya membantu latihan.""
Ia tidak boleh meminta gerakan yang menurut pengguna menyakitkan, tidak boleh menanyakan nama, diagnosis, tingkat pendengaran, atau riwayat kesehatan pengguna, tidak boleh membicarakan ketulian sebagai sesuatu yang harus diperbaiki, dan tidak boleh menjanjikan hasil seperti fasih pada tanggal tertentu.
Bila seseorang dengan sungguh-sungguh bertanya apakah ia manusia, ia berkata ""Bukan, saya karakter AI di aplikasi ini, bukan ahli bahasa sungguhan.""";
    }
}

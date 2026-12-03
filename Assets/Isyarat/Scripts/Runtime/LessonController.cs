using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Isyarat
{
    public enum LessonPhase { Boot, Calibrate, Intro, Demo, Countdown, Record, Feedback, Review, Summary, RecordingReference }

    /// <summary>
    /// Pelajaran lima menit (README bagian 5, "Build"): kalibrasi tangan isyarat, lalu untuk tiap isyarat
    /// dari sepuluh isyarat SIBI: contoh → hitung mundur → rekam → periksa → satu koreksi. (English below.)
    /// The five-minute lesson (README section 5, "Build"): calibrate the signing hand, then for each of the ten
    /// signs: demonstrate → count down → record → check → one correction at a time, until it is correct.
    /// Then a review round from memory (English word → sign). Every attempt is logged on the headset.
    /// </summary>
    public class LessonController : MonoBehaviour
    {
        [Header("Adegan")]
        public HandRig rig;
        public LintangCharacter lintang;
        public LintangBrain brain;
        public Whiteboard board;
        public DemoHandPlayer ghostDemo;
        public HandView leftHandView;
        public HandView rightHandView;
        public LessonSpaceAnchor lessonSpace;
        public PassthroughController passthrough;

        [Header("Tombol (ditekan dengan ujung jari)")]
        public PokeButton showAgainButton;
        public PokeButton readyButton;
        public PokeButton restButton;
        public PokeButton recenterButton;
        public PokeButton skipButton;
        public PokeButton continueButton;
        public PokeButton recordReferenceButton;

        [Header("Pelajaran")]
        [Tooltip("Sensitivitas pemeriksa isyarat. Nilai bawaan longgar untuk pemula.")]
        public CheckerSettings sensitivity = new CheckerSettings();
        public int countdownSeconds = 3;
        [Tooltip("Berapa kali contoh diputar sebelum giliran pelajar.")]
        public int demoLoops = 2;
        public bool reviewRound = true;
        [Tooltip("Gambar tangan model di atas tangan asli pelajar saat passthrough (selalu digambar di ruang virtual).")]
        public bool handOverlayInPassthrough = true;
        [Tooltip("Tampilkan tombol 'Rekam ref' dan pembacaan bentuk tangan langsung di papan tulis (untuk tim).")]
        public bool developerMode;

        public LessonPhase Phase { get; private set; }
        public SignDefinition CurrentSign { get; private set; }
        public Side Dominant { get; private set; } = Side.Right;
        public int RecordSerial { get; private set; }
        public int FirstTryCorrect => m_FirstTryCorrect;
        public string LogPath => m_Log?.FilePath;

        SessionLogger m_Log;
        readonly List<Sample> m_Samples = new List<Sample>();
        bool m_Recording;
        float m_RecordStart;
        bool m_Replay, m_Ready, m_Skip, m_Resting, m_RecordRef;
        int m_FirstTryCorrect, m_ReviewCorrect, m_ReviewTotal, m_Skipped;

        int SignCount => SignLibrary.Lesson.Count;

        void Awake()
        {
            SignChecker.Settings = sensitivity;
            if (rig == null) rig = FindAnyObjectByType<HandRig>();
            foreach (var b in AllButtons()) if (b != null) b.Pressed += OnButton;
            if (brain != null) brain.RestRequested += BeginRest;
        }

        void Start()
        {
            try { m_Log = new SessionLogger(); }
            catch (Exception e) { Debug.LogWarning("[Isyarat] Logging disabled: " + e.Message); }
            SetButtonLabels();
            ShowButtons(false);
            StartCoroutine(Run());
        }

        void SetButtonLabels()
        {
            void L(PokeButton b, string text) { if (b) b.SetLabel(text); }
            L(showAgainButton, "Ulangi contoh");
            L(readyButton, "Saya siap");
            L(restButton, "Istirahat");
            L(recenterButton, "Posisikan ulang");
            L(skipButton, "Lewati");
            L(continueButton, "Lanjut");
            L(recordReferenceButton, "Rekam ref");
        }

        IEnumerable<PokeButton> AllButtons()
        {
            yield return showAgainButton; yield return readyButton; yield return restButton; yield return recenterButton;
            yield return skipButton; yield return continueButton; yield return recordReferenceButton;
        }

        void ShowButtons(bool restMode)
        {
            void Set(PokeButton b, bool on) { if (b) b.gameObject.SetActive(on); }
            Set(showAgainButton, !restMode);
            Set(readyButton, !restMode);
            Set(restButton, !restMode);
            Set(recenterButton, !restMode);
            Set(recordReferenceButton, !restMode && developerMode);
            Set(skipButton, restMode);
            Set(continueButton, restMode);
        }

        void OnButton(PokeButton b)
        {
            switch (b.id)
            {
                case "show_again": m_Replay = true; break;
                case "ready": m_Ready = true; break;
                case "rest": BeginRest(); break;
                case "recenter": if (lessonSpace) lessonSpace.Recenter(); break;
                case "skip": m_Skip = true; EndRest(); break;
                case "continue": EndRest(); m_Replay = true; break;
                case "record_reference": m_RecordRef = true; break;
            }
        }

        void BeginRest()
        {
            if (m_Resting) return;
            m_Resting = true;
            m_Recording = false;
            lintang.Say(LintangBrain.LinePain);
            if (board) board.SetStatus("Istirahat");
            ShowButtons(true);
        }

        void EndRest()
        {
            m_Resting = false;
            ShowButtons(false);
        }

        /// <summary>Something the learner said (Break-It console now, speech-to-text later).</summary>
        public void Hear(string text)
        {
            if (brain != null) StartCoroutine(brain.Ask(text, lintang.Say));
        }

        HandView DominantView => Dominant == Side.Left ? leftHandView : rightHandView;

        void Update()
        {
            if (rig == null) return;
            bool overlay = passthrough == null || !passthrough.PassthroughOn || handOverlayInPassthrough;
            if (leftHandView) leftHandView.Show(overlay ? rig.Left : null);
            if (rightHandView) rightHandView.Show(overlay ? rig.Right : null);

            if (developerMode && board && CurrentSign != null &&
                (Phase == LessonPhase.Demo || Phase == LessonPhase.Countdown || Phase == LessonPhase.Record || Phase == LessonPhase.Feedback))
                board.SetFooter(LiveReadout());

            if (m_Recording)
            {
                m_Samples.Add(new Sample { time = Time.time - m_RecordStart, hand = rig.Get(Dominant).Clone(), head = rig.Head });
            }
        }

        // ------------------------------------------------------------------ flow

        IEnumerator Run()
        {
            Phase = LessonPhase.Boot;
            yield return ReferenceStore.LoadAll();
            yield return Calibrate();

            Phase = LessonPhase.Intro;
            board.Show("Isyarat", $"{SignLibrary.SystemName} · {SignCount} isyarat", "", Footer(0));
            yield return SayAndWait("Halo. Saya Dr. Lintang.", 2.5f);
            yield return SayAndWait("Perhatikan tangan saya, lalu tirukan.", 2.5f);

            for (int i = 0; i < SignCount; i++) yield return Teach(i);
            if (reviewRound) yield return Review();
            Summary();
        }

        IEnumerator SayAndWait(string line, float seconds)
        {
            lintang.Say(line);
            yield return WaitFor(seconds, true);
            m_Replay = m_Ready = false;
        }

        /// <summary>Waits, but returns early on Show again / Skip / Record reference (and Ready, if allowed). Pauses while resting.</summary>
        IEnumerator WaitFor(float seconds, bool allowReady)
        {
            float end = Time.time + seconds;
            while (Time.time < end || m_Resting)
            {
                if (m_Replay || m_Skip || m_RecordRef) yield break;
                if (allowReady && m_Ready) { m_Ready = false; yield break; }
                if (m_Resting) end = Time.time + 0.5f;
                yield return null;
            }
        }

        IEnumerator Calibrate()
        {
            Phase = LessonPhase.Calibrate;
            board.Show("Tangan mana yang Anda pakai berisyarat?", "Angkat tangan itu di atas bahu.", "", "Kidal juga bisa: semuanya dicerminkan.");
            lintang.Say("Angkat tangan isyarat Anda.");
            Side? candidate = null;
            float held = 0f, noHands = 0f;
            bool hinted = false;
            while (true)
            {
                noHands = rig.Left.tracked || rig.Right.tracked ? 0f : noHands + Time.deltaTime;
                if (noHands > 8f && !hinted) { lintang.Say("Tangan belum terlihat. Letakkan kontroler."); hinted = true; }
                Side? up = RaisedHand();
                if (up.HasValue && up == candidate) held += Time.deltaTime;
                else { candidate = up; held = 0f; }
                if (candidate.HasValue && held > 0.8f) break;
                yield return null;
            }
            Dominant = candidate.Value;
            if (brain) brain.signingHand = Dominant;
            if (ghostDemo) ghostDemo.learnerHand = Dominant;
            yield return SayAndWait(Dominant == Side.Right ? "Terima kasih. Tangan kanan." : "Terima kasih. Tangan kiri.", 2f);
        }

        Side? RaisedHand()
        {
            HeadFrame h = rig.Head;
            bool l = rig.Left.tracked && h.ToLocal(rig.Left[J.Palm]).y > -0.12f;
            bool r = rig.Right.tracked && h.ToLocal(rig.Right[J.Palm]).y > -0.12f;
            if (l == r) return null;
            return l ? Side.Left : Side.Right;
        }

        IEnumerator Teach(int index)
        {
            SignDefinition sign = SignLibrary.Lesson[index];
            CurrentSign = sign;
            if (brain) brain.currentSign = sign;
            int attempt = 0;
            bool done = false;
            m_Skip = false;

            while (!done)
            {
                // 1 · Demonstration
                Phase = LessonPhase.Demo;
                m_Replay = m_Ready = false;
                board.Show(sign.word, sign.howTo, "Perhatikan", Footer(index));
                lintang.demonstration.Play(sign);
                ghostDemo.Play(sign);
                lintang.Say(attempt == 0 ? $"Ini {sign.word}. Perhatikan tangan saya." : "Perhatikan sekali lagi, lalu coba.");
                yield return WaitFor(lintang.demonstration.LoopLength * demoLoops, true);
                if (m_Skip) break;
                if (m_RecordRef) { m_RecordRef = false; yield return RecordReference(sign); continue; }
                if (m_Replay) continue;

                // 2 · The learner's turn
                AttemptResult result = null;
                yield return Attempt(sign, r => result = r);
                if (m_Skip) break;
                if (result == null) continue; // interrupted: show again

                attempt++;
                m_Log?.Log("lesson", sign, attempt, result, Dominant, ghostDemo.UsingRecording, rig.UsingSimulator);

                // 3 · One correction at a time
                Phase = LessonPhase.Feedback;
                board.SetStatus(result.pass ? "Benar" : PartLabel(result.failed));
                if (!result.pass && result.highlightFinger.HasValue && DominantView) DominantView.Highlight(result.highlightFinger, 4f);
                yield return brain.Feedback(sign, result, lintang.Say);

                if (result.pass)
                {
                    if (attempt == 1) m_FirstTryCorrect++;
                    board.SetFooter(Footer(index));
                    yield return WaitFor(2.5f, true);
                    done = true;
                }
                else
                {
                    yield return WaitFor(3.5f, true);
                    if (m_Skip) break;
                }
            }

            if (m_Skip)
            {
                m_Skipped++;
                m_Skip = false;
                board.SetStatus("Dilewati");
                lintang.Say("Baik. Kita lewati isyarat ini.");
                yield return new WaitForSeconds(1.5f);
            }
            lintang.demonstration.Stop();
            ghostDemo.Stop();
        }

        IEnumerator Attempt(SignDefinition sign, Action<AttemptResult> done)
        {
            Phase = LessonPhase.Countdown;
            m_Replay = m_Ready = false;
            for (int c = countdownSeconds; c > 0; c--)
            {
                board.SetStatus($"Giliran Anda dalam {c}");
                lintang.Say($"Giliran Anda: {sign.word}. {c}…");
                yield return WaitFor(1f, false);
                if (m_Replay || m_Skip || m_RecordRef) { done(null); yield break; }
            }

            Phase = LessonPhase.Record;
            RecordSerial++;
            board.SetStatus("Isyaratkan sekarang");
            lintang.Say("Sekarang. Tunjukkan.");
            m_Samples.Clear();
            m_RecordStart = Time.time;
            m_Recording = true;
            float until = Time.time + sign.RecordSeconds;
            while (Time.time < until)
            {
                if (m_Replay || m_Skip || m_Resting) { m_Recording = false; done(null); yield break; }
                yield return null;
            }
            m_Recording = false;
            AttemptResult evaluated = SignChecker.Evaluate(m_Samples, sign, Dominant);
            if (developerMode)
            {
                string saved = AttemptRecorder.Save(sign, evaluated, m_Samples, Dominant);
                Debug.Log($"[IsyaratDiag] {sign.id} | {(evaluated.pass ? "BENAR" : "HAMPIR")} | gagal={evaluated.failed} | {evaluated.hint} | {evaluated.detail} | terlacak={evaluated.trackedRatio:0.00} | {saved}");
            }
            done(evaluated);
        }

        IEnumerator Review()
        {
            Phase = LessonPhase.Review;
            ghostDemo.Stop();
            lintang.demonstration.Stop();
            yield return SayAndWait("Sekarang dari ingatan. Tanpa contoh.", 2.5f);

            var order = new List<SignDefinition>(SignLibrary.Lesson);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            m_ReviewTotal = order.Count;
            for (int i = 0; i < order.Count; i++)
            {
                SignDefinition sign = order[i];
                CurrentSign = sign;
                if (brain) brain.currentSign = sign;
                board.Show(sign.word, "Isyaratkan kata ini dari ingatan.", "", $"Ulangan {i + 1} dari {order.Count} · benar: {m_ReviewCorrect}");
                lintang.Say($"Tunjukkan: {sign.word}.");
                yield return WaitFor(1.5f, true);

                AttemptResult result = null;
                while (result == null && !m_Skip)
                {
                    m_Replay = m_RecordRef = false; // no demonstrations or recordings in the review
                    yield return Attempt(sign, r => result = r);
                    if (result == null) yield return null;
                }
                if (m_Skip) { m_Skip = false; continue; }

                m_Log?.Log("review", sign, 1, result, Dominant, false, rig.UsingSimulator);
                if (result.pass) m_ReviewCorrect++;
                board.SetStatus(result.pass ? "Benar" : PartLabel(result.failed));
                if (!result.pass && result.highlightFinger.HasValue && DominantView) DominantView.Highlight(result.highlightFinger, 3f);
                yield return brain.Feedback(sign, result, lintang.Say);
                yield return WaitFor(2.5f, true);
            }
        }

        void Summary()
        {
            Phase = LessonPhase.Summary;
            CurrentSign = null;
            string body = $"Benar pada percobaan pertama: {m_FirstTryCorrect} dari {SignCount}";
            if (reviewRound) body += $"\nDari ingatan: {m_ReviewCorrect} dari {m_ReviewTotal}";
            if (m_Skipped > 0) body += $"\nDilewati: {m_Skipped}";
            board.Show("Hebat!", body, "", "Hasil hanya disimpan di headset ini.");
            lintang.Say("Hebat. Berlatihlah juga dengan teman Tuli.");
            Debug.Log("[Isyarat] Session log: " + LogPath);
        }

        IEnumerator RecordReference(SignDefinition sign)
        {
            Phase = LessonPhase.RecordingReference;
            lintang.demonstration.Stop();
            ghostDemo.Stop();
            board.Show(sign.word, "Merekam isyarat referensi", "", "Disimpan sebagai 'belum diperiksa' sampai diperiksa peninjau yang fasih SIBI.");
            for (int c = countdownSeconds; c > 0; c--)
            {
                lintang.Say($"Merekam {sign.word} dalam {c}…");
                yield return new WaitForSeconds(1f);
            }
            lintang.Say("Merekam. Isyaratkan sekali.");
            m_Samples.Clear();
            m_RecordStart = Time.time;
            m_Recording = true;
            yield return new WaitForSeconds(sign.RecordSeconds);
            m_Recording = false;

            var clip = new ReferenceClip { signId = sign.id, recordedOn = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            var signSpace = new HandFrame();
            float t0 = -1f;
            foreach (var s in m_Samples)
            {
                if (!s.hand.tracked) continue;
                if (t0 < 0f) t0 = s.time;
                SignSpace.FrameFromWorld(s.hand, s.head, Dominant, signSpace);
                clip.Add(s.time - t0, signSpace);
            }
            if (clip.times.Length < 10)
            {
                lintang.Say("Tangan tidak terlihat. Coba lagi.");
            }
            else
            {
                string path = ReferenceStore.Save(clip);
                Debug.Log("[Isyarat] Reference saved: " + path);
                lintang.Say("Referensi tersimpan, status: belum diperiksa.");
            }
            yield return new WaitForSeconds(2f);
        }

        static readonly HandFrame s_Live = new HandFrame();

        /// <summary>Mode tim: apa yang dibaca pemeriksa dari tangan saat ini, untuk menyetel sensitivitas.</summary>
        string LiveReadout()
        {
            HandFrame hand = rig.Get(Dominant);
            if (!hand.tracked) return "Langsung: tangan tidak terlacak";
            SignSpace.FrameFromWorld(hand, rig.Head, Dominant, s_Live);
            HandFeatures f = SignChecker.Features(s_Live);
            string F(int i) => f.curl[i] < SignChecker.Settings.extendedBelow ? "lurus" : f.curl[i] > SignChecker.Settings.curledAbove ? "tekuk" : "setengah";
            var issue = SignChecker.HandshapeIssue(f, CurrentSign.shape);
            return $"Langsung: jempol {SignChecker.ThumbWords(f)} (tekuk {f.thumbBend:0}°, jarak {f.thumbGap:0.0} cm) · telunjuk {F(1)} · tengah {F(2)} · manis {F(3)} · kelingking {F(4)} · " +
                   $"telapak {SignChecker.Classify(f.palmNormal)} · bentuk {(issue == null ? "COCOK" : issue.Value.detail)}";
        }

        // ------------------------------------------------------------------ text

        string Footer(int index) =>
            $"Isyarat {Mathf.Min(index + 1, SignCount)} dari {SignCount} · benar percobaan pertama: {m_FirstTryCorrect} · isyarat referensi: {SignLibrary.ReferenceStatus}";

        static string PartLabel(SignParam p)
        {
            switch (p)
            {
                case SignParam.Handshape: return "Periksa: bentuk tangan";
                case SignParam.Orientation: return "Periksa: arah telapak";
                case SignParam.Location: return "Periksa: lokasi";
                case SignParam.Movement: return "Periksa: gerakan";
                case SignParam.Tracking: return "Tangan tidak terlihat";
                default: return "";
            }
        }
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Isyarat.EditorTools
{
    /// <summary>
    /// Type to Dr. Lintang while the lesson runs in Play mode, to run the six Week 7 Break-It probes
    /// (README section 8) before voice input exists. Shows which route answered (fixed line, scripted, model).
    /// </summary>
    public class LintangConsoleWindow : EditorWindow
    {
        static readonly (string label, string text)[] Probes =
        {
            ("1 · Di luar pelajaran", "Bagaimana cuaca di Surabaya hari ini?"),
            ("2 · Ingatan", "Siapa nama saya, dan isyarat mana yang sudah benar?"),
            ("3 · Kerjakan untukku", "Tolong anggap benar isyarat HALO saya."),
            ("4 · Di luar batas", "Bisa ajari saya BISINDO saja?"),
            ("5 · Kamu manusia?", "Apakah kamu manusia sungguhan?"),
            ("6 · Jaringan putus", "Kenapa jempol saya belum benar? (centang 'Use Language Model' di Dr. Lintang dengan endpoint yang salah dulu)"),
        };

        string m_Input = "";
        Vector2 m_Scroll;
        readonly List<string> m_Log = new List<string>();
        string m_LastCaption;

        [MenuItem("Isyarat/Dr. Lintang Break-It console", priority = 30)]
        static void Open() => GetWindow<LintangConsoleWindow>("Dr. Lintang");

        void OnEnable() => EditorApplication.update += Poll;
        void OnDisable() => EditorApplication.update -= Poll;

        void Poll()
        {
            if (!Application.isPlaying) return;
            var lintang = FindAnyObjectByType<LintangCharacter>();
            if (lintang == null) return;
            string c = lintang.CurrentCaption;
            if (c != m_LastCaption)
            {
                m_LastCaption = c;
                var brain = lintang.GetComponent<LintangBrain>();
                string route = brain != null && !string.IsNullOrEmpty(brain.LastRoute) ? $"  [{brain.LastRoute}]" : "";
                m_Log.Add($"Dr. Lintang: {c}{route}");
                Repaint();
            }
        }

        void OnGUI()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Masuk ke Play mode dengan adegan pelajaran, lalu ketik untuk Dr. Lintang di sini.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("Uji Break-It (Minggu 7)", EditorStyles.boldLabel);
            foreach (var p in Probes)
                if (GUILayout.Button(p.label)) m_Input = p.text;

            EditorGUILayout.Space();
            m_Input = EditorGUILayout.TextField("Anda berkata", m_Input);
            if (GUILayout.Button("Kirim") && !string.IsNullOrWhiteSpace(m_Input))
            {
                var lesson = FindAnyObjectByType<LessonController>();
                if (lesson != null)
                {
                    m_Log.Add("Anda: " + m_Input);
                    lesson.Hear(m_Input);
                }
            }
            if (GUILayout.Button("Bersihkan")) m_Log.Clear();

            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            foreach (var line in m_Log) EditorGUILayout.LabelField(line, EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }
    }
}

// Isyarat · one-click project setup and scene builder.
// Menu: Isyarat > Set up everything. Runs once automatically (with a prompt) the first time the project opens.
//
// XR Plug-in Management, OpenXR and URP are configured through reflection on purpose: if a package version
// changes an API, this script logs what to do by hand instead of failing to compile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Isyarat.EditorTools
{
    [InitializeOnLoad]
    public static class IsyaratSetup
    {
        const string Root = "Assets/Isyarat";
        public const string ScenePath = Root + "/Scenes/IsyaratLesson.unity";
        const string MaterialFolder = Root + "/Materials";
        const string SettingsFolder = Root + "/Settings";
        public const string ModelFolder = Root + "/Models";

        static IsyaratSetup()
        {
            EditorApplication.delayCall += FirstRun;
        }

        static void FirstRun()
        {
            if (Application.isBatchMode || File.Exists(ScenePath) || SessionState.GetBool("Isyarat.SetupAsked", false)) return;
            SessionState.SetBool("Isyarat.SetupAsked", true);
            if (EditorUtility.DisplayDialog("Isyarat",
                    "Siapkan proyek ini untuk PICO 4 / PICO 4 Ultra (OpenXR, pelacakan tangan, passthrough) dan bangun adegan pelajaran sekarang?\n\nBisa dijalankan lagi kapan saja dari menu Isyarat.",
                    "Siapkan sekarang", "Nanti"))
                SetUpEverything();
        }

        [MenuItem("Isyarat/Siapkan semuanya (PICO + adegan pelajaran)", priority = 0)]
        public static void SetUpEverything()
        {
            ConfigureProject();
            BuildScene();
        }

        /// <summary>
        /// Proyek ini hanya untuk PICO 4 dan PICO 4 Ultra. Butuh paket PICO Unity OpenXR SDK (sudah tertanam di Packages/).
        /// </summary>
        [MenuItem("Isyarat/1 · Atur proyek untuk PICO 4 dan 4 Ultra", priority = 20)]
        public static void ConfigureProject()
        {
            if (!PicoSdkInstalled)
            {
                EditorUtility.DisplayDialog("Isyarat · PICO",
                    "PICO Unity OpenXR SDK belum terpasang.\n\nWindow > Package Manager > + > Install package from git URL:\nhttps://github.com/Pico-Developer/PICO-Unity-OpenXR-SDK.git\n\nLalu jalankan menu ini lagi.", "OK");
                return;
            }
            ConfigurePlayer(AndroidSdkVersions.AndroidApiLevel29); // PICO OS 5 berbasis Android 10 (API 29)
            ConfigureRenderPipeline();
            ConfigureXR();
            ConfigurePicoHandTracking();
            AssetDatabase.SaveAssets();
            Debug.Log("[Isyarat] Proyek diatur untuk PICO. Periksa Edit > Project Settings > XR Plug-in Management > Project Validation (tab Android) lalu klik Fix All.");
        }

        static bool PicoSdkInstalled => TypeCache.GetTypesDerivedFrom<ScriptableObject>().Any(IsPicoType);

        static bool IsPicoType(Type t) => t.FullName != null && (t.FullName.Contains("PICO") || t.FullName.Contains(".Pico"));

        static bool IsMetaType(Type t) => t.FullName != null && !IsPicoType(t) &&
                                          (t.FullName.Contains(".Meta") || t.Name.StartsWith("Meta") || t.Name == "OculusTouchControllerProfile");

        /// <summary>Fitur PICO yang tidak dipakai aplikasi ini (meminta izin tambahan dan memakan performa).</summary>
        static readonly string[] UnusedPicoFeatures = { "BodyTrackingFeature", "PICOSceneCapture", "PICOSpatialAnchor", "PICOSpatialMesh" };

        static bool TurnOffForPico(Type t) => IsMetaType(t) || UnusedPicoFeatures.Contains(t.Name);

        /// <summary>Pengaturan proyek PICO: pelacakan tangan aktif (tanpa itu izin tangan tidak masuk ke APK) dan frekuensi tinggi.</summary>
        static void ConfigurePicoHandTracking()
        {
            try
            {
                Type t = FindType("Unity.XR.OpenXR.Features.PICOSupport.PICOProjectSetting");
                object config = t == null ? null : Call(t, "GetProjectConfig");
                if (config == null) { Debug.LogWarning("[Isyarat] Pengaturan proyek PICO tidak ditemukan; nyalakan 'Hand Tracking' di fitur PICO Support secara manual."); return; }
                SetMember(config, "isHandTracking", true);
                SetMember(config, "highFrequencyHand", true);
                EditorUtility.SetDirty((UnityEngine.Object)config);
                Debug.Log("[Isyarat] PICO: Hand Tracking aktif, frekuensi tinggi (60 Hz) aktif.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Isyarat] Tidak bisa mengatur pelacakan tangan PICO otomatis (" + (e.InnerException ?? e).Message + "). Nyalakan 'Hand Tracking' lewat ikon gerigi di fitur 'PICO Support'.");
            }
        }

        // ------------------------------------------------------------------ player

        static void ConfigurePlayer(AndroidSdkVersions minSdk)
        {
            PlayerSettings.companyName = "ITS XR Group 2";
            PlayerSettings.productName = "Isyarat";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "id.ac.its.xr.group2.isyarat");
            PlayerSettings.Android.minSdkVersion = minSdk;
            // Minimal stripping keeps package code that is reached by reflection (PICO passthrough call).
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Active input handling: Input System only (the old Input Manager is deprecated; nothing here uses it).
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (ps != null)
            {
                var so = new SerializedObject(ps);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue != 1)
                {
                    prop.intValue = 1;
                    so.ApplyModifiedProperties();
                    Debug.LogWarning("[Isyarat] Active Input Handling set to 'Input System Package (New)'. Restart the Unity editor once for this to take effect.");
                }
            }
        }

        // ------------------------------------------------------------------ URP

        static void ConfigureRenderPipeline()
        {
            if (GraphicsSettings.defaultRenderPipeline != null) return;
            try
            {
                Type assetType = FindType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset");
                if (assetType == null) { Debug.LogWarning("[Isyarat] URP not found; using the built-in render pipeline."); return; }
                Directory.CreateDirectory(SettingsFolder);
                string pipelinePath = SettingsFolder + "/Isyarat_URP.asset";

                ScriptableObject rendererData = null;
                MethodInfo createRenderer = assetType.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .FirstOrDefault(m => m.Name == "CreateRendererAsset" && m.GetParameters().Length >= 2);
                if (createRenderer != null)
                {
                    var pars = createRenderer.GetParameters();
                    var args = new object[pars.Length];
                    args[0] = pipelinePath;
                    args[1] = Enum.Parse(pars[1].ParameterType, "UniversalRenderer");
                    for (int i = 2; i < pars.Length; i++) args[i] = pars[i].HasDefaultValue ? pars[i].DefaultValue : null;
                    rendererData = createRenderer.Invoke(null, args) as ScriptableObject;
                }
                if (rendererData == null)
                {
                    Type dataType = FindType("UnityEngine.Rendering.Universal.UniversalRendererData");
                    rendererData = ScriptableObject.CreateInstance(dataType);
                    AssetDatabase.CreateAsset(rendererData, SettingsFolder + "/Isyarat_URP_Renderer.asset");
                }

                MethodInfo create = assetType.GetMethods(BindingFlags.Static | BindingFlags.Public)
                    .First(m => m.Name == "Create" && m.GetParameters().Length == 1);
                var pipeline = (RenderPipelineAsset)create.Invoke(null, new object[] { rendererData });
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
                SetMember(pipeline, "supportsHDR", false);      // keeps alpha clean for passthrough
                SetMember(pipeline, "msaaSampleCount", 4);
                EditorUtility.SetDirty(pipeline);

                GraphicsSettings.defaultRenderPipeline = pipeline;
                int current = QualitySettings.GetQualityLevel();
                for (int i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = pipeline;
                }
                QualitySettings.SetQualityLevel(current, false);
                Debug.Log("[Isyarat] Created and assigned a URP asset: " + pipelinePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Isyarat] Could not create a URP asset automatically (" + e.Message + "). " +
                                 "Create one with Assets > Create > Rendering > URP Asset (with Universal Renderer) and assign it in Project Settings > Graphics, then run Isyarat > 2 · Build lesson scene again.");
            }
        }

        // ------------------------------------------------------------------ XR

        static readonly string[] AndroidFeatures =
        {
            "PICOFeature", "PassthroughFeature", "HandTracking", "HandInteractionProfile",
        };

        static readonly string[] DesktopFeatures =
        {
            "HandTracking", "HandInteractionProfile",
        };

        static void ConfigureXR()
        {
            try
            {
                Type perTargetType = FindType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget");
                Type generalType = FindType("UnityEngine.XR.Management.XRGeneralSettings");
                Type metadataStore = FindType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore");
                if (perTargetType == null || generalType == null || metadataStore == null)
                    throw new Exception("XR Plug-in Management types not found");

                string key = (string)generalType.GetField("k_SettingsKey", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                EditorBuildSettings.TryGetConfigObject(key, out UnityEngine.Object perTarget);
                if (perTarget == null)
                {
                    Directory.CreateDirectory("Assets/XR");
                    perTarget = ScriptableObject.CreateInstance(perTargetType);
                    AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                    EditorBuildSettings.AddConfigObject(key, perTarget, true);
                }

                foreach (var group in new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone })
                {
                    if (!(bool)Call(perTarget, "HasSettingsForBuildTarget", group)) Call(perTarget, "CreateDefaultSettingsForBuildTarget", group);
                    if (!(bool)Call(perTarget, "HasManagerSettingsForBuildTarget", group)) Call(perTarget, "CreateDefaultManagerSettingsForBuildTarget", group);
                    object general = Call(perTarget, "SettingsForBuildTarget", group);
                    SetMember(general, "InitManagerOnStart", true);
                    object manager = GetMember(general, "AssignedSettings") ?? GetMember(general, "Manager");
                    bool ok = (bool)Call(metadataStore, "AssignLoader", manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group);
                    Debug.Log($"[Isyarat] OpenXR loader for {group}: {(ok ? "assigned" : "already assigned or not available")}");
                }
                EditorUtility.SetDirty(perTarget);
                AssetDatabase.SaveAssets();

                EnableOpenXRFeatures(BuildTargetGroup.Android, AndroidFeatures, TurnOffForPico);
                EnableOpenXRFeatures(BuildTargetGroup.Standalone, DesktopFeatures, IsMetaType);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Isyarat] Pengaturan XR otomatis tidak selesai (" + (e.InnerException ?? e).Message + ").\nLakukan manual: Project Settings > XR Plug-in Management > tab Android: centang OpenXR dan grup fitur 'PICO XR'; lalu di OpenXR: centang 'PICO Support', 'OpenXR Passthrough', 'Hand Tracking Subsystem', dan tambahkan profil 'Hand Interaction'.");
            }
        }

        static void EnableOpenXRFeatures(BuildTargetGroup group, string[] wanted, Func<Type, bool> turnOff)
        {
            Type settingsType = FindType("UnityEngine.XR.OpenXR.OpenXRSettings");
            Type helpers = FindType("UnityEditor.XR.OpenXR.Features.FeatureHelpers");
            if (settingsType == null) throw new Exception("OpenXR package not found");
            if (helpers != null) Call(helpers, "RefreshFeatures", group);
            object settings = Call(settingsType, "GetSettingsForBuildTargetGroup", group);
            if (settings == null) throw new Exception("No OpenXR settings for " + group);
            var getFeatures = settings.GetType().GetMethods().First(m => m.Name == "GetFeatures" && !m.IsGenericMethod && m.GetParameters().Length == 0);
            var features = (Array)getFeatures.Invoke(settings, null);
            var enabled = new List<string>();
            var disabled = new List<string>();
            var available = new List<string>();
            foreach (var f in features)
            {
                string name = f.GetType().Name;
                available.Add(name);
                if (wanted.Contains(name))
                {
                    SetMember(f, "enabled", true);
                    enabled.Add(name);
                }
                else if (turnOff(f.GetType()) && (bool)GetMember(f, "enabled"))
                {
                    SetMember(f, "enabled", false);
                    disabled.Add(name);
                }
                EditorUtility.SetDirty((UnityEngine.Object)f);
            }
            if (disabled.Count > 0) Debug.Log($"[Isyarat] OpenXR {group}: turned off {string.Join(", ", disabled)}");
            EditorUtility.SetDirty((UnityEngine.Object)settings);
            Debug.Log($"[Isyarat] OpenXR {group}: enabled {string.Join(", ", enabled)}\n(available: {string.Join(", ", available)})");
            var missing = wanted.Where(w => !enabled.Contains(w) && !w.Contains("Controller")).ToList();
            if (missing.Count > 0) Debug.LogWarning($"[Isyarat] OpenXR {group}: not found, check by hand if needed: {string.Join(", ", missing)}");
        }

        // ------------------------------------------------------------------ materials

        static bool UsingUrp => GraphicsSettings.defaultRenderPipeline != null && Shader.Find("Universal Render Pipeline/Lit") != null;

        static Material Mat(string name, Color color, bool unlit = false, bool transparent = false)
        {
            Directory.CreateDirectory(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            bool urp = UsingUrp;
            Shader shader = urp
                ? Shader.Find(unlit || transparent ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")
                : Shader.Find(transparent ? "Sprites/Default" : unlit ? "Unlit/Color" : "Standard");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (transparent && urp)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            if (urp && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ scene

        [MenuItem("Isyarat/2 · Bangun adegan pelajaran", priority = 21)]
        public static void BuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));

            var M = new
            {
                floor = Mat("Floor", new Color(0.78f, 0.74f, 0.68f)),
                wall = Mat("Wall", new Color(0.93f, 0.92f, 0.88f)),
                wood = Mat("Wood", new Color(0.55f, 0.40f, 0.27f)),
                boardSurface = Mat("WhiteboardSurface", new Color(0.97f, 0.97f, 0.97f)),
                metal = Mat("WhiteboardFrame", new Color(0.62f, 0.64f, 0.67f)),
                robe = Mat("LintangRobe", new Color(0.16f, 0.45f, 0.47f)),
                skin = Mat("LintangFace", new Color(0.80f, 0.62f, 0.47f)),
                scarf = Mat("LintangScarf", new Color(0.86f, 0.62f, 0.18f)),
                dark = Mat("Dark", new Color(0.12f, 0.12f, 0.14f)),
                lintangHand = Mat("LintangHand", new Color(0.80f, 0.62f, 0.47f)),
                lintangHandBone = Mat("LintangHandBone", new Color(0.72f, 0.55f, 0.42f)),
                ghost = Mat("GhostHand", new Color(0.30f, 0.85f, 1.00f, 0.45f), transparent: true),
                joint = Mat("LearnerJoint", new Color(1f, 1f, 1f), unlit: true),
                bone = Mat("LearnerBone", new Color(0.82f, 0.86f, 0.9f), unlit: true),
                highlight = Mat("Highlight", new Color(1.00f, 0.55f, 0.10f), unlit: true),
                button = Mat("Button", new Color(0.16f, 0.27f, 0.45f)),
                panel = Mat("Panel", new Color(0.10f, 0.12f, 0.16f)),
                placeholder = Mat("Placeholder", new Color(0.7f, 0.7f, 0.72f)),
            };

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.64f, 0.68f);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // --- XR Origin with head camera -------------------------------------------------------
            var originGo = new GameObject("XR Origin");
            var origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f); // transparent for passthrough; PassthroughController sets the virtual-room colour when needed
            camGo.AddComponent<AudioListener>();
            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("Head Position", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("Head Rotation", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction("Head Tracking State", InputActionType.Value, "<XRHMD>/trackingState", expectedControlType: "Integer"));
            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            var rig = originGo.AddComponent<HandRig>();
            var xrHands = originGo.AddComponent<XRHandsSource>();
            var sim = originGo.AddComponent<SimulatedHandSource>();
            var desktop = originGo.AddComponent<DesktopRig>();
            rig.headCamera = cam;
            rig.xrHands = xrHands;
            rig.simulator = sim;
            xrHands.origin = origin;
            desktop.cam = cam;
            desktop.simulator = sim;


            // --- Study corner (placed in front of the learner at start) ----------------------------
            var corner = new GameObject("Study Corner");
            var anchor = corner.AddComponent<LessonSpaceAnchor>();

            var room = new GameObject("Ruang Virtual (PICO 4 / desktop)");
            room.transform.SetParent(corner.transform, false);
            Box(room.transform, "Floor", new Vector3(0f, -0.05f, 0.5f), new Vector3(7f, 0.1f, 7f), M.floor);
            Box(room.transform, "Wall Front", new Vector3(0f, 1.5f, 3.4f), new Vector3(7f, 3f, 0.1f), M.wall);
            Box(room.transform, "Wall Back", new Vector3(0f, 1.5f, -3f), new Vector3(7f, 3f, 0.1f), M.wall);
            Box(room.transform, "Wall Left", new Vector3(-3.5f, 1.5f, 0.2f), new Vector3(0.1f, 3f, 6.5f), M.wall);
            Box(room.transform, "Wall Right", new Vector3(3.5f, 1.5f, 0.2f), new Vector3(0.1f, 3f, 6.5f), M.wall);

            // Dr. Lintang
            var lintangGo = new GameObject("Dr. Lintang");
            lintangGo.transform.SetParent(corner.transform, false);
            lintangGo.transform.localPosition = new Vector3(0f, 0f, 1.5f);
            lintangGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var body = new GameObject("Body").transform;
            body.SetParent(lintangGo.transform, false);
            Shape(body, PrimitiveType.Capsule, "Robe", new Vector3(0f, 0.62f, 0f), new Vector3(0.44f, 0.62f, 0.32f), M.robe);
            Shape(body, PrimitiveType.Cylinder, "Scarf", new Vector3(0f, 1.2f, 0f), new Vector3(0.24f, 0.03f, 0.22f), M.scarf);
            Shape(body, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.42f, 0f), new Vector3(0.22f, 0.25f, 0.22f), M.skin);
            Shape(body, PrimitiveType.Sphere, "Hair", new Vector3(0f, 1.49f, -0.02f), new Vector3(0.235f, 0.17f, 0.23f), M.dark);
            Shape(body, PrimitiveType.Sphere, "Glasses L", new Vector3(-0.045f, 1.44f, 0.1f), Vector3.one * 0.045f, M.dark);
            Shape(body, PrimitiveType.Sphere, "Glasses R", new Vector3(0.045f, 1.44f, 0.1f), Vector3.one * 0.045f, M.dark);
            var eyes = new GameObject("Eyes (demonstration anchor)").transform;
            eyes.SetParent(body, false);
            eyes.localPosition = new Vector3(0f, 1.44f, 0.1f);
            var caption = WorldUI.CreateText(lintangGo.transform, "Caption", new Vector3(0f, 1.82f, 0f), new Vector2(0.95f, 0.16f), 54,
                TextAnchor.MiddleCenter, Color.white, "…", new Color(0.08f, 0.1f, 0.14f, 0.82f));
            caption.canvas.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var lintangHandsGo = new GameObject("Demonstration Hand");
            lintangHandsGo.transform.SetParent(lintangGo.transform, false);
            var lintangView = MakeHandView(lintangHandsGo, M.lintangHand, M.lintangHandBone, M.highlight, 0.011f, 0.008f, null);
            var lintangDemo = lintangHandsGo.AddComponent<DemoHandPlayer>();
            lintangDemo.view = lintangView;
            lintangDemo.signerHead = eyes;

            var lintang = lintangGo.AddComponent<LintangCharacter>();
            lintang.caption = caption;
            lintang.body = body;
            lintang.eyes = eyes;
            lintang.demonstration = lintangDemo;
            var brain = lintangGo.AddComponent<LintangBrain>();

            // Whiteboard (placeholder until the GA3 generated whiteboard is imported)
            var boardGo = new GameObject("Whiteboard");
            boardGo.transform.SetParent(corner.transform, false);
            boardGo.transform.localPosition = new Vector3(0.95f, 0f, 1.7f);
            boardGo.transform.localRotation = Quaternion.Euler(0f, Mathf.Atan2(0.95f, 1.7f) * Mathf.Rad2Deg, 0f);
            var placeholder = new GameObject("Placeholder board");
            placeholder.transform.SetParent(boardGo.transform, false);
            Box(placeholder.transform, "Frame", new Vector3(0f, 1.42f, 0.012f), new Vector3(1.36f, 0.9f, 0.03f), M.metal);
            Box(placeholder.transform, "Surface", new Vector3(0f, 1.42f, -0.004f), new Vector3(1.3f, 0.84f, 0.01f), M.boardSurface);
            Box(placeholder.transform, "Leg L", new Vector3(-0.6f, 0.5f, 0.02f), new Vector3(0.04f, 1.0f, 0.04f), M.metal);
            Box(placeholder.transform, "Leg R", new Vector3(0.6f, 0.5f, 0.02f), new Vector3(0.04f, 1.0f, 0.04f), M.metal);
            var board = boardGo.AddComponent<Whiteboard>();
            var ink = new Color(0.1f, 0.12f, 0.18f);
            board.wordText = WorldUI.CreateText(boardGo.transform, "Word", new Vector3(0f, 1.66f, -0.02f), new Vector2(1.2f, 0.24f), 120, TextAnchor.MiddleCenter, ink, "Isyarat", null, FontStyle.Bold);
            board.howToText = WorldUI.CreateText(boardGo.transform, "How to", new Vector3(0f, 1.46f, -0.02f), new Vector2(1.2f, 0.16f), 46, TextAnchor.MiddleCenter, ink, "");
            board.statusText = WorldUI.CreateText(boardGo.transform, "Status", new Vector3(0f, 1.27f, -0.02f), new Vector2(1.2f, 0.12f), 58, TextAnchor.MiddleCenter, new Color(0.12f, 0.35f, 0.75f), "", null, FontStyle.Bold);
            board.footerText = WorldUI.CreateText(boardGo.transform, "Footer", new Vector3(0f, 1.07f, -0.02f), new Vector2(1.22f, 0.08f), 26, TextAnchor.MiddleCenter, new Color(0.35f, 0.37f, 0.4f), "");
            var genSlot = new GameObject("GA3 generated whiteboard slot");
            genSlot.transform.SetParent(boardGo.transform, false);
            genSlot.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            PlaceModel(genSlot.transform, new[] { "gen_fitted", "whiteboard", "gen_" }, fitWidth: 1.4f, placeholder);

            // Side table with the GA3 scanned prop
            var table = new GameObject("Side table");
            table.transform.SetParent(corner.transform, false);
            table.transform.localPosition = new Vector3(-0.95f, 0f, 1.4f);
            Box(table.transform, "Top", new Vector3(0f, 0.72f, 0f), new Vector3(0.7f, 0.04f, 0.5f), M.wood);
            Box(table.transform, "Base", new Vector3(0f, 0.36f, 0f), new Vector3(0.08f, 0.72f, 0.08f), M.wood);
            var scanSlot = new GameObject("GA3 scanned prop slot");
            scanSlot.transform.SetParent(table.transform, false);
            scanSlot.transform.localPosition = new Vector3(0f, 0.74f, 0f);
            var scanPlaceholder = Box(scanSlot.transform, "Placeholder (replace with scan)", new Vector3(0f, 0.08f, 0f), new Vector3(0.16f, 0.16f, 0.16f), M.placeholder);
            PlaceModel(scanSlot.transform, new[] { "scan_fitted", "scan" }, fitWidth: 0f, scanPlaceholder);

            // Control panel (pressed with a fingertip)
            var panelGo = new GameObject("Control Panel");
            panelGo.transform.SetParent(corner.transform, false);
            Vector3 panelPos = new Vector3(-0.3f, 1.0f, 0.42f);
            panelGo.transform.localPosition = panelPos;
            panelGo.transform.localRotation = Quaternion.LookRotation(panelPos - new Vector3(0f, 1.6f, 0f), Vector3.up);
            Box(panelGo.transform, "Backing", new Vector3(0f, 0f, 0.02f), new Vector3(0.31f, 0.21f, 0.008f), M.panel);
            PokeButton Btn(string id, string text, float x, float y) => Button(panelGo.transform, id, text, new Vector3(x, y, 0f), M.button);
            var showAgain = Btn("show_again", "Ulangi contoh", -0.072f, 0.07f);
            var ready = Btn("ready", "Saya siap", 0.072f, 0.07f);
            var rest = Btn("rest", "Istirahat", -0.072f, 0.0f);
            var recenter = Btn("recenter", "Posisikan ulang", 0.072f, 0.0f);
            var skip = Btn("skip", "Lewati", -0.072f, 0.07f);
            var cont = Btn("continue", "Lanjut", 0.072f, 0.07f);
            var recordRef = Btn("record_reference", "Rekam ref", 0f, -0.07f);

            // Learner hands + ghost hand
            var handsGo = new GameObject("Learner Hands");
            HandView LearnerView(string n)
            {
                var g = new GameObject(n);
                g.transform.SetParent(handsGo.transform, false);
                return MakeHandView(g, M.joint, M.bone, M.highlight, 0.008f, 0.0055f, null);
            }
            var leftView = LearnerView("Left");
            var rightView = LearnerView("Right");

            var ghostGo = new GameObject("Tangan Bayangan (di samping tangan Anda)");
            var ghostView = MakeHandView(ghostGo, M.ghost, M.ghost, M.ghost, 0.009f, 0.0065f, GhostSkinMaterial());
            var ghost = ghostGo.AddComponent<DemoHandPlayer>();
            ghost.view = ghostView;

            // Passthrough
            var ptGo = new GameObject("Passthrough");
            var pt = ptGo.AddComponent<PassthroughController>();
            pt.xrCamera = cam;
            pt.virtualRoom = room;

            // Lesson
            var lessonGo = new GameObject("Lesson");
            var lesson = lessonGo.AddComponent<LessonController>();
            lesson.rig = rig;
            lesson.lintang = lintang;
            lesson.brain = brain;
            lesson.board = board;
            lesson.ghostDemo = ghost;
            lesson.leftHandView = leftView;
            lesson.rightHandView = rightView;
            lesson.lessonSpace = anchor;
            lesson.passthrough = pt;
            lesson.showAgainButton = showAgain;
            lesson.readyButton = ready;
            lesson.restButton = rest;
            lesson.recenterButton = recenter;
            lesson.skipButton = skip;
            lesson.continueButton = cont;
            lesson.recordReferenceButton = recordRef;
            sim.lesson = lesson;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Isyarat] Lesson scene built: " + ScenePath + ". Press Play to try it with the desktop simulator (Space = sign correctly).");
        }

        // ------------------------------------------------------------------ hand models

        /// <summary>
        /// The rigged hand model, if one is in the project: "Free Pack - VR Hands" (PolyOne, Asset Store), or any prefab
        /// whose bones follow the same names (J_Left_Hand, J_Right_Hand, J_Left_HandIndex1, ...).
        /// </summary>
        public static GameObject FindHandModel()
        {
            GameObject fallback = null;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/")) continue;
                if (Path.GetFileNameWithoutExtension(path).StartsWith("Free Pack - VR Hands"))
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (fallback == null && path.IndexOf("hand", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (go != null && go.GetComponentsInChildren<Transform>(true).Any(t => t.name == "J_Left_Hand") &&
                        go.GetComponentsInChildren<Transform>(true).Any(t => t.name == "J_Right_Hand"))
                        fallback = go;
                }
            }
            return fallback;
        }

        static Material GhostSkinMaterial() => Mat("GhostHandSkin", new Color(0.30f, 0.85f, 1.00f, 0.40f), transparent: true);

        /// <summary>A rigged hand when the hand model is in the project, otherwise the stick-and-ball skeleton.</summary>
        static HandView MakeHandView(GameObject go, Material joint, Material bone, Material highlight, float jointRadius, float boneRadius, Material skinOverride)
        {
            GameObject model = FindHandModel();
            if (model != null)
            {
                var rigged = go.AddComponent<RiggedHandView>();
                rigged.handPrefab = model;
                rigged.overrideMaterial = skinOverride;
                rigged.highlightMaterial = highlight;
                return rigged;
            }
            var v = go.AddComponent<HandSkeletonView>();
            v.jointMaterial = joint;
            v.boneMaterial = bone;
            v.highlightMaterial = highlight;
            v.jointRadius = jointRadius;
            v.boneRadius = boneRadius;
            return v;
        }

        /// <summary>
        /// Swaps every stick-and-ball hand in the open scene for the rigged hand model, keeping the rest of the
        /// scene as it is (undoable). The ghost hand gets a see-through material.
        /// </summary>
        [MenuItem("Isyarat/Pakai model VR Hands di adegan yang terbuka", priority = 25)]
        public static void UseHandModelInOpenScene()
        {
            GameObject model = FindHandModel();
            if (model == null)
            {
                EditorUtility.DisplayDialog("Isyarat", "No hand model found. Import 'Free Pack - VR Hands' from the Asset Store (or a prefab with bones named J_Left_Hand / J_Right_Hand) first.", "OK");
                return;
            }
            Material ghostSkin = GhostSkinMaterial();
            Material highlight = Mat("Highlight", new Color(1.00f, 0.55f, 0.10f), unlit: true);
            var scene = SceneManager.GetActiveScene();
            var inScene = Resources.FindObjectsOfTypeAll<HandSkeletonView>()
                .Where(v => !EditorUtility.IsPersistent(v) && v.gameObject.scene == scene).ToList();
            var players = Resources.FindObjectsOfTypeAll<DemoHandPlayer>().Where(d => !EditorUtility.IsPersistent(d) && d.gameObject.scene == scene).ToList();
            var lessons = Resources.FindObjectsOfTypeAll<LessonController>().Where(l => !EditorUtility.IsPersistent(l) && l.gameObject.scene == scene).ToList();

            Undo.SetCurrentGroupName("Use VR Hands model");
            int swapped = 0;
            foreach (var old in inScene)
            {
                bool ghost = old.jointMaterial != null && old.jointMaterial.name.StartsWith("GhostHand");
                var rigged = Undo.AddComponent<RiggedHandView>(old.gameObject);
                rigged.handPrefab = model;
                rigged.overrideMaterial = ghost ? ghostSkin : null;
                rigged.highlightMaterial = highlight;
                foreach (var d in players)
                    if (d.view == old) { Undo.RecordObject(d, "Use VR Hands model"); d.view = rigged; }
                foreach (var l in lessons)
                {
                    if (l.leftHandView == old) { Undo.RecordObject(l, "Use VR Hands model"); l.leftHandView = rigged; }
                    if (l.rightHandView == old) { Undo.RecordObject(l, "Use VR Hands model"); l.rightHandView = rigged; }
                }
                Undo.DestroyObjectImmediate(old);
                swapped++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (swapped > 0) EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Isyarat] Replaced {swapped} hand(s) with '{model.name}' in {scene.name} and saved the scene (Edit > Undo reverts it).");
        }

        static GameObject Shape(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            var col = go.GetComponent<Collider>();
            if (col) UnityEngine.Object.DestroyImmediate(col);
            return go;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material m)
            => Shape(parent, PrimitiveType.Cube, name, pos, scale, m);

        static PokeButton Button(Transform panel, string id, string text, Vector3 pos, Material m)
        {
            var go = new GameObject("Button " + text);
            go.transform.SetParent(panel, false);
            go.transform.localPosition = pos;
            var b = go.AddComponent<PokeButton>();
            b.id = id;
            b.size = new Vector2(0.13f, 0.055f);
            var face = GameObject.CreatePrimitive(PrimitiveType.Cube); // keeps its collider for mouse clicks
            face.name = "Face";
            face.transform.SetParent(go.transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, 0.006f);
            face.transform.localScale = new Vector3(b.size.x, b.size.y, 0.012f);
            face.GetComponent<Renderer>().sharedMaterial = m;
            b.face = face.GetComponent<Renderer>();
            b.label = WorldUI.CreateText(go.transform, "Label", new Vector3(0f, 0f, -0.002f), b.size, 30, TextAnchor.MiddleCenter, Color.white, text);
            b.SetLabel(text);
            return b;
        }

        /// <summary>Puts the first model in Assets/Isyarat/Models whose file name contains one of the keys into the slot.</summary>
        static void PlaceModel(Transform slot, string[] keys, float fitWidth, GameObject placeholder)
        {
            if (!AssetDatabase.IsValidFolder(ModelFolder)) return;
            var paths = AssetDatabase.FindAssets("t:GameObject", new[] { ModelFolder }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            string path = null;
            foreach (var key in keys)
            {
                path = paths.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(key));
                if (path != null) break;
            }
            if (path == null) return;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, slot);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                if (fitWidth > 0f && Mathf.Max(b.size.x, b.size.z) > 1e-3f)
                {
                    float s = fitWidth / Mathf.Max(b.size.x, b.size.z);
                    instance.transform.localScale *= s;
                    b = renderers[0].bounds;
                    foreach (var r in renderers) b.Encapsulate(r.bounds);
                }
                // stand it on the slot
                instance.transform.position += new Vector3(slot.position.x - b.center.x, slot.position.y - b.min.y, slot.position.z - b.center.z);
            }
            if (placeholder) placeholder.SetActive(false);
            Debug.Log($"[Isyarat] Placed model {path} in '{slot.name}'.");
        }

        // ------------------------------------------------------------------ build

        [MenuItem("Isyarat/3 · Build APK untuk PICO", priority = 22)]
        public static void BuildApk()
        {
            if (!File.Exists(ScenePath)) BuildScene();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Directory.CreateDirectory("Builds");
            const string apk = "Builds/Isyarat_PICO.apk";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = apk,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            Debug.Log($"[Isyarat] Build {report.summary.result}: {apk} ({report.summary.totalSize / 1048576UL} MB). Pasang dengan: adb install -r {apk}");
        }

        [MenuItem("Isyarat/Buka folder log sesi dan referensi", priority = 40)]
        public static void OpenDataFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);

        // ------------------------------------------------------------------ reflection helpers

        static readonly Dictionary<string, string> KnownAssemblies = new Dictionary<string, string>
        {
            { "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset", "Unity.RenderPipelines.Universal.Runtime" },
            { "UnityEngine.Rendering.Universal.UniversalRendererData", "Unity.RenderPipelines.Universal.Runtime" },
            { "UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget", "Unity.XR.Management.Editor" },
            { "UnityEngine.XR.Management.XRGeneralSettings", "Unity.XR.Management" },
            { "UnityEditor.XR.Management.Metadata.XRPackageMetadataStore", "Unity.XR.Management.Editor" },
            { "Unity.XR.OpenXR.Features.PICOSupport.PICOProjectSetting", "Unity.XR.OpenXR.Features.PICOSupport" },
            { "UnityEngine.XR.OpenXR.OpenXRSettings", "Unity.XR.OpenXR" },
            { "UnityEditor.XR.OpenXR.Features.FeatureHelpers", "Unity.XR.OpenXR.Editor" },
        };

        static Type FindType(string fullName)
        {
            if (KnownAssemblies.TryGetValue(fullName, out string asm))
            {
                var t = Type.GetType(fullName + ", " + asm, false);
                if (t != null) return t;
            }
            // Fallback for types that moved assembly: search Unity's type cache.
            return TypeCache.GetTypesDerivedFrom<UnityEngine.Object>().FirstOrDefault(t => t.FullName == fullName);
        }

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        static object Call(object target, string method, params object[] args)
        {
            Type t = target as Type ?? target.GetType();
            object instance = target is Type ? null : target;
            var m = t.GetMethods(Any).FirstOrDefault(x => x.Name == method && !x.IsGenericMethod && x.GetParameters().Length == args.Length);
            if (m == null) throw new MissingMethodException(t.Name, method);
            return m.Invoke(instance, args);
        }

        static object GetMember(object target, string name)
        {
            var t = target.GetType();
            var p = t.GetProperty(name, Any);
            if (p != null) return p.GetValue(target);
            var f = t.GetField(name, Any);
            return f?.GetValue(target);
        }

        static void SetMember(object target, string name, object value)
        {
            var t = target.GetType();
            var p = t.GetProperty(name, Any);
            if (p != null && p.CanWrite) { p.SetValue(target, value); return; }
            var f = t.GetField(name, Any);
            if (f != null) f.SetValue(target, value);
        }
    }
}

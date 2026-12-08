// ---------------------------------------------------------------------------
//  S28 포스트프로세싱 실습 자동 구성 / Inspector 캡처 / Game 뷰 녹화
//  메뉴: CG > S28 1. Profile·Local Volume 만들기
//        CG > S28 2. Inspector 캡처
//        CG > S28 3. Game 뷰 녹화 (Post Processing 끔 → 켬, 정자 밖 → 안)
//  결과: 프로젝트 폴더/S28_Output (Assets 밖)
//  값은 슬라이드 표를 그대로 따른다. "(그대로)"인 값은 체크하지 않고 기본값으로 둔다.
// ---------------------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

public static class S28Setup
{
    const string DIR       = "Assets/S28";
    const string SRC_LAND  = "Assets/S27/S27_Landscape.unity";
    const string DST_LAND  = DIR + "/S28_Landscape.unity";
    const string PROFILE   = DIR + "/S28_Profile.asset";
    const string LPROFILE  = DIR + "/S28_Local_Profile.asset";
    const string OUT_DIR   = "S28_Output";
    const string VIDEO     = "S28_PostProcessing";
    const string MARK_BUILD = DIR + "/.runbuild";
    const string MARK_PREV  = DIR + "/.runpreview";   // 내용: 카메라 경로 (없으면 기본)
    const string MARK_CAP   = DIR + "/.runcapture";
    const string MARK_REC   = DIR + "/.runrecord";
    const string PATH_FILE  = DIR + "/S28_CameraPath.txt"; // 줄: start px py pz / end px py pz / target tx ty tz
    const string FLAG_REC  = "S28.PendingRecord";

    static string log = "";
    static void L(string s) { log += s + "\n"; Debug.Log("[S28] " + s); }
    static void Flush(string file) { Directory.CreateDirectory(OUT_DIR); File.WriteAllText(Path.Combine(OUT_DIR, file), log); }

    [DidReloadScripts]
    static void AutoRun()
    {
        if (File.Exists(MARK_BUILD)) { File.Delete(MARK_BUILD); EditorApplication.delayCall += () => { Build(); }; return; }
        if (File.Exists(MARK_PREV))  { File.Delete(MARK_PREV);  EditorApplication.delayCall += Preview; return; }
        if (File.Exists(MARK_CAP))   { File.Delete(MARK_CAP);   EditorApplication.delayCall += Capture; return; }
        if (File.Exists(MARK_REC))   { File.Delete(MARK_REC);   EditorApplication.delayCall += Record; return; }
        if (File.Exists(DIR + "/.runcands")) { var t = File.ReadAllText(DIR + "/.runcands"); File.Delete(DIR + "/.runcands"); EditorApplication.delayCall += () => Cands(t); return; }
    }

    static void Cands(string text)
    {
        log = "";
        try
        {
            if (SceneManager.GetActiveScene().path != DST_LAND) EditorSceneManager.OpenScene(DST_LAND, OpenSceneMode.Single);
            var main = Find("Main Camera").GetComponent<Camera>();
            var p0 = main.transform.position; var r0 = main.transform.rotation;
            var others = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c != main && c.enabled).ToList();
            foreach (var c in others) c.enabled = false;
            int i = 0;
            foreach (var line in text.Split('\n'))
            {
                var f = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 6) continue;
                i++;
                var p = new Vector3(P(f[0]), P(f[1]), P(f[2])); var t = new Vector3(P(f[3]), P(f[4]), P(f[5]));
                main.transform.SetPositionAndRotation(p, Quaternion.LookRotation(t - p));
                Snap(main, Path.Combine(OUT_DIR, "_cand_" + i + ".png"), 640, 360);
                L("후보 " + i + ": " + line.Trim());
            }
            main.transform.SetPositionAndRotation(p0, r0);
            foreach (var c in others) c.enabled = true;
        }
        catch (Exception ex) { L("오류: " + ex); }
        Flush("_cands_log.txt");
    }

    // =====================================================================
    //  1. Profile · Local Volume
    // =====================================================================
    [MenuItem("CG/S28 1. Profile·Local Volume 만들기", false, 40)]
    public static void BuildMenu() { Build(); }

    static T Add<T>(VolumeProfile p) where T : VolumeComponent
    {
        var c = p.Add<T>(false);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }

    static VolumeProfile NewProfile(string path)
    {
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);
        return p;
    }

    static Color Srgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

    static bool Build()
    {
        log = "";
        try
        {
            if (EditorApplication.isPlaying) { L("Play 중에는 실행할 수 없습니다."); return false; }
            if (!AssetDatabase.IsValidFolder(DIR)) AssetDatabase.CreateFolder("Assets", "S28");

            // 씬: S27_Landscape -> Save As S28_Landscape
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            if (!File.Exists(DST_LAND))
            {
                var s = EditorSceneManager.OpenScene(SRC_LAND, OpenSceneMode.Single);
                EditorSceneManager.SaveScene(s, DST_LAND, false);
                L("Save As: " + SRC_LAND + " -> " + DST_LAND);
            }
            if (SceneManager.GetActiveScene().path != DST_LAND) EditorSceneManager.OpenScene(DST_LAND, OpenSceneMode.Single);

            // ---- S28_Profile ----
            var gp = NewProfile(PROFILE);

            var bloom = Add<Bloom>(gp);
            bloom.threshold.Override(1f);
            bloom.intensity.Override(1f);
            // Scatter 0.7, Tint 흰색: 그대로

            var tone = Add<Tonemapping>(gp);
            tone.mode.Override(TonemappingMode.ACES);

            var ca = Add<ColorAdjustments>(gp);
            ca.contrast.Override(15f);
            ca.colorFilter.Override(Srgb(200, 220, 255).linear);   // HDR 색 칸: 선형값으로 저장, Inspector에는 200,220,255로 보임
            ca.saturation.Override(-15f);
            ca.postExposure.Override(0.5f);                        // 슬라이드: 장면이 너무 어두우면 Post Exposure 0.5

            var vig = Add<Vignette>(gp);
            vig.intensity.Override(0.35f);
            vig.smoothness.Override(0.4f);
            // Color 검정, Center (0.5,0.5), Rounded 끔: 그대로

            var dof = Add<DepthOfField>(gp);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(8f);
            dof.gaussianEnd.Override(20f);
            dof.gaussianMaxRadius.Override(1f);

            var wb = Add<WhiteBalance>(gp);
            wb.temperature.Override(-20f);

            var st = Add<SplitToning>(gp);
            st.shadows.Override(Srgb(70, 110, 160));
            st.highlights.Override(Srgb(255, 170, 90));

            var fg = Add<FilmGrain>(gp);
            fg.type.Override(FilmGrainLookup.Medium1);
            fg.intensity.Override(0.3f);

            var chr = Add<ChromaticAberration>(gp);
            chr.intensity.Override(0.2f);

            var mb = Add<MotionBlur>(gp);
            mb.intensity.Override(0.4f);

            EditorUtility.SetDirty(gp);
            L("S28_Profile: Bloom, Tonemapping, Color Adjustments, Vignette, Depth of Field, White Balance, Split Toning, Film Grain, Chromatic Aberration, Motion Blur");

            // ---- S28_Local_Profile ----
            var lp = NewProfile(LPROFILE);
            var lca = Add<ColorAdjustments>(lp);
            lca.colorFilter.Override(Srgb(255, 210, 170).linear);
            lca.postExposure.Override(0.3f);
            EditorUtility.SetDirty(lp);
            AssetDatabase.SaveAssets();

            // ---- Global Volume ----
            var gvGo = Find("Global Volume");
            if (gvGo == null) { gvGo = new GameObject("Global Volume"); gvGo.AddComponent<Volume>().isGlobal = true; }
            var gv = gvGo.GetComponent<Volume>();
            gv.enabled = true; gv.isGlobal = true; gv.weight = 1f; gv.priority = 0f;
            gv.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PROFILE);
            L("Global Volume Profile = S28_Profile");

            // ---- Main Camera ----
            var main = Find("Main Camera")?.GetComponent<Camera>();
            if (main != null)
            {
                var d = main.GetUniversalAdditionalCameraData();
                d.renderPostProcessing = true;
                L("Main Camera Post Processing 켬, HDR=" + main.allowHDR + ", 위치 " + main.transform.position);
            }

            // ---- Pavilion Volume (Box Volume) ----
            var old = Find("Pavilion Volume"); if (old != null) Object.DestroyImmediate(old);
            var pav = Find("Pavilion");
            Bounds pb = new Bounds(Vector3.zero, Vector3.one * 4);
            if (pav != null)
            {
                var rs = pav.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0) { pb = rs[0].bounds; foreach (var r in rs) pb.Encapsulate(r.bounds); }
                L("Pavilion bounds center " + pb.center + " size " + pb.size);
            }
            else L("Pavilion 없음");
            var pvGo = new GameObject("Pavilion Volume");
            pvGo.transform.position = pb.center;
            pvGo.transform.localScale = pb.size;
            var box = pvGo.AddComponent<BoxCollider>(); box.isTrigger = true;
            var pv = pvGo.AddComponent<Volume>();
            pv.isGlobal = false; pv.blendDistance = 3f; pv.priority = 1f; pv.weight = 1f;
            pv.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(LPROFILE);
            L("Pavilion Volume: Local, Blend Distance 3, Priority 1, Profile S28_Local_Profile");

            // 다른 카메라 정보
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                L("카메라: " + c.name + " enabled=" + c.enabled + " active=" + c.gameObject.activeInHierarchy + " depth=" + c.depth + " pos " + c.transform.position);
            var sc = Find("S27_ShotCamera");
            if (sc != null) L("S27_ShotCamera pos " + sc.transform.position + " fwd " + sc.transform.forward);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            L("씬 저장");

            DefaultPath(pb);
            Flush("_log_1.txt");
            Preview();
            return true;
        }
        catch (Exception e) { L("오류: " + e); Flush("_log_1.txt"); return false; }
    }

    static GameObject Find(string name)
    {
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        return null;
    }

    // =====================================================================
    //  카메라 경로
    // =====================================================================
    static void DefaultPath(Bounds pb)
    {
        if (File.Exists(PATH_FILE)) return;
        var sc = Find("S27_ShotCamera");
        Vector3 end = sc != null ? sc.transform.position : pb.center + Vector3.back * 2f;
        Vector3 target = new Vector3(pb.center.x, pb.min.y + 1.4f, pb.center.z);
        var dir = end - target; dir.y = 0; dir.Normalize();
        float r = Mathf.Max(pb.extents.x, pb.extents.z) + 7f;
        Vector3 start = target + dir * r + Vector3.up * 1.6f;
        WritePath(start, end, target);
    }

    static void WritePath(Vector3 s, Vector3 e, Vector3 t)
    {
        string F(Vector3 v) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1} {2}", v.x, v.y, v.z);
        File.WriteAllText(PATH_FILE, "start " + F(s) + "\nend " + F(e) + "\ntarget " + F(t) + "\n");
    }

    static void ReadPath(out Vector3 s, out Vector3 e, out Vector3 t)
    {
        s = e = t = Vector3.zero;
        foreach (var line in File.ReadAllLines(PATH_FILE))
        {
            var f = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (f.Length < 4) continue;
            var v = new Vector3(P(f[1]), P(f[2]), P(f[3]));
            if (f[0] == "start") s = v; else if (f[0] == "end") e = v; else if (f[0] == "target") t = v;
        }
    }
    static float P(string x) => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture);

    // 시간(초, 녹화 기준) -> 카메라 자세
    const float T_OFF = 3.5f, T_HOLD = 5.5f, T_IN = 10.5f, T_END = 12f;
    static void Pose(float t, Vector3 s, Vector3 e, Vector3 tg, out Vector3 pos, out Quaternion rot)
    {
        // 0~T_HOLD: 바깥에서 정자 쪽으로 아주 천천히 다가감, T_HOLD~T_IN: 정자 안으로 들어감
        Vector3 s2 = Vector3.Lerp(s, e, 0.12f);
        if (t < T_HOLD) pos = Vector3.Lerp(s, s2, t / T_HOLD);
        else
        {
            float u = Mathf.Clamp01((t - T_HOLD) / (T_IN - T_HOLD));
            u = u * u * (3f - 2f * u);
            pos = Vector3.Lerp(s2, e, u);
        }
        rot = Quaternion.LookRotation(tg - pos, Vector3.up);
    }

    [MenuItem("CG/S28 미리보기", false, 49)]
    public static void Preview()
    {
        log = "";
        try
        {
            if (SceneManager.GetActiveScene().path != DST_LAND) EditorSceneManager.OpenScene(DST_LAND, OpenSceneMode.Single);
            ReadPath(out var s, out var e, out var tg);
            var main = Find("Main Camera").GetComponent<Camera>();
            var d = main.GetUniversalAdditionalCameraData();
            var p0 = main.transform.position; var r0 = main.transform.rotation;
            var others = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c != main && c.enabled).ToList();
            foreach (var c in others) c.enabled = false;
            Directory.CreateDirectory(OUT_DIR);
            var times = new[] { 1f, 4f, 7f, 8.5f, 11f };
            for (int i = 0; i < times.Length; i++)
            {
                Pose(times[i], s, e, tg, out var pos, out var rot);
                main.transform.SetPositionAndRotation(pos, rot);
                d.renderPostProcessing = times[i] >= T_OFF;
                Snap(main, Path.Combine(OUT_DIR, "_prev_" + i + "_t" + times[i] + ".png"), 960, 540);
                L("t=" + times[i] + " pos " + pos + " PP " + d.renderPostProcessing);
            }
            main.transform.SetPositionAndRotation(p0, r0);
            d.renderPostProcessing = true;
            foreach (var c in others) c.enabled = true;
        }
        catch (Exception ex) { L("오류: " + ex); }
        Flush("_prev_log.txt");
    }

    static void Snap(Camera cam, string file, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
    }

    // =====================================================================
    //  2. Inspector 캡처
    // =====================================================================
    [MenuItem("CG/S28 2. Inspector 캡처", false, 41)]
    public static void Capture()
    {
        log = "";
        if (SceneManager.GetActiveScene().path != DST_LAND) EditorSceneManager.OpenScene(DST_LAND, OpenSceneMode.Single);
        var targets = new[] { "Global Volume", "Pavilion Volume" };
        var type = typeof(Editor).Assembly.GetType("UnityEditor.InspectorWindow");
        var win = ScriptableObject.CreateInstance(type) as EditorWindow;
        var res0 = Screen.currentResolution; float ppp = EditorGUIUtility.pixelsPerPoint;
        float sh = res0.height / ppp;
        win.ShowUtility();
        win.position = new Rect(60, 40, 800, Mathf.Min(1000, sh - 90));
        Directory.CreateDirectory(OUT_DIR);

        int ti = 0, page = 0, frames = 0; float lastOffset = -1;
        Selection.activeGameObject = Find(targets[0]);
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            frames++;
            win.Repaint();
            if (frames < 40) return;
            var sv = win.rootVisualElement.Q<ScrollView>();
            string name = targets[ti].Replace(" ", "");
            string file = Path.Combine(OUT_DIR, "Inspector_" + name + "_" + (page + 1) + ".png");
            L(GrabWindow(win, file) + " offset " + (sv != null ? sv.scrollOffset.y.ToString() : "-"));
            float cur = sv != null ? sv.scrollOffset.y : 0;
            bool more = sv != null && sv.verticalScroller.highValue > cur + 1f && page < 6;
            if (more)
            {
                float step = sv.contentViewport.layout.height * 0.6f;
                sv.scrollOffset = new Vector2(0, Mathf.Min(cur + step, sv.verticalScroller.highValue));
                page++; frames = 25; return;
            }
            ti++; page = 0; frames = 0;
            if (ti < targets.Length) { Selection.activeGameObject = Find(targets[ti]); return; }
            EditorApplication.update -= tick;
            win.Close();
            Flush("_capture_log.txt");
        };
        EditorApplication.update += tick;
    }

    static string GrabWindow(EditorWindow win, string file)
    {
        float ppp = EditorGUIUtility.pixelsPerPoint;
        int cw = Mathf.RoundToInt(win.position.width * 2f), ch = Mathf.RoundToInt(win.position.height * 2f);
        try
        {
            var rt = new RenderTexture(cw, ch, 0, RenderTextureFormat.ARGB32);
            if (false && InternalEditorUtility.CaptureEditorWindow(win, rt))
            {
                RenderTexture.active = rt;
                var t2 = new Texture2D(cw, ch, TextureFormat.RGB24, false);
                t2.ReadPixels(new Rect(0, 0, cw, ch), 0, 0); t2.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(file, t2.EncodeToPNG());
                Object.DestroyImmediate(t2); rt.Release(); Object.DestroyImmediate(rt);
                return "저장: " + file + " (" + cw + "x" + ch + ")";
            }
            rt.Release(); Object.DestroyImmediate(rt);
        }
        catch (Exception e) { L("CaptureEditorWindow 실패: " + e.Message); }
        Rect r = win.position;
        cw = Mathf.RoundToInt(r.width); ch = Mathf.RoundToInt(r.height);
        Color[] px = InternalEditorUtility.ReadScreenPixel(new Vector2(r.x, r.y), cw, ch);
        var tex = new Texture2D(cw, ch, TextureFormat.RGB24, false);
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return "저장(화면 읽기): " + file;
    }

    // =====================================================================
    //  3. Game 뷰 녹화
    // =====================================================================
    static RecorderController controller;
    static bool recording;
    static int startFrame;
    static double wallStart;
    static Camera recCam;
    static Vector3 pS, pE, pT;
    const float WARMUP = 9f;
    const int FPS = 30;

    [MenuItem("CG/S28 3. Game 뷰 녹화 (12초)", false, 42)]
    public static void Record()
    {
        if (SceneManager.GetActiveScene().path != DST_LAND)
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorSceneManager.OpenScene(DST_LAND, OpenSceneMode.Single);
        }
        SessionState.SetBool(FLAG_REC, true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(FLAG_REC, false)) return;
        SessionState.SetBool(FLAG_REC, false);
        Directory.CreateDirectory(OUT_DIR);
        string lg = Path.Combine(OUT_DIR, "_record_log.txt");
        File.WriteAllText(lg, "Play 시작 " + DateTime.Now.ToString("HH:mm:ss") + "\n");
        try
        {
            ReadPath(out pS, out pE, out pT);
            recCam = Camera.main ?? Find("Main Camera").GetComponent<Camera>();
            // Main Camera만 Game 뷰에 보이게, 카메라를 움직이는 스크립트는 끔
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c != recCam) c.enabled = false;
            recCam.transform.SetParent(null, true);
            foreach (var b in recCam.GetComponents<MonoBehaviour>())
                if (!(b is UniversalAdditionalCameraData)) b.enabled = false;
            var player = Find("Player");
            if (player != null) foreach (var b in player.GetComponentsInChildren<MonoBehaviour>()) b.enabled = false;
            recCam.depth = 100;
            Pose(0, pS, pE, pT, out var p0, out var r0);
            recCam.transform.SetPositionAndRotation(p0, r0);
            recCam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            RenderPipelineManager.beginCameraRendering -= OnBeginCam;
            RenderPipelineManager.beginCameraRendering += OnBeginCam;

            var cs = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "S28 PostProcessing";
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings { Codec = CoreEncoderSettings.OutputCodec.MP4, EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High };
            movie.CaptureAudio = false;
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.OutputFile = Path.GetFullPath(Path.Combine(OUT_DIR, VIDEO));
            cs.AddRecorderSettings(movie);
            cs.SetRecordModeToManual();
            cs.FrameRate = FPS;
            cs.CapFrameRate = true;
            controller = new RecorderController(cs);
            recording = false;
            wallStart = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }
        catch (Exception e) { File.AppendAllText(lg, "오류: " + e + "\n"); EditorApplication.isPlaying = false; }
    }

    static float RecTime => recording ? (Time.frameCount - startFrame) / (float)FPS : 0f;

    static void OnBeginCam(ScriptableRenderContext ctx, Camera cam)
    {
        if (cam != recCam || recCam == null) return;
        float t = RecTime;
        Pose(t, pS, pE, pT, out var p, out var r);
        recCam.transform.SetPositionAndRotation(p, r);
    }

    static void Tick()
    {
        string lg = Path.Combine(OUT_DIR, "_record_log.txt");
        if (controller == null) { EditorApplication.update -= Tick; return; }
        if (!EditorApplication.isPlaying) { Stop("Play가 중간에 끝남"); return; }
        if (!recording)
        {
            if (EditorApplication.timeSinceStartup - wallStart < WARMUP) return;
            controller.PrepareRecording();
            controller.StartRecording();
            recording = true;
            startFrame = Time.frameCount;
            wallStart = EditorApplication.timeSinceStartup;
            File.AppendAllText(lg, "녹화 시작 " + DateTime.Now.ToString("HH:mm:ss") + "\n");
            return;
        }
        float t = RecTime;
        var d = recCam.GetUniversalAdditionalCameraData();
        bool on = t >= T_OFF;
        if (d.renderPostProcessing != on) { d.renderPostProcessing = on; File.AppendAllText(lg, "Post Processing " + (on ? "켬" : "끔") + " t=" + t + "\n"); }
        if (t < T_END && EditorApplication.timeSinceStartup - wallStart < 240) return;
        Stop("녹화 끝 (" + (Time.frameCount - startFrame) + "프레임)");
    }

    static void Stop(string why)
    {
        EditorApplication.update -= Tick;
        RenderPipelineManager.beginCameraRendering -= OnBeginCam;
        if (controller != null && recording) controller.StopRecording();
        controller = null; recording = false;
        File.AppendAllText(Path.Combine(OUT_DIR, "_record_log.txt"), why + " " + DateTime.Now.ToString("HH:mm:ss") + "\n");
        EditorApplication.isPlaying = false;
    }
}
// touch 1796701819
// touch 1796701934
// touch 1796702020
// touch 1796702111
// touch 1796702201
// touch 1796702288
// touch 1796702378
// touch 1796702462

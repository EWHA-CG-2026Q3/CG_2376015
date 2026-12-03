#if S27_HAS_VFX
// ---------------------------------------------------------------------------
//  S27 VFX Graph 실습 자동 생성 / 캡처 / 녹화
//  메뉴: CG > S27 1. 먼지·반딧불 만들기
//        CG > S27 2. 그래프 창 캡처 (S27_Firefly)
//        CG > S27 3. Game 뷰 녹화 (12초)
//        CG > S27 전체 실행 (1 → 2 → 3)
//  결과: 프로젝트 폴더/S27_Output (Assets 밖)
//
//  슬라이드 표를 그대로 따른다.
//  S27_Dust  : Simple Loop 템플릿 → Rate 20, Local, Capacity 300, Bounds Manual (0,1.5,0)/(3.5,4,3.5)
//              Lifetime 8~12, Position Box (0,1.5,0)/(3,3,3) Volume, Speed Random 0~0.02,
//              Set Size 0.001~0.01(추가), Gravity 끔, Turbulence(추가) 0.1/0.5/Drag 1,
//              Size Over Life 끔, Color Over Life 흰색 + 알파 0→80→0
//  S27_Firefly: S27_Dust 복제 → Rate 0.5, Capacity 10, Lifetime 4~6, Size 0.03~0.05,
//              Set Color(추가) HDR (91,191,0) Intensity 4.7, Turbulence 0.6/0.4,
//              Additive, 알파 0,255,0,255,0,255,0
//  이 파일은 VFX Graph 편집기 내부 API를 쓰기 위해 별도 asmdef(S27.Editor.asmdef)에 들어 있다.
// ---------------------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEditor.VFX;
using UnityEditor.VFX.Block;
using UnityEditor.VFX.UI;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.VFX;
using Object = UnityEngine.Object;
using Type = System.Type;
using Transform = UnityEngine.Transform;

public static class S27Setup
{
    const string DIR       = "Assets/S27";
    const string SRC_LAND  = "Assets/S26/S26_Landscape.unity";
    const string SRC_LAND2 = "Assets/S13/S13_Landscape.unity";
    const string DST_LAND  = DIR + "/S27_Landscape.unity";
    const string DUST      = DIR + "/S27_Dust.vfx";
    const string FIREFLY   = DIR + "/S27_Firefly.vfx";
    const string OUT_DIR   = "S27_Output";
    const string SHOT_GRAPH = "S27_Firefly_Graph.png";
    const string VIDEO     = "S27_Dust_Firefly";          // .mp4
    const string MARK_ALL  = DIR + "/.runall";
    const string MARK_REC  = DIR + "/.runrecord";
    const string MARK_CAP  = DIR + "/.runcapture";
    const string FLAG_REC  = "S27.PendingRecord";
    const string MARK_CANDS = DIR + "/.camcands";
    const string MARK_SET   = DIR + "/.camset";
    const string FLAG_CHAIN = "S27.ChainRecord";
    const float WARMUP = 10f, DURATION = 12f; const int FRAMES = 330;   // 30fps × 11초

    static string log = "";
    static void L(string s) { log += s + "\n"; Debug.Log("[S27] " + s); }
    static void Flush(string file)
    {
        Directory.CreateDirectory(OUT_DIR);
        File.WriteAllText(Path.Combine(OUT_DIR, file), log);
    }

    // =====================================================================
    //  자동 실행 (마커 파일)
    // =====================================================================
    [DidReloadScripts]
    static void AutoRun()
    {
        if (File.Exists(MARK_ALL)) { File.Delete(MARK_ALL); EditorApplication.delayCall += RunAll; return; }
        if (File.Exists(DIR + "/.grabonly"))
        {
            File.Delete(DIR + "/.grabonly");
            EditorApplication.delayCall += () =>
            {
                log = "";
                var w = Resources.FindObjectsOfTypeAll<VFXViewWindow>().FirstOrDefault();
                if (w == null) { L("그래프 창 없음"); }
                else { L(GrabWindow(w, Path.Combine(OUT_DIR, SHOT_GRAPH))); }
                Flush("_grab_log.txt");
            };
            return;
        }
        if (File.Exists(MARK_CAP)) { File.Delete(MARK_CAP); EditorApplication.delayCall += () => CaptureGraph(false); return; }
        if (File.Exists(MARK_REC)) { File.Delete(MARK_REC); EditorApplication.delayCall += Record; return; }
        if (File.Exists(MARK_CANDS)) { var t = File.ReadAllText(MARK_CANDS); File.Delete(MARK_CANDS); EditorApplication.delayCall += () => RenderCandidates(t); return; }
        if (File.Exists(MARK_SET)) { var t = File.ReadAllText(MARK_SET); File.Delete(MARK_SET); EditorApplication.delayCall += () => SetCamera(t); }
    }

    [MenuItem("CG/S27 전체 실행 (1 → 2 → 3)", false, 30)]
    public static void RunAll()
    {
        if (!Build()) return;
        CaptureGraph(true);   // 캡처가 끝나면 녹화로 이어짐
    }

    // =====================================================================
    //  1. 먼지·반딧불 만들기
    // =====================================================================
    [MenuItem("CG/S27 1. 먼지·반딧불 만들기", false, 31)]
    public static void BuildMenu() { Build(); }

    static bool Build()
    {
        log = "";
        try
        {
            if (EditorApplication.isPlaying) { L("Play 중에는 실행할 수 없습니다."); return false; }
            if (!AssetDatabase.IsValidFolder(DIR)) AssetDatabase.CreateFolder("Assets", "S27");

            // ---- 씬 준비 (File > Save As 와 같은 결과) ----
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            if (!File.Exists(DST_LAND))
            {
                string src = File.Exists(SRC_LAND) ? SRC_LAND : SRC_LAND2;
                Scene s = EditorSceneManager.OpenScene(src, OpenSceneMode.Single);
                EditorSceneManager.SaveScene(s, DST_LAND, false);
                L("Save As: " + src + " -> " + DST_LAND);
            }
            if (SceneManager.GetActiveScene().path != DST_LAND)
                EditorSceneManager.OpenScene(DST_LAND, OpenSceneMode.Single);

            // ---- 먼지 그래프 ----
            string tpl = VisualEffectAssetEditorUtility.templatePath + "Simple_Loop.vfx";
            CloseGraphWindows();
            if (File.Exists(DUST)) AssetDatabase.DeleteAsset(DUST);
            if (File.Exists(FIREFLY)) AssetDatabase.DeleteAsset(FIREFLY);
            VisualEffectAssetEditorUtility.CreateTemplateAsset(DUST, tpl);
            L("템플릿: " + tpl + " -> " + DUST);
            ConfigureDust(DUST);

            // ---- 반딧불: 먼지 복제 후 값만 바꿈 (Ctrl+D) ----
            if (!AssetDatabase.CopyAsset(DUST, FIREFLY)) { L("복제 실패: " + FIREFLY); Flush("_log_1.txt"); return false; }
            AssetDatabase.ImportAsset(FIREFLY, ImportAssetOptions.ForceUpdate);
            L("복제: " + DUST + " -> " + FIREFLY);
            ConfigureFirefly(FIREFLY);

            // ---- 장면에 놓기 ----
            PlaceInScene();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            L("씬 저장: " + DST_LAND);
            Flush("_log_1.txt");
            return true;
        }
        catch (Exception e)
        {
            L("오류: " + e);
            Flush("_log_1.txt");
            return false;
        }
    }

    // ---------------------------------------------------------------------
    static VFXGraph Load(string path, out VisualEffectResource res)
    {
        res = VisualEffectResource.GetResourceAtPath(path);
        if (res == null) throw new Exception("VisualEffectResource를 찾지 못함: " + path);
        var g = res.GetGraph();
        if (g == null) throw new Exception("그래프가 없음: " + path);
        return g;
    }

    static void Save(VisualEffectResource res, string path)
    {
        res.WriteAssetWithSubAssets();
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    static T Ctx<T>(VFXGraph g) where T : VFXContext
    {
        var c = g.children.OfType<T>().FirstOrDefault();
        if (c == null) throw new Exception("컨텍스트 없음: " + typeof(T).Name);
        return c;
    }

    static VFXContext Output(VFXGraph g)
    {
        var c = g.children.OfType<VFXAbstractRenderedOutput>().FirstOrDefault();
        if (c == null) throw new Exception("Output 컨텍스트 없음");
        return c;
    }

    static string Attr(VFXBlock b)
    {
        var f = b.GetType().GetField("attribute", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return f != null ? f.GetValue(b) as string : null;
    }

    static SetAttribute FindSet(VFXContext ctx, string attribute)
        => ctx.children.OfType<SetAttribute>().FirstOrDefault(b => Attr(b) == attribute);

    static AttributeFromCurve FindCurve(VFXContext ctx, string attribute)
        => ctx.children.OfType<AttributeFromCurve>().FirstOrDefault(b => Attr(b) == attribute);

    static T Find<T>(VFXContext ctx) where T : VFXBlock
    {
        var b = ctx.children.OfType<T>().FirstOrDefault();
        if (b == null) throw new Exception(ctx.GetType().Name + "에 " + typeof(T).Name + " 블록 없음");
        return b;
    }

    // 설정(Setting)값: 필드 타입이 enum이면 이름으로 바꿈
    static FieldInfo SettingField(VFXModel m, string name)
    {
        for (Type t = m.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (f != null) return f;
        }
        throw new Exception(m.GetType().Name + "에 설정 '" + name + "' 없음");
    }

    static void Set(VFXModel m, string name, object value)
    {
        var f = SettingField(m, name);
        object v = value;
        if (f.FieldType.IsEnum && value is string s) v = Enum.Parse(f.FieldType, s);
        else if (f.FieldType != value.GetType()) v = Convert.ChangeType(value, f.FieldType);
        m.SetSettingValue(name, v);
        L("  " + Label(m) + " [" + name + "] = " + v);
    }

    static VFXSlot Slot(IVFXSlotContainer m, string name)
    {
        var s = m.inputSlots.FirstOrDefault(x => x.name == name);
        if (s == null)
            throw new Exception(Label(m as VFXModel) + "에 슬롯 '" + name + "' 없음. 있는 슬롯: " +
                                string.Join(", ", m.inputSlots.Select(x => x.name + ":" + x.property.type.Name)));
        return s;
    }

    static VFXSlot SlotOfType(IVFXSlotContainer m, Type t)
    {
        var s = m.inputSlots.FirstOrDefault(x => x.property.type == t);
        if (s == null)
            throw new Exception(Label(m as VFXModel) + "에 " + t.Name + " 슬롯 없음. 있는 슬롯: " +
                                string.Join(", ", m.inputSlots.Select(x => x.name + ":" + x.property.type.Name)));
        return s;
    }

    static void Val(IVFXSlotContainer m, string name, object value)
    {
        var s = Slot(m, name);
        s.value = value;
        L("  " + Label(m as VFXModel) + " (" + name + ") = " + Fmt(value));
    }

    static string Label(VFXModel m) => m == null ? "?" : (m is VFXBlock b ? b.name : m.GetType().Name);

    static string Fmt(object v)
    {
        switch (v)
        {
            case AABox a: return "center " + a.center + ", size " + a.size;
            case OrientedBox o: return "center " + o.center + ", size " + o.size;
            case Gradient g: return "gradient alpha[" + string.Join(" ", g.alphaKeys.Select(k => k.time.ToString("0.00") + ":" + k.alpha.ToString("0.00"))) + "]";
            default: return Convert.ToString(v);
        }
    }

    static void Enable(VFXBlock b, bool on)
    {
        b.activationSlot.value = on;
        L("  " + b.name + (on ? " 켬" : " 끔 (체크 해제)"));
    }

    static T AddBlock<T>(VFXContext ctx) where T : VFXBlock
    {
        var b = ScriptableObject.CreateInstance<T>();
        ctx.AddChild(b);
        return b;
    }

    static SetAttribute AddSet(VFXContext ctx, string attribute, string random)
    {
        var b = ScriptableObject.CreateInstance<SetAttribute>();
        b.SetSettingValue("attribute", attribute);
        b.SetSettingValue("Composition", Enum.Parse(SettingField(b, "Composition").FieldType, "Overwrite"));
        b.SetSettingValue("Random", Enum.Parse(SettingField(b, "Random").FieldType, random));
        ctx.AddChild(b);
        L("  추가: " + b.name);
        return b;
    }

    static void SetSpace(VFXContext ctx, string space)
    {
        var p = ctx.GetType().GetProperty("space", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        p.SetValue(ctx, Enum.Parse(p.PropertyType, space));
        L("  Initialize 공간 = " + space);
    }

    static Gradient Grad(Color col, params float[] alphas)
    {
        var g = new Gradient();
        var ak = new GradientAlphaKey[alphas.Length];
        for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i], alphas.Length == 1 ? 0 : i / (float)(alphas.Length - 1));
        g.SetKeys(new[] { new GradientColorKey(col, 0f), new GradientColorKey(col, 1f) }, ak);
        return g;
    }

    static void DumpGraph(VFXGraph g, string title)
    {
        L("---- " + title + " ----");
        foreach (var c in g.children.OfType<VFXContext>())
        {
            L("[" + c.GetType().Name + "] " + c.label);
            foreach (var b in c.children)
                L("   " + (b.enabled ? "[v] " : "[ ] ") + b.name + "  (" + string.Join(", ", b.inputSlots.Select(s => s.name + "=" + Fmt(s.value))) + ")");
        }
    }

    // =====================================================================
    //  먼지
    // =====================================================================
    static void ConfigureDust(string path)
    {
        var g = Load(path, out var res);
        DumpGraph(g, "템플릿 그대로");
        L("== 먼지 설정 ==");

        // (1/4) Spawn, 공간, Capacity, Bounds
        var spawn = Ctx<VFXBasicSpawner>(g);
        Val(Find<VFXSpawnerConstantRate>(spawn), "Rate", 20f);

        var init = Ctx<VFXBasicInitialize>(g);
        SetSpace(init, "Local");
        var data = init.GetData();
        Set(data, "capacity", 300u);
        Set(data, "boundsMode", "Manual");
        Val(init, "bounds", new AABox { center = new Vector3(0, 1.5f, 0), size = new Vector3(3.5f, 4f, 3.5f) });

        // (2/4) 수명, 위치, 속도, 크기
        var life = FindSet(init, "lifetime") ?? AddSet(init, "lifetime", "Uniform");
        Set(life, "Random", "Uniform");
        Val(life, "A", 8f); Val(life, "B", 12f);

        var pos = Find<PositionShape>(init);
        Set(pos, "shape", "OrientedBox");
        Set(pos, "positionMode", "Volume");
        var boxSlot = SlotOfType(pos, typeof(OrientedBox));
        boxSlot.value = new OrientedBox { center = new Vector3(0, 1.5f, 0), angles = Vector3.zero, size = new Vector3(3, 3, 3) };
        L("  " + pos.name + " (" + boxSlot.name + ") = " + Fmt(boxSlot.value));

        var vel = Find<VelocityBase>(init);
        Set(vel, "speedMode", "Random");
        Val(vel, "MinSpeed", 0f); Val(vel, "MaxSpeed", 0.02f);

        var size = FindSet(init, "size") ?? AddSet(init, "size", "Uniform");
        Set(size, "Random", "Uniform");
        Val(size, "A", 0.001f); Val(size, "B", 0.01f);

        // (3/4) Gravity, Linear Drag, Turbulence
        var upd = Ctx<VFXBasicUpdate>(g);
        Enable(Find<Gravity>(upd), false);
        var turb = upd.children.OfType<Turbulence>().FirstOrDefault() ?? AddBlock<Turbulence>(upd);
        Enable(turb, true);
        Val(turb, "Intensity", 0.1f);
        Val(turb, "frequency", 0.5f);
        Val(turb, "Drag", 1f);

        // (4/4) Output
        var outp = Output(g);
        Set(outp, "blendMode", "Alpha");
        var sizeLife = FindCurve(outp, "size");
        if (sizeLife != null) Enable(sizeLife, false);
        var colLife = FindCurve(outp, "color");
        if (colLife == null) throw new Exception("Output에 Multiply Color Over Life 블록 없음");
        Enable(colLife, true);
        var gs = SlotOfType(colLife, typeof(Gradient));
        gs.value = Grad(Color.white, 0f, 80f / 255f, 0f);
        L("  " + colLife.name + " (" + gs.name + ") = " + Fmt(gs.value));

        Save(res, path);
        DumpGraph(Load(path, out _), "S27_Dust 결과");
    }

    // =====================================================================
    //  반딧불 (먼지 복제본에서 값만 바꿈)
    // =====================================================================
    static void ConfigureFirefly(string path)
    {
        var g = Load(path, out var res);
        L("== 반딧불 설정 ==");

        var spawn = Ctx<VFXBasicSpawner>(g);
        Val(Find<VFXSpawnerConstantRate>(spawn), "Rate", 0.5f);

        var init = Ctx<VFXBasicInitialize>(g);
        Set(init.GetData(), "capacity", 10u);

        var life = FindSet(init, "lifetime");
        Val(life, "A", 4f); Val(life, "B", 6f);

        var size = FindSet(init, "size");
        Val(size, "A", 0.03f); Val(size, "B", 0.05f);

        // HDR 노랑-초록: (91,191,0) sRGB, Intensity 4.7 -> 선형값 × 2^4.7
        var col = FindSet(init, "color") ?? AddSet(init, "color", "Off");
        Color c = new Color(91f / 255f, 191f / 255f, 0f).linear;
        float k = Mathf.Pow(2f, 4.7f);
        var cs = col.inputSlots.First(s => s.name != "Blend");
        object cv = cs.property.type == typeof(Color) ? (object)new Color(c.r * k, c.g * k, c.b * k, 1f)
                                                      : new Vector3(c.r * k, c.g * k, c.b * k);
        cs.value = cv;
        L("  " + col.name + " (" + cs.name + ") = " + Fmt(cv) + "  (R91 G191 B0, Intensity 4.7)");

        var upd = Ctx<VFXBasicUpdate>(g);
        var turb = Find<Turbulence>(upd);
        Val(turb, "Intensity", 0.6f);
        Val(turb, "frequency", 0.4f);

        var outp = Output(g);
        Set(outp, "blendMode", "Additive");
        var colLife = FindCurve(outp, "color");
        var gs = SlotOfType(colLife, typeof(Gradient));
        gs.value = Grad(Color.white, 0f, 1f, 0f, 1f, 0f, 1f, 0f);
        L("  " + colLife.name + " (" + gs.name + ") = " + Fmt(gs.value));

        // 캡처에서 Initialize와 Output이 함께 크게 보이도록 Update·Output을 오른쪽 칸으로 옮김 (배치만 바꿈)
        var sp = spawn.position;
        float dx = 460f;
        upd.position = new Vector2(init.position.x + dx, init.position.y);
        outp.position = new Vector2(init.position.x + dx * 2f, init.position.y);
        L("  배치: Update/Output을 오른쪽 두 칸으로 (" + upd.position + ", " + outp.position + ")");

        Save(res, path);
        DumpGraph(Load(path, out _), "S27_Firefly 결과");
    }

    // =====================================================================
    //  장면에 놓기
    // =====================================================================
    static GameObject FindIncludingInactive(string name)
    {
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        return null;
    }

    static void PlaceInScene()
    {
        L("== 장면 배치 ==");
        foreach (var n in new[] { "S27_Dust", "S27_Firefly", "S27_ShotCamera" })
        {
            var old = FindIncludingInactive(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        GameObject pav = FindIncludingInactive("Pavilion");
        Vector3 floor = Vector3.zero; Bounds pb = new Bounds(Vector3.zero, Vector3.one * 4);
        if (pav != null)
        {
            var rs = pav.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) { pb = rs[0].bounds; foreach (var r in rs) pb.Encapsulate(r.bounds); }
            floor = new Vector3(pb.center.x, pb.min.y, pb.center.z);
            Physics.SyncTransforms();
            var start = new Vector3(pb.center.x, pb.min.y + 1.5f, pb.center.z);
            var hits = Physics.RaycastAll(start, Vector3.down, 3f).Where(h => h.transform.IsChildOf(pav.transform)).ToArray();
            if (hits.Length > 0) floor.y = hits.Max(h => h.point.y);
            L("Pavilion 위치 " + pav.transform.position + ", 크기 " + pb.size + ", 바닥 가운데 " + floor + (hits.Length > 0 ? " (Raycast)" : " (Bounds 아래면)"));
        }
        else L("Pavilion을 찾지 못해 원점에 놓음");

        var dust = MakeVfx("S27_Dust", DUST, floor);
        var fire = MakeVfx("S27_Firefly", FIREFLY, floor);

        // 녹화용 카메라: 정자 안, 긴 방향 한쪽 끝 가까이에서 가운데를 봄 (난간 격자에 가리지 않게)
        var cam = new GameObject("S27_ShotCamera").AddComponent<Camera>();
        var main = Camera.main;
        Vector3 bestPos; int bestScore;
        PickCamera(floor, pav, out bestPos, out bestScore);
        cam.transform.position = bestPos;
        cam.transform.LookAt(floor + Vector3.up * 1.4f);
        cam.fieldOfView = 60f;
        cam.depth = 100;
        cam.nearClipPlane = 0.05f;
        if (main != null)
        {
            cam.clearFlags = main.clearFlags;
            cam.backgroundColor = main.backgroundColor;
            var src = main.GetUniversalAdditionalCameraData();
            var dst = cam.GetUniversalAdditionalCameraData();
            dst.renderPostProcessing = src.renderPostProcessing;
            dst.antialiasing = src.antialiasing;
        }
        L("S27_ShotCamera " + cam.transform.position + " -> " + (floor + Vector3.up * 1.4f));
        try
        {
            var rt = new RenderTexture(960, 540, 24);
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(OUT_DIR);
            File.WriteAllBytes(Path.Combine(OUT_DIR, "_camera_preview.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
            L("카메라 미리보기: " + OUT_DIR + "/_camera_preview.png");
        }
        catch (Exception e) { L("미리보기 실패: " + e.Message); }
        Selection.activeGameObject = fire;
    }

    // 먼지 상자 안 여러 점으로 시선을 쏘아, 다른 물체(바운딩 박스)에 가장 덜 가리는 카메라 자리를 고름
    static void PickCamera(Vector3 floor, GameObject pav, out Vector3 best, out int bestScore)
    {
        Physics.SyncTransforms();
        var blockers = new List<Bounds>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!r.enabled || r is ParticleSystemRenderer || r.GetComponent<VisualEffect>() != null) continue;
            if (r.name.StartsWith("Plane_Ground") || r.GetComponent<Terrain>() != null) continue;
            var b = r.bounds;
            if (b.size.x * b.size.z > 60f) continue;      // 바닥·물 같은 넓은 판은 뺌
            if (pav != null && r.transform.IsChildOf(pav.transform) && b.max.y < floor.y + 0.15f) continue;   // 정자 바닥
            blockers.Add(b);
        }
        var targets = new List<Vector3>();
        foreach (float y in new[] { 0.6f, 1.4f, 2.3f })
            foreach (var o in new[] { Vector3.zero, new Vector3(1.1f, 0, 0), new Vector3(-1.1f, 0, 0), new Vector3(0, 0, 1.1f), new Vector3(0, 0, -1.1f) })
                targets.Add(floor + Vector3.up * y + o);

        best = floor + Vector3.back * 3f + Vector3.up * 1.5f; bestScore = int.MaxValue;
        string sheet = "";
        foreach (float rad in new[] { 2.6f, 3.4f, 4.4f })
            for (int a = 0; a < 16; a++)
            {
                float ang = a * 22.5f * Mathf.Deg2Rad;
                Vector3 c = floor + new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang)) * rad + Vector3.up * 1.5f;
                int score = 0;
                if (Physics.CheckSphere(c, 0.25f, ~0, QueryTriggerInteraction.Ignore)) score += 100;
                foreach (var t in targets)
                    score += 2 * Physics.RaycastAll(c, (t - c).normalized, (t - c).magnitude, ~0, QueryTriggerInteraction.Ignore).Length;
                foreach (var b in blockers)
                {
                    if (b.Contains(c)) { score += 100; continue; }
                    foreach (var t in targets)
                    {
                        var d = t - c; float len = d.magnitude;
                        if (b.IntersectRay(new Ray(c, d / len), out float hit) && hit < len - 0.05f && !b.Contains(t)) score++;
                    }
                }
                score = score * 10 + Mathf.RoundToInt(Mathf.Abs(rad - 3.4f) * 3f);   // 가리는 게 같으면 3.4m 쪽
                sheet += "  r " + rad + " 각 " + (a * 22.5f) + " -> " + score + "\n";
                if (score < bestScore) { bestScore = score; best = c; }
            }
        L("카메라 후보 점수 (낮을수록 덜 가림):\n" + sheet + "선택: " + best + " 점수 " + bestScore);
    }

    // ---- 카메라 후보 미리보기 / 지정 (각 줄: px py pz [tx ty tz], 목표 생략 시 먼지 가운데 위 1.4m) ----
    static void OpenLand()
    {
        if (SceneManager.GetActiveScene().path != DST_LAND) EditorSceneManager.OpenScene(DST_LAND, OpenSceneMode.Single);
    }

    static bool ParsePose(string line, Vector3 defTarget, out Vector3 p, out Vector3 t)
    {
        var f = line.Split(new[] { ' ', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        p = t = defTarget;
        if (f.Length < 3) return false;
        p = new Vector3(f[0], f[1], f[2]);
        t = f.Length >= 6 ? new Vector3(f[3], f[4], f[5]) : defTarget;
        return true;
    }

    static void Snap(Camera cam, string file, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
    }

    static void RenderCandidates(string text)
    {
        log = "";
        try
        {
            OpenLand();
            var cam = FindIncludingInactive("S27_ShotCamera").GetComponent<Camera>();
            var dust = FindIncludingInactive("S27_Dust").transform.position;
            Vector3 p0 = cam.transform.position; Quaternion r0 = cam.transform.rotation;
            Directory.CreateDirectory(OUT_DIR);
            int i = 0;
            foreach (var line in text.Split('\n'))
            {
                if (!ParsePose(line, dust + Vector3.up * 1.4f, out var p, out var t)) continue;
                i++;
                cam.transform.position = p; cam.transform.LookAt(t);
                Snap(cam, Path.Combine(OUT_DIR, "_cand_" + i + ".png"), 640, 360);
                L("후보 " + i + ": " + p + " -> " + t);
            }
            cam.transform.position = p0; cam.transform.rotation = r0;
        }
        catch (Exception e) { L("오류: " + e); }
        Flush("_cands_log.txt");
    }

    static void SetCamera(string text)
    {
        log = "";
        try
        {
            OpenLand();
            var cam = FindIncludingInactive("S27_ShotCamera").GetComponent<Camera>();
            var dust = FindIncludingInactive("S27_Dust").transform.position;
            if (ParsePose(text.Split('\n')[0], dust + Vector3.up * 1.4f, out var p, out var t))
            {
                cam.transform.position = p; cam.transform.LookAt(t);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                Snap(cam, Path.Combine(OUT_DIR, "_camera_preview.png"), 960, 540);
                L("카메라 지정: " + p + " -> " + t + ", 씬 저장");
            }
        }
        catch (Exception e) { L("오류: " + e); }
        Flush("_camset_log.txt");
    }

    static GameObject MakeVfx(string name, string path, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var ve = go.AddComponent<VisualEffect>();
        ve.visualEffectAsset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(path);
        L(name + " 배치 " + pos + ", Asset Template = " + (ve.visualEffectAsset != null ? ve.visualEffectAsset.name : "없음!"));
        return go;
    }

    // =====================================================================
    //  2. 그래프 창 캡처
    // =====================================================================
    static void CloseGraphWindows()
    {
        foreach (var w in Resources.FindObjectsOfTypeAll<VFXViewWindow>().ToArray())
            try { w.Close(); } catch { }
    }

    [MenuItem("CG/S27 2. 그래프 창 캡처 (S27_Firefly)", false, 32)]
    public static void CaptureGraphMenu() { CaptureGraph(false); }

    static void CaptureGraph(bool chainRecord)
    {
        if (!chainRecord) log = "";
        var asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(FIREFLY);
        if (asset == null) { L("S27_Firefly.vfx 없음. 먼저 1번을 실행하세요."); Flush("_log_2.txt"); return; }
        CloseGraphWindows();
        try
        {
            // 배치 정리: Update·Output 윗변을 Initialize 윗변에 맞춤 (값은 그대로)
            var g = Load(FIREFLY, out var res);
            var init = Ctx<VFXBasicInitialize>(g); var upd = Ctx<VFXBasicUpdate>(g); var outp = Output(g);
            upd.position = new Vector2(init.position.x + 460f, init.position.y);
            outp.position = new Vector2(init.position.x + 920f, init.position.y);
            Save(res, FIREFLY);
            asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(FIREFLY);
        }
        catch (Exception e) { L("배치 정리 실패: " + e.Message); }
        AssetDatabase.OpenAsset(asset);   // 더블클릭과 같음
        var win = VFXViewWindow.GetWindow(asset, true);
        win.Show();
        win.Focus();
        if (win.docked) win.maximized = true;
        else
        {
            var res0 = Screen.currentResolution;
            float ppp0 = EditorGUIUtility.pixelsPerPoint;
            float sw = res0.width / ppp0, sh = res0.height / ppp0;
            win.position = new Rect(20, 40, Mathf.Min(1600, sw - 40), Mathf.Min(1000, sh - 100));
        }

        int frames = 0;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            win.Repaint();
            frames++;
            if (frames == 40 || frames == 80 || frames == 115)
            {
                try
                {
                    var gv = win.graphView;
                    gv.ClearSelection();
                    foreach (var cu in gv.GetAllContexts().ToList())
                    {
                        var m = cu.controller.model;
                        if (m is VFXBasicInitialize || m is VFXAbstractRenderedOutput) gv.AddToSelection(cu);
                    }
                    gv.FrameSelection();
                    if (frames == 115) gv.ClearSelection();
                }
                catch (Exception e) { L("Frame 실패: " + e.Message); try { win.graphView.FrameAll(); } catch { } }
            }
            if (frames == 120) win.Focus();
            if (frames < 140) return;
            EditorApplication.update -= tick;
            Directory.CreateDirectory(OUT_DIR);
            L(GrabWindow(win, Path.Combine(OUT_DIR, SHOT_GRAPH)));
            if (win.maximized) win.maximized = false;
            Flush("_log_2.txt");
            if (chainRecord) EditorApplication.delayCall += Record;
        };
        EditorApplication.update += tick;
    }

    static string GrabWindow(EditorWindow win, string file)
    {
        float ppp = EditorGUIUtility.pixelsPerPoint;
        try
        {
            win.Focus();
            int cw = Mathf.RoundToInt(win.position.width * ppp), ch = Mathf.RoundToInt(win.position.height * ppp);
            var rt = new RenderTexture(cw, ch, 0, RenderTextureFormat.ARGB32);
            if (InternalEditorUtility.CaptureEditorWindow(win, rt))
            {
                RenderTexture.active = rt;
                var t2 = new Texture2D(cw, ch, TextureFormat.RGB24, false);
                t2.ReadPixels(new Rect(0, 0, cw, ch), 0, 0); t2.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(file, t2.EncodeToPNG());
                Object.DestroyImmediate(t2); rt.Release(); Object.DestroyImmediate(rt);
                return "저장(CaptureEditorWindow): " + file + " (" + cw + "x" + ch + ")";
            }
            rt.Release(); Object.DestroyImmediate(rt);
        }
        catch (Exception e) { L("CaptureEditorWindow 실패, 화면 읽기로 대신: " + e.Message); }
        Rect r = win.position;
        int w = Mathf.RoundToInt(r.width * ppp), h = Mathf.RoundToInt(r.height * ppp);
        Color[] px = InternalEditorUtility.ReadScreenPixel(new Vector2(r.x * ppp, r.y * ppp), w, h);
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return "저장: " + file + " (" + w + "x" + h + ", ppp " + ppp + ", rect " + r + ")";
    }

    // =====================================================================
    //  3. Game 뷰 녹화
    // =====================================================================
    static RecorderController controller;
    static double startTime;
    static bool recording;
    static int startFrame;

    [MenuItem("CG/S27 3. Game 뷰 녹화 (11초)", false, 33)]
    public static void Record()
    {
        if (SceneManager.GetActiveScene().path != DST_LAND)
        {
            if (!File.Exists(DST_LAND)) { Debug.LogError("[S27] 먼저 1번을 실행하세요."); return; }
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

        var cs = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "S27 Dust Firefly";
        movie.Enabled = true;
        movie.EncoderSettings = new CoreEncoderSettings
        {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
        };
        movie.CaptureAudio = false;
        movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
        Directory.CreateDirectory(OUT_DIR);
        movie.OutputFile = Path.GetFullPath(Path.Combine(OUT_DIR, VIDEO));
        cs.AddRecorderSettings(movie);
        cs.SetRecordModeToManual();
        cs.FrameRate = 30f;
        cs.CapFrameRate = true;
        controller = new RecorderController(cs);

        recording = false;
        startTime = EditorApplication.timeSinceStartup;
        File.WriteAllText(Path.Combine(OUT_DIR, "_record_log.txt"), "Play 시작 " + DateTime.Now.ToString("HH:mm:ss") + " (" + WARMUP + "초 기다린 뒤 녹화)\n");
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (controller == null) { EditorApplication.update -= Tick; return; }
        double t = EditorApplication.timeSinceStartup - startTime;
        if (!EditorApplication.isPlaying) { Stop("Play가 중간에 끝남"); return; }
        if (!recording)
        {
            if (t < WARMUP) return;   // 먼지(8~12초)와 반딧불이 화면에 찰 때까지 기다림
            controller.PrepareRecording();
            controller.StartRecording();
            recording = true;
            startFrame = Time.frameCount;
            startTime = EditorApplication.timeSinceStartup;
            File.AppendAllText(Path.Combine(OUT_DIR, "_record_log.txt"), "녹화 시작 " + DateTime.Now.ToString("HH:mm:ss") + "\n");
            Debug.Log("[S27] 녹화 시작 (" + DURATION + "초)");
            return;
        }
        if (Time.frameCount - startFrame < FRAMES && t < 180) return;   // 편집기가 느려도 영상은 11초가 되게 프레임 수로 셈
        Stop("녹화 끝 (" + (Time.frameCount - startFrame) + "프레임)");
    }

    static void Stop(string why)
    {
        EditorApplication.update -= Tick;
        if (controller != null && recording) controller.StopRecording();
        controller = null; recording = false;
        File.AppendAllText(Path.Combine(OUT_DIR, "_record_log.txt"), why + " " + DateTime.Now.ToString("HH:mm:ss") + " -> " + OUT_DIR + "/" + VIDEO + ".mp4\n");
        Debug.Log("[S27] " + why + ": " + OUT_DIR + "/" + VIDEO + ".mp4");
        EditorApplication.isPlaying = false;
    }
}
#endif
// rev 1796268339

// ---------------------------------------------------------------------------
//  기말: 토끼네 집 앞 Local Volume (S28 Local Volume 응용)
//  카메라가 빗속에서 집 문 앞으로 다가갈수록 화면이 서서히 따뜻해짐
//  메뉴: CG > Final 집 앞 Local Volume 만들기 / 비교 캡처
//  마커 파일(Assets/Final/.housewarm)의 첫 줄: sample | build cx cy cz sx sy sz blend | compare t1 t2 ...
//  결과 로그·캡처: 프로젝트 폴더/Final_Output (Assets 밖)
// ---------------------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class Final_HouseWarm
{
    const string SCENE   = "Assets/Final/Final_RainyDay.unity";
    const string PROFILE = "Assets/Final/Final_HouseWarm_Profile.asset";
    const string MARKER  = "Assets/Final/.housewarm";
    const string OUT     = "Final_Output";
    const string VOL     = "House Warm Volume (Local)";
    const string FLAG    = "Final.HouseWarm.Play";
    const string ARGS    = "Final.HouseWarm.Args";

    static string log = "";
    static void L(string s) { log += s + "\n"; Debug.Log("[HouseWarm] " + s); }
    static void Flush(string f) { Directory.CreateDirectory(OUT); File.WriteAllText(Path.Combine(OUT, f), log); }
    static float P(string x) => float.Parse(x, CultureInfo.InvariantCulture);

    [DidReloadScripts]
    static void Auto()
    {
        if (!File.Exists(MARKER)) return;
        var line = File.ReadAllText(MARKER).Trim(); File.Delete(MARKER);
        EditorApplication.delayCall += () => Run(line);
    }

    static void Run(string line)
    {
        var f = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (f.Length == 0) return;
        if (f[0] == "build") Build(new Vector3(P(f[1]), P(f[2]), P(f[3])), new Vector3(P(f[4]), P(f[5]), P(f[6])), P(f[7]));
        else if (f[0] == "sample" || f[0] == "compare") StartPlay(line);
    }

    static GameObject Find(string name)
    {
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.StartsWith(name)) return t.gameObject;
        return null;
    }

    static void OpenScene()
    {
        if (SceneManager.GetActiveScene().path != SCENE)
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
        }
    }

    // ------------------------------------------------------------------ 만들기
    [MenuItem("CG/Final 집 앞 Local Volume 만들기 (기본값)", false, 60)]
    static void BuildMenu()
    {
        OpenScene();
        var b = HouseBounds();
        Build(b.center, b.size + new Vector3(1f, 0f, 1f), 4f);
    }

    static Bounds HouseBounds()
    {
        var house = Find("RabbitHouse");
        var rs = house.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void Build(Vector3 center, Vector3 size, float blend)
    {
        log = "";
        try
        {
            OpenScene();
            // Profile: S28_Local_Profile과 같은 구성 (Color Adjustments: Color Filter + Post Exposure)
            if (File.Exists(PROFILE)) AssetDatabase.DeleteAsset(PROFILE);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, PROFILE);
            var ca = p.Add<ColorAdjustments>(false);
            ca.name = "ColorAdjustments";
            AssetDatabase.AddObjectToAsset(ca, p);
            ca.postExposure.Override(0.2f);                       // 집 앞이 조금 환해짐
            // Color Filter(곱하기)는 파스텔 초록이 탁해져서, 빛의 색온도를 바꾸는 White Balance로 따뜻하게 함
            var wb = p.Add<WhiteBalance>(false);
            wb.name = "WhiteBalance";
            AssetDatabase.AddObjectToAsset(wb, p);
            wb.temperature.Override(25f);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();

            var old = Find(VOL); if (old != null) Object.DestroyImmediate(old);
            var go = new GameObject(VOL);
            go.transform.position = center;
            go.transform.localScale = size;
            var box = go.AddComponent<BoxCollider>(); box.isTrigger = true;
            var v = go.AddComponent<Volume>();
            v.isGlobal = false; v.blendDistance = blend; v.priority = 1f; v.weight = 1f;
            v.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PROFILE);
            var gv = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(x => x.isGlobal);
            if (gv != null) go.transform.SetSiblingIndex(gv.transform.GetSiblingIndex() + 1);
            L("만듦: " + VOL + " center " + center + " size " + size + " blend " + blend + ", Priority 1, Profile " + PROFILE);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            L("씬 저장");
        }
        catch (Exception e) { L("오류: " + e); }
        Flush("_housewarm_build.txt");
    }

    // ------------------------------------------------------------------ Play: 카메라 위치 기록 / 비교 캡처
    [MenuItem("CG/Final 집 앞 비교 캡처", false, 61)]
    static void CompareMenu() { StartPlay("compare 1 9 16 20 23 25"); }

    static void StartPlay(string line)
    {
        OpenScene();
        SessionState.SetBool(FLAG, true);
        SessionState.SetString(ARGS, line);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged -= OnPlay;
        EditorApplication.playModeStateChanged += OnPlay;
    }

    static List<float> todo; static bool sampling; static float nextSample; static Volume warm; static Camera cam;
    static double wall0;

    static void OnPlay(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(FLAG, false)) return;
        SessionState.SetBool(FLAG, false);
        var f = SessionState.GetString(ARGS, "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        log = "";
        sampling = f[0] == "sample";
        todo = f.Skip(1).Select(P).OrderBy(x => x).ToList();
        nextSample = 0f;
        cam = Camera.main;
        var go = Find(VOL); warm = go != null ? go.GetComponent<Volume>() : null;
        if (sampling)
        {
            var hb = HouseBounds();
            L("집 bounds center " + hb.center.ToString("F2") + " size " + hb.size.ToString("F2"));
            if (warm != null) L("Volume center " + warm.transform.position.ToString("F2") + " size " + warm.transform.localScale.ToString("F2") + " blend " + warm.blendDistance);
        }
        wall0 = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    // 상자 밖에서의 거리 → 섞이는 정도 (URP와 같은 방식: 1 - 거리/blend)
    static float WarmWeight(Vector3 p)
    {
        if (warm == null) return 0f;
        var col = warm.GetComponent<BoxCollider>();
        var closest = col.ClosestPoint(p);
        float d = (closest - p).magnitude;
        if (d <= 0.0001f) return 1f;
        return warm.blendDistance > 0 ? Mathf.Clamp01(1f - d / warm.blendDistance) : 0f;
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; Flush(sampling ? "_housewarm_sample.txt" : "_housewarm_compare.txt"); return; }
        float t = Time.time;
        if (sampling)
        {
            if (t >= nextSample)
            {
                nextSample += 0.5f;
                L("t " + t.ToString("F1") + " cam " + cam.transform.position.ToString("F2") + " warm " + WarmWeight(cam.transform.position).ToString("F2"));
            }
            if (t > 28.2f || EditorApplication.timeSinceStartup - wall0 > 120) End();
            return;
        }
        if (todo.Count > 0 && t >= todo[0])
        {
            float tt = todo[0]; todo.RemoveAt(0);
            float w = WarmWeight(cam.transform.position);
            if (warm != null) warm.enabled = false;
            Snap(Path.Combine(OUT, "compare_t" + tt + "_before.png"));
            if (warm != null) warm.enabled = true;
            Snap(Path.Combine(OUT, "compare_t" + tt + "_after.png"));
            L("t " + tt + " cam " + cam.transform.position.ToString("F2") + " warm " + w.ToString("F2"));
        }
        if (todo.Count == 0 || EditorApplication.timeSinceStartup - wall0 > 120) End();
    }

    static void End()
    {
        EditorApplication.update -= Tick;
        Flush(sampling ? "_housewarm_sample.txt" : "_housewarm_compare.txt");
        EditorApplication.isPlaying = false;
    }

    static void Snap(string file)
    {
        Directory.CreateDirectory(OUT);
        int w = 960, h = 540;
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
}
// touch 1796703813
// touch 1796703878
// touch 1796704031
// touch 1796704178
// touch 1796708408
// touch 1796708907

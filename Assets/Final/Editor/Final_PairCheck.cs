// ---------------------------------------------------------------------------
//  기말: 토끼·개구리 간격 / 우산이 토끼를 뚫는지 점검 (Play 모드에서 값만 바꿔 보고 기록)
//  마커 Assets/Final/.paircheck 첫 줄:
//    test <pairSpacing> <walkTiltAngle> <tiltAngle> <frogEndX> [캡처 시각들...]   → Play 중에만 값 적용, 씬은 그대로
//    apply <pairSpacing> <walkTiltAngle> <tiltAngle> <frogEndX>                  → 씬의 Final_Director 값 저장
//  결과: Final_Output/_pair_*.txt, pair_t*.png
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
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class Final_PairCheck
{
    const string SCENE  = "Assets/Final/Final_RainyDay.unity";
    const string MARKER = "Assets/Final/.paircheck";
    const string OUT    = "Final_Output";
    const string FLAG   = "Final.PairCheck.Play";
    const string ARGS   = "Final.PairCheck.Args";

    static string log = "";
    static void L(string s) { log += s + "\n"; }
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
        if (SceneManager.GetActiveScene().path != SCENE) EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
        var f = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (f[0] == "probe")
        {
            // probe x y z : Reflection Probe를 옮기고 캐릭터를 잠깐 끈 채 다시 굽기
            log = "";
            var probe = Object.FindFirstObjectByType<ReflectionProbe>();
            Undo.RecordObject(probe.transform, "Probe");
            L("이전 Probe 위치 " + probe.transform.position.ToString("F2"));
            probe.transform.position = new Vector3(P(f[1]), P(f[2]), P(f[3]));
            var hidden = new List<GameObject>();
            foreach (string n in new[] { "Frog", "Rabbit" }) { var c = GameObject.Find(n); if (c != null) { c.SetActive(false); hidden.Add(c); } }
            string path = "Assets/Final/Final_ReflectionProbe.exr";
            bool ok = false;
            try { ok = Lightmapping.BakeReflectionProbe(probe, path); }
            finally { foreach (var c in hidden) c.SetActive(true); }
            if (ok)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var cube = AssetDatabase.LoadAssetAtPath<Texture>(path);
                probe.customBakedTexture = cube;
                foreach (var m in new[] { "PuddleWater", "Water" })
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Final/Mat_Final_" + m + ".mat");
                    if (mat != null) { mat.SetTexture("_EnvCube", cube); EditorUtility.SetDirty(mat); }
                }
            }
            EditorUtility.SetDirty(probe);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            L("새 Probe 위치 " + probe.transform.position.ToString("F2") + ", 굽기 " + (ok ? "완료" : "실패") + ", 씬 저장");
            File.WriteAllText(Path.Combine(OUT, "_probe.txt"), log);
            return;
        }
        if (f[0] == "layout" || f[0] == "puddles")
        {
            log = "";
            if (f[0] == "puddles")
            {
                // puddles x z sx sz rotY  (웅덩이 수만큼 반복)
                var rootP = GameObject.Find("Puddles (물웅덩이)").transform;
                for (int i = 0; i < rootP.childCount && 1 + i * 5 + 4 < f.Length; i++)
                {
                    var c = rootP.GetChild(i);
                    Undo.RecordObject(c, "Puddle");
                    var pos = c.position; c.position = new Vector3(P(f[1 + i * 5]), pos.y, P(f[2 + i * 5]));
                    var bm = c.GetComponent<Mid_BlobMesh>();
                    if (bm != null) { Undo.RecordObject(bm, "Puddle"); bm.radiusX = P(f[3 + i * 5]); bm.radiusZ = P(f[4 + i * 5]); bm.Rebuild(); EditorUtility.SetDirty(bm); }
                    c.rotation = Quaternion.Euler(0, P(f[5 + i * 5]), 0);
                    EditorUtility.SetDirty(c);
                }
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                L("웅덩이 옮김, 씬 저장");
            }
            foreach (var n in new[] { "LotusPond", "Puddles (물웅덩이)", "RabbitHouse", "Path", "Bench" })
            {
                var go = GameObject.Find(n) ?? SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).FirstOrDefault(g => g.name.StartsWith(n));
                if (go == null) { L(n + " 없음"); continue; }
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) { L(n + " pos " + go.transform.position.ToString("F2")); continue; }
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                L(go.name + " center " + b.center.ToString("F2") + " size " + b.size.ToString("F2"));
                if (n.StartsWith("Puddles")) foreach (Transform c in go.transform) { var bm = c.GetComponent<Mid_BlobMesh>(); L("  웅덩이 " + c.position.ToString("F2") + " rotY " + c.eulerAngles.y.ToString("F0") + (bm ? " r " + bm.radiusX + "x" + bm.radiusZ : "")); }
            }
            // 위에서 내려다본 그림
            var camGO = new GameObject("_TopCam"); var cam = camGO.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 4.5f;
            camGO.transform.position = new Vector3(0.8f, 12f, -0.5f); camGO.transform.rotation = Quaternion.Euler(90, 0, 0);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 30f;
            int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
            Directory.CreateDirectory(OUT); File.WriteAllBytes(Path.Combine(OUT, "_top.png"), tex.EncodeToPNG());
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(camGO);
            L("위 그림: 가운데 (0.8, -0.5), 가로 16m x 세로 9m, 위쪽 = +z");
            File.WriteAllText(Path.Combine(OUT, "_layout.txt"), log);
            return;
        }
        if (f[0] == "collide")
        {
            log = "";
            var d = Object.FindFirstObjectByType<Final_RainyDayDirector>();
            Undo.RecordObject(d, "Avoid overlap");
            Collider Make(Transform t)
            {
                if (t == null) return null;
                var mf = t.GetComponent<MeshFilter>();
                if (mf == null) { mf = t.GetComponentInChildren<MeshFilter>(); if (mf == null) return null; t = mf.transform; }
                var c = t.GetComponent<MeshCollider>(); if (c == null) c = t.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = mf.sharedMesh; c.convex = true; c.isTrigger = true;
                L("콜라이더: " + t.name + " (Convex MeshCollider, Trigger)");
                return c;
            }
            d.frogCollider = Make(d.frogBody);
            d.rabbitCollider = Make(d.rabbitBody);
            var hand = d.frogHand.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "HandBlob");
            d.handCollider = Make(hand);
            // 우산 줄기: CapsuleCollider (줄기 굵기보다 조금 두껍게)
            var umbT = d.frogHand.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "LotusUmbrella");
            if (umbT != null)
            {
                var lu = umbT.GetComponent<Mid_LotusUmbrella>();
                float h = lu != null ? lu.stemHeight : 1.85f;
                var cap = umbT.GetComponent<CapsuleCollider>(); if (cap == null) cap = umbT.gameObject.AddComponent<CapsuleCollider>();
                cap.direction = 1; cap.radius = 0.05f; cap.height = h * 0.9f; cap.center = new Vector3(0f, h * 0.5f, 0f); cap.isTrigger = true;
                d.stemCollider = cap;
                L("콜라이더: LotusUmbrella 줄기 (Capsule, 반지름 0.05, 높이 " + cap.height + ")");
            }
            d.rabbitEarColliders = d.rabbit.GetComponentsInChildren<Transform>(true).Where(x => x.name == "Ear").Select(x => Make(x)).Where(c => c != null).ToArray();
            d.avoidOverlap = true;
            d.pairSpacing = P(f[1]);
            EditorUtility.SetDirty(d);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            L("avoidOverlap 켬, pairSpacing " + d.pairSpacing + " (씬 저장)");
            Directory.CreateDirectory(OUT); File.WriteAllText(Path.Combine(OUT, "_pair_collide.txt"), log);
            return;
        }
        if (f[0] == "apply")
        {
            log = "";
            var d = Object.FindFirstObjectByType<Final_RainyDayDirector>();
            Undo.RecordObject(d, "Pair spacing");
            L("이전: pairSpacing " + d.pairSpacing + ", walkTiltAngle " + d.walkTiltAngle + ", tiltAngle " + d.tiltAngle + ", frogEndX " + d.frogEndX);
            d.pairSpacing = P(f[1]); d.walkTiltAngle = P(f[2]); d.tiltAngle = P(f[3]); d.frogEndX = P(f[4]);
            EditorUtility.SetDirty(d);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            L("이후: pairSpacing " + d.pairSpacing + ", walkTiltAngle " + d.walkTiltAngle + ", tiltAngle " + d.tiltAngle + ", frogEndX " + d.frogEndX + " (씬 저장)");
            Directory.CreateDirectory(OUT); File.WriteAllText(Path.Combine(OUT, "_pair_apply.txt"), log);
            return;
        }
        SessionState.SetBool(FLAG, true);
        SessionState.SetString(ARGS, line);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Hook() { EditorApplication.playModeStateChanged -= OnPlay; EditorApplication.playModeStateChanged += OnPlay; }

    static Final_RainyDayDirector dir; static List<float> shots; static float next; static string tag; static double wall0;
    static List<Vector3> prevR = new List<Vector3>(), prevF = new List<Vector3>(); static float jerkR, jerkF, jerkD; static int lastFrame; static List<float> dHist = new List<float>(), dtHist = new List<float>();
    static List<MeshCollider> probes = new List<MeshCollider>(); static MeshFilter umb;
    static bool Inside(Collider c, Vector3 p) { return (c.ClosestPoint(p) - p).sqrMagnitude < 1e-8f; }
    static string Probe()
    {
        if (umb == null) return "";
        var hits = new Dictionary<string, int>();
        var tr = umb.transform;
        var lu = umb.GetComponent<Mid_LotusUmbrella>();
        float sh = lu != null ? lu.stemHeight : 1.85f;
        var pts = new List<(Vector3 p, string part)>();
        for (int i = 0; i <= 40; i++) pts.Add((tr.TransformPoint(new Vector3(0, sh * i / 40f, 0)), "줄기"));
        foreach (var v in umb.sharedMesh.vertices)
            if (new Vector2(v.x, v.z).magnitude > 0.1f) pts.Add((tr.TransformPoint(v), "잎"));
        foreach (var (p, part) in pts)
            foreach (var c in probes)
                if (Inside(c, p)) { string k = part + "→" + c.transform.root.name + "/" + c.name; hits[k] = hits.TryGetValue(k, out var n) ? n + 1 : 1; }
        // 잎을 뚫고 위로 삐져나온 꼭짓점 (귀·눈·몸): 우산 좌표에서 잎 면보다 위
        if (lu != null)
            foreach (var c in probes)
            {
                var mf = c.GetComponent<MeshFilter>(); if (mf == null) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var q = tr.InverseTransformPoint(mf.transform.TransformPoint(v));
                    float r = new Vector2(q.x, q.z).magnitude;
                    if (r > lu.leafRadius * 0.95f) continue;
                    float surf = lu.stemHeight - lu.domeHeight * (r / lu.leafRadius) * (r / lu.leafRadius);
                    if (q.y > surf - 0.02f && q.y < lu.stemHeight + 0.5f) { string k = "잎관통←" + c.transform.root.name + "/" + c.name; hits[k] = hits.TryGetValue(k, out var n2) ? n2 + 1 : 1; }
                }
            }
        // 손이 토끼 쪽에 있는지
        var fb = dir.frogBody;
        float handX = fb.InverseTransformPoint(dir.frogHand.position).x, rabbitX = fb.InverseTransformPoint(dir.rabbit.position).x;
        return " | 손 " + (Mathf.Sign(handX) == Mathf.Sign(rabbitX) ? "토끼쪽" : "반대쪽") + " | " + (hits.Count == 0 ? "우산 뚫림 없음" : string.Join(" ", hits.Select(kv => kv.Key + ":" + kv.Value)));
    }
    static Renderer[] umbrella, rabbitR; static Renderer frogBodyR, rabbitBodyR;

    static void OnPlay(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(FLAG, false)) return;
        SessionState.SetBool(FLAG, false);
        var f = SessionState.GetString(ARGS, "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        log = "";
        dir = Object.FindFirstObjectByType<Final_RainyDayDirector>();
        L("원래 값: pairSpacing " + dir.pairSpacing + ", walkTiltAngle " + dir.walkTiltAngle + ", tiltAngle " + dir.tiltAngle + ", frogEndX " + dir.frogEndX);
        if (f.Length >= 5)
        {
            dir.pairSpacing = P(f[1]); dir.walkTiltAngle = P(f[2]); dir.tiltAngle = P(f[3]); dir.frogEndX = P(f[4]);
        }
        tag = "s" + dir.pairSpacing.ToString("0.00", CultureInfo.InvariantCulture);
        L("테스트 값: pairSpacing " + dir.pairSpacing + ", walkTiltAngle " + dir.walkTiltAngle + ", tiltAngle " + dir.tiltAngle + ", frogEndX " + dir.frogEndX);
        if (f.Contains("nocol")) { dir.avoidOverlap = false; tag += "_nocol"; }
        shots = f.Skip(5).Where(x => x != "nocol").Select(P).OrderBy(x => x).ToList();
        prevR.Clear(); prevF.Clear(); dHist.Clear(); dtHist.Clear(); jerkR = jerkF = jerkD = 0; lastFrame = -1;
        umbrella = dir.frogHand.GetComponentsInChildren<Renderer>();
        rabbitR = dir.rabbit.GetComponentsInChildren<Renderer>();
        frogBodyR = dir.frogBody.GetComponent<Renderer>() ?? dir.frogBody.GetComponentInChildren<Renderer>();
        rabbitBodyR = dir.rabbitBody.GetComponent<Renderer>() ?? dir.rabbitBody.GetComponentInChildren<Renderer>();
        L("우산 렌더러: " + string.Join(", ", umbrella.Select(r => r.name)));
        L("토끼 렌더러: " + string.Join(", ", rabbitR.Select(r => r.name)));
        L("개구리 몸 " + (frogBodyR ? frogBodyR.name + " size " + frogBodyR.bounds.size.ToString("F2") : "없음") + ", 토끼 몸 " + (rabbitBodyR ? rabbitBodyR.name + " size " + rabbitBodyR.bounds.size.ToString("F2") : "없음"));
        probes.Clear();
        foreach (var root in new[] { dir.frog, dir.rabbit })
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                string n = mf.name;
                if (!(n == "FrogBody" || n.StartsWith("EyeBump") || n == "RabbitBody" || n == "Ear" || n == "HandBlob")) continue;
                if (n == "HandBlob") continue;
                var c = mf.GetComponent<MeshCollider>(); if (c == null) c = mf.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = mf.sharedMesh; c.convex = true; c.isTrigger = true;
                probes.Add(c);
            }
        umb = dir.frogHand.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m => m.name == "LotusUmbrella");
        foreach (var c in new Collider[] { dir.frogCollider, dir.rabbitCollider, dir.handCollider, dir.stemCollider })
        {
            if (c == null) { L("콜라이더 없음"); continue; }
            var mc = c as MeshCollider;
            L("콜라이더 " + c.name + " enabled " + c.enabled + " active " + c.gameObject.activeInHierarchy + " bounds " + c.bounds.size.ToString("F2") + (mc != null ? " mesh " + (mc.sharedMesh != null ? mc.sharedMesh.name + "/" + mc.sharedMesh.vertexCount : "null") : ""));
        }
        L("검사 대상: " + string.Join(", ", probes.Select(c => c.name)));
        next = 0; wall0 = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    // 몸(타원체 근사) 사이 틈: 중심 거리 - 두 반지름 (수평)
    static float Radius(Renderer r) { var e = r.bounds.extents; return (e.x + e.z) * 0.5f; }

    // 우산 메시 꼭짓점이 토끼 렌더러(귀 포함) 안에 몇 개 들어가는지: 각 렌더러 bounds를 타원체로 봄
    static int Penetration(out string where)
    {
        int n = 0; where = "";
        var hits = new Dictionary<string, int>();
        foreach (var u in umbrella)
        {
            var mf = u.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            var m = mf.sharedMesh; var tr = u.transform; var verts = m.vertices;
            for (int i = 0; i < verts.Length; i += 1)
            {
                var w = tr.TransformPoint(verts[i]);
                foreach (var r in rabbitR)
                {
                    if (r.name.ToLower().Contains("blush") || r.name.ToLower().Contains("eye") || r.name.ToLower().Contains("mouth") || r.name.ToLower().Contains("nose")) continue;
                    var b = r.bounds; var d = w - b.center; var e = b.extents * 0.92f;
                    if (e.x < 1e-4f || e.y < 1e-4f || e.z < 1e-4f) continue;
                    float q = (d.x * d.x) / (e.x * e.x) + (d.y * d.y) / (e.y * e.y) + (d.z * d.z) / (e.z * e.z);
                    if (q < 1f) { n++; hits[u.name + "→" + r.name] = hits.TryGetValue(u.name + "→" + r.name, out var c) ? c + 1 : 1; }
                }
            }
        }
        where = string.Join(" ", hits.Select(kv => kv.Key + ":" + kv.Value));
        return n;
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
        float t = Time.time;
        // 덜컹거림: 프레임마다 위치의 2차 차분(가속도) 수평 크기 — 0.5초 구간 최댓값
        if (Time.frameCount != lastFrame)
        {
            lastFrame = Time.frameCount;
            void Acc(List<Vector3> h, Vector3 p, ref float m)
            {
                p.y = 0; h.Add(p); if (h.Count > 3) h.RemoveAt(0);
                if (h.Count == 3) m = Mathf.Max(m, (h[2] - 2 * h[1] + h[0]).magnitude * 1000f);
            }
            Acc(prevR, dir.rabbit.position, ref jerkR); Acc(prevF, dir.frog.position, ref jerkF);
            // 둘 사이 거리의 가속도 (m/s², 실제 시간 기준) — 길을 따라 움직이는 건 빼고 벌어짐/좁혀짐만 봄
            Vector3 a2 = dir.frog.position - dir.rabbit.position; a2.y = 0;
            dHist.Add(a2.magnitude); dtHist.Add(Mathf.Max(Time.deltaTime, 1e-4f));
            if (dHist.Count > 3) { dHist.RemoveAt(0); dtHist.RemoveAt(0); }
            if (dHist.Count == 3)
            {
                float v1 = (dHist[1] - dHist[0]) / dtHist[1], v2 = (dHist[2] - dHist[1]) / dtHist[2];
                jerkD = Mathf.Max(jerkD, Mathf.Abs(v2 - v1) / dtHist[2]);
            }
        }
        if (t >= next)
        {
            next += 0.5f;
            Vector3 a = dir.frog.position, b = dir.rabbit.position; a.y = b.y = 0;
            float dist = (a - b).magnitude;
            float gap = frogBodyR && rabbitBodyR ? dist - Radius(frogBodyR) - Radius(rabbitBodyR) : 0;
            int pen = Penetration(out var where);
            string exact = "";
            if (dir.rabbitCollider != null)
            {
                float Depth(Collider x, Collider y)
                {
                    if (x == null || y == null) return 0f;
                    return Physics.ComputePenetration(x, x.transform.position, x.transform.rotation, y, y.transform.position, y.transform.rotation, out _, out float dd) ? dd : 0f;
                }
                exact = " | 콜라이더 파고듦: 몸 " + Depth(dir.rabbitCollider, dir.frogCollider).ToString("F3") + " 손 " + Depth(dir.rabbitCollider, dir.handCollider).ToString("F3");
            }
            string jk = " 흔들림(mm/f²) 토끼 " + jerkR.ToString("F1") + " 개구리 " + jerkF.ToString("F1") + " 거리가속 " + jerkD.ToString("F2"); jerkR = jerkF = jerkD = 0;
            L("t " + t.ToString("F1") + jk + " 중심거리 " + dist.ToString("F2") + " 몸 틈(근사) " + gap.ToString("F2") + " 우산→토끼(근사) " + pen + (pen > 0 ? " (" + where + ")" : "") + exact + Probe());
        }
        if (shots.Count > 0 && t >= shots[0])
        {
            float s = shots[0]; shots.RemoveAt(0);
            Snap(Path.Combine(OUT, "pair_" + tag + "_t" + s + ".png"));
        }
        if (t > 27.5f || EditorApplication.timeSinceStartup - wall0 > 120)
        {
            EditorApplication.update -= Tick;
            Directory.CreateDirectory(OUT); File.WriteAllText(Path.Combine(OUT, "_pair_" + tag + ".txt"), log);
            EditorApplication.isPlaying = false;
        }
    }

    static void Snap(string file)
    {
        Directory.CreateDirectory(OUT);
        var cam = Camera.main; int w = 960, h = 540;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
    }
}
// touch 1796704612
// touch 1796704712
// touch 1796704807
// touch 1796704895
// touch 1796706154
// touch 1796706841
// touch 1796707254
// touch 1796707579
// touch 1796708255
// touch 1796708835

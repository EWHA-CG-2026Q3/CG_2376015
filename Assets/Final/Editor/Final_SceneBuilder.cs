#if UNITY_EDITOR
// Final_SceneBuilder.cs
// 기말 프로젝트 장면 자동 생성 (에디터 전용)
// 메뉴: CG > Final 장면 만들기 (비 오는 날의 우정)
//
//   - Assets/Mid/Mid_RainyDay.unity 를 Assets/Final/Final_RainyDay.unity 로 복사해서 그 위에 작업 (Mid 폴더는 그대로)
//   - ⑤ 조명: 모든 재질을 우리 툰 셰이더(CG/Final_Toon) 재질 Mat_Final_* 로 바꿈 (색은 Mid 재질에서 가져옴)
//   - 새 오브젝트: 토끼네 집(코드 메시, 창문 불빛 Point Light), 초롱(ProBuilder 메시), 연꽃, Spline 곡선 길
//   - 심화: 반사(S25) — Reflection Probe + 툰 셰이더가 프로브를 읽어 물웅덩이·연못에 장면이 비침
//   - 12/8 기말 안내 보완(Final_Upgrade): 돌계단 코드 메시, ⑤ 조명 2(Half Lambert), 데칼(젖은 발자국), 공지 형식 이름표
//   - 심화: VFX Graph(S27) — 반딧불 그래프를 복제해 초롱·창문 둘레에 떠다니는 따뜻한 빛가루
//   - 수업 실습 반영: S17·S18·S20 Water 텍스처(연잎, 물 흐름, 기와, 흙길), S20 Rim/Mirror, S22 Spline Animate 카메라,
//                    S23 Spline Extrude 덩굴 + bilinear 잎, S25 레이마칭 비구름, S30 FinalLabel 이름표
//   - 비: Final_RainGL(길이/속도/굵기 다양) + 물보라·파문 파티클 + 연잎 가장자리 물방울(Collision → 물보라)
//   - URP: 파티클(물보라·파문·물방울 Collision), Bloom/Vignette Volume
//   - 연출: Final_RainyDayDirector (Mid 연출 + 베지어 점프/카메라 + 함께 걷기 + 창문 불빛)
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;

public static class Final_SceneBuilder
{
    const string DIR = "Assets/Final";
    const string MID_SCENE = "Assets/Mid/Mid_RainyDay.unity";
    const string SCENE_PATH = DIR + "/Final_RainyDay.unity";
    const string MARKER = DIR + "/.runsetup";
    const string LOGFILE = DIR + "/_build_log.txt";
    const string TOON_SHADER = DIR + "/Final_Toon.shader";
    const string URP_PARTICLE_MAT = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";

    static readonly Vector3 HousePos = new Vector3(3.45f, 0f, 2.45f);
    const float HouseYaw = 12f;

    static bool silent;
    static string log = "";
    static void L(string s) { log += s + "\n"; Debug.Log("[Final] " + s); }

    [DidReloadScripts]
    static void AutoRun()
    {
        if (!File.Exists(MARKER)) return;
        File.Delete(MARKER);
        EditorApplication.delayCall += () => { silent = true; Build(); silent = false; };
    }

    [MenuItem("CG/Final 장면 만들기 (비 오는 날의 우정)", false, 51)]
    public static void Build()
    {
        log = "";
        try
        {
            if (!PrepareScene(out Scene scene)) { WriteLog("중단"); return; }

            Shader toon = AssetDatabase.LoadAssetAtPath<Shader>(TOON_SHADER);
            if (toon == null) { L("툰 셰이더를 찾지 못함: " + TOON_SHADER); WriteLog("오류"); return; }

            // ---------- Mid 연출에서 연결 정보 가져오기 ----------
            Mid_RainyDayDirector mid = Object.FindFirstObjectByType<Mid_RainyDayDirector>();
            if (mid == null) { L("Mid_RainyDayDirector를 찾지 못함"); WriteLog("오류"); return; }
            Mid_LotusUmbrella umbrella = mid.frogHand.GetComponentInChildren<Mid_LotusUmbrella>();

            // ---------- ⑤ 재질을 툰 셰이더로 ----------
            ConvertMaterials(toon);

            // ---------- 새 오브젝트 ----------
            PushAwayFromHouse();
            Transform house = BuildHouse(toon, out Light windowLight, out Renderer windowRenderer);
            BuildLantern(toon, house);
            BuildWarmGlow(house);
            BuildVine(toon, house);
            BuildLotusFlowers(toon);
            SplineContainer path = BuildPath(toon);
            BuildClouds();

            // ---------- 비, 물보라, 물방울, 웅덩이 ----------
            Transform[] puddles = BuildPuddles(toon);
            BuildReflectionProbe(toon);
            BuildRain(mid, umbrella, puddles);

            // ---------- 연출 ----------
            Final_RainyDayDirector director = BuildDirector(mid, path, windowLight, windowRenderer);

            // ---------- URP 후처리 ----------
            BuildVolume();

            // ---------- 수업 실습 반영: 텍스처와 S20 Rim ----------
            ApplyTexturesAndRim();

            // ---------- S30 채점용 이름표 ----------
            // ---------- 12/8 기말 안내 보완: 돌계단(코드 메시), ⑤ 조명 2, 데칼, 공지 형식 이름표 ----------
            Final_Upgrade.Apply();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = director.gameObject;
            L("저장: " + SCENE_PATH);
            WriteLog("완료");
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            L(e.ToString());
            WriteLog("오류");
        }
    }

    static void WriteLog(string title)
    {
        File.WriteAllText(LOGFILE, "Final 장면 만들기: " + title + "\n\n" + log);
        if (!silent) EditorUtility.DisplayDialog("Final 장면 만들기", title + "\n\n" + log, "확인");
    }

    // =====================================================================
    static bool PrepareScene(out Scene scene)
    {
        scene = default;
        if (silent)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    L("지금 열린 장면에 저장 안 된 변경이 있어서 멈췄습니다. 저장한 뒤 메뉴 CG > Final 장면 만들기를 누르세요.");
                    return false;
                }
        }
        else
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            if (File.Exists(SCENE_PATH) &&
                !EditorUtility.DisplayDialog("Final 장면 만들기",
                    SCENE_PATH + " 가 이미 있습니다.\nMid 장면에서 새로 만들어 덮어쓸까요?\n(Mat_Final_ 재질은 지우지 않고 그대로 씁니다)",
                    "덮어쓰기", "취소"))
                return false;
        }
        if (!File.Exists(MID_SCENE)) { L("Mid 장면이 없습니다: " + MID_SCENE); return false; }

        if (File.Exists(SCENE_PATH)) AssetDatabase.DeleteAsset(SCENE_PATH);
        AssetDatabase.CopyAsset(MID_SCENE, SCENE_PATH);
        scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
        L("Mid 장면을 복사해서 엶: " + SCENE_PATH);
        return true;
    }

    // =====================================================================
    //  ⑤ 재질: Mat_Mid_X (URP Lit) → Mat_Final_X (CG/Final_Toon)
    // =====================================================================
    static readonly HashSet<string> CharacterMats = new HashSet<string> { "Frog", "FrogFeet", "Rabbit", "Lotus" };
    static readonly HashSet<string> FaceMats = new HashSet<string> { "EyeWhite", "EyeBlack", "Mouth", "Blush", "Nose", "EarInner", "FrogBelly" };
    static readonly HashSet<string> GroundMats = new HashSet<string> { "Grass", "GrassFar", "Path", "Cliff", "Shore", "Water", "Puddle" };

    static void ConvertMaterials(Shader toon)
    {
        var cache = new Dictionary<Material, Material>();
        int count = 0;

        foreach (Mid_ProceduralMesh m in Object.FindObjectsByType<Mid_ProceduralMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (m.material == null) continue;
            Material fm = ToFinal(m.material, toon, cache);
            if (fm == null) continue;
            m.material = fm;
            m.Rebuild();
            EditorUtility.SetDirty(m);
            count++;
        }
        // 우리 메시가 아닌 것 (잔디 Plane 등)
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.GetComponent<Mid_ProceduralMesh>() != null) continue;
            Material src = r.sharedMaterial;
            Material fm = src != null ? ToFinal(src, toon, cache) : null;
            if (fm == null) continue;
            r.sharedMaterial = fm;
            EditorUtility.SetDirty(r);
            count++;
        }
        L("⑤ 툰 재질로 바꿈: 렌더러 " + count + "개, 재질 " + cache.Count + "개");
    }

    static Material ToFinal(Material src, Shader toon, Dictionary<Material, Material> cache)
    {
        if (cache.TryGetValue(src, out Material done)) return done;
        if (!src.name.StartsWith("Mat_Mid_") || src.shader == toon) return null;
        if (!src.HasProperty("_BaseColor")) return null;

        string key = src.name.Substring("Mat_Mid_".Length);
        Color c = src.GetColor("_BaseColor");
        float smooth = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0.5f;

        int steps = 3;
        float outline = 0f;
        if (CharacterMats.Contains(key)) outline = 0.012f;
        else if (FaceMats.Contains(key)) { outline = 0f; steps = 2; }
        else if (GroundMats.Contains(key)) { outline = 0f; steps = 2; }
        else outline = 0.009f;   // 나무, 덤불, 수국

        float spec = smooth * 0.35f;
        if (key == "EyeBlack") spec = 0.9f;
        if (key == "Water") { spec = 0.6f; steps = 3; }

        Material fm = ToonMat(key, toon, c, steps, spec, Mathf.Lerp(6f, 80f, smooth), outline);
        cache[src] = fm;
        return fm;
    }

    // Mat_Final_<name>: 이미 있으면 그대로 씀 (색을 바꿔 두었다면 유지)
    static Material ToonMat(string name, Shader toon, Color color, int steps, float spec, float shininess, float outline)
    {
        string path = DIR + "/Mat_Final_" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(toon);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_ToonSteps", steps);
        mat.SetFloat("_SpecStrength", spec);
        mat.SetFloat("_Shininess", shininess);
        mat.SetFloat("_OutlineWidth", outline);
        Color oc = color * 0.42f; oc.a = 1f;
        mat.SetColor("_OutlineColor", oc);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // =====================================================================
    //  배경: 집 자리에 있던 나무/수국을 옆으로 비킴
    // =====================================================================
    static void PushAwayFromHouse()
    {
        GameObject bg = GameObject.Find("Background");
        if (bg == null) return;
        foreach (Transform child in bg.transform)
        {
            if (child.name != "Tree" && child.name != "Hydrangea") continue;
            Vector3 d = child.position - HousePos;
            d.y = 0f;
            float need = 1.55f;
            if (d.magnitude >= need) continue;
            Vector3 dir = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.right;
            if (dir.z < -0.3f) dir = new Vector3(Mathf.Sign(dir.x + 0.001f), 0f, 0.2f).normalized;   // 길 쪽(앞)으로는 비키지 않게
            child.position = new Vector3(HousePos.x, child.position.y, HousePos.z) + dir * need;
            L("집 자리 비우기: " + child.name + " → " + child.position);
        }
    }

    // =====================================================================
    //  새 오브젝트 1: 토끼네 집
    // =====================================================================
    static Transform BuildHouse(Shader toon, out Light windowLight, out Renderer windowRenderer)
    {
        Material wall   = ToonMat("HouseWall",   toon, new Color(0.98f, 0.92f, 0.80f), 3, 0.05f, 12f, 0.012f);
        Material roof   = ToonMat("HouseRoof",   toon, new Color(0.95f, 0.52f, 0.50f), 3, 0.15f, 30f, 0.014f);
        Material door   = ToonMat("HouseDoor",   toon, new Color(0.66f, 0.45f, 0.32f), 3, 0.05f, 12f, 0f);
        Material window = ToonMat("HouseWindow", toon, new Color(0.45f, 0.30f, 0.18f), 2, 0.3f, 60f, 0f);
        Material knob   = ToonMat("HouseKnob",   toon, new Color(0.95f, 0.80f, 0.35f), 2, 0.6f, 60f, 0f);
        Material stone  = ToonMat("HouseStone",  toon, new Color(0.80f, 0.78f, 0.74f), 2, 0.05f, 10f, 0f);

        Transform root = new GameObject("RabbitHouse (토끼네 집)").transform;
        root.position = HousePos;
        root.rotation = Quaternion.Euler(0f, HouseYaw, 0f);

        Final_RabbitHouse wallPart = HousePart("Wall", root, Final_RabbitHouse.Part.Wall, wall);
        HousePart("Roof", root, Final_RabbitHouse.Part.Roof, roof);
        HousePart("Door", root, Final_RabbitHouse.Part.Door, door);
        Final_RabbitHouse win = HousePart("Window", root, Final_RabbitHouse.Part.Window, window);
        windowRenderer = win.GetComponent<MeshRenderer>();

        // 문고리, 디딤돌 (중간에 만든 둥근 메시 재사용)
        Mid_BlobMesh k = Blob("DoorKnob", root, wallPart.WallPoint(wallPart.doorAngle + 11f, 0.27f, 0.03f), knob, 0.025f, 0.025f, 0.025f, 1f, false);
        Mid_BlobMesh s = Blob("StepStone", root, wallPart.WallPoint(wallPart.doorAngle, 0f, 0.22f), stone, 0.24f, 0.16f, 0.03f, 0.3f, true);
        s.stacks = 4; s.Rebuild();
        _ = k;

        // ⑤ 창문의 따뜻한 불빛: 창문 바로 바깥의 Point Light (툰 셰이더의 추가 조명 반복문이 받음)
        GameObject lightGO = new GameObject("WindowLight (Point)");
        lightGO.transform.SetParent(root, false);
        lightGO.transform.localPosition = wallPart.WindowLightPoint(0.3f);
        windowLight = lightGO.AddComponent<Light>();
        windowLight.type = LightType.Point;
        windowLight.color = new Color(1f, 0.72f, 0.38f);
        windowLight.range = 3.2f;
        windowLight.intensity = 0.6f;
        windowLight.shadows = LightShadows.None;

        L("새 오브젝트: 토끼네 집 (벽/회전곡면 지붕/문/창문 + Point Light)");
        return root;
    }

    static Final_RabbitHouse HousePart(string name, Transform parent, Final_RabbitHouse.Part part, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Final_RabbitHouse h = go.AddComponent<Final_RabbitHouse>();
        h.part = part;
        h.material = mat;
        h.Rebuild();
        return h;
    }


    // =====================================================================
    //  새 오브젝트 3: 청사초롱 (ProBuilder 메시, S26 기말 요구)
    //  사물: 초롱 — 6각 몸체, 테두리를 남기고 뚫린 창, 뾰족한 지붕, 손잡이
    //  지정 도구: Extrude, Bevel, Delete Faces, Collapse (+ 손잡이 합치기 Merge Objects)
    //  스무딩 그룹: 6각 몸체·지붕은 각진 면(0), 손잡이 고리는 둥근 면(1)
    // =====================================================================
    static void PBCommit(ProBuilderMesh m) { m.ToMesh(); m.Refresh(); }

    static Vector3 PBCenter(ProBuilderMesh m, Face f)
    {
        var p = m.positions; Vector3 c = Vector3.zero;
        foreach (int i in f.distinctIndexes) c += p[i];
        return c / f.distinctIndexes.Count;
    }

    static Vector3 PBNormal(ProBuilderMesh m, Face f)
    {
        var p = m.positions; var ix = f.indexes; Vector3 n = Vector3.zero;
        for (int t = 0; t + 2 < ix.Count; t += 3)
            n += Vector3.Cross(p[ix[t + 1]] - p[ix[t]], p[ix[t + 2]] - p[ix[t]]);
        return n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.zero;
    }

    static List<Face> PBFaces(ProBuilderMesh m, System.Func<Vector3, Vector3, bool> pred)
    {
        return m.faces.Where(f => pred(PBCenter(m, f), PBNormal(m, f))).ToList();
    }

    static int[] PBVerts(IEnumerable<Face> faces) { return faces.SelectMany(f => f.distinctIndexes).Distinct().ToArray(); }

    // 같은 자리 정점(공유 정점)까지 함께 옮김
    static void PBMove(ProBuilderMesh m, IEnumerable<int> idx, System.Func<Vector3, Vector3> f)
    {
        var all = new List<int>();
        m.GetCoincidentVertices(idx, all);
        var p = m.positions.ToArray();
        foreach (int i in all.Distinct()) p[i] = f(p[i]);
        m.positions = p;
    }

    static float PBRad(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

    static List<Edge> PBEdges(ProBuilderMesh m, System.Func<Vector3, Vector3, bool> pred)
    {
        var res = new List<Edge>();
        var seen = new HashSet<Edge>();
        var p = m.positions;
        foreach (var we in WingedEdge.GetWingedEdges(m))
        {
            if (!seen.Add(we.edge.common)) continue;
            Edge e = we.edge.local;
            if (pred(p[e.a], p[e.b])) res.Add(e);
        }
        return res;
    }

    static void BuildLantern(Shader toon, Transform house)
    {
        Material frame = ToonMat("LanternFrame", toon, new Color(0.80f, 0.22f, 0.25f), 3, 0.15f, 30f, 0.005f);
        Material roof  = ToonMat("LanternRoof",  toon, new Color(0.20f, 0.30f, 0.58f), 3, 0.25f, 40f, 0.005f);
        Material metal = ToonMat("LanternMetal", toon, new Color(0.95f, 0.76f, 0.34f), 2, 0.7f, 60f, 0f);
        Material candle = ToonMat("LanternCandle", toon, new Color(1f, 0.85f, 0.6f), 2, 0f, 10f, 0f);
        frame.SetFloat("_Cull", 0f);    // 창이 뚫려 있어서 안쪽 면도 보이게 (양면)
        roof.SetFloat("_Cull", 0f);
        candle.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.28f) * 2.5f);
        EditorUtility.SetDirty(frame); EditorUtility.SetDirty(roof); EditorUtility.SetDirty(candle);

        const float R = 0.11f, H = 0.22f, e = 0.004f;
        var log2 = new List<string>();

        // 1) 6각 몸체: 6각 기둥
        ProBuilderMesh m = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 6, R, H, 0);
        PBCommit(m);
        foreach (var f in m.faces) f.smoothingGroup = 0;           // 각진 면
        float yTop = m.positions.Max(v => v.y), yBot = m.positions.Min(v => v.y);

        // 2) 테두리를 남기고 뚫린 창: 옆면마다 Extrude(거리 0, 면마다 따로) → 면 중심 쪽으로 줄임 → Delete Faces
        var sides = PBFaces(m, (c, n) => Mathf.Abs(n.y) < 0.3f);
        m.Extrude(sides, ExtrudeMethod.IndividualFaces, 0f); PBCommit(m);
        foreach (var f in sides)
        {
            Vector3 c = PBCenter(m, f);
            PBMove(m, f.distinctIndexes, v => new Vector3(c.x + (v.x - c.x) * 0.66f, c.y + (v.y - c.y) * 0.62f, c.z + (v.z - c.z) * 0.66f));
        }
        PBCommit(m);
        m.DeleteFaces(sides); PBCommit(m);
        log2.Add("창 " + sides.Count + "개 (Extrude + Delete Faces)");

        // 3) 뾰족한 지붕: 윗면 Extrude 0 → 넓혀 처마 → Extrude(처마 두께) → Extrude(지붕 높이) → Collapse로 한 점
        var top = PBFaces(m, (c, n) => n.y > 0.9f && c.y > yTop - 0.01f);
        m.Extrude(top, ExtrudeMethod.FaceNormal, 0f); PBCommit(m);
        PBMove(m, PBVerts(top), v => new Vector3(v.x * 1.55f, v.y, v.z * 1.55f)); PBCommit(m);
        m.Extrude(top, ExtrudeMethod.FaceNormal, 0.025f); PBCommit(m);
        float yEave = yTop + 0.025f;
        m.Extrude(top, ExtrudeMethod.FaceNormal, 0.13f); PBCommit(m);
        m.MergeVertices(PBVerts(top), false); PBCommit(m);           // Collapse: 윗면 정점을 한 점으로
        float yTip = m.positions.Max(v => v.y);

        // 4) 받침: 아랫면 Extrude 0 → 넓힘 → 아래로 Extrude
        var bot = PBFaces(m, (c, n) => n.y < -0.9f && c.y < yBot + 0.01f);
        m.Extrude(bot, ExtrudeMethod.FaceNormal, 0f); PBCommit(m);
        PBMove(m, PBVerts(bot), v => new Vector3(v.x * 1.2f, v.y, v.z * 1.2f)); PBCommit(m);
        m.Extrude(bot, ExtrudeMethod.FaceNormal, 0.03f); PBCommit(m);
        float yBase = m.positions.Min(v => v.y);

        // 5) Bevel: 처마 바깥 모서리, 받침 바깥 모서리
        int bevelCount = 0;
        try
        {
            var eave = PBEdges(m, (a, b) => Mathf.Abs(a.y - yEave) < e && Mathf.Abs(b.y - yEave) < e && PBRad(a) > R * 1.4f && PBRad(b) > R * 1.4f);
            if (eave.Count > 0 && Bevel.BevelEdges(m, eave, 0.008f) != null) bevelCount += eave.Count;
            PBCommit(m);
            var baseEdges = PBEdges(m, (a, b) => Mathf.Abs(a.y - yBase) < e && Mathf.Abs(b.y - yBase) < e && PBRad(a) > R * 1.1f && PBRad(b) > R * 1.1f);
            if (baseEdges.Count > 0 && Bevel.BevelEdges(m, baseEdges, 0.008f) != null) bevelCount += baseEdges.Count;
            PBCommit(m);
        }
        catch (System.Exception ex) { L("초롱 Bevel 경고: " + ex.Message); }
        log2.Add("Bevel 모서리 " + bevelCount + "개");

        // 6) 면별 재질: 몸체 테두리 = 빨강, 지붕·받침 = 파랑 (청사초롱)
        m.SetMaterial(m.faces, frame);
        var roofFaces = PBFaces(m, (c, n) => c.y > yTop + 0.001f || c.y < yBot - 0.001f);
        m.SetMaterial(roofFaces, roof);
        PBCommit(m);

        // 7) 손잡이: 고리(Torus, 둥근 면 smoothing 1)를 세워 꼭대기에 놓고 Merge Objects로 하나로 합침
        ProBuilderMesh ring = ShapeGenerator.GenerateTorus(PivotLocation.Center, 8, 16, 0.04f, 0.009f, true, 360f, 360f);
        PBCommit(ring);
        Quaternion stand = Quaternion.Euler(90f, 0f, 0f);
        Vector3 ringPos = new Vector3(0f, yTip + 0.03f, 0f);
        PBMove(ring, Enumerable.Range(0, ring.vertexCount), v => stand * v + ringPos);
        foreach (var f in ring.faces) f.smoothingGroup = 1;
        ring.SetMaterial(ring.faces, metal);
        PBCommit(ring);
        CombineMeshes.Combine(new List<ProBuilderMesh> { m, ring }, m);
        Object.DestroyImmediate(ring.gameObject);
        PBCommit(m);
        float yHandle = m.positions.Max(v => v.y);

        // 8) 집 벽에서 뻗어 나온 걸이 팔 끝에 매닮 (문 왼쪽)
        Final_RabbitHouse wall = house.Find("Wall").GetComponent<Final_RabbitHouse>();
        float angle = wall.doorAngle + 30f;   // 문 오른쪽, 창문 왼쪽 (마지막 장면에서 캐릭터에 가려지지 않게)
        const float armY = 0.6f, hangR = 0.92f;
        Vector3 armBase = wall.WallPoint(angle, armY);
        Vector3 radial = new Vector3(armBase.x, 0f, armBase.z).normalized;
        Mid_BlobMesh arm = Blob("LanternArm", house, armBase, metal, 0.012f, 0.012f, hangR - PBRad(armBase) + 0.02f, 0.1f, true);
        arm.transform.localRotation = Quaternion.FromToRotation(Vector3.up, radial);

        m.gameObject.name = "PB_Lantern (ProBuilder 초롱)";
        m.transform.SetParent(house, false);
        m.transform.localPosition = radial * hangR + Vector3.up * (armY - yHandle + 0.01f);

        // 안에서 빛나는 촛불 + Point Light (툰 셰이더의 추가 조명으로 둘레가 따뜻해짐)
        Mid_BlobMesh flame = Blob("Candle", m.transform, new Vector3(0f, -0.03f, 0f), candle, 0.03f, 0.03f, 0.06f, 0.6f, true);
        _ = flame;
        GameObject lightGO = new GameObject("LanternLight (Point)");
        lightGO.transform.SetParent(m.transform, false);
        Light light = lightGO.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.66f, 0.35f);
        light.range = 1.8f;
        light.intensity = 1.4f;
        light.shadows = LightShadows.None;

        EditorUtility.SetDirty(m);
        L("새 오브젝트: ProBuilder 초롱 — " + string.Join(", ", log2) + ", 지붕 Collapse, 손잡이 Merge, 스무딩 그룹 0/1, 면 " + m.faceCount + "개");
    }



    // =====================================================================
    //  S23 실습: Spline Extrude 덩굴 줄기 + bilinear patch 나뭇잎 (토끼네 집 벽)
    //  S23 과제 2·3과 같은 방법: 줄기는 Spline Extrude, 잎은 네 모서리를 섞은 bilinear patch + 잎 텍스처
    // =====================================================================
    // S23 과제의 잎 네 모서리 (교수자 Finish 값)
    static readonly Vector3 C00 = new Vector3(-0.199f,  0.123f, -0.535f);
    static readonly Vector3 C10 = new Vector3(-1.315f,  0.506f, -0.768f);
    static readonly Vector3 C01 = new Vector3(-0.240f,  0.451f,  0.268f);
    static readonly Vector3 C11 = new Vector3(-1.207f, -0.420f,  0.395f);

    static void BuildVine(Shader toon, Transform house)
    {
        Final_RabbitHouse wall = house.Find("Wall").GetComponent<Final_RabbitHouse>();
        Material stem = ToonMat("VineStem", toon, new Color(0.42f, 0.55f, 0.26f), 3, 0.05f, 20f, 0f);
        Material leaf = ToonMat("VineLeaf", toon, new Color(1f, 1f, 1f), 3, 0.15f, 40f, 0f);
        Texture leafTex = AssetDatabase.LoadAssetAtPath<Texture>(DIR + "/Textures/Tex_Final_VineLeaf.png");
        leaf.SetTexture("_BaseMap", leafTex);
        leaf.SetFloat("_Cutoff", 0.4f);        // 잎 모양 밖(투명)은 잘라 냄
        leaf.SetFloat("_Cull", 0f);            // 위에서 보든 아래에서 보든 (S23 Render Face: Both)
        leaf.SetFloat("_UVMode", 0f);
        EditorUtility.SetDirty(leaf);

        // 1) 줄기: 벽을 따라 지그재그로 오르는 Spline (집 오른쪽 앞, 창문 오른쪽)
        GameObject go = new GameObject("Vine (S23 Spline Extrude)");
        go.transform.SetParent(house, false);
        SplineContainer container = go.AddComponent<SplineContainer>();
        // 문 왼쪽(-90 - 24°) 아래에서 지그재그로 올라 문 위(-90°)로 휘어 감 (카메라가 늘 보는 앞쪽 벽)
        float[] ang = { -118f, -126f, -116f, -124f, -112f, -100f, -86f };
        float[] hy  = { 0.0f, 0.13f, 0.26f, 0.39f, 0.53f, 0.66f, 0.74f };
        var knots = new List<float3>();
        for (int i = 0; i < ang.Length; i++)
        {
            Vector3 p = wall.WallPoint(ang[i], hy[i], 0.02f);
            knots.Add(new float3(p.x, p.y, p.z));
        }
        container.Spline = new Spline(knots, TangentMode.AutoSmooth);

        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        SplineExtrude ex = go.AddComponent<SplineExtrude>();
        ex.targetMesh = new Mesh { name = "Final_VineMesh" };
        mf.sharedMesh = ex.targetMesh;
        ex.Container = container;
        ex.Radius = 0.016f;          // 줄기 굵기
        ex.Sides = 6;                // 단면 다각형의 변 수
        ex.SegmentsPerUnit = 30f;
        ex.Capped = true;
        ex.Range = new Vector2(0f, 1f);
        ex.RebuildOnSplineChange = true;
        ex.Rebuild();
        mr.sharedMaterial = stem;

        // 2) 잎: 줄기 위의 t 지점마다 잎 꼭지(Corner00)를 붙이고, 벽 바깥쪽으로 좌우 번갈아 뻗게 (S23 BuildLeaves와 같음)
        Vector3 cAvg = (C00 + C10 + C01 + C11) * 0.25f;
        Vector3 leafDir = cAvg - C00; leafDir.y = 0f; leafDir.Normalize();
        float[] ts = { 0.08f, 0.2f, 0.32f, 0.44f, 0.56f, 0.68f, 0.8f, 0.9f, 0.98f };
        for (int i = 0; i < ts.Length; i++)
        {
            Vector3 p = (Vector3)container.EvaluatePosition(ts[i]);   // 월드
            Vector3 outH = p - house.position; outH.y = 0f; outH.Normalize();
            outH = Quaternion.AngleAxis(i % 2 == 0 ? 50f : -50f, Vector3.up) * outH;

            GameObject leafRoot = new GameObject("Leaf_" + (i + 1).ToString("00"));
            leafRoot.transform.SetParent(go.transform, true);
            leafRoot.transform.position = p;
            leafRoot.transform.rotation = Quaternion.FromToRotation(leafDir, outH) * Quaternion.Euler(0f, 0f, (i % 3 - 1) * 12f);

            GameObject patch = new GameObject("BilinearPatch");
            patch.transform.SetParent(leafRoot.transform, false);
            patch.AddComponent<MeshFilter>();
            patch.AddComponent<MeshRenderer>().sharedMaterial = leaf;
            GameObject corners = new GameObject("Corners");
            corners.transform.SetParent(patch.transform, false);
            Transform c00 = Corner(corners.transform, "Corner00", C00);
            Transform c10 = Corner(corners.transform, "Corner10", C10);
            Transform c01 = Corner(corners.transform, "Corner01", C01);
            Transform c11 = Corner(corners.transform, "Corner11", C11);
            patch.SetActive(false);
            Final_BilinearPatch bp = patch.AddComponent<Final_BilinearPatch>();
            bp.corner00 = c00; bp.corner10 = c10; bp.corner01 = c01; bp.corner11 = c11;
            bp.uSegments = 4; bp.vSegments = 4;
            patch.SetActive(true);
            float sc = 0.13f + 0.03f * (i % 3);
            patch.transform.localScale = Vector3.one * sc;
            patch.transform.localPosition = -C00 * sc;     // 꼭지(Corner00)가 줄기 위에 오도록
        }
        L("S23: 집 벽 덩굴 (Spline Extrude) + bilinear patch 잎 " + ts.Length + "장 (잎 텍스처, 알파 잘라 내기)");
    }

    static Transform Corner(Transform parent, string name, Vector3 local)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = local;
        return g.transform;
    }

    // =====================================================================
    //  S25 레이마칭: 하늘에 잿빛 비구름 (쿼드를 창문 삼아 구름 덩어리를 그림, S24 알파 블렌딩)
    // =====================================================================
    static void BuildClouds()
    {
        string matPath = DIR + "/Mat_Final_RainCloud.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            Shader sh = AssetDatabase.LoadAssetAtPath<Shader>(DIR + "/Final_RaymarchCloud.shader");
            if (sh == null) { L("구름 셰이더가 없어 건너뜀"); return; }
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetColor("_CloudColor", new Color(0.56f, 0.59f, 0.66f));   // 하늘(0.66, 0.73, 0.84)보다 어두운 잿빛 비구름
        mat.SetFloat("_Radius", 0.47f);
        mat.SetFloat("_Density", 9f);
        mat.SetFloat("_NoiseScale", 4f);
        EditorUtility.SetDirty(mat);
        Transform root = new GameObject("RainClouds (S25 Raymarching)").transform;
        Vector3[] pos = { new Vector3(-3.8f, 3.7f, 12f), new Vector3(0.8f, 4.3f, 14f), new Vector3(4.8f, 3.6f, 12.5f), new Vector3(-7.5f, 4.1f, 14f), new Vector3(8.6f, 4.2f, 14.5f), new Vector3(2.6f, 3.3f, 11.5f) };
        Vector3[] size = { new Vector3(8f, 3.6f, 8f), new Vector3(9f, 3.8f, 9f), new Vector3(7.5f, 3.2f, 7.5f), new Vector3(8f, 3.4f, 8f), new Vector3(8f, 3.5f, 8f), new Vector3(6f, 2.6f, 6f) };
        for (int i = 0; i < pos.Length; i++)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Cloud";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(root, false);
            q.transform.position = pos[i];
            q.transform.localScale = size[i];
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        L("S25: 레이마칭 비구름 " + pos.Length + "개 (Final_RaymarchCloud)");
    }

    // =====================================================================
    //  수업 실습 반영: 텍스처(S17·S18), 흐르는 물(S20 Water), 윤곽 빛(S20 Rim)
    // =====================================================================
    static void ApplyTexturesAndRim()
    {
        // 연잎 우산·연못 연잎: UV가 없는 중간 메시라 물체 기준 (x, z)를 UV로. 가운데가 (0.5, 0.5)에 오게
        Look("Lotus", "Tex_Final_LotusLeaf.png", 1, new Vector2(0.45f, 0.45f), new Vector2(0.5f, 0.5f), Vector2.zero);
        // 연못·웅덩이: 월드 (x, z)를 UV로, 시간에 따라 흐름 (S20 Water + S18 Repeat)
        Look("Water", "Tex_Final_Water.png", 2, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.03f, 0.02f));
        Look("PuddleWater", "Tex_Final_Water.png", 2, new Vector2(0.8f, 0.8f), Vector2.zero, new Vector2(0.02f, 0.03f));
        // 흙길: 중간의 흙길 조각(UV 없음)과 Spline 길이 같은 재질 → 월드 (x, z)로 자갈 무늬를 되풀이
        Look("Path", "Tex_Final_PathDirt.png", 2, new Vector2(0.9f, 0.9f), Vector2.zero, Vector2.zero);
        // 지붕: 회전 곡면을 만든 (둘레, 단면)을 UV로 → 비늘 기와가 줄지어 감 (Tiling 10 x 5)
        Look("HouseRoof", "Tex_Final_RoofTile.png", 0, new Vector2(10f, 5f), Vector2.zero, Vector2.zero);

        // S20 Rim: 비 오는 저녁, 캐릭터 윤곽에 하늘빛이 은은하게
        foreach (string n in new[] { "Frog", "FrogFeet", "Rabbit" })
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(DIR + "/Mat_Final_" + n + ".mat");
            if (m == null) continue;
            m.SetColor("_RimColor", new Color(0.16f, 0.18f, 0.26f));
            m.SetFloat("_RimPower", 3f);
            EditorUtility.SetDirty(m);
        }
        L("텍스처: 연잎(물체 XZ), 연못·웅덩이(월드 XZ, 흐름), 흙길(월드 XZ), 지붕 기와(메시 UV) / S20 Rim: 개구리·토끼");
    }

    static void Look(string mat, string tex, int uvMode, Vector2 tiling, Vector2 offset, Vector2 flow)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(DIR + "/Mat_Final_" + mat + ".mat");
        Texture t = AssetDatabase.LoadAssetAtPath<Texture>(DIR + "/Textures/" + tex);
        if (m == null || t == null) { L("텍스처 건너뜀: " + mat + " / " + tex); return; }
        m.SetTexture("_BaseMap", t);
        m.SetTextureScale("_BaseMap", tiling);
        m.SetTextureOffset("_BaseMap", offset);
        m.SetFloat("_UVMode", uvMode);
        m.SetVector("_Flow", new Vector4(flow.x, flow.y, 0f, 0f));
        EditorUtility.SetDirty(m);
    }

    // =====================================================================
    //  S30 FinalLabel: 채점 대상 오브젝트 위의 이름표 (Play 중 L 키로 켜고 끔)
    // =====================================================================
    static void AddLabels(Mid_LotusUmbrella umbrella, Transform house, SplineContainer path, Transform[] puddles)
    {
        int n = 0;
        void Label(GameObject go, string text, Vector3 offset)
        {
            if (go == null) return;
            var label = go.AddComponent<FinalLabel>();
            var so = new SerializedObject(label);
            so.FindProperty("label").stringValue = text;
            so.FindProperty("offset").vector3Value = offset;
            so.ApplyModifiedPropertiesWithoutUndo();
            n++;
        }
        GameObject Find(string name) { return GameObject.Find(name); }

        Label(Find("Frog"), "개구리: ④ 변환·Hierarchy, ⑥ 베지어 점프", new Vector3(0f, 0.75f, 0f));
        Label(Find("Rabbit"), "토끼: ④ 변환(표정), ⑤ 툰 셰이더", new Vector3(0f, 1.25f, 0f));
        if (umbrella != null) Label(umbrella.gameObject, "코드 메시(반복문): 연잎 우산", new Vector3(0f, 2.15f, 0f));
        Label(Find("Rain (GL) + Splash"), "③ GL 빗줄기 + 파티클 물보라", new Vector3(-2.2f, 2.6f, -1.5f));
        Label(house.gameObject, "코드 메시: 토끼네 집 (⑥ 회전 곡면 지붕)", new Vector3(0f, 1.95f, 0f));
        Transform lantern = house.Find("PB_Lantern (ProBuilder 초롱)");
        if (lantern != null) Label(lantern.gameObject, "ProBuilder: 청사초롱", new Vector3(0f, 0.3f, 0f));
        Transform vine = house.Find("Vine (S23 Spline Extrude)");
        if (vine != null)
        {
            // 이름표를 덩굴 중간 높이, 벽 바깥쪽에 띄움
            Vector3 mid = (Vector3)vine.GetComponent<SplineContainer>().EvaluatePosition(0.5f);
            Vector3 outward = mid - house.position; outward.y = 0f; outward.Normalize();
            Label(vine.gameObject, "S23 Spline Extrude 덩굴 + bilinear 잎", mid - vine.position + outward * 0.35f + Vector3.up * 0.15f);
        }
        Final_LotusFlower flower = Object.FindFirstObjectByType<Final_LotusFlower>();
        if (flower != null) Label(flower.gameObject, "⑥ 베지어 곡면: 연꽃", new Vector3(0f, 0.45f, 0f));
        if (path != null) Label(path.gameObject, "⑥ Spline: 함께 걷는 길", new Vector3(1.3f, 0.3f, -0.95f));
        if (puddles != null && puddles.Length > 0) Label(puddles[0].gameObject, "심화: 반사 웅덩이 (Reflection Probe)", new Vector3(0f, 0.25f, 0f));
        // 빛가루 이름표는 창문 쪽 VFX에 (초롱 이름표와 겹치지 않게)
        var glows = house.GetComponentsInChildren<UnityEngine.VFX.VisualEffect>();
        if (glows.Length > 0) Label(glows[glows.Length - 1].gameObject, "심화: VFX Graph 빛가루", new Vector3(0.25f, 1.25f, 0f));
        Label(Find("RainClouds (S25 Raymarching)"), "레이마칭 비구름", new Vector3(1.2f, 6.2f, 14f));
        L("S30 FinalLabel 이름표 " + n + "개 (Play 중 L 키로 켜고 끔)");
    }

    // =====================================================================
    //  [심화] VFX Graph (S27): 초롱과 창문 둘레를 떠다니는 따뜻한 빛가루
    //  S27_Firefly.vfx를 복제한 Final_WarmGlow.vfx — 값만 바꿈:
    //    Rate 0.5 → 3, Capacity 10 → 48, Set Color 초록 HDR → 따뜻한 주황 HDR (Bloom으로 번짐)
    //  그래프가 Local 공간이라, Visual Effect 오브젝트의 크기(0.5배)로 떠다니는 범위를 줄임
    // =====================================================================
    static void BuildWarmGlow(Transform house)
    {
        const string VFX_PATH = DIR + "/Final_WarmGlow.vfx";
        var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.VFX.VisualEffectAsset>(VFX_PATH);
        if (asset == null) { L("VFX Graph 파일이 없어 빛가루는 건너뜀: " + VFX_PATH); return; }

        const float scale = 0.5f;
        var spots = new List<Vector3>();
        Transform lantern = house.Find("PB_Lantern (ProBuilder 초롱)");
        if (lantern != null) spots.Add(lantern.position);
        Light window = house.GetComponentsInChildren<Light>().FirstOrDefault(l => l.name.StartsWith("WindowLight"));
        if (window != null) spots.Add(window.transform.position);

        foreach (Vector3 p in spots)
        {
            GameObject go = new GameObject("WarmGlow (VFX Graph)");
            go.transform.SetParent(house, true);
            // 그래프의 상자 가운데가 (0, 1.5, 0)이므로, 크기를 줄인 만큼 내려서 상자 가운데를 불빛에 맞춤
            go.transform.position = p - Vector3.up * (1.5f * scale);
            go.transform.localScale = Vector3.one * scale;
            var vfx = go.AddComponent<UnityEngine.VFX.VisualEffect>();
            vfx.visualEffectAsset = asset;
        }
        L("[심화] VFX Graph 빛가루 " + spots.Count + "곳 (초롱, 창문) — Final_WarmGlow.vfx (S27_Firefly 복제)");
    }

    // =====================================================================
    //  [심화] 반사 (S25 Reflection Probe)
    //  프로브가 웅덩이 높이에서 주변(하늘, 나무, 집, 초롱)을 큐브맵으로 찍어 두고,
    //  S20 Mirror처럼 툰 셰이더가 _EnvCube(구운 큐브맵)를 시선이 튕겨 나가는 방향으로 읽어 물웅덩이·연못에 비침.
    //  Box Projection으로 가까운 물체의 위치를 맞춤.
    //  캐릭터는 계속 움직이므로 찍을 때 잠깐 꺼서 배경만 담음 (S25처럼 미리 구워 두는 방식)
    // =====================================================================
    static void BuildReflectionProbe(Shader toon)
    {
        GameObject go = new GameObject("ReflectionProbe (반사, 심화)");
        go.transform.position = new Vector3(-1.7f, 0.12f, 0.4f);   // 웅덩이 높이, 연못과 큰 웅덩이 사이
        ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
        probe.resolution = 256;
        probe.boxProjection = true;
        probe.size = new Vector3(12f, 7f, 10f);
        probe.importance = 1;
        var so = new SerializedObject(probe);
        var dyn = so.FindProperty("m_RenderDynamicObjects");
        if (dyn != null) { dyn.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }

        // 캐릭터를 잠깐 끄고 굽기
        var hidden = new List<GameObject>();
        foreach (string n in new[] { "Frog", "Rabbit" })
        {
            GameObject c = GameObject.Find(n);
            if (c != null) { c.SetActive(false); hidden.Add(c); }
        }
        string path = DIR + "/Final_ReflectionProbe.exr";
        bool ok = false;
        try { ok = Lightmapping.BakeReflectionProbe(probe, path); }
        finally { foreach (var c in hidden) c.SetActive(true); }
        if (ok)
        {
            AssetDatabase.ImportAsset(path);
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
        }
        // S20 Mirror 방식: 구운 큐브맵을 재질의 _EnvCube 칸에 넣고 _Reflectivity만큼 섞음
        Texture cube = ok ? AssetDatabase.LoadAssetAtPath<Texture>(path) : null;
        SetReflect("PuddleWater", cube, 0.6f, 0.05f);
        SetReflect("Water", cube, 0.3f, 0.1f);
        L("[심화] Reflection Probe (Box Projection) 굽기 " + (ok ? "완료" : "실패") + " + 툰 셰이더 반사: 물웅덩이·연못");
    }

    static void SetReflect(string name, Texture cube, float reflectivity, float roughness)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DIR + "/Mat_Final_" + name + ".mat");
        if (mat == null || cube == null) return;
        mat.SetTexture("_EnvCube", cube);
        mat.SetFloat("_Reflectivity", reflectivity);
        mat.SetFloat("_Roughness", roughness);
        EditorUtility.SetDirty(mat);
    }

    // =====================================================================
    //  새 오브젝트 2: 연꽃 (베지어 곡면 꽃잎)
    // =====================================================================
    static void BuildLotusFlowers(Shader toon)
    {
        string path = DIR + "/Mat_Final_LotusFlower.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = ToonMat("LotusFlower", toon, Color.white, 3, 0.15f, 30f, 0.004f);
            mat.SetFloat("_VertexColorAmount", 1f);
            mat.SetColor("_OutlineColor", new Color(0.62f, 0.30f, 0.42f));
            EditorUtility.SetDirty(mat);
        }

        GameObject pondGO = GameObject.Find("LotusPond");
        Transform pond = pondGO != null ? pondGO.transform : null;
        Vector3 basePos = pond != null ? pond.position : new Vector3(-2.5f, 0f, 1.7f);

        Vector3[] spots = { new Vector3(-0.45f, 0.02f, 0.15f), new Vector3(0.05f, 0.02f, -0.3f), new Vector3(0.62f, 0.02f, 0.3f) };
        float[] sizes = { 0.85f, 0.65f, 0.5f };
        for (int i = 0; i < spots.Length; i++)
        {
            GameObject go = new GameObject("LotusFlower (연꽃)");
            if (pond != null) go.transform.SetParent(pond, false);
            go.transform.localPosition = pond != null ? spots[i] : basePos + spots[i];
            go.transform.localRotation = Quaternion.Euler(0f, i * 40f, 0f);
            go.transform.localScale = Vector3.one * sizes[i];
            Final_LotusFlower f = go.AddComponent<Final_LotusFlower>();
            f.material = mat;
            if (i == 2)   // 작은 꽃봉오리: 꽃잎을 덜 눕힘
            {
                f.layers = new[]
                {
                    new Final_LotusFlower.Layer { count = 6, tilt = 22f, length = 0.26f, width = 0.08f, yawOffset = 0f },
                    new Final_LotusFlower.Layer { count = 5, tilt = 8f,  length = 0.24f, width = 0.075f, yawOffset = 30f },
                };
            }
            f.Rebuild();
        }
        L("새 오브젝트: 연꽃 " + spots.Length + "송이 (3차 베지어 곡면 꽃잎)");
    }

    // =====================================================================
    //  ⑥ Spline 길: 두 캐릭터가 서 있는 곳 → 토끼네 집 문 앞
    // =====================================================================
    static SplineContainer BuildPath(Shader toon)
    {
        GameObject go = new GameObject("WalkPath (Spline)");
        SplineContainer container = go.AddComponent<SplineContainer>();

        Quaternion rot = Quaternion.Euler(0f, HouseYaw, 0f);
        Vector3 doorFront = HousePos + rot * new Vector3(-0.9f, 0f, -1.35f);   // 집 왼쪽 앞 (카메라에 집이 가려지지 않게)
        var knots = new List<float3>
        {
            new float3(0.1f, 0f, 0.05f),      // 둘이 서 있던 곳 (가운데)
            new float3(0.3f, 0f, -0.7f),      // 먼저 카메라 쪽으로 몇 걸음
            new float3(1.3f, 0f, -0.9f),      // 오른쪽으로 꺾어서
            new float3(2.1f, 0f, -0.25f),
            new float3(doorFront.x - 0.05f, 0f, doorFront.z - 0.6f),
            new float3(doorFront.x, 0f, doorFront.z),   // 토끼네 집 문 앞
        };
        container.Spline = new Spline(knots, TangentMode.AutoSmooth);

        Material pathMat = AssetDatabase.LoadAssetAtPath<Material>(DIR + "/Mat_Final_Path.mat");
        if (pathMat == null) pathMat = ToonMat("Path", toon, new Color(0.86f, 0.76f, 0.58f), 2, 0.1f, 20f, 0f);

        GameObject meshGO = new GameObject("WalkPath Mesh");
        meshGO.transform.SetParent(go.transform, false);
        Final_SplinePathMesh pm = meshGO.AddComponent<Final_SplinePathMesh>();
        pm.spline = container;
        pm.material = pathMat;
        pm.Rebuild();

        // 둘이 멈춰 서는 자리에 덤불이 있으면 옆으로 비킴
        GameObject bg = GameObject.Find("Background");
        if (bg != null)
            foreach (Transform child in bg.transform)
            {
                if (child.name != "Hydrangea" && child.name != "Tree") continue;
                Vector3 d = child.position - doorFront; d.y = 0f;
                if (d.magnitude >= 1.1f) continue;
                child.position = new Vector3(doorFront.x - 1.25f, child.position.y, doorFront.z + 0.35f);
                L("멈추는 자리 비우기: " + child.name + " → " + child.position);
            }

        L("⑥ Spline 길: 매듭 " + knots.Count + "개, 끝 = 집 문 앞 " + doorFront);
        return container;
    }

    // =====================================================================
    //  물웅덩이: 바닥에 붙은 납작한 메시 + 젖은 반짝임 툰 재질 (빗방울 파문이 여기서만 퍼짐)
    // =====================================================================
    static Transform[] BuildPuddles(Shader toon)
    {
        // 이전 버전에서 만든 데칼 파일 정리 (URP 데칼은 우리 툰 셰이더에 보이지 않아서 메시로 바꿈)
        if (File.Exists(DIR + "/Mat_Final_Puddle.mat")) AssetDatabase.DeleteAsset(DIR + "/Mat_Final_Puddle.mat");
        if (File.Exists(DIR + "/Final_SG_Decal.shadergraph")) AssetDatabase.DeleteAsset(DIR + "/Final_SG_Decal.shadergraph");

        Material mat = ToonMat("PuddleWater", toon, new Color(0.56f, 0.64f, 0.78f), 3, 0.8f, 60f, 0f);

        Transform root = new GameObject("Puddles (물웅덩이)").transform;
        // 길 한가운데 덩그러니 있던 웅덩이를 연못 가장자리 둘레로 옮김 (물이 고이는 자리처럼)
        Vector3[] spots = { new Vector3(-1.2f, 0f, 0.8f), new Vector3(-2.25f, 0f, 0.72f), new Vector3(-3.65f, 0f, 1.2f), new Vector3(-2.9f, 0f, 0.15f) };
        Vector2[] sizes = { new Vector2(0.45f, 0.27f), new Vector2(0.2f, 0.12f), new Vector2(0.22f, 0.13f), new Vector2(0.26f, 0.15f) };
        float[] yaws = { 15f, -10f, 60f, -25f };
        var list = new List<Transform>();
        for (int i = 0; i < spots.Length; i++)
        {
            Mid_BlobMesh p = Blob("Puddle", root, spots[i] + Vector3.up * 0.016f, mat, sizes[i].x, sizes[i].y, 0.003f, 1f, true);
            p.transform.localRotation = Quaternion.Euler(0f, yaws[i], 0f);
            p.segments = 28; p.stacks = 3; p.Rebuild();
            list.Add(p.transform);
        }
        L("물웅덩이 " + spots.Length + "개 (납작한 메시, 빗방울 파문은 웅덩이 안에서만)");
        return list.ToArray();
    }

    // =====================================================================
    //  비 + 물보라 + 파문 + 연잎 물방울
    // =====================================================================
    static void BuildRain(Mid_RainyDayDirector mid, Mid_LotusUmbrella umbrella, Transform[] puddles)
    {
        Mid_RainGL midRain = Object.FindFirstObjectByType<Mid_RainGL>();
        GameObject rainGO = midRain != null ? midRain.gameObject : new GameObject("Rain (GL)");
        Material glMat = midRain != null ? midRain.glMaterial : null;
        if (midRain != null) Object.DestroyImmediate(midRain);

        // GL 재질 복제 (Mid는 그대로)
        string glPath = DIR + "/Mat_Final_Rain.mat";
        Material finalGl = AssetDatabase.LoadAssetAtPath<Material>(glPath);
        if (finalGl == null && glMat != null)
        {
            finalGl = new Material(glMat);
            AssetDatabase.CreateAsset(finalGl, glPath);
        }

        Material splashMat = ParticleMat("Splash", new Color(0.92f, 0.96f, 1f, 0.85f));
        Material rippleMat = ParticleMat("Ripple", new Color(0.85f, 0.92f, 1f, 0.55f));

        rainGO.name = "Rain (GL) + Splash";
        rainGO.transform.position = new Vector3(0.6f, 0f, 1.3f);

        ParticleSystem splash = MakeSplash("RainSplash (Particle)", rainGO.transform, splashMat, 4000);
        ParticleSystem ripple = MakeRipple("RainRipple (Particle)", rainGO.transform, rippleMat);

        Final_RainGL rain = rainGO.AddComponent<Final_RainGL>();
        rain.glMaterial = finalGl;
        rain.areaSize = new Vector3(18f, 6f, 10f);
        rain.umbrella = umbrella;
        rain.splash = splash;
        rain.ripple = ripple;
        rain.puddles = puddles;
        rain.rippleChance = 0.9f;
        rain.dropletsPerHit = 4;

        // 연잎 가장자리 물방울: 중력으로 떨어지고, 땅(Plane)에 닿으면 Collision → 하위 파티클로 물보라
        GameObject ground = new GameObject("DripGround (Collision Plane)");
        ground.transform.SetParent(rainGO.transform, false);
        ground.transform.position = new Vector3(0f, 0.005f, 0f);

        GameObject dripGO = new GameObject("LeafDrips (Particle)");
        dripGO.transform.SetParent(rainGO.transform, false);
        ParticleSystem drips = dripGO.AddComponent<ParticleSystem>();
        drips.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = drips.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 2f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.045f);
        main.startColor = new Color(0.9f, 0.95f, 1f, 0.9f);
        main.gravityModifier = 0.9f;
        main.maxParticles = 300;
        var em = drips.emission; em.rateOverTime = 0f;
        var sh = drips.shape; sh.enabled = false;
        var col = drips.collision;
        col.enabled = true;
        col.type = ParticleSystemCollisionType.Planes;
        col.AddPlane(ground.transform);
        col.dampen = 1f;
        col.bounce = 0f;
        col.lifetimeLoss = 1f;
        var dr = dripGO.GetComponent<ParticleSystemRenderer>();
        dr.sharedMaterial = splashMat;
        dr.renderMode = ParticleSystemRenderMode.Stretch;   // 떨어지는 속도만큼 길쭉한 물방울
        dr.velocityScale = 0.05f;
        dr.lengthScale = 1.6f;

        ParticleSystem dripSplash = MakeSplash("DripSplash (Sub Emitter)", dripGO.transform, splashMat, 400);
        var se = dripSplash.emission;
        se.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });
        var dsShape = dripSplash.shape;
        dsShape.enabled = true;
        dsShape.shapeType = ParticleSystemShapeType.Cone;
        dsShape.angle = 40f;
        dsShape.radius = 0.01f;
        dsShape.rotation = new Vector3(-90f, 0f, 0f);       // 원뿔을 위로
        var dsMain = dripSplash.main;
        dsMain.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        dsMain.loop = false;
        var subs = drips.subEmitters;
        subs.enabled = true;
        subs.AddSubEmitter(dripSplash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);

        Final_LeafDrip leafDrip = dripGO.AddComponent<Final_LeafDrip>();
        leafDrip.umbrella = umbrella;
        leafDrip.drops = drips;
        drips.Play();

        L("비: Final_RainGL (가는 비 GL.LINES + 굵은 비 GL.QUADS) + 물보라/파문 파티클 + 연잎 물방울(Collision Sub Emitter)");
    }

    static Material ParticleMat(string name, Color color)
    {
        string path = DIR + "/Mat_Final_" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Material src = AssetDatabase.LoadAssetAtPath<Material>(URP_PARTICLE_MAT);
        mat = src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        mat.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // 튀어 오르는 작은 물방울 (스크립트가 Emit으로 직접 뿜음)
    static ParticleSystem MakeSplash(string name, Transform parent, Material mat, int max)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.028f, 0.05f);
        main.startColor = new Color(0.92f, 0.96f, 1f, 0.8f);
        main.gravityModifier = 0.45f;
        main.maxParticles = max;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Play();
        return ps;
    }

    // 땅에 눕혀서 퍼지는 동그란 파문
    static ParticleSystem MakeRipple(string name, Transform parent, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.16f);
        main.startColor = new Color(0.85f, 0.92f, 1f, 0.5f);
        main.gravityModifier = 0f;
        main.maxParticles = 1500;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.3f, 1f, 1.8f));
        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        colLife.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        ps.Play();
        return ps;
    }

    // =====================================================================
    //  연출
    // =====================================================================
    static Final_RainyDayDirector BuildDirector(Mid_RainyDayDirector mid, SplineContainer path, Light windowLight, Renderer windowRenderer)
    {
        GameObject go = mid.gameObject;
        go.name = "Final_Director";
        Final_RainyDayDirector d = go.AddComponent<Final_RainyDayDirector>();

        // 연결 (Mid 연출이 쓰던 것 그대로)
        d.frog = mid.frog; d.frogBody = mid.frogBody; d.frogHand = mid.frogHand;
        d.rabbit = mid.rabbit; d.rabbitBody = mid.rabbitBody;
        d.earLeft = mid.earLeft; d.earRight = mid.earRight; d.rabbitMouth = mid.rabbitMouth;
        d.blushLeft = mid.blushLeft; d.blushRight = mid.blushRight;
        d.eyeLeft = mid.eyeLeft; d.eyeRight = mid.eyeRight;
        d.happyEyeLeft = mid.happyEyeLeft; d.happyEyeRight = mid.happyEyeRight;

        // 중간에 맞춰 둔 값 (시간표는 기말용 새 값)
        d.frogStartX = mid.frogStartX; d.frogEndX = mid.frogEndX; d.hopHeight = mid.hopHeight;
        d.frogWalkYaw = mid.frogWalkYaw; d.frogLookRabbitYaw = mid.frogLookRabbitYaw; d.tiltAngle = mid.tiltAngle;
        d.blushSoft = mid.blushSoft; d.blushDeep = mid.blushDeep;
        d.earDroopAngle = mid.earDroopAngle; d.earUpAngle = mid.earUpAngle;
        d.turnAngle = mid.turnAngle; d.leanAngle = mid.leanAngle; d.leanShift = mid.leanShift;

        d.path = path;
        d.windowLight = windowLight;
        d.windowRenderer = windowRenderer;
        // S22 실습 1처럼: 카메라 경로(Spline) + Spline Animate + LookAtTarget
        Camera cam = Camera.main;
        if (cam != null)
        {
            GameObject pathGO = new GameObject("CameraPath (Spline)");
            SplineContainer camPath = pathGO.AddComponent<SplineContainer>();
            var knots = new List<float3>();
            foreach (Vector3 k in d.camKnots) knots.Add(new float3(k.x, k.y, k.z));
            camPath.Spline = new Spline(knots, TangentMode.AutoSmooth);

            GameObject targetGO = new GameObject("CameraTarget (카메라가 바라보는 곳)");
            targetGO.transform.position = d.wideLook;

            SplineAnimate anim = cam.gameObject.AddComponent<SplineAnimate>();
            anim.Container = camPath;
            anim.PlayOnAwake = false;                               // 시간표는 연출 스크립트가 Normalized Time으로 정함
            anim.Alignment = SplineAnimate.AlignmentMode.None;      // 방향은 LookAtTarget이 정함 (S22와 같음)
            anim.Loop = SplineAnimate.LoopMode.Once;
            Final_LookAtTarget look = cam.gameObject.AddComponent<Final_LookAtTarget>();
            look.target = targetGO.transform;

            d.camAnimate = anim;
            d.camTarget = targetGO.transform;
            cam.transform.position = d.camKnots[0];
            cam.transform.rotation = Quaternion.LookRotation(d.wideLook - d.camKnots[0]);
            L("S22 카메라: CameraPath(매듭 " + knots.Count + "개) + Spline Animate + Final_LookAtTarget");
        }

        Object.DestroyImmediate(mid);
        L("연출: Final_RainyDayDirector (Mid 연결 그대로, 기말 시간표 " + d.loopLength + "초)");
        return d;
    }

    // =====================================================================
    //  URP 후처리: Bloom(창문 불빛이 번지게) + Vignette
    // =====================================================================
    static void BuildVolume()
    {
        string path = DIR + "/Final_VolumeProfile.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.8f));
            bloom.name = "Bloom";
            AssetDatabase.AddObjectToAsset(bloom, profile);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.5f);
            vignette.name = "Vignette";
            AssetDatabase.AddObjectToAsset(vignette, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        GameObject go = new GameObject("Final Global Volume (Bloom)");
        Volume v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = profile;

        Camera cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
        }
        L("URP 후처리: Global Volume (Bloom, Vignette), 카메라 Post Processing 켬");
    }

    // =====================================================================
    static Mid_BlobMesh Blob(string name, Transform parent, Vector3 localPos, Material mat,
                             float radiusX, float radiusZ, float topHeight, float bottomSquash, bool pivotAtBottom)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        Mid_BlobMesh blob = go.AddComponent<Mid_BlobMesh>();
        blob.radiusX = radiusX;
        blob.radiusZ = radiusZ;
        blob.topHeight = topHeight;
        blob.bottomSquash = bottomSquash;
        blob.pivotAtBottom = pivotAtBottom;
        blob.material = mat;
        blob.Rebuild();
        return blob;
    }
}
#endif

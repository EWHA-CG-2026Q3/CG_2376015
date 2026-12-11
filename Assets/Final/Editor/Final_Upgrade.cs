#if UNITY_EDITOR
// Final_Upgrade.cs
// 기말 프로젝트 — 12/8 기말 안내 기준에 맞춘 보완 (에디터 전용)
// 메뉴: CG > Final 보완 (돌계단·조명 2·데칼·이름표)
//   지금의 Final_RainyDay 장면 위에 덧붙임 (장면을 처음부터 다시 만들지 않음, 여러 번 눌러도 같은 결과)
//   Final 장면 만들기(Final_SceneBuilder.Build)도 마지막에 이걸 부름
//
//   [기말] 코드 메시   : 토끼네 집 문 앞 반원 돌계단 (Final_StoneSteps) — 원래 있던 둥근 디딤돌(StepStone)을 바꿈
//   [기말] ⑤ 조명 2    : CG/Final_HalfLambert (Half Lambert + Normal/Occlusion Map + 젖은 반사광) → 돌계단
//   [기말] 심화: 데칼  : 집으로 가는 길 위 젖은 발자국 (URP Decal Projector, 직접 그린 발자국 텍스처)
//   [기말] ⑥ 카메라 경로: 영상 앞 30초 이름표 투어 (Final_LabelTour) — 채점 대상을 차례로 보여 줌
//   이름표             : 공지 형식 "[구분] 항목 이름: 내가 만든 것", 채점 항목 12개만
//
//   마커 Assets/Final/.upgrade 가 있으면 스크립트를 다시 불러올 때 자동 실행
//   확인용 캡처: 프로젝트 폴더/Final_Output/upgrade_*.png (Assets 밖)
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

public static class Final_Upgrade
{
    const string DIR = "Assets/Final";
    const string TEX = DIR + "/Textures";
    const string SCENE = DIR + "/Final_RainyDay.unity";
    const string MARKER = DIR + "/.upgrade";
    const string OUT = "Final_Output";
    const string URP_DECAL_MAT = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Decal.mat";

    const string STEPS_NAME = "StoneSteps (돌계단)";
    const string DECAL_NAME = "Decal_Footprints (젖은 발자국)";

    static string log = "";
    static void L(string s) { log += s + "\n"; Debug.Log("[Upgrade] " + s); }

    [DidReloadScripts]
    static void Auto()
    {
        if (!File.Exists(MARKER)) return;
        File.Delete(MARKER);
        EditorApplication.delayCall += () => Run(true);
    }

    [MenuItem("CG/Final 보완 (돌계단·조명 2·데칼·이름표)", false, 52)]
    static void Menu() { Run(false); }

    static void Run(bool capture)
    {
        log = "";
        try
        {
            if (EditorApplication.isPlaying) { L("Play 중에는 실행하지 않음"); Flush(); return; }
            if (SceneManager.GetActiveScene().path != SCENE)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { L("취소"); Flush(); return; }
                EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
            }
            Apply();
            Scene scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            L("저장: " + scene.path);
            if (capture) Capture();
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            L("오류: " + e);
        }
        Flush();
    }

    static void Flush()
    {
        Directory.CreateDirectory(OUT);
        File.WriteAllText(Path.Combine(OUT, "_upgrade_log.txt"), log);
    }

    // Final_SceneBuilder.Build()에서도 부름 (장면이 열려 있는 상태)
    public static void Apply()
    {
        SetupTextures();
        Transform house = FindByName("RabbitHouse (토끼네 집)");
        Transform steps = BuildSteps(house);
        Transform[] decals = BuildDecals();
        Relabel(steps, decals);
        BuildTour();
        ApplyTips();
    }

    // =====================================================================
    //  S29 "장면을 돋보이게 하는 팁"
    //   1) 안개: 색은 이미 하늘(카메라 배경색)과 같음 → 짙기를 올려 먼 언덕·나무가 빗속 공기에 묻히게 (가까운 캐릭터는 거의 그대로)
    //   2) 중심 오브젝트 강조: Final_VolumeProfile에 Depth of Field(Bokeh)를 더하고, 초점 거리는 Final_FocusFollow가 매 프레임 정함
    // =====================================================================
    static void ApplyTips()
    {
        float oldDensity = RenderSettings.fogDensity;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.055f;
        L("팁: 안개 짙기 " + oldDensity.ToString("F3") + " → " + RenderSettings.fogDensity.ToString("F3") + " (색 " + RenderSettings.fogColor + " = 하늘 색)");

        string path = DIR + "/Final_VolumeProfile.asset";
        var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(path);
        if (profile == null) { L("팁: Final_VolumeProfile 없음"); return; }
        if (!profile.TryGet(out DepthOfField dof))
        {
            dof = profile.Add<DepthOfField>(true);
            dof.name = "DepthOfField";
            AssetDatabase.AddObjectToAsset(dof, profile);
        }
        dof.active = true;
        dof.mode.Override(DepthOfFieldMode.Bokeh);
        dof.focusDistance.Override(3f);
        dof.focalLength.Override(42f);      // 작을수록 덜 흐림
        dof.aperture.Override(5.6f);        // 클수록 덜 흐림 → 배경만 살짝
        dof.bladeCount.Override(6);
        EditorUtility.SetDirty(dof);
        EditorUtility.SetDirty(profile);

        Transform volT = FindByName("Final Global Volume (Bloom)");
        if (volT == null) { L("팁: Global Volume 없음"); return; }
        var ff = volT.GetComponent<Final_FocusFollow>();
        if (ff == null) ff = volT.gameObject.AddComponent<Final_FocusFollow>();
        ff.tour = FindByName(TOUR_NAME)?.GetComponent<Final_LabelTour>();
        ff.storyTarget = FindByName("CameraTarget (카메라가 바라보는 곳)");
        L("팁: Depth of Field(Bokeh, f/5.6, 42mm) + 초점 자동 맞춤 (투어 대상 / 이야기 CameraTarget)");
    }

    // =====================================================================
    //  텍스처 가져오기 설정: Normal Map은 Normal map 종류로, Occlusion은 색 공간 변환 없이(Linear)
    // =====================================================================
    static void SetupTextures()
    {
        Importer(TEX + "/Tex_Final_Stone_Normal.png", ti => { ti.textureType = TextureImporterType.NormalMap; });
        Importer(TEX + "/Tex_Final_Stone_Occlusion.png", ti => { ti.sRGBTexture = false; });
        Importer(TEX + "/Tex_Final_Stone_Base.png", ti => { ti.wrapMode = TextureWrapMode.Repeat; });
        Importer(TEX + "/Tex_Final_Decal_Footprints.png", ti => { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; });
    }

    static void Importer(string path, System.Action<TextureImporter> set)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { L("텍스처 없음: " + path); return; }
        set(ti);
        ti.SaveAndReimport();
    }

    static Texture2D Tex(string name) { return AssetDatabase.LoadAssetAtPath<Texture2D>(TEX + "/" + name); }

    // =====================================================================
    //  [기말] 코드 메시 + ⑤ 조명 2: 반원 돌계단
    // =====================================================================
    static Transform BuildSteps(Transform house)
    {
        if (house == null) { L("토끼네 집을 찾지 못함"); return null; }

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(DIR + "/Final_HalfLambert.shader");
        string matPath = DIR + "/Mat_Final_StoneSteps.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
        mat.shader = shader;
        mat.SetColor("_BaseColor", new Color(1f, 0.98f, 0.95f));
        mat.SetTexture("_BaseMap", Tex("Tex_Final_Stone_Base.png"));
        mat.SetTexture("_BumpMap", Tex("Tex_Final_Stone_Normal.png"));
        mat.SetFloat("_BumpScale", 1.0f);
        mat.SetTexture("_OcclusionMap", Tex("Tex_Final_Stone_Occlusion.png"));
        mat.SetFloat("_OcclusionStrength", 0.9f);
        mat.SetColor("_DarkColor", new Color(0.42f, 0.47f, 0.64f));   // 비 오는 저녁 하늘의 푸른 기운
        mat.SetFloat("_Wetness", 0.65f);
        mat.SetFloat("_SpecStrength", 0.4f);
        mat.SetFloat("_AmbientStrength", 0.35f);
        EditorUtility.SetDirty(mat);

        // 원래 디딤돌(중간 둥근 메시)과 이전에 만든 돌계단을 지움
        foreach (string old in new[] { "StepStone", STEPS_NAME })
        {
            Transform t = house.Find(old);
            while (t != null) { Object.DestroyImmediate(t.gameObject); t = house.Find(old); }
        }

        Final_RabbitHouse wall = house.Find("Wall")?.GetComponent<Final_RabbitHouse>();
        GameObject go = new GameObject(STEPS_NAME);
        go.transform.SetParent(house, false);
        if (wall != null)
        {
            Vector3 p = wall.WallPoint(wall.doorAngle, 0f, -0.03f);   // 문 아래, 벽 살짝 안쪽 (뒷면이 벽에 묻힘)
            Vector3 outward = new Vector3(p.x, 0f, p.z).normalized;
            go.transform.localPosition = new Vector3(p.x, 0f, p.z);
            go.transform.localRotation = Quaternion.LookRotation(-outward, Vector3.up);   // 계단은 -z로 펼쳐지므로 +z가 벽 쪽
        }
        var s = go.AddComponent<Final_StoneSteps>();
        s.material = mat;
        s.Rebuild();
        var mf = go.GetComponent<MeshFilter>().sharedMesh;
        L("[기말] 코드 메시: 반원 돌계단 — " + s.steps + "층 × " + s.segments + "조각, 정점 " + mf.vertexCount + ", 삼각형 " + (mf.triangles.Length / 3)
          + ", 탄젠트 " + (mf.tangents.Length > 0 ? "있음" : "없음") + ", 위치 " + go.transform.position.ToString("F2"));
        L("[기말] ⑤ 조명 2: " + shader.name + " → " + matPath);
        return go.transform;
    }

    // =====================================================================
    //  [기말] 심화: 데칼 — 집으로 가는 Spline 길 위의 젖은 발자국 (토끼 발 + 개구리 발)
    //  URP 기본 Decal 셰이더(Shader Graphs/Decal)를 복제한 재질에 직접 그린 발자국 텍스처를 넣음 (수업 데칼 재질은 쓰지 않음)
    //  툰 셰이더와 돌 셰이더가 DBuffer를 읽어 표면 색에 섞음
    // =====================================================================
    static Transform[] BuildDecals()
    {
        foreach (var old in Object.FindObjectsByType<DecalProjector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (old.name.StartsWith("Decal_Footprints")) Object.DestroyImmediate(old.gameObject);

        string matPath = DIR + "/Mat_Final_Decal_Footprints.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            Material src = AssetDatabase.LoadAssetAtPath<Material>(URP_DECAL_MAT);
            mat = new Material(src);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        Texture2D tex = Tex("Tex_Final_Decal_Footprints.png");
        mat.SetTexture("Base_Map", tex);
        mat.SetFloat("_DrawOrder", 1f);
        if (mat.HasProperty("Normal_Blend")) mat.SetFloat("Normal_Blend", 0f);
        EditorUtility.SetDirty(mat);

        SplineContainer path = FindByName("WalkPath (Spline)")?.GetComponent<SplineContainer>();
        if (path == null) { L("WalkPath를 찾지 못함"); return new Transform[0]; }

        var director = Object.FindFirstObjectByType<Final_RainyDayDirector>();
        float[] spots = { 0.42f, 0.72f };
        var list = new List<Transform>();
        for (int i = 0; i < spots.Length; i++)
        {
            Vector3 pos = (Vector3)path.EvaluatePosition(spots[i]);
            Vector3 tan = ((Vector3)path.EvaluateTangent(spots[i]));
            tan.y = 0f; tan.Normalize();

            GameObject go = new GameObject(DECAL_NAME + (i == 0 ? "" : " " + (i + 1)));
            go.transform.position = pos + Vector3.up * 0.06f;
            // 앞(z) = 아래로 비춤, 오른쪽(x) = 걷는 방향 (텍스처의 발자국이 왼쪽 → 오른쪽으로 찍힘)
            go.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.down, tan));
            var dp = go.AddComponent<DecalProjector>();
            dp.material = mat;
            dp.size = new Vector3(1.2f, 0.3f, 0.12f);
            dp.pivot = new Vector3(0f, 0f, 0.06f);
            dp.drawDistance = 60f;
            var reveal = go.AddComponent<Final_FootprintReveal>();
            if (director != null) { reveal.director = director; reveal.frog = director.frog; reveal.rabbit = director.rabbit; }
            list.Add(go.transform);
        }
        L("[기말] 심화: 데칼 — 젖은 발자국 " + list.Count + "개 (길 " + string.Join(", ", spots.Select(s => (s * 100).ToString("F0") + "%")) + " 자리), 재질 " + matPath);
        return list.ToArray();
    }

    // =====================================================================
    //  S30 이름표: "[구분] 항목 이름: 내가 만든 것" (보고서 2. 요구사항 점검표의 항목 이름과 같게)
    // =====================================================================
    static void Relabel(Transform steps, Transform[] decals)
    {
        int removed = 0;
        foreach (var l in Object.FindObjectsByType<FinalLabel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { Object.DestroyImmediate(l); removed++; }

        int n = 0;
        void Label(Transform t, string text, Vector3 offset)
        {
            if (t == null) { L("이름표 대상 없음: " + text); return; }
            var label = t.gameObject.AddComponent<FinalLabel>();
            var so = new SerializedObject(label);
            so.FindProperty("label").stringValue = text;
            so.FindProperty("offset").vector3Value = offset;
            so.ApplyModifiedPropertiesWithoutUndo();
            n++;
        }

        var director = Object.FindFirstObjectByType<Final_RainyDayDirector>();
        Transform frogT = FindByName("Frog");
        // 개구리가 든 연잎 우산 (연못에 떠 있는 연잎도 같은 스크립트라 개구리 아래에서 찾음)
        var umbrella = frogT != null ? frogT.GetComponentInChildren<Mid_LotusUmbrella>(true) : null;
        Transform house = FindByName("RabbitHouse (토끼네 집)");

        Label(umbrella != null ? umbrella.transform : null, "[중간] ① 반복문 메시: 연잎 우산", new Vector3(0f, 2.15f, 0f));
        Label(FindByName("Frog"), "[중간] ④ 변환: 개구리 → 손 → 우산 Hierarchy", new Vector3(0f, 0.75f, 0f));
        Label(FindByName("Rain (GL) + Splash"), "[중간] 추가 요소: ③ GL 빗줄기", new Vector3(-2.2f, 2.6f, -1.5f));
        Label(steps, "[기말] 코드 메시: 반원 돌계단", new Vector3(-0.45f, 0.42f, -0.25f));
        Label(house != null ? house.Find("PB_Lantern (ProBuilder 초롱)") : null, "[기말] ProBuilder 메시: 청사초롱", new Vector3(0f, 0.3f, 0f));
        Label(FindByName("Rabbit"), "[기말] ⑤ 조명 1: 툰 셰이딩 (Blinn-Phong·림)", new Vector3(0f, 1.25f, 0f));
        Label(steps, "[기말] ⑤ 조명 2: Half Lambert 젖은 돌", new Vector3(0.45f, 0.2f, -0.35f));

        // [기말] ⑥ 카메라 경로 이름표는 BuildTour()가 투어 경로에 붙임

        var flower = Object.FindFirstObjectByType<Final_LotusFlower>();
        Label(flower != null ? flower.transform : null, "[기말] ⑥ 곡면 메시: 연꽃잎 베지어 곡면", new Vector3(0f, 0.45f, 0f));
        Label(decals.Length > 0 ? decals[0] : null, "[기말] 심화: 데칼: 젖은 발자국", new Vector3(0f, 0.2f, 0f));

        Transform warm = FindByName("House Warm Volume (Local)");
        Transform vol = warm != null ? warm : FindByName("Final Global Volume (Bloom)");
        Label(vol, "[기말] 심화: 포스트프로세싱: 비네트·집 앞 색 보정", warm != null ? new Vector3(0f, 1.6f, 0f) : new Vector3(0f, 2.5f, 0f));

        Transform puddles = FindByName("Puddles (물웅덩이)");
        // 캐릭터와 우산에 가리지 않게 개구리에서 가장 먼 웅덩이에 붙임
        Transform puddle = null;
        if (puddles != null)
            foreach (Transform c in puddles)
                if (puddle == null || frogT == null || (c.position - frogT.position).sqrMagnitude > (puddle.position - frogT.position).sqrMagnitude) puddle = c;
        Label(puddle, "[기말] 심화: 반사 또는 VFX: 반사 웅덩이", new Vector3(0f, 0.25f, 0f));

        L("이름표: 이전 " + removed + "개 지우고 " + n + "개 붙임 (Play 중 L 키)");
    }


    // =====================================================================
    //  [기말] ⑥ 카메라 경로: 이름표 투어 (영상 앞 30초)
    //  이름표가 붙은 채점 대상을 왼쪽(연못) → 가운데(두 캐릭터) → 오른쪽(토끼네 집) 순서로 돌며 바라봄
    //  매듭 자리 = 대상의 이름표 위치에서 원래 카메라 방향으로 dist만큼 뒤, dist의 절반만큼 위
    // =====================================================================
    const string TOUR_NAME = "LabelTour Camera (이름표 투어)";
    const string TOUR_PATH = "LabelTourPath (Spline)";

    static void BuildTour()
    {
        foreach (string old in new[] { TOUR_NAME, TOUR_PATH })
        {
            Transform t = FindByName(old);
            while (t != null) { Object.DestroyImmediate(t.gameObject); t = FindByName(old); }
        }
        Camera main = null;
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (c.CompareTag("MainCamera")) { main = c; break; }
        if (main == null) { L("투어: 원래 카메라를 찾지 못함"); return; }
        var director = Object.FindFirstObjectByType<Final_RainyDayDirector>();

        // 바라볼 순서 (이름표 앞부분, 거리)
        // (이름표 앞부분, 거리, 높이 비율: 클수록 위에서 내려다봄, 렌더러 가운데를 볼지)
        var order = new (string prefix, float dist, float up, bool useBounds)[]
        {
            ("[기말] ⑥ 곡면 메시", 1.5f, 0.5f, true),
            ("[기말] 심화: 반사", 1.1f, 0.22f, true),     // 낮게 비스듬히 봐야 웅덩이에 하늘·나무가 비친 모습이 보임 (Fresnel)
            ("[중간] ① 반복문 메시", 2.6f, 0.25f, true),  // 우산 잎을 앞에서 조금 위로
            ("[중간] ④ 변환", 1.6f, 0.35f, true),
            ("[기말] ⑤ 조명 1", 1.7f, 0.35f, true),
            ("[중간] 추가 요소", 3.2f, 0.5f, false),
            ("[기말] 심화: 데칼", 1.3f, 1.0f, false),
            ("[기말] 코드 메시", 1.5f, 0.5f, true),
            ("[기말] ProBuilder 메시", 1.3f, 0.3f, true),
            ("[기말] 심화: 포스트프로세싱", 2.6f, 0.35f, false),
        };
        var labels = Object.FindObjectsByType<FinalLabel>(FindObjectsSortMode.None);
        Vector3 fwd = main.transform.forward; fwd.y = 0f; fwd.Normalize();

        GameObject pathGO = new GameObject(TOUR_PATH);
        var container = pathGO.AddComponent<SplineContainer>();
        var knots = new List<Unity.Mathematics.float3>();
        var looks = new List<Transform>();

        Transform AddLook(string name, Vector3 p)
        {
            var g = new GameObject(name); g.transform.SetParent(pathGO.transform, false); g.transform.position = p;
            return g.transform;
        }

        // 시작: 원래 카메라 자리에서 장면 전체
        Vector3 center = main.transform.position + main.transform.forward * 5f;
        knots.Add(main.transform.position);
        looks.Add(AddLook("Look_00 (장면 전체)", center));

        int k = 1;
        foreach (var (prefix, dist, up, useBounds) in order)
        {
            FinalLabel hit = labels.FirstOrDefault(l => LabelText(l).StartsWith(prefix));
            if (hit == null) { L("투어: 이름표 없음 " + prefix); continue; }
            Vector3 lookP = hit.transform.position + LabelOffset(hit) * 0.55f;
            var rs = hit.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
            if (useBounds && rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                lookP = b.center;
            }
            if (prefix.Contains("포스트프로세싱"))
            {
                Transform house = FindByName("RabbitHouse (토끼네 집)");
                if (house != null) lookP = house.position + Vector3.up * 0.7f;   // 따뜻해지는 집 앞을 바라봄
            }
            Vector3 view = lookP - fwd * dist + Vector3.up * dist * up;
            knots.Add(view);
            looks.Add(AddLook("Look_" + k.ToString("00") + " " + prefix, lookP));
            k++;
        }
        // 끝: 다시 원래 카메라 자리로 (이야기 카메라로 자연스럽게 넘김)
        knots.Add(main.transform.position);
        looks.Add(AddLook("Look_" + k.ToString("00") + " (장면 전체)", center));

        container.Spline = new Spline();
        foreach (var p in knots) container.Spline.Add(new BezierKnot(p), TangentMode.AutoSmooth);

        // 투어 카메라: 원래 카메라 설정을 그대로 복사 (후처리 포함), 투어 동안 Camera.main
        GameObject camGO = new GameObject(TOUR_NAME);
        camGO.tag = "MainCamera";
        camGO.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
        Camera cam = camGO.AddComponent<Camera>();
        cam.CopyFrom(main);
        var data = camGO.AddComponent<UniversalAdditionalCameraData>();
        var mainData = main.GetComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = mainData == null || mainData.renderPostProcessing;
        cam.enabled = false;                                     // Play 때 Final_LabelTour가 켬
        var tour = camGO.AddComponent<Final_LabelTour>();
        tour.path = container;
        tour.lookTargets = looks.ToArray();
        tour.duration = 30f;
        tour.storyCamera = main;
        tour.director = director;

        // ⑥ 카메라 경로 이름표: 투어 시작 화면 가운데
        var label = pathGO.AddComponent<FinalLabel>();
        var so = new SerializedObject(label);
        so.FindProperty("label").stringValue = "[기말] ⑥ 카메라 경로: 이름표 투어 Spline";
        so.FindProperty("offset").vector3Value = center - pathGO.transform.position + Vector3.up * 1.2f;
        so.ApplyModifiedPropertiesWithoutUndo();

        L("[기말] ⑥ 카메라 경로: 이름표 투어 — 매듭 " + knots.Count + "개, " + tour.duration + "초, 바라볼 대상 " + (looks.Count - 2) + "곳");
    }

    static string LabelText(FinalLabel l) { return new SerializedObject(l).FindProperty("label").stringValue; }
    static Vector3 LabelOffset(FinalLabel l) { return new SerializedObject(l).FindProperty("offset").vector3Value; }

    static Transform FindByName(string name)
    {
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
        return null;
    }

    // =====================================================================
    //  확인용 캡처: 돌계단·발자국 클로즈업, 장면 첫 화면
    // =====================================================================
    static void Capture()
    {
        Transform steps = FindByName(STEPS_NAME);
        Transform decal = FindByName(DECAL_NAME);
        Camera main = Camera.main;
        if (main == null) return;

        var go = new GameObject("_UpgradeCaptureCam");
        Camera cam = go.AddComponent<Camera>();
        cam.CopyFrom(main);
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;

        if (steps != null)
        {
            Vector3 front = steps.position - steps.forward * 0.9f + Vector3.up * 0.45f;   // 돌계단 앞 위에서 내려다봄
            go.transform.position = front;
            go.transform.LookAt(steps.position + Vector3.up * 0.05f - steps.forward * 0.15f);
            cam.fieldOfView = 40f;
            Snap(cam, "upgrade_steps.png");
        }
        if (decal != null)
        {
            go.transform.position = decal.position + new Vector3(0f, 1.1f, 0f) - decal.up * 0.9f;
            go.transform.LookAt(decal.position);
            cam.fieldOfView = 45f;
            Snap(cam, "upgrade_decal.png");
        }
        // 투어 매듭마다 한 장씩 (매듭 자리에서 그 대상을 바라본 모습)
        Transform tp = FindByName(TOUR_PATH);
        if (tp != null)
        {
            var sc = tp.GetComponent<SplineContainer>();
            var tourC = FindByName(TOUR_NAME)?.GetComponent<Final_LabelTour>();
            cam.fieldOfView = main.fieldOfView;
            for (int i = 0; i < sc.Spline.Count && tourC != null; i++)
            {
                go.transform.position = sc.transform.TransformPoint((Vector3)sc.Spline[i].Position);
                go.transform.LookAt(tourC.lookTargets[i].position);
                Snap(cam, "tour_" + i.ToString("00") + ".png");
            }
        }
        Object.DestroyImmediate(go);
        Snap(main, "upgrade_main.png");
        L("캡처: " + OUT + "/upgrade_*.png");
    }

    static void Snap(Camera cam, string file)
    {
        int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 24);
        var prev = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory(OUT);
        File.WriteAllBytes(Path.Combine(OUT, file), tex.EncodeToPNG());
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
    }
}
#endif

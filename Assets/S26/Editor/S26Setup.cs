#if UNITY_EDITOR
// ---------------------------------------------------------------------------
//  S26 ProBuilder 실습 자동 생성 / 캡처
//  메뉴: CG > S26 1. 실습 도형 만들기 + Scene 뷰 캡처
//        CG > S26 2. 화로 다듬기 + Game 뷰 캡처
//        CG > S26 Scene 뷰만 다시 캡처
//  결과: 프로젝트 폴더/S26_Screenshots (Assets 밖)
//
//  1) S26/S26_ProBuilder 씬: PB_Pyramid, PB_Diamond, PB_House, PB_Cup
//     - 피라미드: Cube + Collapse Vertices
//     - 다이아몬드: Cube + Extrude(위/아래) + Collapse Vertices
//     - 집: Cube + Extrude + 폭 줄이기 + Weld Vertices(0.05) + 면별 재질(지붕/벽)
//     - 컵: Cylinder + Extrude(inset/파기/굽) + Bevel(0.01) + Delete Faces + Fill Hole + 스무딩 그룹(몸체 1, 안쪽 2)
//  2) S25_Landscape -> S26/S26_Landscape 로 Save As, PB_FireBowl
//     - Cylinder + Insert Edge Loop(가운데 불룩) + Extrude(테두리/안쪽 파기) + Bevel
//     - 다리 Cube 3개 Merge Objects, 안쪽 면 어두운 재질, 스무딩, 테두리 윗면 UV(World Space, Tile)
//     - 기존 화로 자식(숯, Point Light, 연기, 용암)을 PB_FireBowl로 옮기고 기존 FireBowl은 끔
// ---------------------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.ProBuilder;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using EditorUtility = UnityEditor.EditorUtility;

public static class S26Setup
{
    const string DIR        = "Assets/S26";
    const string PB_SCENE   = DIR + "/S26_ProBuilder_auto.unity";   // 교수님 씬(S26_ProBuilder.unity)과 겹치지 않게
    const string SRC_LAND   = "Assets/S25/S25_Landscape.unity";
    const string DST_LAND   = DIR + "/S26_Landscape_auto.unity";
    const string OUT_DIR    = "S26_Screenshots";
    const string SHOT_SCENE = "01_SceneView_피라미드_다이아몬드_집_컵.png";
    const string SHOT_GAME  = "02_GameView_ProBuilder_화로.png";
    const int W = 1920, H = 1080;

    static string log = "";
    static void L(string s) { log += s + "\n"; Debug.Log("[S26] " + s); }

    // =====================================================================
    //  재질
    // =====================================================================
    static Material Mat(string name, Color c, float smooth = 0.3f, float metal = 0f)
    {
        string path = DIR + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c); m.color = c;
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    // =====================================================================
    //  ProBuilder 도우미
    // =====================================================================
    static void Commit(ProBuilderMesh m) { m.ToMesh(); m.Refresh(); }

    static Vector3 Center(ProBuilderMesh m, Face f)
    {
        var p = m.positions; Vector3 c = Vector3.zero;
        foreach (int i in f.distinctIndexes) c += p[i];
        return c / f.distinctIndexes.Count;
    }

    static Vector3 Normal(ProBuilderMesh m, Face f)
    {
        var p = m.positions; var ix = f.indexes;
        Vector3 n = Vector3.zero;
        for (int t = 0; t + 2 < ix.Count; t += 3)
            n += Vector3.Cross(p[ix[t + 1]] - p[ix[t]], p[ix[t + 2]] - p[ix[t]]);
        return n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.zero;
    }

    static float MinY(ProBuilderMesh m) { return m.positions.Min(v => v.y); }
    static float MaxY(ProBuilderMesh m) { return m.positions.Max(v => v.y); }
    static float Rad(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

    static List<Face> Faces(ProBuilderMesh m, Func<Vector3, Vector3, bool> pred)
    {
        return m.faces.Where(f => pred(Center(m, f), Normal(m, f))).ToList();
    }

    static int[] Verts(IEnumerable<Face> faces)
    {
        return faces.SelectMany(f => f.distinctIndexes).Distinct().ToArray();
    }

    static int[] VertsWhere(ProBuilderMesh m, Func<Vector3, bool> pred)
    {
        var p = m.positions;
        return Enumerable.Range(0, p.Count).Where(i => pred(p[i])).ToArray();
    }

    // 같은 자리(공유 정점)까지 포함해서 위치를 바꿈
    static void Move(ProBuilderMesh m, IEnumerable<int> idx, Func<Vector3, Vector3> f)
    {
        var all = new List<int>();
        m.GetCoincidentVertices(idx, all);
        var p = m.positions.ToArray();
        foreach (int i in all.Distinct()) p[i] = f(p[i]);
        m.positions = p;
    }

    static void ScaleXZ(ProBuilderMesh m, IEnumerable<int> idx, float sx, float sz)
    {
        Move(m, idx, v => new Vector3(v.x * sx, v.y, v.z * sz));
    }

    static List<Edge> Edges(ProBuilderMesh m, Func<Vector3, Vector3, bool> pred)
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

    static int BevelWhere(ProBuilderMesh m, float amount, Func<Vector3, Vector3, bool> pred)
    {
        var edges = Edges(m, pred);
        if (edges.Count > 0) { Bevel.BevelEdges(m, edges, amount); Commit(m); }
        return edges.Count;
    }

    // 구멍 가장자리(짝 없는 모서리)를 찾아 새 면으로 막음 (Fill Hole)
    static Face FillHole(ProBuilderMesh m, Vector3 wantNormal)
    {
        var border = WingedEdge.GetWingedEdges(m).Where(w => w.opposite == null).ToList();
        if (border.Count == 0) return null;
        var byCommon = new Dictionary<int, int>();
        foreach (var w in border)
        {
            if (!byCommon.ContainsKey(w.edge.common.a)) byCommon[w.edge.common.a] = w.edge.local.a;
            if (!byCommon.ContainsKey(w.edge.common.b)) byCommon[w.edge.common.b] = w.edge.local.b;
        }
        // 가장자리 순서대로 정렬
        var next = new Dictionary<int, int>();
        foreach (var w in border) next[w.edge.common.a] = w.edge.common.b;
        var order = new List<int>();
        int start = border[0].edge.common.a, cur = start;
        for (int guard = 0; guard < 1000; guard++)
        {
            order.Add(byCommon[cur]);
            if (!next.TryGetValue(cur, out cur) || cur == start) break;
        }
        Face f = m.CreatePolygon(order, false);
        if (f == null) f = m.CreatePolygon(order, true);
        if (f != null && Vector3.Dot(Normal(m, f), wantNormal) < 0f) f.Reverse();
        Commit(m);
        return f;
    }

    static ProBuilderMesh Named(ProBuilderMesh m, string name, Vector3 pos, Material mat)
    {
        m.gameObject.name = name;
        m.transform.position = pos;
        if (mat != null) { m.SetMaterial(m.faces, mat); }
        Commit(m);
        return m;
    }

    static void Finish(ProBuilderMesh m)
    {
        Commit(m);
        m.Optimize();
        EditorUtility.SetDirty(m);
    }

    // =====================================================================
    //  1. 실습 도형 4개
    // =====================================================================
    [MenuItem("CG/S26 (자동 버전) 1. 실습 도형 만들기 + Scene 뷰 캡처", false, 11)]
    public static void BuildShapes()
    {
        log = "";
        if (!AssetDatabase.IsValidFolder(DIR)) AssetDatabase.CreateFolder("Assets", "S26");
        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

        Scene scene = File.Exists(PB_SCENE)
            ? EditorSceneManager.OpenScene(PB_SCENE, OpenSceneMode.Single)
            : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (var n in new[] { "PB_Pyramid", "PB_Diamond", "PB_House", "PB_Cup" })
        { var g = GameObject.Find(n); if (g != null) Object.DestroyImmediate(g); }

        Material mPyr   = Mat("Mat_S26_Pyramid", new Color(0.93f, 0.72f, 0.33f));
        Material mDia   = Mat("Mat_S26_Diamond", new Color(0.45f, 0.78f, 0.95f), 0.85f);
        Material mRoof  = Mat("Mat_S26_Roof",    new Color(0.72f, 0.22f, 0.18f));
        Material mWall  = Mat("Mat_S26_Wall",    new Color(0.93f, 0.89f, 0.80f));
        Material mCup   = Mat("Mat_S26_Cup",     new Color(0.95f, 0.95f, 0.97f), 0.75f);

        // ---- 피라미드: Cube + Collapse ----------------------------------
        {
            var m = ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one);
            float top = MaxY(m);
            int[] tv = VertsWhere(m, v => v.y > top - 0.01f);
            m.MergeVertices(tv, false);              // Collapse Vertices
            Commit(m);
            Named(m, "PB_Pyramid", new Vector3(-3f, 0.5f, 0f), mPyr);
            Finish(m);
            L("PB_Pyramid 정점 " + m.vertexCount + "개, 면 " + m.faceCount + "개");
        }

        // ---- 다이아몬드: Cube + Extrude + Collapse ------------------------
        {
            var m = ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one);
            var top = Faces(m, (c, n) => n.y > 0.9f);
            m.TranslateVertices(top, Vector3.down * 0.8f);               // 두께 0.2 판
            Commit(m);
            m.Extrude(top, ExtrudeMethod.FaceNormal, 0.5f);               // 윗면 위로 0.5
            Commit(m);
            m.MergeVertices(Verts(top), false);                           // Collapse
            Commit(m);
            var bot = Faces(m, (c, n) => n.y < -0.9f);
            m.Extrude(bot, ExtrudeMethod.FaceNormal, 0.8f);               // 아랫면 아래로 0.8
            Commit(m);
            m.MergeVertices(Verts(bot), false);
            Commit(m);
            Named(m, "PB_Diamond", new Vector3(-1f, 0.8f + 0.5f, 0f), mDia);
            Finish(m);
            L("PB_Diamond 정점 " + m.vertexCount + "개");
        }

        // ---- 집: Cube + Extrude + Weld + 면별 재질 -----------------------
        {
            var m = ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one);
            var top = Faces(m, (c, n) => n.y > 0.9f);
            m.Extrude(top, ExtrudeMethod.FaceNormal, 0.6f);               // 지붕 높이
            Commit(m);
            ScaleXZ(m, Verts(top), 0.02f, 1f);                             // X 폭을 0에 가깝게
            Commit(m);
            float yTop = MaxY(m);
            int[] tv = VertsWhere(m, v => v.y > yTop - 0.01f);
            m.WeldVertices(tv, 0.05f);                                     // Weld Distance 0.05
            Commit(m);
            m.SetMaterial(m.faces, mWall);
            var roof = Faces(m, (c, n) => n.y > 0.2f && Mathf.Abs(n.x) > 0.2f);
            m.SetMaterial(roof, mRoof);
            Named(m, "PB_House", new Vector3(1f, 0.5f, 0f), null);
            Finish(m);
            L("PB_House 지붕 면 " + roof.Count + "개, 재질 칸 " + m.GetComponent<MeshRenderer>().sharedMaterials.Length + "개");
        }

        // ---- 컵: Cylinder + Extrude + Bevel + Fill Hole + 스무딩 -----------
        {
            const float R = 0.4f, Hh = 0.9f;
            var m = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 16, R, Hh, 0);
            Commit(m);
            float yTop = MaxY(m), yBot = MinY(m);
            // 테두리: 윗면 inset
            var top = Faces(m, (c, n) => n.y > 0.9f && c.y > yTop - 0.01f);
            m.Extrude(top, ExtrudeMethod.FaceNormal, 0f); Commit(m);
            ScaleXZ(m, Verts(top), 0.85f, 0.85f); Commit(m);
            // 안쪽 파기 (바닥 두께 남김)
            m.Extrude(top, ExtrudeMethod.FaceNormal, 0f); Commit(m);
            m.TranslateVertices(top, Vector3.down * (Hh - 0.12f)); Commit(m);
            // 굽: 아랫면 줄이고 살짝 내림
            var bot = Faces(m, (c, n) => n.y < -0.9f && c.y < yBot + 0.01f);
            m.Extrude(bot, ExtrudeMethod.FaceNormal, 0f); Commit(m);
            ScaleXZ(m, Verts(bot), 0.8f, 0.8f); Commit(m);
            m.Extrude(bot, ExtrudeMethod.FaceNormal, 0f); Commit(m);
            m.TranslateVertices(bot, Vector3.down * 0.05f); Commit(m);
            float yFoot = MinY(m);

            // Bevel: 테두리 바깥, 테두리 안쪽, 굽 모서리 (거리 0.01)
            const float e = 0.005f;
            int b1 = BevelWhere(m, 0.01f, (a, b) => Mathf.Abs(a.y - yTop) < e && Mathf.Abs(b.y - yTop) < e && Rad(a) > R * 0.95f && Rad(b) > R * 0.95f);
            int b2 = BevelWhere(m, 0.01f, (a, b) => Mathf.Abs(a.y - yTop) < e && Mathf.Abs(b.y - yTop) < e && Mathf.Abs(Rad(a) - R * 0.85f) < 0.01f && Mathf.Abs(Rad(b) - R * 0.85f) < 0.01f);
            int b3 = BevelWhere(m, 0.01f, (a, b) => Mathf.Abs(a.y - yFoot) < e && Mathf.Abs(b.y - yFoot) < e && Rad(a) > R * 0.75f && Rad(b) > R * 0.75f);
            L("PB_Cup Bevel 모서리: 테두리 바깥 " + b1 + ", 안쪽 " + b2 + ", 굽 " + b3);

            // 굽 바닥 면 지우고 Fill Hole
            yFoot = MinY(m);
            var foot = Faces(m, (c, n) => n.y < -0.9f && c.y < yFoot + 0.002f);
            m.DeleteFaces(foot); Commit(m);
            Face filled = FillHole(m, Vector3.down);
            L("PB_Cup 바닥 면 " + foot.Count + "개 지움, Fill Hole " + (filled != null ? "성공" : "실패"));

            // 스무딩: 바깥 몸체 1, 안쪽 벽 2
            foreach (var f in m.faces) f.smoothingGroup = 0;
            foreach (var f in m.faces)
            {
                Vector3 c = Center(m, f), n = Normal(m, f);
                if (Mathf.Abs(n.y) > 0.3f) continue;
                Vector3 radial = new Vector3(c.x, 0f, c.z).normalized;
                float d = Vector3.Dot(n, radial);
                if (d > 0.9f && Rad(c) > R * 0.97f && c.y > yBot + 0.01f && c.y < yTop - 0.02f) f.smoothingGroup = 1;
                else if (d < -0.9f && c.y < yTop - 0.02f && c.y > yBot) f.smoothingGroup = 2;
            }
            Named(m, "PB_Cup", new Vector3(3f, -yFoot, 0f), mCup);
            Finish(m);
            L("PB_Cup 정점 " + m.vertexCount + "개, 면 " + m.faceCount + "개");
        }

        // 바닥과 조명
        if (GameObject.Find("S26_Ground") == null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Plane);
            g.name = "S26_Ground"; g.transform.localScale = Vector3.one * 1.2f;
            g.GetComponent<MeshRenderer>().sharedMaterial = Mat("Mat_S26_Ground", new Color(0.55f, 0.58f, 0.6f), 0.1f);
        }

        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), PB_SCENE);
        L("씬 저장: " + PB_SCENE);
        AssetDatabase.SaveAssets();
        CaptureSceneViewLater();
    }

    // =====================================================================
    //  Scene 뷰 캡처 (Shaded Wireframe, 실제 Scene 창 화면을 읽음)
    // =====================================================================
    [MenuItem("CG/S26 (자동 버전) Scene 뷰만 다시 캡처", false, 13)]
    public static void CaptureSceneViewLater()
    {
        if (SceneManager.GetActiveScene().path != PB_SCENE) EditorSceneManager.OpenScene(PB_SCENE, OpenSceneMode.Single);
        SceneView sv = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
        sv.Repaint();
        sv.cameraMode = SceneView.GetBuiltinCameraMode(DrawCameraMode.TexturedWire);   // Shaded Wireframe
        sv.in2DMode = false;
        sv.orthographic = false;
        sv.drawGizmos = true;
        Selection.activeGameObject = null;
        sv.LookAt(new Vector3(0f, 0.55f, 0f), Quaternion.Euler(20f, -10f, 0f), 3.1f, false, true);
        sv.Repaint();

        int frames = 0;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            sv.Repaint();
            if (++frames < 90) return;
            EditorApplication.update -= tick;
            Directory.CreateDirectory(OUT_DIR);
            string res = GrabWindow(sv, Path.Combine(OUT_DIR, SHOT_SCENE));
            L(res);
            File.WriteAllText(Path.Combine(OUT_DIR, "_log_1.txt"), log);
        };
        EditorApplication.update += tick;
    }

    static string GrabWindow(EditorWindow win, string file)
    {
        float ppp = EditorGUIUtility.pixelsPerPoint;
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
    //  2. 화로 다듬기 + Game 뷰 캡처
    // =====================================================================
    [MenuItem("CG/S26 (자동 버전) 2. 화로 다듬기 + Game 뷰 캡처", false, 12)]
    public static void BuildFireBowl()
    {
        log = "";
        if (!AssetDatabase.IsValidFolder(DIR)) AssetDatabase.CreateFolder("Assets", "S26");
        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        if (!File.Exists(DST_LAND))
        {
            // File > Save As 와 같은 결과: S25 씬을 열어 S26 폴더에 새 이름으로 저장
            Scene s25 = EditorSceneManager.OpenScene(SRC_LAND, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(s25, DST_LAND, false);
            L("Save As: " + SRC_LAND + " -> " + DST_LAND);
        }
        EditorSceneManager.OpenScene(DST_LAND, OpenSceneMode.Single);

        // 이전 실행 정리 (자식들을 원래 자리로 되돌린 뒤 지움)
        GameObject oldBowl = FindIncludingInactive("FireBowl");
        GameObject firepit = FindIncludingInactive("Firepit");
        if (oldBowl == null || firepit == null) { L("FireBowl/Firepit을 찾지 못했습니다."); Flush("_log_2.txt"); return; }
        GameObject prev = GameObject.Find("PB_FireBowl");
        if (prev != null) Object.DestroyImmediate(prev);

        Transform oldT = oldBowl.transform;
        Bounds ob = oldBowl.GetComponent<Renderer>().bounds;
        Vector3 basePos = new Vector3(ob.center.x, ob.min.y, ob.center.z);   // 기존 화로 바닥 가운데
        float R = ob.extents.x;                                               // 0.75
        L("기존 화로 바닥 " + basePos + ", 반지름 " + R.ToString("0.00"));

        Material metal = oldBowl.GetComponent<Renderer>().sharedMaterial;
        Material inner = Mat("Mat_S26_FireBowlInner", new Color(0.08f, 0.06f, 0.05f), 0.15f);

        // ---- 그릇 ---------------------------------------------------------
        const float LEG = 0.3f, BODY = 0.4f, DEPTH = 0.2f;
        var m = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 20, R * 0.85f, BODY, 0);
        Commit(m);
        float y0 = MinY(m);
        Move(m, Enumerable.Range(0, m.vertexCount), v => v + Vector3.up * (LEG - y0));   // 바닥이 LEG 높이
        Commit(m);
        float yTop = MaxY(m), yBot = MinY(m);

        // Insert Edge Loop: 옆면 세로 모서리 고리 가운데에 고리 하나
        var vertical = Edges(m, (a, b) => Mathf.Abs(a.y - b.y) > BODY * 0.9f);
        var con = m.Connect(vertical);
        Commit(m);
        float yMid = (yTop + yBot) * 0.5f;
        int[] mid = VertsWhere(m, v => Mathf.Abs(v.y - yMid) < 0.01f && Rad(v) > R * 0.5f);
        ScaleXZ(m, mid, 1.18f, 1.18f);                                        // 가운데 불룩
        Commit(m);
        L("Insert Edge Loop: 세로 모서리 " + vertical.Count + "개, 새 모서리 " + (con.item2 != null ? con.item2.Length : 0) + "개");

        // 테두리 + 안쪽 파기
        var top = Faces(m, (c, n) => n.y > 0.9f && c.y > yTop - 0.01f);
        m.Extrude(top, ExtrudeMethod.FaceNormal, 0f); Commit(m);
        ScaleXZ(m, Verts(top), 0.82f, 0.82f); Commit(m);
        m.Extrude(top, ExtrudeMethod.FaceNormal, 0f); Commit(m);
        m.TranslateVertices(top, Vector3.down * DEPTH); Commit(m);
        // 바닥은 조금 좁게 (Extrude + 줄이기)
        var bot = Faces(m, (c, n) => n.y < -0.9f && c.y < yBot + 0.01f);
        m.Extrude(bot, ExtrudeMethod.FaceNormal, 0f); Commit(m);
        ScaleXZ(m, Verts(bot), 0.75f, 0.75f); Commit(m);

        // Bevel: 테두리 바깥/안쪽
        const float e = 0.005f;
        float rOut = R * 0.85f, rIn = R * 0.85f * 0.82f;
        int b1 = BevelWhere(m, 0.02f, (a, b) => Mathf.Abs(a.y - yTop) < e && Mathf.Abs(b.y - yTop) < e && Rad(a) > rOut * 0.97f && Rad(b) > rOut * 0.97f);
        int b2 = BevelWhere(m, 0.015f, (a, b) => Mathf.Abs(a.y - yTop) < e && Mathf.Abs(b.y - yTop) < e && Mathf.Abs(Rad(a) - rIn) < 0.01f && Mathf.Abs(Rad(b) - rIn) < 0.01f);
        L("Bevel: 테두리 바깥 " + b1 + ", 안쪽 " + b2);

        // 면별 재질 + 스무딩 + 테두리 UV
        m.SetMaterial(m.faces, metal);
        var innerFaces = new List<Face>();
        foreach (var f in m.faces) f.smoothingGroup = 0;
        foreach (var f in m.faces)
        {
            Vector3 c = Center(m, f), n = Normal(m, f);
            Vector3 radial = new Vector3(c.x, 0f, c.z).normalized;
            float d = Vector3.Dot(n, radial);
            bool insideR = Rad(c) < rIn - 0.005f;
            if (insideR && c.y < yTop - 0.01f) innerFaces.Add(f);           // 안쪽 벽 + 안쪽 바닥
            if (Mathf.Abs(n.y) < 0.75f && d > 0.5f && c.y > yBot + 0.005f && c.y < yTop - 0.01f) f.smoothingGroup = 1;   // 불룩한 몸체
            else if (Mathf.Abs(n.y) < 0.3f && d < -0.9f && insideR) f.smoothingGroup = 2;                                   // 안쪽 벽
        }
        m.SetMaterial(innerFaces, inner);
        var rim = Faces(m, (c, n) => n.y > 0.9f && c.y > yTop - 0.01f);
        foreach (var f in rim)
        {
            f.textureGroup = 1; f.manualUV = false;
            var uv = f.uv; uv.useWorldSpace = true; uv.fill = AutoUnwrapSettings.Fill.Tile; uv.scale = Vector2.one * 0.5f; f.uv = uv;
        }
        Commit(m);
        L("안쪽 면 " + innerFaces.Count + "개 어두운 재질, 테두리 윗면 " + rim.Count + "개 UV 그룹");

        // ---- 다리 3개 + Merge Objects ---------------------------------------
        var parts = new List<ProBuilderMesh> { m };
        for (int i = 0; i < 3; i++)
        {
            float a = (90f + i * 120f) * Mathf.Deg2Rad;
            var leg = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(0.09f, LEG + 0.05f, 0.09f));
            Vector3 lp = new Vector3(Mathf.Cos(a) * R * 0.55f, (LEG + 0.05f) * 0.5f, Mathf.Sin(a) * R * 0.55f);
            Move(leg, Enumerable.Range(0, leg.vertexCount), v => v + lp);
            leg.SetMaterial(leg.faces, metal);
            Commit(leg);
            parts.Add(leg);
        }
        var merged = CombineMeshes.Combine(parts, m);
        foreach (var p in parts.Skip(1)) if (p != null) Object.DestroyImmediate(p.gameObject);
        m.gameObject.name = "PB_FireBowl";
        m.transform.position = basePos;
        Finish(m);
        m.gameObject.AddComponent<MeshCollider>();
        L("Merge Objects: 그릇 + 다리 3개 -> PB_FireBowl (정점 " + m.vertexCount + ", 면 " + m.faceCount + ", 재질 칸 " + m.GetComponent<MeshRenderer>().sharedMaterials.Length + ")");

        // ---- 기존 화로 자식(숯, Point Light, 연기, 용암)을 옮기고 기존 화로 끄기 ----------------
        float lift = (LEG + BODY - DEPTH) - (ob.max.y - basePos.y) + 0.03f;   // 새 안쪽 바닥에 맞춰 올림
        var movers = new List<Transform>();
        foreach (Transform c in firepit.transform) if (c != oldT && c != m.transform) movers.Add(c);
        foreach (Transform c in oldT) movers.Add(c);
        foreach (var t in movers)
        {
            t.SetParent(m.transform, true);
            t.position += Vector3.up * lift;
            L("옮김: " + t.name);
        }
        oldBowl.SetActive(false);
        L("기존 FireBowl 끔, 자식 올림 " + lift.ToString("0.00"));

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        L("씬 저장: " + DST_LAND);

        // ---- Game 뷰 캡처: 화로를 보는 카메라 ------------------------------------
        Camera main = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                            .FirstOrDefault(c => c.CompareTag("MainCamera"));
        Vector3 bowlC = basePos + Vector3.up * 0.45f;
        Vector3 dir = main != null ? main.transform.position - bowlC : Vector3.back;
        dir.y = 0f; if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
        dir.Normalize();
        Vector3 camPos = bowlC + dir * 2.6f + Vector3.up * 1.1f;
        Directory.CreateDirectory(OUT_DIR);
        L(RenderShot(Path.Combine(OUT_DIR, SHOT_GAME), camPos, bowlC + Vector3.down * 0.05f, 45f, main));

        // Game 뷰에서도 같은 장면이 보이도록 Main Camera를 그 자리로 (Player를 옮김)
        if (main != null)
        {
            Transform player = main.transform.parent != null ? main.transform.parent : main.transform;
            Vector3 offset = main.transform.position - player.position;
            player.position = camPos - offset;
            main.transform.rotation = Quaternion.LookRotation(bowlC + Vector3.down * 0.05f - camPos, Vector3.up);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            L("Main Camera를 화로 쪽으로 옮김");
        }
        Flush("_log_2.txt");
    }

    static void Flush(string name)
    {
        Directory.CreateDirectory(OUT_DIR);
        File.WriteAllText(Path.Combine(OUT_DIR, name), log);
    }

    static GameObject FindIncludingInactive(string name)
    {
        return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(t => t.name == name).Select(t => t.gameObject).FirstOrDefault();
    }

    static string RenderShot(string file, Vector3 pos, Vector3 target, float fov, Camera src)
    {
        GameObject go = new GameObject("S26_TempCaptureCamera");
        go.hideFlags = HideFlags.DontSave;
        Camera cam = go.AddComponent<Camera>();
        if (src != null) { cam.clearFlags = src.clearFlags; cam.backgroundColor = src.backgroundColor; }
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.03f;
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(target - pos, Vector3.up);

        RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        RenderTexture prev = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release(); Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
        return "저장: " + file;
    }
}
#endif

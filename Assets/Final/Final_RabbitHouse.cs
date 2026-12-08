// Final_RabbitHouse.cs
// 기말 프로젝트 — 새 오브젝트: 토끼네 집 (① 반복문 메시 + ⑥ 곡선과 곡면)
//
// 동글동글한 원통형 오두막. 같은 스크립트를 4개 오브젝트에 붙이고 part만 다르게 씀 (Mid_TerraceMesh 방식)
//   - Wall   : 벽. 원 위의 점 n개를 높이별로 여러 층 쌓은 원기둥.
//              가운데가 살짝 불룩하도록 높이에 따라 반지름에 sin을 더함 (술통 모양)
//   - Roof   : 지붕 = "회전 곡면". 지붕의 옆 단면을 3차 베지어 곡선(제어점 4개)으로 정하고,
//              그 곡선을 y축 둘레로 반복문으로 돌려 곡면을 만듦.  처마 끝은 sin 물결로 꽃잎처럼 구불구불
//   - Door   : 벽 곡면에 딱 붙은 아치형 문 (벽과 같은 반지름 식 + 조금 바깥으로)
//   - Window : 벽에 붙은 동그란 창문. 툰 셰이더의 발광(Emission) + Point Light → ⑤ 창문의 따뜻한 불빛
// 원점 = 집 바닥 가운데, 앞(-z) = 문이 있는 쪽
using UnityEngine;

[ExecuteAlways]
public class Final_RabbitHouse : Final_ProceduralMesh
{
    public enum Part { Wall, Roof, Door, Window }

    public Part part = Part.Wall;
    [Range(8, 96)] public int segments = 48;

    [Header("벽")]
    public float radius = 0.62f;
    public float wallHeight = 0.8f;
    public float bulge = 0.06f;            // 가운데가 불룩한 정도 (반지름 비율)
    [Range(1, 16)] public int wallStacks = 6;

    [Header("지붕 (단면 베지어 곡선: 처마 → 꼭대기)")]
    public float eaveOut = 1.32f;          // 처마가 벽보다 얼마나 넓은지 (반지름 비율)
    public float eaveDrop = 0.06f;         // 처마 끝이 벽 위보다 내려온 정도
    public float roofHeight = 1.0f;        // 벽 위 → 지붕 꼭대기
    public float shoulder = 0.42f;         // 둥근 어깨의 높이 (P1)
    public float tipLean = 0.08f;          // 꼭대기가 살짝 뒤로 휘는 정도
    [Range(2, 32)] public int roofStacks = 14;
    [Range(0, 16)] public int scallops = 9;  // 처마 물결 개수
    public float scallopDepth = 0.035f;

    [Header("문 / 창문")]
    public float doorAngle = -90f;         // 문이 있는 방향 (-90 = 앞)
    public float doorWidthDeg = 38f;
    public float doorHeight = 0.42f;       // 아치가 시작하는 높이
    public float doorArch = 0.13f;
    public float windowAngle = -42f;
    public float windowHeight = 0.5f;
    public float windowRadius = 0.13f;
    public float surfacePush = 0.012f;     // 벽에서 띄우는 거리 (깜빡임 방지)

    // 높이 y에서 벽의 반지름 (술통 모양)
    public float WallRadius(float y)
    {
        float t = Mathf.Clamp01(y / wallHeight);
        return radius * (1f + bulge * Mathf.Sin(Mathf.PI * t));
    }

    // 벽 위의 점 (각도는 도, 0 = +x, -90 = 앞)
    public Vector3 WallPoint(float angleDeg, float y, float push = 0f)
    {
        float a = angleDeg * Mathf.Deg2Rad;
        float r = WallRadius(y) + push;
        return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
    }

    // 창문 바깥쪽(불빛을 둘 곳)
    public Vector3 WindowLightPoint(float distance)
    {
        return WallPoint(windowAngle, windowHeight, distance);
    }

    protected override void BuildShape()
    {
        switch (part)
        {
            case Part.Wall:   BuildWall();   break;
            case Part.Roof:   BuildRoof();   break;
            case Part.Door:   BuildDoor();   break;
            case Part.Window: BuildWindow(); break;
        }
    }

    // ---------- 벽: 층마다 원 위의 점 n개 → 이웃한 두 층을 사각형으로 ----------
    void BuildWall()
    {
        int start = vertices.Count;
        for (int k = 0; k <= wallStacks; k++)
        {
            float y = wallHeight * k / wallStacks;
            for (int i = 0; i <= segments; i++)     // 마지막 점 = 첫 점 (격자로 잇기 쉽게)
            {
                AddVertex(WallPoint(360f / segments * i, y));
                AddUV((float)i / segments, y / wallHeight);   // u = 둘레를 따라, v = 높이
            }
        }
        AddGrid(start, segments, wallStacks, false);
    }

    // ---------- 지붕: 베지어 단면 곡선을 y축 둘레로 돌린 회전 곡면 ----------
    // 단면의 제어점 (x = 중심에서의 거리, y = 높이)
    void RoofProfile(out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3)
    {
        float top = wallHeight;
        p0 = new Vector3(radius * eaveOut, top - eaveDrop, 0f);                 // 처마 끝
        p1 = new Vector3(radius * eaveOut * 0.92f, top + roofHeight * shoulder, 0f);   // 둥근 어깨
        p2 = new Vector3(radius * 0.28f, top + roofHeight * 0.62f, 0f);         // 좁아지는 곳
        p3 = new Vector3(0f, top + roofHeight, 0f);                             // 꼭대기
    }

    void BuildRoof()
    {
        RoofProfile(out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3);

        // 1) 윗면: v(단면 곡선을 따라) x 각도(돌리기) 격자
        int start = vertices.Count;
        for (int k = 0; k <= roofStacks; k++)
        {
            float v = (float)k / roofStacks;
            Vector3 q = Final_Bezier.Cubic(p0, p1, p2, p3, v);   // 단면 곡선 위의 점 (거리, 높이)
            float edge = (1f - v) * (1f - v) * (1f - v);         // 처마 쪽에서만 물결
            for (int i = 0; i <= segments; i++)
            {
                float angle = 360f / segments * i * Mathf.Deg2Rad;
                float wave = 1f + scallopDepth * Mathf.Sin(scallops * angle) * edge * 3f;
                float r = q.x * wave;
                float lean = tipLean * v * v;                     // 꼭대기로 갈수록 뒤(+z)로 살짝 휨
                AddVertex(new Vector3(Mathf.Cos(angle) * r, q.y, Mathf.Sin(angle) * r + lean));
                AddUV((float)i / segments, v);             // u = 둘레, v = 단면 곡선을 따라 (기와 무늬가 줄지어 감)
            }
        }
        AddGrid(start, segments, roofStacks, false);

        // 2) 처마 밑면: 처마 끝 원 → 벽 위 원, 아래를 보게 (밑에서 올려다봐도 속이 비어 보이지 않게)
        int under = vertices.Count;
        for (int k = 0; k <= 1; k++)
        {
            for (int i = 0; i <= segments; i++)
            {
                float angle = 360f / segments * i * Mathf.Deg2Rad;
                float r = k == 0
                    ? p0.x * (1f + scallopDepth * Mathf.Sin(scallops * angle) * 3f)
                    : WallRadius(wallHeight) * 0.98f;
                float y = k == 0 ? p0.y : wallHeight + 0.02f;
                AddVertex(new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r));
                AddUV((float)i / segments, 0f);
            }
        }
        AddGrid(under, segments, 1, true);
    }

    // ---------- 문: 벽 곡면 위의 아치. 가로(각도) x 세로 격자, 가로 위치마다 윗변 높이가 다름 ----------
    void BuildDoor()
    {
        const int cols = 12, rows = 6;
        int start = vertices.Count;
        for (int j = 0; j <= rows; j++)
        {
            float t = (float)j / rows;                      // 0 = 바닥, 1 = 윗변
            for (int i = 0; i <= cols; i++)
            {
                float x = -1f + 2f * i / cols;              // -1 ~ 1 (문 폭 방향)
                float top = doorHeight + doorArch * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x));  // 반원 아치
                float angle = doorAngle - x * doorWidthDeg * 0.5f;
                AddVertex(WallPoint(angle, top * t, surfacePush));
                AddUV((x + 1f) * 0.5f, top * t / (doorHeight + doorArch));
            }
        }
        AddGrid(start, cols, rows, true);
    }

    // ---------- 창문: 벽 곡면 위의 동그란 판 (가운데 점 + 원 위의 점) ----------
    void BuildWindow()
    {
        int n = 24;
        float angularRadius = windowRadius / radius * Mathf.Rad2Deg;   // 호의 길이 → 각도
        int center = AddVertex(WallPoint(windowAngle, windowHeight, surfacePush));
        AddUV(0.5f, 0.5f);
        int ring = vertices.Count;
        for (int i = 0; i < n; i++)
        {
            float a = 360f / n * i * Mathf.Deg2Rad;
            AddVertex(WallPoint(windowAngle + Mathf.Cos(a) * angularRadius,
                                windowHeight + Mathf.Sin(a) * windowRadius, surfacePush));
            AddUV(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a));
        }
        for (int i = 0; i < n; i++)
            AddTriangle(center, ring + (i + 1) % n, ring + i);
    }
}

// Final_SplinePathMesh.cs
// 기말 프로젝트 — 둘이 토끼네 집까지 걸어가는 곡선 길 (⑥ 곡선 + ① 반복문 메시)
//
// 길의 모양은 S23에서 배운 Spline(SplineContainer)으로 정함 — 매듭(knot) 몇 개만 놓으면 부드러운 곡선이 됨.
// 이 스크립트는 그 곡선을 따라 반복문으로 띠(ribbon) 메시를 만듦
//   1) t = 0 ~ 1 을 samples 칸으로 나누고, 곡선 위의 점(EvaluatePosition)과 진행 방향(EvaluateTangent)을 구함
//   2) 진행 방향과 위쪽(y)의 외적 = 옆 방향. 가운데 점에서 옆으로 ±폭만큼 떨어진 두 점을 놓음
//   3) 이웃한 두 줄을 사각형(삼각형 2개)으로 이음 — S23 bilinear patch의 "점 잇기"와 같음
// 길 가장자리는 sin으로 폭을 조금씩 바꿔 흙길처럼 자연스럽게.
// 캐릭터도 같은 Spline을 따라 걸어감 (Final_RainyDayDirector)
using UnityEngine;
using UnityEngine.Splines;

[ExecuteAlways]
public class Final_SplinePathMesh : Final_ProceduralMesh
{
    public SplineContainer spline;
    [Range(4, 200)] public int samples = 60;
    public float width = 0.38f;             // 길 폭(반)
    public float widthWave = 0.12f;         // 폭이 들쭉날쭉한 정도 (비율)
    public float height = 0.012f;           // 땅에서 살짝 띄움 (깜빡임 방지)
    [Range(1, 8)] public int acrossSegments = 2;

    protected override void Update()
    {
        base.Update();
#if UNITY_EDITOR
        // Spline의 매듭을 움직이면 길도 따라 바뀌게 (편집 중에만)
        if (!Application.isPlaying && spline != null && spline.transform.hasChanged)
        {
            spline.transform.hasChanged = false;
            Rebuild();
        }
#endif
    }

    protected override void BuildShape()
    {
        if (spline == null || spline.Spline == null || spline.Spline.Count < 2) return;

        int start = vertices.Count;
        float length = spline.CalculateLength();                       // 길 전체 길이 (UV의 v를 거리로)
        for (int j = 0; j <= samples; j++)
        {
            float t = (float)j / samples;
            Vector3 center = (Vector3)spline.EvaluatePosition(t);      // 월드 좌표
            Vector3 forward = ((Vector3)spline.EvaluateTangent(t));
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward);         // 진행 방향의 오른쪽

            // 시작과 끝은 둥글게 좁아지고, 가운데는 sin으로 들쭉날쭉
            float endTaper = Mathf.Min(1f, Mathf.Min(t, 1f - t) * 12f) * 0.35f + 0.65f;
            float w = width * endTaper * (1f + widthWave * Mathf.Sin(t * 37f) * Mathf.Sin(t * 11f + 1f));

            for (int i = 0; i <= acrossSegments; i++)
            {
                float s = -1f + 2f * i / acrossSegments;               // -1(왼쪽) ~ 1(오른쪽)
                Vector3 world = center + side * (s * w);
                world.y = center.y + height;
                AddVertex(transform.InverseTransformPoint(world));
                AddUV((float)i / acrossSegments, t * length);          // u = 길 폭, v = 걸어간 거리(m) → 흙 무늬가 길을 따라 되풀이(Repeat)
            }
        }
        AddGrid(start, acrossSegments, samples, false);
    }
}

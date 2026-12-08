// Final_Bezier.cs
// 기말 프로젝트 — ⑥ 곡선과 곡면: 베지어 곡선 / 베지어 곡면 계산 (S22 De Casteljau, S23 patch)
//
// De Casteljau (S22): 이웃한 두 점 사이를 t 비율로 섞는(Lerp) 일을, 점이 하나 남을 때까지 되풀이함
//   제어점 4개 P0 P1 P2 P3
//   1차: A = Lerp(P0,P1,t)  B = Lerp(P1,P2,t)  C = Lerp(P2,P3,t)
//   2차: D = Lerp(A,B,t)    E = Lerp(B,C,t)
//   3차: 곡선 위의 점 = Lerp(D,E,t)
//   마지막에 남은 두 점 D → E 방향이 그 점에서 곡선이 나아가는 방향(접선), 크기는 3 x (E - D)
//   Spline의 한 구간도 제어점 4개의 베지어 곡선 (S22)
//
// 베지어 곡면 = 제어점 4 x 4 (S23 bilinear patch를 넓힌 것)
//   bilinear patch: 두 변을 u로 섞고(L, R) → 그 둘을 v로 섞음(P)
//   여기서도 똑같이: 네 줄을 각각 u로 De Casteljau → 나온 네 점을 v로 De Casteljau
//
// 사용하는 곳: 개구리 점프 궤적, 카메라 이동(Final_RainyDayDirector), 집 지붕 단면(Final_RabbitHouse),
//             연꽃잎 곡면(Final_LotusFlower)
using UnityEngine;

public static class Final_Bezier
{
    // De Casteljau로 3차 베지어 곡선 위의 점과 접선을 함께 구함
    public static Vector3 DeCasteljau(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t, out Vector3 tangent)
    {
        Vector3 a = Vector3.Lerp(p0, p1, t);   // 1차
        Vector3 b = Vector3.Lerp(p1, p2, t);
        Vector3 c = Vector3.Lerp(p2, p3, t);
        Vector3 d = Vector3.Lerp(a, b, t);     // 2차
        Vector3 e = Vector3.Lerp(b, c, t);
        tangent = 3f * (e - d);                // 남은 두 점의 방향 = 접선
        return Vector3.Lerp(d, e, t);          // 3차: 곡선 위의 점
    }

    // 3차 베지어 곡선 위의 점
    public static Vector3 Cubic(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        return DeCasteljau(p0, p1, p2, p3, t, out _);
    }

    // 3차 베지어 곡선의 접선(진행 방향)
    public static Vector3 CubicTangent(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        DeCasteljau(p0, p1, p2, p3, t, out Vector3 tangent);
        return tangent;
    }

    // 3차 베지어 곡면 위의 점. p[i, j]: i = u 방향(0~3), j = v 방향(0~3)
    public static Vector3 Patch(Vector3[,] p, float u, float v)
    {
        // 1) v 방향 줄(j)마다 u로 De Casteljau → 점 4개
        Vector3 q0 = Cubic(p[0, 0], p[1, 0], p[2, 0], p[3, 0], u);
        Vector3 q1 = Cubic(p[0, 1], p[1, 1], p[2, 1], p[3, 1], u);
        Vector3 q2 = Cubic(p[0, 2], p[1, 2], p[2, 2], p[3, 2], u);
        Vector3 q3 = Cubic(p[0, 3], p[1, 3], p[2, 3], p[3, 3], u);
        // 2) 그 네 점을 v로 De Casteljau
        return Cubic(q0, q1, q2, q3, v);
    }
}

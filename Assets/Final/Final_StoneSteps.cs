// Final_StoneSteps.cs
// 기말 프로젝트 — [기말] 코드 메시: 토끼네 집 문 앞 반원 돌계단
//
// 반원(반달) 모양 돌판을 steps장 쌓은 계단. 위로 갈수록 반지름이 줄어듦
//   - 정점, 삼각형, UV를 모두 코드로 만듦
//   - 정점 분할: 윗면·옆면 조각·뒷면이 정점을 함께 쓰지 않고 면마다 따로 가짐
//                → RecalculateNormals()가 면마다 한 방향 normal을 만들어 모서리가 각지게 보임
//   - UV: 윗면은 (x, z), 옆면은 (둘레를 따라 잰 길이, 높이) → 돌 텍스처가 늘어나지 않고 같은 크기로 깔림
//   - RecalculateTangents(): Normal Map을 읽으려면 탄젠트가 필요함 (⑤ 조명 2 셰이더가 씀)
//   - Inspector의 steps(층 수), segments(반원을 나눈 조각 수)를 바꾸면 모양이 바로 바뀜
//   - 기본값(3층, 7조각): 한 층에 윗면 7 + 옆면 14 + 뒷면 2 = 삼각형 23개 → 모두 69개
// 원점 = 맨 아래 층 뒷변 가운데, 계단은 -z(앞)쪽으로 펼쳐짐 (뒷변은 집 벽에 붙음)
using UnityEngine;

[ExecuteAlways]
public class Final_StoneSteps : Final_ProceduralMesh
{
    [Range(1, 6)] public int steps = 3;              // 층 수
    [Range(3, 24)] public int segments = 7;          // 반원을 몇 조각으로 나눌지 (클수록 둥글게)
    public float radius = 0.38f;                      // 맨 아래 층 반지름
    [Range(0.4f, 0.95f)] public float shrink = 0.72f; // 한 층 올라갈 때마다 반지름에 곱함
    public float stepHeight = 0.04f;                  // 한 층의 두께
    [Range(0f, 0.2f)] public float roughness = 0.08f; // 돌 가장자리가 들쭉날쭉한 정도 (반지름 비율)
    public int seed = 3;
    public float uvScale = 2.2f;                      // 1 m에 텍스처가 몇 번 반복되는지

    protected override void BuildShape()
    {
        for (int k = 0; k < steps; k++)
        {
            float r = radius * Mathf.Pow(shrink, k);
            float y0 = stepHeight * k;
            float y1 = y0 + stepHeight;

            // 반원 둘레의 점 (segments + 1개): 각도 0° (오른쪽) → 180° (왼쪽), 앞쪽(-z)으로 휘어짐
            Vector3[] rim = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.PI * i / segments;
                float jitter = (i == 0 || i == segments) ? 0f : (Hash(k * 97 + i + seed * 31) - 0.5f) * 2f * roughness;
                float ri = r * (1f + jitter);
                rim[i] = new Vector3(Mathf.Cos(a) * ri, 0f, -Mathf.Sin(a) * ri);
            }

            // ① 윗면: 가운데 점 + 둘레 점으로 부채꼴 삼각형 (이 면만의 정점)
            int c = AddVertex(new Vector3(0f, y1, 0f)); AddUV(0f, 0f);
            int first = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                AddVertex(rim[i] + Vector3.up * y1);
                AddUV(rim[i].x * uvScale, rim[i].z * uvScale);
            }
            for (int i = 0; i < segments; i++)
                AddTriangle(c, first + i, first + i + 1);   // 위에서 봤을 때 시계 방향 → 위를 향함

            // ② 옆면: 조각마다 사각형 하나, 정점 4개를 새로 만듦 (이웃 조각과 공유하지 않음 → 각진 모서리)
            float arc = 0f;
            for (int i = 0; i < segments; i++)
            {
                Vector3 p = rim[i], q = rim[i + 1];
                float len = Vector3.Distance(p, q);
                int a0 = AddVertex(p + Vector3.up * y0); AddUV(arc * uvScale, y0 * uvScale);
                int a1 = AddVertex(q + Vector3.up * y0); AddUV((arc + len) * uvScale, y0 * uvScale);
                int a2 = AddVertex(p + Vector3.up * y1); AddUV(arc * uvScale, y1 * uvScale);
                int a3 = AddVertex(q + Vector3.up * y1); AddUV((arc + len) * uvScale, y1 * uvScale);
                AddTriangle(a0, a1, a2);   // 바깥에서 봤을 때 시계 방향 → 바깥을 향함
                AddTriangle(a1, a3, a2);
                arc += len;
            }

            // ③ 뒷면: 지름 쪽 직사각형 (벽에 붙는 면)
            Vector3 right = rim[0], left = rim[segments];
            int b0 = AddVertex(right + Vector3.up * y0); AddUV(right.x * uvScale, y0 * uvScale);
            int b1 = AddVertex(left + Vector3.up * y0);  AddUV(left.x * uvScale, y0 * uvScale);
            int b2 = AddVertex(right + Vector3.up * y1); AddUV(right.x * uvScale, y1 * uvScale);
            int b3 = AddVertex(left + Vector3.up * y1);  AddUV(left.x * uvScale, y1 * uvScale);
            AddTriangle(b0, b2, b1);
            AddTriangle(b1, b2, b3);
        }
    }

    // 같은 입력이면 항상 같은 0~1 값 (돌 가장자리가 매번 같은 모양이 되게)
    static float Hash(int n)
    {
        float s = Mathf.Sin(n * 12.9898f) * 43758.5453f;
        return s - Mathf.Floor(s);
    }
}

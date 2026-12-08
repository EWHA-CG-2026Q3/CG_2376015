// Final_LotusFlower.cs
// 기말 프로젝트 — 새 오브젝트: 연못의 연꽃 (⑥ 곡면 + ① 반복문 메시)
//
// 꽃잎 한 장 = 3차 베지어 곡면(제어점 4 x 4)
//   - u(가로, 꽃잎 폭) x v(세로, 뿌리 → 끝) 격자 점을 Final_Bezier.Patch로 계산하고
//     S23 bilinear patch와 같은 방법으로 이웃한 네 점을 삼각형 2개로 이음
//   - 가운데 제어점을 바깥으로 밀어서 오목한 숟가락 모양, 끝 제어점 4개를 한 점으로 모아 뾰족하게
// 꽃 한 송이 = 꽃잎을 반복문으로 돌려 가며 3층(바깥 8장, 가운데 8장, 안쪽 6장)으로 놓음
//   - 층마다 눕는 각도(tilt)가 달라서 바깥 층은 활짝, 안쪽 층은 오므린 모양
// 정점 색: 꽃잎 뿌리는 하얗고 끝으로 갈수록 분홍 (툰 셰이더의 _VertexColorAmount = 1)
// 가운데 연밥(노란 원기둥)도 같은 메시에 반복문으로 만듦
using UnityEngine;

[ExecuteAlways]
public class Final_LotusFlower : Final_ProceduralMesh
{
    [System.Serializable]
    public struct Layer
    {
        public int count;          // 꽃잎 수
        public float tilt;         // 세운 상태(0)에서 바깥으로 눕힌 각도
        public float length;       // 꽃잎 길이
        public float width;        // 꽃잎 폭(반)
        public float yawOffset;    // 층마다 꽃잎이 엇갈리게
    }

    [Header("꽃잎 층 (바깥 → 안쪽)")]
    public Layer[] layers =
    {
        new Layer { count = 8, tilt = 62f, length = 0.30f, width = 0.085f, yawOffset = 0f },
        new Layer { count = 8, tilt = 38f, length = 0.28f, width = 0.08f,  yawOffset = 22.5f },
        new Layer { count = 6, tilt = 14f, length = 0.22f, width = 0.07f,  yawOffset = 10f },
    };

    [Header("꽃잎 모양")]
    public float cup = 0.05f;          // 가운데가 바깥으로 불룩한 정도 (오목한 숟가락)
    public float tipCurl = 0.03f;      // 끝이 안쪽으로 오므라드는 정도
    public float baseRadius = 0.03f;   // 꽃잎 뿌리가 가운데에서 떨어진 거리
    [Range(2, 16)] public int uSegments = 6;
    [Range(2, 16)] public int vSegments = 8;

    [Header("색 (정점 색)")]
    public Color rootColor = new Color(1.00f, 0.97f, 0.95f);
    public Color tipColor = new Color(0.98f, 0.55f, 0.72f);
    public Color podColor = new Color(0.98f, 0.86f, 0.35f);

    protected override void BuildShape()
    {
        for (int k = 0; k < layers.Length; k++)
        {
            Layer layer = layers[k];
            for (int n = 0; n < layer.count; n++)
            {
                float yaw = layer.yawOffset + 360f / layer.count * n;
                BuildPetal(layer, yaw);
            }
        }
        BuildPod();
    }

    // 꽃잎 한 장의 제어점 4 x 4 (꽃잎 자신의 좌표: x = 폭, y = 길이, z = 바깥쪽)
    Vector3[,] PetalControlPoints(Layer layer)
    {
        float[] rowWidth = { 0.25f, 1.0f, 0.85f, 0f };   // 뿌리는 좁고, 가운데 넓고, 끝은 한 점
        float[] rowCup   = { 0.3f,  1.0f, 0.8f,  0f };   // 가운데 줄일수록 더 오목
        float[] across   = { -1f, -1f / 3f, 1f / 3f, 1f };
        var p = new Vector3[4, 4];
        for (int j = 0; j < 4; j++)
        {
            float y = layer.length * j / 3f;
            for (int i = 0; i < 4; i++)
            {
                float x = across[i] * layer.width * rowWidth[j];
                bool middle = (i == 1 || i == 2);
                float z = middle ? cup * rowCup[j] : 0f;       // 가운데 제어점만 바깥으로 → 오목
                if (j == 3) z = -tipCurl;                       // 끝은 안쪽으로 살짝 오므림
                p[i, j] = new Vector3(x, y, z);
            }
        }
        return p;
    }

    void BuildPetal(Layer layer, float yawDeg)
    {
        Vector3[,] control = PetalControlPoints(layer);
        // 꽃잎 좌표 → 꽃 좌표: 바깥으로 tilt만큼 눕히고(X축 회전), yaw만큼 돌림(Y축 회전)
        Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f) * Quaternion.Euler(layer.tilt, 0f, 0f);
        Vector3 basePos = Quaternion.Euler(0f, yawDeg, 0f) * new Vector3(0f, 0.02f, baseRadius);

        // 앞면과 뒷면은 정점을 따로 (법선이 서로 반대로 계산되게)
        for (int side = 0; side < 2; side++)
        {
            int start = vertices.Count;
            for (int j = 0; j <= vSegments; j++)
            {
                float v = (float)j / vSegments;
                Color c = Color.Lerp(rootColor, tipColor, Mathf.Pow(v, 1.6f));
                for (int i = 0; i <= uSegments; i++)
                {
                    float u = (float)i / uSegments;
                    Vector3 local = Final_Bezier.Patch(control, u, v);
                    AddVertex(basePos + rot * local, c);
                    AddUV(u, v);                                    // S23처럼 곡면을 만든 (u, v)를 그대로 UV로
                }
            }
            AddGrid(start, uSegments, vSegments, side == 1);
        }
    }

    // 가운데 연밥: 원기둥 옆면 + 윗면 (원 위의 점 n개, 중간 과제 힌트와 같은 방법)
    void BuildPod()
    {
        const int n = 16;
        const float r = 0.055f, h = 0.09f;
        Color side = podColor * 0.85f; side.a = 1f;
        int bottom = vertices.Count;
        for (int i = 0; i < n; i++)
        {
            float a = 360f / n * i * Mathf.Deg2Rad;
            AddVertex(new Vector3(Mathf.Cos(a) * r * 0.8f, 0f, Mathf.Sin(a) * r * 0.8f), side);
            AddUV((float)i / n, 0f);
        }
        int top = vertices.Count;
        for (int i = 0; i < n; i++)
        {
            float a = 360f / n * i * Mathf.Deg2Rad;
            AddVertex(new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r), side);
            AddUV((float)i / n, 1f);
        }
        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            AddTriangle(bottom + i, top + i, bottom + next);
            AddTriangle(bottom + next, top + i, top + next);
        }
        // 윗면은 정점을 새로 (윗면 법선이 위를 보게)
        int center = AddVertex(new Vector3(0f, h + 0.005f, 0f), podColor);
        AddUV(0.5f, 0.5f);
        int capStart = vertices.Count;
        for (int i = 0; i < n; i++)
        {
            float a = 360f / n * i * Mathf.Deg2Rad;
            AddVertex(new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r), podColor);
            AddUV(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a));
        }
        for (int i = 0; i < n; i++)
            AddTriangle(center, capStart + (i + 1) % n, capStart + i);
    }
}

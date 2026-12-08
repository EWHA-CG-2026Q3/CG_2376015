// Final_LeafDrip.cs
// 기말 프로젝트 — 기울어진 연잎의 "가장 낮은 가장자리"에서 빗물이 똑똑 떨어짐 (코멘트 반영)
//
// 코멘트: "연잎의 물결 모양 가장자리를 직접 메시로 구현하셨기 때문에, 이 형태를 활용해 물방울이 떨어지는
//          위치까지 결정할 수 있을 것 같습니다. 우산이 기울어진 방향의 낮은 가장자리에서 물방울이 떨어지도록"
// 방법
//   1) Mid_LotusUmbrella가 가장자리 점을 만드는 식을 그대로 써서 가장자리 점 n개를 우산 좌표로 계산
//   2) 우산의 변환(TransformPoint)으로 월드 좌표로 바꾸고, 그중 y가 가장 낮은 점을 찾음
//      → 우산을 토끼 쪽으로 기울이면 낮은 점도 자연스럽게 토끼 쪽 물결 끝으로 옮겨 감
//   3) 기울어진 만큼(위쪽 방향과 월드 위쪽의 각도) 자주 그 점에서 물방울 파티클을 떨어뜨림
using UnityEngine;

public class Final_LeafDrip : MonoBehaviour
{
    public Mid_LotusUmbrella umbrella;
    public ParticleSystem drops;            // 중력으로 떨어지는 물방울 (땅에 닿으면 Collision → 물보라)
    public float maxRate = 9f;              // 가장 많이 기울었을 때 1초에 떨어지는 물방울 수
    public float fullTiltAngle = 25f;       // 이 각도 이상 기울면 maxRate
    [Range(1, 4)] public int candidates = 2; // 가장 낮은 점 몇 군데에서 번갈아 떨어뜨릴지

    float timer;
    readonly System.Collections.Generic.List<Vector3> rim = new System.Collections.Generic.List<Vector3>();

    // 가장자리 i번째 점 (Mid_LotusUmbrella.BuildLeaf의 t = 1일 때와 같은 식)
    Vector3 RimPointLocal(int i)
    {
        Mid_LotusUmbrella u = umbrella;
        float angle = 360f / u.segments * i * Mathf.Deg2Rad;
        float wave = Mathf.Sin(u.waveCount * angle);
        float r = u.leafRadius + u.waveRadius * wave;
        float y = u.stemHeight - u.domeHeight + u.waveHeight * wave;
        return new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
    }

    void Update()
    {
        if (umbrella == null || drops == null) return;

        float tilt = Vector3.Angle(umbrella.transform.up, Vector3.up);
        float rate = maxRate * Mathf.Clamp01((tilt - 3f) / fullTiltAngle);
        if (rate <= 0.01f) { timer = 0f; return; }

        timer += Time.deltaTime;
        float interval = 1f / rate;
        while (timer >= interval)
        {
            timer -= interval;
            EmitAtLowestEdge();
        }
    }

    void EmitAtLowestEdge()
    {
        // 월드 좌표의 가장자리 점들을 y가 낮은 순서로
        rim.Clear();
        for (int i = 0; i < umbrella.segments; i++)
            rim.Add(umbrella.transform.TransformPoint(RimPointLocal(i)));
        rim.Sort((a, b) => a.y.CompareTo(b.y));

        Vector3 p = rim[Random.Range(0, Mathf.Min(candidates, rim.Count))];
        var ep = new ParticleSystem.EmitParams();
        ep.position = p + Vector3.down * 0.02f;
        ep.velocity = Vector3.down * 0.2f;
        ep.applyShapeToPosition = false;
        drops.Emit(ep, 1);
    }
}

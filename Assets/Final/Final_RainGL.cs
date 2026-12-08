// Final_RainGL.cs
// 기말 프로젝트 — 빗줄기 (③ GL로 직접 그리기, Mid_RainGL을 발전시킴) + 물보라 (URP 파티클)
//
// 중간 발표 코멘트 반영
//   - "빗줄기마다 길이와 속도를 조금씩 다르게"           → 빗방울마다 speed, length를 따로 정함
//   - "굵고 긴 선과 가늘고 짧은 선을 섞으면 더 입체적"     → 굵은 비(GL.QUADS, 카메라를 향한 얇은 사각형)
//                                                        + 가는 비(GL.LINES) 두 종류
//   - "땅이나 연잎에 닿는 순간이 보이지 않아 공중에서 사라지는 느낌"
//   - "물보라 파티클을 연잎 우산 윗면에도"                 → 땅/연잎에 닿은 그 자리에서 파티클을 직접 뿜음
//
// 연잎에 닿았는지는 우산의 "자기 좌표"로 바꿔서 계산함 (S08~S12 변환)
//   빗방울 위치를 우산 기준 좌표로 바꾸면(InverseTransformPoint) 우산이 기울어져 있어도
//   잎 표면 높이 = stemHeight - domeHeight * (r / leafRadius)^2  (Mid_LotusUmbrella의 식 그대로) 로 비교할 수 있음
using UnityEngine;

[ExecuteAlways]
public class Final_RainGL : MonoBehaviour
{
    [Header("GL로 그릴 때 쓸 재질 (Mid_GLColor 셰이더)")]
    public Material glMaterial;

    [Header("비가 내리는 상자 (이 오브젝트 위치 = 바닥 가운데)")]
    public int dropCount = 900;
    public Vector3 areaSize = new Vector3(16f, 6f, 9f);
    public Vector3 wind = new Vector3(-0.8f, 0f, 0f);

    [Header("가는 비 (GL.LINES)")]
    public Vector2 lightSpeed = new Vector2(5.5f, 7.5f);
    public Vector2 lightLength = new Vector2(0.12f, 0.26f);
    public Color lightColor = new Color(1f, 1f, 1f, 0.45f);

    [Header("굵은 비 (GL.QUADS)")]
    [Range(0f, 1f)] public float heavyRatio = 0.3f;
    public Vector2 heavySpeed = new Vector2(8f, 10f);
    public Vector2 heavyLength = new Vector2(0.34f, 0.55f);
    public float heavyWidth = 0.009f;
    public Color heavyColor = new Color(0.95f, 0.97f, 1f, 0.6f);

    [Header("연잎 우산 (닿으면 물보라, 아래로는 비가 안 내림)")]
    public Mid_LotusUmbrella umbrella;

    [Header("물보라 (URP 파티클)")]
    public ParticleSystem splash;            // 튀어 오르는 작은 물방울
    public ParticleSystem ripple;            // 땅에 퍼지는 동그란 파문 (땅에 눕힌 파티클)
    [Range(0, 6)] public int dropletsPerHit = 3;
    [Range(0f, 1f)] public float groundSplashChance = 0.6f;
    [Range(0f, 1f)] public float rippleChance = 0.35f;
    public float splashSpeed = 1.1f;

    [Header("물웅덩이 — 웅덩이 안에 떨어진 비만 파문을 그림. 비워 두면 어디서나")]
    public Transform[] puddles;
    public float puddleRadius = 0.3f;

    Vector3[] pos;
    float[] speed;
    float[] length;
    bool[] heavy;

    void OnEnable() { InitDrops(); }

    void InitDrops()
    {
        pos = new Vector3[dropCount];
        speed = new float[dropCount];
        length = new float[dropCount];
        heavy = new bool[dropCount];
        for (int i = 0; i < dropCount; i++)
        {
            heavy[i] = Random.value < heavyRatio;
            speed[i] = heavy[i] ? Random.Range(heavySpeed.x, heavySpeed.y) : Random.Range(lightSpeed.x, lightSpeed.y);
            length[i] = heavy[i] ? Random.Range(heavyLength.x, heavyLength.y) : Random.Range(lightLength.x, lightLength.y);
            pos[i] = RandomPoint(Random.Range(0f, areaSize.y));
        }
    }

    Vector3 RandomPoint(float height)
    {
        Vector3 basePos = transform.position;
        return new Vector3(basePos.x + Random.Range(-0.5f, 0.5f) * areaSize.x,
                           basePos.y + height,
                           basePos.z + Random.Range(-0.5f, 0.5f) * areaSize.z);
    }

    Vector3 Velocity(int i) { return Vector3.down * speed[i] + wind; }

    // 0 = 우산과 상관없음, 1 = 지금 잎에 닿음(hitPoint에 닿은 자리), 2 = 잎 아래 깊숙이 (그냥 없앰)
    int LeafTest(Vector3 p, out Vector3 hitPoint)
    {
        hitPoint = p;
        if (umbrella == null) return 0;
        Transform u = umbrella.transform;
        Vector3 local = u.InverseTransformPoint(p);
        float r = new Vector2(local.x, local.z).magnitude / umbrella.leafRadius;
        if (r >= 1f) return 0;
        float surfaceY = umbrella.stemHeight - umbrella.domeHeight * r * r;
        if (local.y > surfaceY) return 0;
        if (local.y < surfaceY - 0.4f) return 2;
        hitPoint = u.TransformPoint(new Vector3(local.x, surfaceY + 0.01f, local.z));
        return 1;
    }

    void Update()
    {
        if (pos == null || pos.Length != dropCount) InitDrops();
        if (!Application.isPlaying) return;

        float groundY = transform.position.y;
        float dt = Time.deltaTime;
        for (int i = 0; i < pos.Length; i++)
        {
            pos[i] += Velocity(i) * dt;

            int leaf = LeafTest(pos[i], out Vector3 hit);
            if (leaf == 1)
            {
                Splash(hit, umbrella.transform.up, 1f, false);
                Respawn(i);
            }
            else if (leaf == 2)
            {
                Respawn(i);
            }
            else if (pos[i].y < groundY)
            {
                Vector3 p = new Vector3(pos[i].x, groundY + 0.01f, pos[i].z);
                if (Random.value < groundSplashChance) Splash(p, Vector3.up, heavy[i] ? 1f : 0.6f, true);
                Respawn(i);
            }
        }
    }

    void Respawn(int i)
    {
        pos[i] = RandomPoint(areaSize.y + Random.Range(0f, 1f));
    }

    // 닿은 자리에서 작은 물방울 몇 개를 위로(표면 법선 쪽으로) 튀김
    void Splash(Vector3 point, Vector3 normal, float strength, bool onGround)
    {
        if (splash != null)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int k = 0; k < dropletsPerHit; k++)
            {
                Vector3 spread = Random.insideUnitSphere * 0.55f;
                Vector3 dir = (normal + spread).normalized;
                ep.position = point;
                ep.velocity = dir * splashSpeed * strength * Random.Range(0.6f, 1.2f);
                ep.applyShapeToPosition = false;
                splash.Emit(ep, 1);
            }
        }
        if (onGround && ripple != null && InPuddle(point) && Random.value < rippleChance)
        {
            var ep = new ParticleSystem.EmitParams();
            ep.position = point;
            ep.velocity = Vector3.zero;
            ep.applyShapeToPosition = false;
            ripple.Emit(ep, 1);
        }
    }

    bool InPuddle(Vector3 p)
    {
        if (puddles == null || puddles.Length == 0) return true;
        foreach (Transform t in puddles)
        {
            if (t == null) continue;
            Vector3 d = p - t.position;
            d.y = 0f;
            if (d.magnitude < puddleRadius) return true;
        }
        return false;
    }

    void OnRenderObject()
    {
        if (glMaterial == null || pos == null) return;
        Camera cam = Camera.current;
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;

        glMaterial.SetPass(0);

        // 가는 비: 선
        GL.Begin(GL.LINES);
        GL.Color(lightColor);
        for (int i = 0; i < pos.Length; i++)
        {
            if (heavy[i]) continue;
            Vector3 tail = -Velocity(i).normalized * length[i];
            GL.Vertex(pos[i]);
            GL.Vertex(pos[i] + tail);
        }
        GL.End();

        // 굵은 비: 카메라 쪽을 보는 얇고 긴 사각형 (꼬리 쪽은 투명하게)
        GL.Begin(GL.QUADS);
        Color tailColor = heavyColor;
        tailColor.a = 0f;
        for (int i = 0; i < pos.Length; i++)
        {
            if (!heavy[i]) continue;
            Vector3 dir = Velocity(i).normalized;
            Vector3 tail = -dir * length[i];
            Vector3 toCam = camPos - pos[i];
            Vector3 side = Vector3.Cross(dir, toCam).normalized * (heavyWidth * 0.5f);   // 빗줄기와 시선에 모두 수직
            GL.Color(heavyColor);
            GL.Vertex(pos[i] - side);
            GL.Vertex(pos[i] + side);
            GL.Color(tailColor);
            GL.Vertex(pos[i] + tail + side);
            GL.Vertex(pos[i] + tail - side);
        }
        GL.End();
    }
}

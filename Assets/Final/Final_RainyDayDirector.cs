// Final_RainyDayDirector.cs
// 기말 프로젝트 — 장면 연출 (④ 변환 + ⑥ 곡선). Mid_RainyDayDirector를 이어받아 발전시킴
//
// 사용자 조작 없이 "지금 몇 초인지"로 모든 물체의 위치/회전/크기와 카메라를 정함 (loopLength초마다 반복)
//
//   0초 ~        비 오는 저녁, 토끼가 귀를 늘어뜨린 채 오들오들
//   frogEnter ~  개구리가 폴짝폴짝 걸어옴 — 한 번 뛸 때마다 3차 베지어 곡선 궤적 (⑥)
//   frogArrive ~ 서로 바라봄, 카메라가 두 캐릭터의 앞쪽 사선으로 이동 (코멘트 반영)
//                카메라는 S22 실습처럼 Spline(CameraPath)을 따라 Spline Animate로 움직이고,
//                Final_LookAtTarget(S22_LookAtTarget)으로 CameraTarget을 바라봄.
//                이 스크립트는 "지금 경로의 어디쯤(Normalized Time)"과 "무엇을 볼지(CameraTarget 위치)"만 정함
//   ~ tiltEnd    손을 축으로 우산을 토끼 쪽으로 기울임 (Hierarchy: 개구리 → 몸 → 손 → 우산)
//   ~ touchedEnd 귀가 올라오고 웃음, ^^ 눈, 볼이 붉어지고 개구리에게 기댐
//   ~ smileHold  미소를 잠깐 더 유지 (코멘트: "토끼의 미소가 잠깐 더 유지되도록")
//   walkStart ~  둘이 한 우산을 쓰고 Spline 길을 따라 토끼네 집까지 함께 걸어감 (⑥ Spline, 코멘트/기획 반영)
//                카메라는 둘을 따라감
//   walkEnd ~    집 앞에 도착 → 창문 불빛이 따뜻하게 밝아짐 (⑤) → 둘이 카메라 쪽으로 돌아섬
using UnityEngine;
using UnityEngine.Splines;

public class Final_RainyDayDirector : MonoBehaviour
{
    [Header("개구리")]
    public Transform frog;
    public Transform frogBody;
    public Transform frogHand;
    public float frogStartX = -4.5f;
    public float frogEndX = -0.55f;
    public float hopHeight = 0.18f;
    public float hopsPerSecond = 1.8f;
    public float frogWalkYaw = -60f;
    public float frogLookRabbitYaw = -80f;
    public float tiltAngle = 30f;
    public float walkTiltAngle = 24f;      // 걸어갈 때는 조금 덜 기울여 둘 다 덮음

    [Header("토끼")]
    public Transform rabbit;
    public Transform rabbitBody;
    public Transform earLeft;
    public Transform earRight;
    public Transform rabbitMouth;
    public Transform blushLeft;
    public Transform blushRight;
    public Transform eyeLeft;
    public Transform eyeRight;
    public Transform happyEyeLeft;
    public Transform happyEyeRight;
    public Color blushSoft = new Color(1.0f, 0.62f, 0.70f);
    public Color blushDeep = new Color(1.0f, 0.28f, 0.40f);
    public float earDroopAngle = 110f;
    public float earUpAngle = 22f;
    public float turnAngle = 25f;
    public float leanAngle = 9f;
    public float leanShift = 0.08f;

    [Header("함께 걷는 길 (Spline)")]
    public SplineContainer path;
    public float pairSpacing = 0.36f;      // 길 가운데에서 각자 떨어진 거리

    [Header("토끼네 집 창문 불빛")]
    public Light windowLight;
    public Renderer windowRenderer;
    public Color windowColor = new Color(1f, 0.72f, 0.38f);
    public float windowDim = 0.8f;         // 처음 (발광 세기 / 불빛 세기)
    public float windowBright = 3.2f;      // 도착했을 때
    public float lightDim = 0.6f;
    public float lightBright = 2.6f;

    [Header("카메라 (S22: Spline Animate + LookAtTarget)")]
    public SplineAnimate camAnimate;       // Main Camera의 Spline Animate (경로 = CameraPath)
    public Transform camTarget;            // 카메라가 바라볼 빈 오브젝트 (Final_LookAtTarget의 target)
    // CameraPath의 매듭(knot) 자리. 빌더가 이 값으로 경로를 만듦
    public Vector3[] camKnots =
    {
        new Vector3(-0.4f, 0.9f, -3.7f),    // 0 처음: 낮고 가깝게 (코멘트: 아래쪽 빈 잔디 줄이기)
        new Vector3(0.45f, 1.1f, -2.45f),   // 1 우산 씌워 줄 때: 두 캐릭터 앞쪽 사선 (코멘트)
        new Vector3(-0.4f, 1.15f, -3.25f),  // 2 걷기 시작: 한 걸음 물러섬
        new Vector3(0.8f, 1.15f, -4.2f),    // 3 걷는 중: 옆에서 따라감
        new Vector3(1.6f, 1.15f, -3.55f),   // 4
        new Vector3(1.75f, 1.35f, -2.05f),  // 5 도착: 왼쪽에 둘, 오른쪽에 집과 초롱 (우산까지 담기게 조금 물러섬)
    };
    public Vector3 wideLook = new Vector3(-0.4f, 0.78f, 0.4f);
    public Vector3 closeLook = new Vector3(0.1f, 1.05f, 0.1f);
    public Vector3 endLook = new Vector3(2.9f, 0.95f, 1.7f);

    [Header("시간표 (초)")]
    public float frogEnter = 2.0f;
    public float frogArrive = 6.0f;
    public float lookRabbitEnd = 6.8f;
    public float tiltEnd = 8.4f;
    public float cheerEnd = 10.0f;
    public float touchedEnd = 11.4f;
    public float smileHold = 14.0f;
    public float walkStart = 14.9f;
    public float walkEnd = 22.4f;
    public float faceCameraStart = 23.2f;
    public float faceCameraEnd = 24.2f;
    public float loopLength = 28f;
    public float startTime = 0f;           // 테스트용: 이 시각부터 재생

    Vector3 rabbitBasePos;
    Vector3 frogBasePos;
    float[] knotT;                         // 매듭 i가 경로 전체의 몇 % 자리인지 (0~1)
    MaterialPropertyBlock block;
    Renderer blushRendererLeft, blushRendererRight;

    void Start()
    {
        rabbitBasePos = rabbit.localPosition;
        frogBasePos = frog.localPosition;
        block = new MaterialPropertyBlock();
        if (blushLeft != null)  blushRendererLeft  = blushLeft.GetComponent<Renderer>();
        if (blushRight != null) blushRendererRight = blushRight.GetComponent<Renderer>();

        // 매듭 번호 → 경로 비율(0~1). Spline은 매듭 사이 구간마다 길이가 달라서 직접 바꿔 둠
        if (camAnimate != null && camAnimate.Container != null)
        {
            Spline spline = camAnimate.Container.Spline;
            knotT = new float[spline.Count];
            for (int i = 0; i < spline.Count; i++)
                knotT[i] = spline.ConvertIndexUnit(i, PathIndexUnit.Knot, PathIndexUnit.Normalized);
        }
    }

    void Update()
    {
        float t = (Time.time + startTime) % loopLength;
        AnimateFrog(t);
        AnimateRabbit(t);
        AnimateWindow(t);
        AnimateCamera(t);
    }

    // a ~ b 구간에서 0 → 1로 부드럽게 바뀌는 값
    static float Progress(float t, float a, float b)
    {
        float u = Mathf.Clamp01((t - a) / (b - a));
        return u * u * (3f - 2f * u);
    }

    // 몸이 dir 방향을 보게 하는 y 회전 각도 (캐릭터의 앞 = -z)
    static float YawToward(Vector3 dir)
    {
        return Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
    }

    // ---------------- 길 (Spline) ----------------
    float WalkT(float t) { return Progress(t, walkStart, walkEnd); }

    Vector3 PathCenter(float u) { return path != null ? (Vector3)path.EvaluatePosition(u) : Vector3.zero; }

    Vector3 PathDir(float u)
    {
        if (path == null) return Vector3.right;
        Vector3 d = path.EvaluateTangent(Mathf.Clamp(u, 0.001f, 0.999f));
        d.y = 0f;
        return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.right;
    }

    // 길을 걷는 방향의 오른쪽 (진행 방향과 위쪽의 외적).
    // 길이 처음에 카메라 쪽(-z)으로 출발하므로, 개구리(-x에 서 있음)는 오른쪽, 토끼는 왼쪽 → 서로 엇갈리지 않음
    Vector3 PathRight(float u) { return Vector3.Cross(Vector3.up, PathDir(u)); }
    Vector3 FrogOnPath(float u)   { return PathCenter(u) + PathRight(u) * pairSpacing; }
    Vector3 RabbitOnPath(float u) { return PathCenter(u) - PathRight(u) * pairSpacing; }

    // 마지막에 카메라를 보는 각도
    float FaceCameraYaw(Vector3 from)
    {
        Vector3 d = camKnots[camKnots.Length - 1] - from;
        d.y = 0f;
        return YawToward(d);
    }

    // ---------------- 개구리 ----------------
    void AnimateFrog(float t)
    {
        Vector3 standPos = new Vector3(frogEndX, 0f, frogBasePos.z);
        Vector3 startPos = new Vector3(frogStartX, 0f, frogBasePos.z);
        Vector3 p;
        float stretch = 0f;

        if (t < frogArrive)
        {
            // 1) 걸어오기: 폴짝 한 번 = 3차 베지어 곡선 하나
            //    P0 = 뛰는 곳, P3 = 내려앉는 곳, P1/P2 = 그 위로 띄운 제어점 → 포물선 같은 궤적
            //    (t=0.5에서 높이 = 0.75 x 제어점 높이 이므로 제어점을 hopHeight x 4/3 만큼 올림)
            float duration = frogArrive - frogEnter;
            int hops = Mathf.Max(1, Mathf.RoundToInt(duration * hopsPerSecond));
            float phase = Mathf.Clamp01((t - frogEnter) / duration) * hops;
            int k = Mathf.Min(Mathf.FloorToInt(phase), hops - 1);
            float s = phase - k;
            Vector3 a = Vector3.Lerp(startPos, standPos, (float)k / hops);
            Vector3 b = Vector3.Lerp(startPos, standPos, (float)(k + 1) / hops);
            Vector3 lift = Vector3.up * hopHeight * 4f / 3f;
            p = Final_Bezier.Cubic(a, Vector3.Lerp(a, b, 0.2f) + lift, Vector3.Lerp(a, b, 0.8f) + lift, b, s);
            if (t > frogEnter) stretch = (p.y / hopHeight) - 0.5f;   // 떠 있으면 길쭉, 땅이면 납작
        }
        else if (t < walkStart)
        {
            // 2) 서 있다가, 걷기 직전에 길 위의 자리로 옮겨 감
            p = Vector3.Lerp(standPos, FrogOnPath(0f), Progress(t, smileHold, walkStart));
        }
        else
        {
            // 3) 함께 걷기: 길(Spline) 위를 따라가며, 높이는 1차원 베지어로 작게 폴짝
            float u = WalkT(t);
            p = FrogOnPath(u);
            float hopPhase = Mathf.Clamp01((t - walkStart) / (walkEnd - walkStart)) * Mathf.Round((walkEnd - walkStart) * hopsPerSecond);
            float s = hopPhase - Mathf.Floor(hopPhase);
            float h = (t < walkEnd) ? Final_Bezier.Cubic(Vector3.zero, Vector3.up * hopHeight * 0.8f,
                                                            Vector3.up * hopHeight * 0.8f, Vector3.zero, s).y : 0f;
            p.y += h;
            if (t < walkEnd) stretch = h / (hopHeight * 0.6f) - 0.5f;
        }
        frog.localPosition = p;
        frogBody.localScale = new Vector3(1f - 0.08f * stretch, 1f + 0.14f * stretch, 1f - 0.08f * stretch);

        // 몸 방향
        float yaw = Mathf.LerpAngle(frogWalkYaw, frogLookRabbitYaw, Progress(t, frogArrive, lookRabbitEnd));
        yaw = Mathf.LerpAngle(yaw, YawToward(PathDir(0f)), Progress(t, smileHold, walkStart));
        if (t >= walkStart) yaw = YawToward(PathDir(WalkT(t)));
        yaw = Mathf.LerpAngle(yaw, FaceCameraYaw(FrogOnPath(1f)), Progress(t, faceCameraStart, faceCameraEnd));
        frog.localRotation = Quaternion.Euler(0f, yaw, 0f);

        // 우산 기울이기: 손을 회전 → 자식인 우산이 손을 축으로 기울어짐 (늘 토끼 쪽으로)
        float angle = Mathf.Lerp(tiltAngle, walkTiltAngle, Progress(t, smileHold, walkStart));
        float tilt = Progress(t, lookRabbitEnd, tiltEnd) * angle * Mathf.Deg2Rad;
        Vector3 toRabbit = frogBody.InverseTransformDirection(rabbit.position - frogHand.position);
        toRabbit.y = 0f;
        toRabbit = toRabbit.sqrMagnitude > 0.0001f ? toRabbit.normalized : Vector3.right;
        Vector3 tiltedUp = Vector3.up * Mathf.Cos(tilt) + toRabbit * Mathf.Sin(tilt);
        frogHand.localRotation = Quaternion.FromToRotation(Vector3.up, tiltedUp);
    }

    // ---------------- 토끼 ----------------
    void AnimateRabbit(float t)
    {
        float cheer = Progress(t, tiltEnd - 0.4f, cheerEnd);
        float touched = Progress(t, cheerEnd - 0.2f, touchedEnd);
        bool walking = t >= walkStart && t < walkEnd;

        // 위치: 처음 자리 → 감동해서 조금 다가감 → 길 위의 자리 → 길을 따라 걷기
        Vector3 standPos = rabbitBasePos + new Vector3(-leanShift * touched, 0f, 0f);
        Vector3 p = Vector3.Lerp(standPos, RabbitOnPath(0f), Progress(t, smileHold, walkStart));
        if (t >= walkStart) p = RabbitOnPath(WalkT(t));
        if (walking) p.y += Mathf.Abs(Mathf.Sin((t - walkStart) * Mathf.PI * 2.2f)) * 0.035f;   // 깡총깡총
        rabbit.localPosition = p;

        // 방향: 개구리 쪽으로 → 길 방향 → 마지막에 카메라 쪽
        float yaw = Progress(t, frogArrive - 0.3f, lookRabbitEnd) * turnAngle;
        yaw = Mathf.LerpAngle(yaw, YawToward(PathDir(0f)), Progress(t, smileHold, walkStart));
        if (t >= walkStart) yaw = YawToward(PathDir(WalkT(t)));
        yaw = Mathf.LerpAngle(yaw, FaceCameraYaw(RabbitOnPath(1f)), Progress(t, faceCameraStart, faceCameraEnd));
        rabbit.localRotation = Quaternion.Euler(0f, yaw, 0f);

        // 오들오들 → 안심, 감동하면 개구리 쪽으로 기댐 (개구리가 토끼의 어느 쪽에 있든)
        float shiver = 1f - cheer;
        Vector3 frogLocal = rabbit.InverseTransformPoint(frog.position);
        float leanSign = frogLocal.x < 0f ? 1f : -1f;          // +z 회전 = -x 쪽으로 기울어짐
        float lean = touched * leanAngle * leanSign;
        float breath = Mathf.Sin(Mathf.PI * touched) * 0.05f;
        rabbitBody.localPosition = new Vector3(Mathf.Sin(t * 55f) * 0.012f * shiver, 0f, 0f);
        rabbitBody.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 47f) * 1.5f * shiver + lean);
        rabbitBody.localScale = new Vector3(1f + breath, 1f + breath * 0.6f, 1f + breath);

        // 귀 (걸을 때는 깡총거림에 맞춰 살랑)
        float ear = Mathf.Lerp(earDroopAngle, earUpAngle, cheer);
        if (walking) ear += Mathf.Sin((t - walkStart) * Mathf.PI * 2.2f) * 6f;
        earLeft.localRotation  = Quaternion.Euler(0f, 0f,  ear);
        earRight.localRotation = Quaternion.Euler(0f, 0f, -ear);

        // 입: 시무룩(∩) → 웃음(U)
        rabbitMouth.localScale = new Vector3(1f, Mathf.Lerp(-1f, 1f, cheer), 1f);

        // 눈: 동그란 눈 → ^^ 눈 (걸어가는 동안에도 계속 행복한 ^^)
        float open = 1f - Progress(t, cheerEnd - 0.2f, cheerEnd + 0.5f);
        float happy = Progress(t, cheerEnd + 0.2f, cheerEnd + 0.7f);
        if (eyeLeft != null && eyeRight != null && happyEyeLeft != null && happyEyeRight != null)
        {
            eyeLeft.localScale  = new Vector3(1f, open, 1f);
            eyeRight.localScale = new Vector3(1f, open, 1f);
            happyEyeLeft.localScale  = new Vector3(happy, -happy, happy);
            happyEyeRight.localScale = new Vector3(happy, -happy, happy);
        }

        // 볼터치
        float blush = cheer * 0.6f + touched * 0.55f;
        blushLeft.localScale  = Vector3.one * blush;
        blushRight.localScale = Vector3.one * blush;
        Color blushColor = Color.Lerp(blushSoft, blushDeep, touched);
        SetColor(blushRendererLeft, "_BaseColor", blushColor);
        SetColor(blushRendererRight, "_BaseColor", blushColor);
    }

    // ---------------- 창문 불빛 (⑤) ----------------
    void AnimateWindow(float t)
    {
        float on = Progress(t, walkEnd - 1.2f, walkEnd + 0.8f);
        float flicker = 1f + 0.04f * Mathf.Sin(t * 9f) * Mathf.Sin(t * 3.7f);   // 촛불처럼 아주 살짝
        if (windowLight != null)
        {
            windowLight.color = windowColor;
            windowLight.intensity = Mathf.Lerp(lightDim, lightBright, on) * flicker;
        }
        SetColor(windowRenderer, "_EmissionColor", windowColor * Mathf.Lerp(windowDim, windowBright, on) * flicker);
    }

    // ---------------- 카메라 (S22 Spline Animate + LookAtTarget) ----------------
    float KnotT(int i) { return knotT != null && i < knotT.Length ? knotT[i] : (float)i / Mathf.Max(1, camKnots.Length - 1); }

    Vector3 FollowLook(float t) { return PathCenter(WalkT(t)) + new Vector3(0.25f, 0.8f, 0.6f); }

    void AnimateCamera(float t)
    {
        if (camAnimate == null || camTarget == null) return;

        // 1) 경로 위의 자리 (Normalized Time): 시간표에 맞춰 매듭에서 매듭으로
        float u;
        if (t < smileHold)
            u = Mathf.Lerp(KnotT(0), KnotT(1), Progress(t, frogArrive, tiltEnd));              // 넓게 → 앞쪽 사선
        else if (t < walkStart + 0.8f)
            u = Mathf.Lerp(KnotT(1), KnotT(2), Progress(t, smileHold, walkStart + 0.8f));      // 한 걸음 물러섬
        else if (t < walkEnd - 1.5f)
            u = Mathf.Lerp(KnotT(2), KnotT(4), Mathf.InverseLerp(walkStart + 0.8f, walkEnd - 1.5f, t));   // 둘을 따라감
        else
            u = Mathf.Lerp(KnotT(4), KnotT(5), Progress(t, walkEnd - 1.5f, walkEnd + 0.8f));   // 집 앞으로
        camAnimate.NormalizedTime = u;     // Spline Animate가 이 비율의 자리로 카메라를 옮김

        // 2) 바라볼 곳: Final_LookAtTarget이 LateUpdate에서 이 물체를 바라봄
        Vector3 look = Vector3.Lerp(wideLook, closeLook, Progress(t, frogArrive, tiltEnd));
        look = Vector3.Lerp(look, FollowLook(t), Progress(t, smileHold, walkStart + 0.8f));
        look = Vector3.Lerp(look, endLook, Progress(t, walkEnd - 1.5f, walkEnd + 0.8f));
        camTarget.position = look;
    }

    void SetColor(Renderer r, string property, Color c)
    {
        if (r == null) return;
        r.GetPropertyBlock(block);
        block.SetColor(property, c);
        r.SetPropertyBlock(block);
    }
}

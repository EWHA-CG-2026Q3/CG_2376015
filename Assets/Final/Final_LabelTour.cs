// Final_LabelTour.cs
// 기말 프로젝트 — [기말] ⑥ 카메라 경로: 영상 앞부분의 "이름표 투어"
//
// Play를 누르면 처음 duration초 동안 투어 카메라가 Spline(TourPath)을 따라 움직이며
// 채점 대상(이름표가 붙은 오브젝트)을 하나씩 바라봄 → 끝나면 원래 카메라로 넘기고 이야기 연출을 처음부터 시작
//   - 매듭 i ↔ 바라볼 대상 i. 매듭 사이에서는 앞뒤 두 대상 사이를 부드럽게 옮겨 바라봄 (SmoothStep)
//   - 매듭은 장면에 맞게 에디터에서 놓음 (Final_Upgrade가 대상 위치를 보고 처음 자리를 정함, 손으로 옮겨도 됨)
//   - 투어가 끝나면 이름표를 끔 (Play 중 L 키로 다시 켤 수 있음)
//   - 투어 동안 이름표가 보이도록 이 카메라가 Camera.main이 됨 (원래 카메라는 잠시 꺼 둠)
//   - 수업 S22 Spline Animate와 달리, 위치는 Spline을 직접 계산(EvaluatePosition)하고 바라보는 대상을 매듭마다 바꿈
using UnityEngine;
using UnityEngine.Splines;

public class Final_LabelTour : MonoBehaviour
{
    public SplineContainer path;
    public Transform[] lookTargets;            // 매듭 i에서 바라볼 곳 (매듭 수와 같게)
    public float duration = 30f;               // 투어 길이 (초)
    [Range(0f, 0.45f)] public float hold = 0.3f; // 매듭 근처에서 잠깐 머무는 비율 (0이면 계속 같은 속도)
    public Camera storyCamera;                 // 원래 카메라 (이야기 연출이 움직임)
    public Final_RainyDayDirector director;
    public bool playTour = true;               // 끄면 투어 없이 바로 이야기

    public bool IsTouring => !done;            // 투어 중인지 (초점 맞추기 스크립트가 씀)
    public Vector3 CurrentLook { get; private set; } // 지금 바라보는 곳

    Camera tourCamera;
    float startTime;
    bool done;
    float[] knotT;

    // 이름표(FinalLabel, 수업 제공 스크립트)를 켜고 끔. L 키와 같은 값(static show)을 바꿈
    static void SetLabels(bool on)
    {
        var f = typeof(FinalLabel).GetField("show", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        if (f != null) f.SetValue(null, on);
    }

    void Awake()
    {
        tourCamera = GetComponent<Camera>();
        SetLabels(true);                                            // 투어(확인 구간) 동안은 이름표를 켬
        if (!playTour || path == null) { Finish(); return; }
        if (director != null) director.enabled = false;            // 투어가 끝날 때까지 이야기를 멈춰 둠
        if (storyCamera != null) storyCamera.enabled = false;
        tourCamera.enabled = true;
        if (storyCamera != null) tourCamera.depth = storyCamera.depth + 1;   // 겹쳐도 투어 카메라가 위에 그려지게
        Debug.Log("[LabelTour] 시작: 매듭 " + path.Spline.Count + "개, " + duration + "초");

        Spline s = path.Spline;
        knotT = new float[s.Count];
        for (int i = 0; i < s.Count; i++)
            knotT[i] = s.ConvertIndexUnit(i, PathIndexUnit.Knot, PathIndexUnit.Normalized);
        startTime = Time.time;
    }

    void LateUpdate()
    {
        if (done) return;
        // 다른 스크립트가 켜더라도 투어 동안은 이야기와 원래 카메라를 계속 꺼 둠
        if (director != null && director.enabled) director.enabled = false;
        if (storyCamera != null && storyCamera.enabled) storyCamera.enabled = false;
        float p = (Time.time - startTime) / duration;
        if (p >= 1f) { Finish(); return; }

        int n = knotT.Length;
        // 전체 진행 p → 몇 번째 구간인지, 구간 안에서 얼마나 갔는지
        float seg = p * (n - 1);
        int i = Mathf.Min(Mathf.FloorToInt(seg), n - 2);
        float f = seg - i;
        // 매듭 근처에서 머물기: 구간 앞뒤 hold 비율은 거의 멈춰 있고 가운데서 움직임
        float m = Mathf.InverseLerp(hold, 1f - hold, f);
        float eased = Mathf.SmoothStep(0f, 1f, m);

        float t = Mathf.Lerp(knotT[i], knotT[i + 1], eased);
        transform.position = path.transform.TransformPoint((Vector3)path.Spline.EvaluatePosition(t));

        Vector3 a = Target(i), b = Target(i + 1);
        Vector3 look = Vector3.Lerp(a, b, eased);
        CurrentLook = look;
        transform.rotation = Quaternion.Slerp(transform.rotation,
            Quaternion.LookRotation(look - transform.position, Vector3.up), 1f - Mathf.Exp(-6f * Time.deltaTime));
    }

    Vector3 Target(int i)
    {
        if (lookTargets == null || i >= lookTargets.Length || lookTargets[i] == null) return transform.position + transform.forward;
        return lookTargets[i].position;
    }

    void Finish()
    {
        done = true;
        Debug.Log("[LabelTour] 끝: 이야기 카메라로 넘김");
        if (playTour) SetLabels(false);                             // 확인 구간이 끝나면 이름표를 끄고 장면만 보여 줌 (L 키로 다시 켤 수 있음)
        if (tourCamera != null) tourCamera.enabled = false;
        if (storyCamera != null) storyCamera.enabled = true;
        if (director != null)
        {
            director.startTime = -Time.time;                          // 이야기를 0초부터 시작
            director.enabled = true;
        }
    }
}


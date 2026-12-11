// Final_FocusFollow.cs
// 기말 프로젝트 — 심화: 포스트프로세싱 (피사계 심도, S29 "중심 오브젝트 강조" 팁)
//   카메라가 지금 바라보는 곳까지의 거리를 매 프레임 재서 Depth of Field의 초점 거리로 넣음
//   → 이름표 투어 중에는 지금 보여 주는 평가 대상에, 이야기 중에는 두 캐릭터(CameraTarget)에 초점이 맞고 배경이 살짝 흐려짐
//   수업처럼 Volume에서 값을 손으로 정하는 대신, 초점 거리를 코드로 계속 바꿈
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Volume))]
public class Final_FocusFollow : MonoBehaviour
{
    public Final_LabelTour tour;
    public Transform storyTarget;             // 이야기 카메라가 바라보는 곳 (CameraTarget)
    public float smooth = 6f;                 // 클수록 초점이 빨리 따라감
    public float minDistance = 0.8f;

    DepthOfField dof;
    float focus = 3f;

    void Start()
    {
        // volume.profile은 이 Volume만의 복사본 (Assets의 원본 파일은 바뀌지 않음)
        GetComponent<Volume>().profile.TryGet(out dof);
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (dof == null || cam == null) return;

        Vector3 target;
        if (tour != null && tour.IsTouring) target = tour.CurrentLook;
        else if (storyTarget != null) target = storyTarget.position;
        else return;

        float d = Mathf.Max(minDistance, Vector3.Distance(cam.transform.position, target));
        focus = Mathf.Lerp(focus, d, 1f - Mathf.Exp(-smooth * Time.deltaTime));
        dof.focusDistance.value = focus;
    }
}

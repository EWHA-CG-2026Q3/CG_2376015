// Final_FootprintReveal.cs
// 기말 프로젝트 — [심화] 데칼: 젖은 발자국이 둘이 지나간 뒤에야 길에 나타나게 함
//   - 걷기 전(walkStart 전)에는 데칼을 숨김 (fadeFactor = 0)
//   - 개구리나 토끼가 데칼 가까이(revealRadius) 오면 그때부터 서서히 진해짐
//   - 연출이 처음으로 돌아가면(loopLength마다) 다시 숨김
//   - 이름표 투어(이야기 연출이 멈춰 있는 동안)에는 채점 확인용으로 항상 보이게 함
//   - Play 중이 아닐 때(편집 중)는 항상 보이게 해서 위치를 맞추기 쉽게 함
using UnityEngine;
using UnityEngine.Rendering.Universal;

[ExecuteAlways]
[RequireComponent(typeof(DecalProjector))]
public class Final_FootprintReveal : MonoBehaviour
{
    public Final_RainyDayDirector director;
    public Transform frog;
    public Transform rabbit;
    public float revealRadius = 0.7f;
    public float fadeSeconds = 0.8f;

    DecalProjector projector;
    float fade;

    void OnEnable() { projector = GetComponent<DecalProjector>(); }

    void Update()
    {
        if (projector == null) return;
        if (!Application.isPlaying || director == null)
        {
            projector.fadeFactor = 1f;
            return;
        }

        if (!director.enabled)
        {
            projector.fadeFactor = 1f;                                       // 이름표 투어(확인 구간) 동안은 발자국을 보여 줌
            fade = 0f;
            return;
        }
        float t = (Time.time + director.startTime) % director.loopLength;   // 연출과 같은 시각
        if (t < director.walkStart)
        {
            fade = 0f;                                                       // 아직 걷기 전 (또는 처음으로 돌아감)
        }
        else if (Near(frog) || Near(rabbit) || fade > 0f)
        {
            fade = Mathf.MoveTowards(fade, 1f, Time.deltaTime / fadeSeconds);
        }
        projector.fadeFactor = fade;
    }

    bool Near(Transform who)
    {
        if (who == null) return false;
        Vector3 d = who.position - transform.position;
        d.y = 0f;
        return d.magnitude < revealRadius;
    }
}

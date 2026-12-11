#if UNITY_EDITOR
// 발표자료용 장면 캡처 (에디터 전용, 채점과 무관)
// 마커 Assets/Final/.shots → 위에서 비스듬히 내려다본 전체 장면을 1920x1080으로 찍고,
// 이름표가 붙은 채점 대상의 화면 위치를 Final_Output/shot_points.txt에 적음 (발표자료의 번호 표시용)
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class Final_Shots
{
    const string MARKER = "Assets/Final/.shots";
    const string OUT = "Final_Output";

    [DidReloadScripts]
    static void Auto()
    {
        if (!File.Exists(MARKER)) return;
        string line = File.ReadAllText(MARKER).Trim();
        File.Delete(MARKER);
        EditorApplication.delayCall += () => Shoot(line);
    }

    // line: "px py pz tx ty tz fov"
    static void Shoot(string line)
    {
        var f = line.Split(' ');
        float P(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture);
        Vector3 pos = new Vector3(P(0), P(1), P(2)), target = new Vector3(P(3), P(4), P(5));

        Camera main = Camera.main;
        var go = new GameObject("_ShotCam");
        Camera cam = go.AddComponent<Camera>();
        if (main != null) cam.CopyFrom(main);
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;                    // 피사계 심도 없이 또렷하게
        go.transform.position = pos;
        go.transform.LookAt(target);
        cam.fieldOfView = P(6);
        cam.farClipPlane = 200f;

        int w = 1920, h = 1080;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory(OUT);
        File.WriteAllBytes(Path.Combine(OUT, "shot_overview.png"), tex.EncodeToPNG());

        var sb = new StringBuilder();
        foreach (var l in Object.FindObjectsByType<FinalLabel>(FindObjectsSortMode.None))
        {
            var so = new SerializedObject(l);
            string text = so.FindProperty("label").stringValue;
            Vector3 off = so.FindProperty("offset").vector3Value;
            Vector3 obj = cam.WorldToScreenPoint(l.transform.position);
            Vector3 lab = cam.WorldToScreenPoint(l.transform.position + off);
            sb.AppendLine(text + "\t" + obj.x.ToString("F0") + "\t" + (h - obj.y).ToString("F0") + "\t" + obj.z.ToString("F1")
                          + "\t" + lab.x.ToString("F0") + "\t" + (h - lab.y).ToString("F0"));
        }
        File.WriteAllText(Path.Combine(OUT, "shot_points.txt"), sb.ToString());
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        Debug.Log("[Shots] " + OUT + "/shot_overview.png");
    }
}
#endif

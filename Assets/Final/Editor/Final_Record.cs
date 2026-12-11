#if UNITY_EDITOR
// ---------------------------------------------------------------------------
//  기말 장면 영상 녹화 (Unity Recorder, Game View -> MP4, 1920x1080 16:9, 30fps)
//  메뉴: CG > Final 장면 영상 녹화
//  Play를 시작하고 게임 시간 DURATION초 동안 Game 뷰를 녹화한 뒤 Play를 끝냄
//    0~30초: 이름표 투어 (이름표 켜짐) → 30초~: 이야기 연출 28초
//  파일: 프로젝트 폴더/Final_Video/CG_Final_2376015.mp4  (Assets 밖, .gitignore의 *.mp4로 GitHub 제외)
//  마커 Assets/Final/.record 가 있으면 스크립트를 다시 불러올 때 자동 실행 (첫 줄에 초를 적으면 그 길이로)
// ---------------------------------------------------------------------------
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Final_Record
{
    const string SCENE = "Assets/Final/Final_RainyDay.unity";
    const string MARKER = "Assets/Final/.record";
    const string OUT_DIR = "Final_Video";
    const string FILE = "CG_Final_2376015";
    const string FLAG = "Final.Record.Pending";
    const string LEN = "Final.Record.Length";
    const float DEFAULT_DURATION = 62f;

    static RecorderController controller;
    static float duration;

    [DidReloadScripts]
    static void AutoRun()
    {
        if (!File.Exists(MARKER)) return;
        string line = File.ReadAllText(MARKER).Trim();
        File.Delete(MARKER);
        float d = DEFAULT_DURATION;
        float.TryParse(line, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        if (d <= 0f) d = DEFAULT_DURATION;
        EditorApplication.delayCall += () => Begin(d);
    }

    [MenuItem("CG/Final 장면 영상 녹화", false, 53)]
    static void Menu() { Begin(DEFAULT_DURATION); }

    static void Begin(float d)
    {
        if (EditorApplication.isPlaying) return;
        if (SceneManager.GetActiveScene().path != SCENE) EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
        SessionState.SetBool(FLAG, true);
        SessionState.SetFloat(LEN, d);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(FLAG, false)) return;
        SessionState.SetBool(FLAG, false);
        duration = SessionState.GetFloat(LEN, DEFAULT_DURATION);

        var cs = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "Final Scene";
        movie.Enabled = true;
        movie.EncoderSettings = new CoreEncoderSettings
        {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
        };
        movie.CaptureAudio = false;
        movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
        Directory.CreateDirectory(OUT_DIR);
        movie.OutputFile = Path.GetFullPath(Path.Combine(OUT_DIR, FILE));
        cs.AddRecorderSettings(movie);
        cs.SetRecordModeToManual();
        cs.FrameRate = 30f;
        cs.CapFrameRate = true;

        controller = new RecorderController(cs);
        controller.PrepareRecording();
        controller.StartRecording();
        File.WriteAllText(Path.Combine(OUT_DIR, "_record_log.txt"), "녹화 시작 " + System.DateTime.Now.ToString("HH:mm:ss") + ", 길이 " + duration + "초\n");
        Debug.Log("[Final] 녹화 시작 (" + duration + "초)");
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (controller == null) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isPlaying && Time.time < duration) return;   // 게임 시간 기준 (프레임 수가 고정되므로 영상 길이와 같음)
        EditorApplication.update -= Tick;
        controller.StopRecording();
        controller = null;
        File.AppendAllText(Path.Combine(OUT_DIR, "_record_log.txt"), "녹화 끝 " + System.DateTime.Now.ToString("HH:mm:ss") + "\n");
        Debug.Log("[Final] 녹화 끝: " + OUT_DIR + "/" + FILE + ".mp4");
        EditorApplication.isPlaying = false;
    }
}
#endif


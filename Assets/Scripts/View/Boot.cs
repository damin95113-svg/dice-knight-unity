// 빈 씬에서 카메라·조명·게임을 코드로 만든다.
using UnityEngine;

namespace DiceKnight
{
    public static class Boot
    {
        public static Camera Cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            Application.targetFrameRate = 120; QualitySettings.vSyncCount = 1;
            foreach (var c in Camera.allCameras) Object.Destroy(c.gameObject);
            var cg = new GameObject("Cam"); Cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>(); // 씬 카메라를 지우므로 소리 듣는 귀도 새로 달아야 함
            Cam.orthographic = true; Cam.orthographicSize = 5.4f; Cam.transform.position = new Vector3(0, 0, -10);
            Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = Pal.Void; Cam.nearClipPlane = .1f; Cam.farClipPlane = 50; Cam.allowMSAA = true;
            // 3D 주사위용 빛: 왼쪽 위에서 비스듬히 (그림자 없음, 상아색 면이 은은하게)
            var lg = new GameObject("Key"); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.05f; l.color = new Color(1f, .95f, .88f);
            lg.transform.rotation = Quaternion.Euler(38, -32, 0); l.shadows = LightShadows.None;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.42f, .37f, .56f);
            new GameObject("Game").AddComponent<Game>();
            new GameObject("DKLive").AddComponent<LiveBalance>();   // 밸런스 랩 수신 (웹 페이지가 SendMessage 로 표 값을 바꾼다)
        }
    }
}

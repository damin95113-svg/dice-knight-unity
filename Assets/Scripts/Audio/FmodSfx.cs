#if DK_FMOD
using System.Collections.Generic;
using FMODUnity;

namespace DiceKnight
{
    // DK_FMOD 빌드에서 Sfx.Play 큐를 FMOD 이벤트 event:/SFX/<큐>로 보낸다 (FMOD/DiceKnight.fspro, Master 뱅크).
    // 이벤트가 없거나(special_ready 등) 뱅크가 아직 안 올라왔으면 false → Sfx가 기존 AudioSource 경로로 낸다.
    static class FmodSfx
    {
        static readonly Dictionary<string, FMOD.Studio.EventDescription> desc = new Dictionary<string, FMOD.Studio.EventDescription>();

        static bool dead;   // FMOD 초기화 실패 → 이후 전부 기존 경로

        public static void Init(bool muted) { SetMuted(muted); }   // RuntimeManager를 깨워 뱅크 로드를 시작

        public static void SetMuted(bool m)
        {
            if (dead) return;
            try { RuntimeManager.MuteAllEvents(m); }
            catch (System.Exception e) { dead = true; UnityEngine.Debug.LogWarning("[FmodSfx] FMOD off: " + e.Message); }
        }

        public static bool Play(string cue, float pitch, float vol)
        {
            if (dead || !RuntimeManager.IsInitialized || !RuntimeManager.HaveAllBanksLoaded) return false;
            FMOD.Studio.EventDescription d;
            if (!desc.TryGetValue(cue, out d))
            {
                RuntimeManager.StudioSystem.getEvent("event:/SFX/" + cue, out d); desc[cue] = d;
                if (!d.isValid() && cue != "special_ready") UnityEngine.Debug.LogWarning("[FmodSfx] no event:/SFX/" + cue + " — using WAV");
            }
            if (!d.isValid()) return false;
            FMOD.Studio.EventInstance e;
            if (d.createInstance(out e) != FMOD.RESULT.OK) return false;
            e.setPitch(pitch); e.setVolume(vol); e.start(); e.release();
            return true;
        }
    }
}
#endif

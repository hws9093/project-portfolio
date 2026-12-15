using System.Collections.Generic;
using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 매장 배경음악. 천장 스피커들에서 같은 곡을 동시에 틀어 매장 어디서든 비슷한 크기로 위에서 들리게 한다.
    /// 곡 목록을 차례로 재생하고 곡 사이를 교차 페이드한다. 스피커가 없으면 2D로 재생한다.
    /// </summary>
    public class ShopMusic : MonoBehaviour
    {
        public AudioClip[] playlist;
        [Tooltip("천장 스피커 위치(비우면 2D)")]
        public Transform[] speakers;
        [Range(0f, 1f)] public float volume = 0.16f;
        [Tooltip("곡 사이 교차 페이드(초)")]
        [Min(0f)] public float crossfade = 1.5f;
        [Tooltip("천장 스피커 느낌(높은음·낮은음을 조금 깎음)")]
        public float lowPassCutoff = 6500f;
        public float highPassCutoff = 160f;
        [Tooltip("재생 속도·음높이(1 = 원래대로). 새벽 프롤로그에서 음악을 늘어뜨릴 때 쓴다.")]
        [Range(0.2f, 1.5f)] public float pitch = 1f;

        readonly List<AudioSource> _a = new(), _b = new();
        int _index;
        bool _muted;

        public AudioSource Current => _a.Count > 0 ? _a[0] : null;
        public int SpeakerCount => _a.Count;

        public void SetMuted(bool muted)
        {
            _muted = muted;
            foreach (var source in _a) source.mute = muted;
            foreach (var source in _b) source.mute = muted;
        }

        void Start()
        {
            if (playlist == null || playlist.Length == 0) return;
            bool spatial = speakers != null && speakers.Length > 0;
            var outputs = spatial ? speakers : new[] { transform };
            foreach (var speaker in outputs)
            {
                if (speaker == null) continue;
                _a.Add(NewSource(speaker.gameObject, spatial));
                _b.Add(NewSource(speaker.gameObject, spatial));
                if (spatial)
                {
                    speaker.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = lowPassCutoff;
                    speaker.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = highPassCutoff;
                }
            }
            if (_a.Count == 0) return;
            SetMuted(_muted);
            Play(_a, NextClip());
        }

        static AudioSource NewSource(GameObject host, bool spatial)
        {
            var src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.volume = 0f;
            // 완전 3D면 스피커 바로 밑에서만 커진다. 반쯤 섞고 거리 감쇠를 넓게 잡아 위에서 고르게 들리게 한다.
            src.spatialBlend = spatial ? 0.55f : 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f;
            src.maxDistance = 16f;
            src.dopplerLevel = 0f;
            return src;
        }

        AudioClip NextClip()
        {
            var clip = playlist[_index % playlist.Length];
            _index++;
            return clip;
        }

        static void Play(List<AudioSource> group, AudioClip clip)
        {
            if (clip == null) return;
            foreach (var src in group)
            {
                src.clip = clip;
                src.volume = 0f;
                src.Play();
            }
        }

        void Update()
        {
            var lead = Current;
            if (lead == null || lead.clip == null) return;
            if (!Mathf.Approximately(lead.pitch, pitch))
            {
                foreach (var src in _a) src.pitch = pitch;
                foreach (var src in _b) src.pitch = pitch;
            }
            float fadeStep = crossfade > 0f ? volume / crossfade * Time.deltaTime : volume;
            var other = _b[0];
            if (lead.isPlaying && (lead.clip.length - lead.time) / Mathf.Max(0.05f, pitch) <= crossfade && !other.isPlaying)
                Play(_b, NextClip());
            if (other.isPlaying)
            {
                Fade(_a, 0f, fadeStep);
                Fade(_b, volume, fadeStep);
                if (!lead.isPlaying || lead.volume <= 0f)
                {
                    foreach (var src in _a) src.Stop();
                    var swap = new List<AudioSource>(_a);
                    _a.Clear(); _a.AddRange(_b);
                    _b.Clear(); _b.AddRange(swap);
                }
            }
            else
            {
                Fade(_a, volume, fadeStep);
                if (!lead.isPlaying) Play(_a, NextClip());
            }
        }

        static void Fade(List<AudioSource> group, float target, float step)
        {
            foreach (var src in group) src.volume = Mathf.MoveTowards(src.volume, target, step);
        }
    }
}

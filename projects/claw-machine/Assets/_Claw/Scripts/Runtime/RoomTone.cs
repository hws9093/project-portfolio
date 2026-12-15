using UnityEngine;

namespace Claw
{
    /// <summary>매장 룸톤(에어컨·환기 같은 낮은 소음). 2D 루프.</summary>
    public class RoomTone : MonoBehaviour
    {
        [Range(0f, 1f)] public float volume = 0.05f;
        AudioSource _source;

        public void SetVolume(float value)
        {
            volume = value;
            if (_source != null) _source.volume = volume;
        }

        void Start()
        {
            var src = gameObject.AddComponent<AudioSource>();
            _source = src;
            src.clip = ProceduralAudio.RoomTone();
            src.loop = true;
            src.volume = volume;
            src.spatialBlend = 0f;
            src.Play();
        }
    }
}

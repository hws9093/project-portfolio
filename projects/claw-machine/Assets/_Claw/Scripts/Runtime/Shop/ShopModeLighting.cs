using UnityEngine;

namespace Claw
{
    public sealed class ShopModeLighting : MonoBehaviour
    {
        public GameObject[] dayLights;
        public Renderer[] priceLabels;
        public GameObject nightLights;
        public ShopMusic music;
        public RoomTone roomTone;
        public Light flashlight;
        public Camera eye;
        public bool IsNight { get; private set; }

        Color _sky, _equator, _ground, _background;
        bool _initialized;
        float _roomVolume, _flashlightBase;

        public void SetNight(bool night)
        {
            if (!_initialized)
            {
                _sky = RenderSettings.ambientSkyColor;
                _equator = RenderSettings.ambientEquatorColor;
                _ground = RenderSettings.ambientGroundColor;
                _background = eye.backgroundColor;
                _roomVolume = roomTone.volume;
                _flashlightBase = flashlight.intensity;
                _initialized = true;
            }

            IsNight = night;
            foreach (var fixture in dayLights) fixture.SetActive(!night);
            if (priceLabels != null)
                foreach (var label in priceLabels) label.enabled = !night;
            nightLights.SetActive(night);
            flashlight.enabled = night;
            if (night) ApplyNightFlashlight(false, 0f);
            RenderSettings.ambientSkyColor = night ? _sky * 0.14f : _sky;
            RenderSettings.ambientEquatorColor = night ? _equator * 0.14f : _equator;
            RenderSettings.ambientGroundColor = night ? _ground * 0.14f : _ground;
            eye.backgroundColor = night ? _background * 0.2f : _background;
            roomTone.SetVolume(night ? _roomVolume * 0.35f : _roomVolume);
            music.SetMuted(night);
        }

        public void ApplyNightFlashlight(bool atMachine, float sightWeight)
        {
            if (!IsNight) return;
            var lamp = flashlight.transform;
            lamp.rotation = PrologueDirector.FlashlightRotation(eye.transform.rotation);
            flashlight.intensity = PrologueDirector.FlashlightIntensity(
                new Pose(lamp.position, lamp.rotation), atMachine, _flashlightBase, sightWeight);
        }

        public void DimFlashlightForScare() =>
            flashlight.intensity = PrologueDirector.FinalFaceFlashlightIntensity;
    }
}

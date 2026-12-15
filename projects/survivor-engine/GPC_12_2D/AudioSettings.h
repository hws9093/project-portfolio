#pragma once

// 볼륨과 반복 재생 제한은 이곳에서 조정한다. 값은 원본 음량의 배율이다.
namespace AudioSettings
{
    inline constexpr float MasterVolume = 0.65f;
    inline constexpr float MusicVolume = 0.30f;
    inline constexpr float EffectsVolume = 0.45f;
    inline constexpr float UpgradeMusicMultiplier = 0.55f;
    inline constexpr float MeleeCooldown = 0.10f;
    inline constexpr float ShotCooldown = 0.06f;
    inline constexpr int VoicesPerClip = 2;
}

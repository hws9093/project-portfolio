#pragma once

#include <filesystem>
#include <memory>

enum class SoundEffect
{
    PlayerDeath,
    PlayerHit,
    MeleeHit,
    RangeShot,
    LevelUp,
    Lose,
    Select,
    Win,
    Count
};

// Demo가 소유한다. 씬을 재시작해도 음원 캐시와 선택 효과음은 유지된다.
// 게임 규칙은 판단하지 않으며, 요청받은 소리의 재생과 수명만 관리한다.
class AudioManager final
{
public:
    AudioManager();
    ~AudioManager();
    AudioManager(AudioManager const&) = delete;
    AudioManager& operator=(AudioManager const&) = delete;

    bool Start(std::filesystem::path const& audioDirectory = {});
    void Update(float delta);
    void End();

    bool PlayMusic();
    void StopMusic();
    bool Play(SoundEffect effect);
    void StopEffects();
    void StopCombatEffects();
    void SetMusicDucked(bool ducked);
    void SetMasterVolume(float volume);
    void SetMusicVolume(float volume);
    void SetEffectsVolume(float volume);
    bool IsReady() const;

private:
    // Windows 오디오 타입을 게임 헤더에서 숨겨 의존성과 빌드 영향을 제한한다.
    struct Implementation;
    std::unique_ptr<Implementation> Impl;
};

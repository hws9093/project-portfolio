#pragma once

#include "Scene.h"
#include "AudioManager.h"
#include "Background.h"
#include "CharacterUnlockManager.h"
#include "Dummy.h"
#include "GameFeedback.h"
#include "GameHUD.h"
#include "GameMenuUI.h"
#include "MeleeWeapon.h"
#include "MonsterSpawner.h"
#include "RangedWeapon.h"
#include "UpgradeManager.h"

// 한 판의 상태 전이와 시스템 연결을 담당한다.
// 개별 UI 구성, 음원 처리, 무기 동작 및 저장은 각 담당 클래스에 위임한다.
class Test final : public Scene
{
public:
    explicit Test(AudioManager& audio) : Audio(audio) {}
    void Start() override;
    Scene* Update() override;
    void End() override;

private:
    enum class GameState { Start, Playing, ResultDelay, Result };

    void UpdateStart(float delta);
    void UpdatePlaying(float delta);
    void UpdateResultDelay(float delta);
    Scene* UpdateResult();
    void GameStart(int characterId);
    void FinishGame(bool victory);
    void UnlockCharacter(int characterId);

    void UpdateStage();
    void UpdateWeapons();
    void UpdatePlayerMonsterCollisions();
    void CollectMonsterRewards();
    void AddMonsterReward(Monster const& monster);
    void ApplyUpgradeStats();
    void UpdateUpgradeSelection();

    void RenderActors();
    void RenderHUD();
    void RenderPausedWorld();
    void RenderResultWorld();
    int GetRequiredExperience() const;
    float GetRemainingGameTime() const;

    static constexpr float MaxGameTime = 300.0f;
    static constexpr float ResultDelay = 1.0f;
    GameState State = GameState::Start;
    bool IsVictory = false;
    float GameTime = 0.0f;
    float ResultTimer = 0.0f;
    int SelectedCharacterId = -1;
    int GameLevel = 1;
    int KillCount = 0;
    int Experience = 0;

    AudioManager& Audio; // Demo 소유: 씬은 수명을 연장하거나 직접 파괴하지 않는다.
    CharacterUnlockManager CharacterUnlocks;
    GameMenuUI Menu;
    GameFeedback Feedback;
    GameHUD HUD;
    BackgroundMap Background;
    Dummy Player;
    MonsterSpawner Spawner;
    UpgradeManager Upgrades;
    MeleeWeapon Melee;
    RangedWeapon RangeWeapon;
    bool RangeWeaponStarted = false;
};

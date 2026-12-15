#include "Test.h"
#include "Engine/Input.h"
#include "Engine/Time.h"

#include <Windows.h>
#include <algorithm>

namespace
{
    constexpr int PotatoFarmerUnlockStage = 15;

    bool IsAabbCollide(Engine::Physics::Component<Quadrangle> const& lhs,
        Engine::Physics::Component<Quadrangle> const& rhs)
    {
        return lhs.Center.x - lhs.Length.x * 0.5f <= rhs.Center.x + rhs.Length.x * 0.5f &&
            lhs.Center.x + lhs.Length.x * 0.5f >= rhs.Center.x - rhs.Length.x * 0.5f &&
            lhs.Center.y - lhs.Length.y * 0.5f <= rhs.Center.y + rhs.Length.y * 0.5f &&
            lhs.Center.y + lhs.Length.y * 0.5f >= rhs.Center.y - rhs.Length.y * 0.5f;
    }
}

void Test::Start()
{
    Background.Start("Image/Tilemap", "Image/Tilemap", "Image/Tilemap", "Image/Tilemap",
        Vector<2>{ 5472.0f, 5472.0f });
    Player.Start();
    Melee.Start();
    Spawner.Start(100);
    CharacterUnlocks.Start();
    Menu.Start(CharacterUnlocks);
    HUD.Start();
    Feedback.Start();
    if (Spawner.ConsumeStageAnnouncement()) Feedback.ShowStage(Spawner.GetSpawnLevel());
    Audio.SetMusicDucked(false);
}

Scene* Test::Update()
{
    float const delta = Engine::Time::Get::Delta();
    Feedback.Update(delta, State == GameState::Playing && !Upgrades.IsSelecting());

    switch (State)
    {
    case GameState::Start:
        UpdateStart(delta);
        break;
    case GameState::Playing:
        UpdatePlaying(delta);
        break;
    case GameState::ResultDelay:
        UpdateResultDelay(delta);
        break;
    case GameState::Result:
        return UpdateResult();
    }
    return nullptr;
}

void Test::UpdateStart(float delta)
{
    Player.ApplyCamera();
    Background.Update(Player.GetBody().Center);
    Background.Render();
    Menu.RenderStart();
    Feedback.RenderUnlock();
    Player.ApplyCamera();

#ifdef _DEBUG
    if (Engine::Input::Get::Key::Down(VK_F8))
    {
        CharacterUnlocks.ResetForDebug();
        Menu.RefreshCharacters(CharacterUnlocks);
    }
#endif

    int const characterId = Menu.UpdateCharacterSelection(delta);
    if (characterId >= 0) GameStart(characterId);
}

void Test::UpdatePlaying(float delta)
{
    Audio.SetMusicDucked(Upgrades.IsSelecting());
    if (Upgrades.IsSelecting())
    {
        UpdateUpgradeSelection();
        RenderPausedWorld();
        return;
    }

    GameTime += delta;
    if (GameTime >= MaxGameTime)
    {
        GameTime = MaxGameTime;
        FinishGame(true);
        RenderPausedWorld();
        return;
    }

    Player.ApplyCamera();
    Background.Update(Player.GetBody().Center);
    Background.Render();

    // 현재 엔진의 몬스터 Update는 렌더링까지 수행한다. 여기서 Render를 중복 호출하지 않는다.
    Spawner.Update(Player.GetBody().Center);
    UpdateStage();
    Player.Update();
    if (!Player.IsDead())
    {
        UpdateWeapons();
        UpdatePlayerMonsterCollisions();
    }
    if (Player.IsDead()) FinishGame(false);
    CollectMonsterRewards();
    RenderActors();
    RenderHUD();
}

void Test::UpdateStage()
{
    if (Spawner.ConsumeStageAnnouncement())
    {
        int const stage = Spawner.GetSpawnLevel();
        Feedback.ShowStage(stage);
        // Stage 15 진입이 아니라 클리어 후 Stage 16에 도달했을 때 해금한다.
        if (stage > PotatoFarmerUnlockStage) UnlockCharacter(2);
    }
    if (!Feedback.IsStageVisible() && Spawner.IsWaitingForStageStart()) Spawner.AllowStageSpawn();
}

void Test::UpdateWeapons()
{
    Point const center = Player.GetBody().Center;
    Vector<2> const location = Vector<2>{ center.x, center.y };
    auto const& monsters = Spawner.GetMonsterPool().GetPool();

    if (Upgrades.IsRangeWeaponActive())
    {
        bool const fired = RangeWeapon.Update(location, Player.IsFacingLeft(), monsters);
        // 샷건도 탄환 수와 관계없이 실제 발사 묶음당 한 번만 소리를 낸다.
        if (fired) Audio.Play(SoundEffect::RangeShot);
        if (RangeWeapon.HasTarget()) Player.SetFacingLeft(RangeWeapon.IsFacingLeft());
    }
    if (Melee.Update(location, Player.IsFacingLeft(), monsters)) Audio.Play(SoundEffect::MeleeHit);
}

void Test::UpdateResultDelay(float delta)
{
    ResultTimer += delta;
    RenderResultWorld();
    Feedback.RenderUnlock();
    Player.ApplyCamera();
    if (ResultTimer >= ResultDelay)
    {
        State = GameState::Result;
        Audio.Play(IsVictory ? SoundEffect::Win : SoundEffect::Lose);
    }
}

Scene* Test::UpdateResult()
{
    RenderResultWorld();
    Menu.RenderResult(IsVictory);
    Feedback.RenderUnlock();
    Player.ApplyCamera();
    if (!Menu.IsRetryRequested()) return nullptr;

    Audio.StopEffects();
    Audio.Play(SoundEffect::Select);
    return new Test(Audio);
}

void Test::GameStart(int characterId)
{
    if (!CharacterUnlocks.IsUnlocked(characterId)) return;

    SelectedCharacterId = characterId;
    CharacterData const& character = CharacterDatabase::Get(characterId);
    Player.ApplyCharacter(character);
    Upgrades.Start(character.StartingWeapon);
    ApplyUpgradeStats();
    Player.ResetForGameStart();

    State = GameState::Playing;
    IsVictory = false;
    GameTime = ResultTimer = 0.0f;
    GameLevel = 1;
    KillCount = Experience = 0;
    Audio.StopEffects();
    Audio.Play(SoundEffect::Select);
    Audio.SetMusicDucked(false);
    Audio.PlayMusic();
}

void Test::FinishGame(bool victory)
{
    if (State != GameState::Playing) return;
    IsVictory = victory;
    ResultTimer = 0.0f;
    State = GameState::ResultDelay;
    Audio.StopMusic();
    Audio.StopEffects();
    if (victory) UnlockCharacter(3);
    else Audio.Play(SoundEffect::PlayerDeath);
}

void Test::UnlockCharacter(int characterId)
{
    if (!CharacterUnlocks.Unlock(characterId)) return;
    CharacterUnlocks.Save();
    Feedback.ShowUnlock(CharacterDatabase::Get(characterId).Name);
}

void Test::UpdatePlayerMonsterCollisions()
{
    for (Monster* monster : Spawner.GetMonsterPool().GetPool())
    {
        if (!monster || !monster->CanCollide() ||
            !IsAabbCollide(Player.GetBody(), monster->GetBody())) continue;

        float const previousHP = Player.GetHP();
        Player.OnDamage(monster->GetDamage());
        // 무적 중 접촉에는 피격 연출과 효과음을 재생하지 않는다.
        if (Player.GetHP() < previousHP)
        {
            Feedback.ShowDamage();
            Audio.Play(SoundEffect::PlayerHit);
        }
    }
}

void Test::CollectMonsterRewards()
{
    int const previousLevel = GameLevel;
    for (Monster* monster : Spawner.GetMonsterPool().GetPool())
    {
        if (monster && monster->ConsumeReward()) AddMonsterReward(*monster);
    }
    if (State == GameState::Playing && GameLevel > previousLevel)
    {
        Audio.StopCombatEffects();
        Audio.SetMusicDucked(true);
        Audio.Play(SoundEffect::LevelUp);
    }
}

void Test::AddMonsterReward(Monster const& monster)
{
    ++KillCount;
    Experience += monster.GetExperienceReward();
    while (Experience >= GetRequiredExperience())
    {
        Experience -= GetRequiredExperience();
        ++GameLevel;
        Upgrades.AddPendingUpgrade();
    }
}

void Test::ApplyUpgradeStats()
{
    CharacterData const& character = CharacterDatabase::Get(SelectedCharacterId);
    float const attackSpeedBonus =
        (1.0f + Upgrades.GetAttackSpeedBonus()) * character.AttackSpeedMultiplier - 1.0f;
    Melee.ApplyStats(
        Upgrades.GetMeleeDamage() * character.DamageMultiplier,
        Upgrades.GetMeleeCount() + character.AdditionalWeaponCount,
        Upgrades.GetMeleeWeaponId(), attackSpeedBonus);
    Player.SetMoveSpeedBonus(Upgrades.GetMoveSpeedBonus());

    if (!Upgrades.IsRangeWeaponActive()) return;
    if (!RangeWeaponStarted)
    {
        RangeWeapon.Start();
        RangeWeaponStarted = true;
    }
    RangeWeapon.ApplyStats(
        Upgrades.GetRangeDamage() * character.DamageMultiplier,
        Upgrades.GetRangeFireInterval() / character.AttackSpeedMultiplier,
        Upgrades.GetRangePenetration() + character.AdditionalPenetration,
        Upgrades.GetRangeWeaponId(), Upgrades.GetRangeProjectileCount());
}

void Test::UpdateUpgradeSelection()
{
    UpgradeSelectionResult const result = Upgrades.UpdateSelection();
    if (!result.Selected) return;
    if (result.HealSelected) Player.HealFull();
    ApplyUpgradeStats();
    Audio.Play(SoundEffect::Select);
    Audio.SetMusicDucked(Upgrades.IsSelecting());
}

void Test::RenderActors()
{
    Player.Render();
    Melee.Render();
    if (RangeWeaponStarted && Upgrades.IsRangeWeaponActive()) RangeWeapon.Render();
}

void Test::RenderHUD()
{
    Feedback.RenderDamage();
    HUD.RenderPlayerHealth(Player.GetBody().Center, Player.GetHP(), Player.GetMaxHP());
    HUD.RenderScreen(GameLevel, KillCount, Experience, GetRequiredExperience(), GetRemainingGameTime());
    Feedback.RenderStage();
    Upgrades.RenderSelection();
    Feedback.RenderUnlock();
    // 메뉴와 알림의 UI 카메라가 다음 월드 프레임에 남지 않게 복원한다.
    Player.ApplyCamera();
}

void Test::RenderPausedWorld()
{
    Player.ApplyCamera();
    Background.Render();
    Spawner.Render();
    RenderActors();
    RenderHUD();
}

void Test::RenderResultWorld()
{
    Player.ApplyCamera();
    Background.Render();
    Player.Render();
}

int Test::GetRequiredExperience() const
{
    int const levelIndex = GameLevel - 1;
    return 15 + levelIndex * 7 + levelIndex * levelIndex * 2;
}

float Test::GetRemainingGameTime() const
{
    return (std::max)(0.0f, MaxGameTime - GameTime);
}

void Test::End()
{
    Audio.StopMusic();
    Audio.StopCombatEffects();
    if (RangeWeaponStarted) RangeWeapon.End();
    Melee.End();
    Spawner.End();
    Player.End();
    Background.End();
}

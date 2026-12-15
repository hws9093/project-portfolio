#include "Engine/Time.h"
#include <cstdlib>
#include <cmath> // 💡 각도 계산(cos, sin)을 위한 헤더 추가
#include "MonsterSpawner.h"

namespace
{
    int const MaxMonsterTypeCount = 4;
    int const StagesPerMonsterTypeUnlock = 5;
    int const SpecialMonsterCount = 5;
    int const MaxStageMonsterCount = 180;
    int const MaxNewestMonsterWeightBonus = 20;
}

void MonsterSpawner::Start(int poolSize)
{
    Pool.Initialize(poolSize);

    BeginStage(1);
}

void MonsterSpawner::Update(Point const& playerPos)
{
    if (StageSpawnedCount >= StageMonsterCount && HasActiveMonster() == false)
    {
        BeginStage(SpawnLevel + 1);
    }

    if (WaitingForStageStart == true)
    {
        auto const& monsters = Pool.GetPool();
        for (Monster* monster : monsters)
        {
            if (monster == nullptr) continue;
            if (monster->IsActive() == false) continue;

            monster->SetTarget(playerPos);
            monster->Update();
        }

        return;
    }

    SpawnTimer += Engine::Time::Get::Delta();
    while (SpawnTimer >= SpawnInterval && StageSpawnedCount < StageMonsterCount)
    {
        SpawnTimer -= SpawnInterval;

        if (SpawnMonster(playerPos) == false) break;
    }

    auto const& monsters = Pool.GetPool();
    for (Monster* monster : monsters)
    {
        if (monster->IsActive() == true)
        {
            monster->SetTarget(playerPos);
            monster->Update();
        }
    }
}

void MonsterSpawner::End()
{
    Pool.Release();
}

void MonsterSpawner::Render()
{
    auto const& monsters = Pool.GetPool();
    for (Monster* monster : monsters)
    {
        if (monster == nullptr) continue;
        if (monster->IsActive() == false) continue;

        monster->Render();
    }
}

void MonsterSpawner::BeginStage(int stage)
{
    SpawnLevel = stage;
    StageSpecialMonsterType = GetSpecialMonsterType(SpawnLevel);
    StageSpecialMonsterCount = GetSpecialMonsterCount(SpawnLevel);
    StageSpecialMonsterSpawnedCount = 0;
    StageMonsterCount = GetStageMonsterCount(SpawnLevel) + StageSpecialMonsterCount;
    StageSpawnedCount = 0;
    SpawnInterval = GetStageSpawnInterval(SpawnLevel);
    SpawnTimer = SpawnInterval;
    WaitingForStageStart = true;
    StageAnnouncementPending = true;
}

bool MonsterSpawner::ConsumeStageAnnouncement()
{
    if (StageAnnouncementPending == false) return false;

    StageAnnouncementPending = false;

    return true;
}

void MonsterSpawner::AllowStageSpawn()
{
    WaitingForStageStart = false;
    SpawnTimer = SpawnInterval;
}

bool MonsterSpawner::SpawnMonster(Point const& playerPos)
{
    Monster* monsterToSpawn = Pool.GetAvailableMonster();

    if (monsterToSpawn == nullptr) return false;

    Vector<2> randomPos = GetRandomSpawnPosition(playerPos);
    int randomType = GetMonsterTypeForStage(SpawnLevel);

    if (StageSpecialMonsterSpawnedCount < StageSpecialMonsterCount)
    {
        randomType = StageSpecialMonsterType;
        ++StageSpecialMonsterSpawnedCount;
    }

    monsterToSpawn->Spawn(randomPos, SpawnLevel, randomType);
    ++StageSpawnedCount;

    return true;
}

bool MonsterSpawner::HasActiveMonster() const
{
    auto const& monsters = Pool.GetPool();

    for (Monster* monster : monsters)
    {
        if (monster == nullptr) continue;
        if (monster->IsActive() == false) continue;

        return true;
    }

    return false;
}

int MonsterSpawner::GetStageMonsterCount(int stage) const
{
    int count = 12 + (stage - 1) * 6;

    if (count > MaxStageMonsterCount) count = MaxStageMonsterCount;

    return count;
}

float MonsterSpawner::GetStageSpawnInterval(int stage) const
{
    float const interval = 0.25f - (stage - 1) * 0.01f;

    if (interval < 0.10f) return 0.10f;
    else                  return interval;
}

int MonsterSpawner::GetSpecialMonsterType(int stage) const
{
    if (stage <= 1) return -1;
    if (stage % StagesPerMonsterTypeUnlock != 0) return -1;

    int const type = stage / StagesPerMonsterTypeUnlock;

    if (type <= 0) return -1;
    if (type >= MaxMonsterTypeCount) return -1;
    return type;
}

int MonsterSpawner::GetSpecialMonsterCount(int stage) const
{
    if (GetSpecialMonsterType(stage) < 0) return 0;
    return SpecialMonsterCount;
}

int MonsterSpawner::GetUnlockedMonsterTypeCount(int stage) const
{
    int const unlockGroup = (stage - 1) / StagesPerMonsterTypeUnlock;
    int const unlockedCount = unlockGroup + 1;

    if (unlockedCount < 1) return 1;
    if (unlockedCount > MaxMonsterTypeCount) return MaxMonsterTypeCount;
    return unlockedCount;
}

int MonsterSpawner::GetMonsterTypeWeight(int type, int stage) const
{
    int const highestUnlockedType = GetUnlockedMonsterTypeCount(stage) - 1;
    int weight = type + 2;

    if (type == highestUnlockedType)
    {
        int const typeUnlockStage = (type * StagesPerMonsterTypeUnlock) + 1;
        int bonus = stage - typeUnlockStage;

        if (bonus < 0) bonus = 0;
        if (bonus > MaxNewestMonsterWeightBonus) bonus = MaxNewestMonsterWeightBonus;

        weight += bonus;
    }

    return weight;
}

int MonsterSpawner::GetMonsterTypeForStage(int stage) const
{
    int const unlockedCount = GetUnlockedMonsterTypeCount(stage);
    int totalWeight = 0;

    for (int type = 0; type < unlockedCount; ++type)
    {
        totalWeight += GetMonsterTypeWeight(type, stage);
    }

    int randomWeight = std::rand() % totalWeight;

    for (int type = 0; type < unlockedCount; ++type)
    {
        randomWeight -= GetMonsterTypeWeight(type, stage);
        if (randomWeight < 0) return type;
    }

    return unlockedCount - 1;
}

Vector<2> MonsterSpawner::GetRandomSpawnPosition(Point const& playerPos)
{
    float const randomAngle = static_cast<float>(std::rand() % 360) * 3.141592f / 180.0f;

    float const randomRadius = SpawnLevel == 1
        ? static_cast<float>(std::rand() % 900) + 3200.0f
        : static_cast<float>(std::rand() % 700) + 2400.0f;

    float const spawnX = playerPos.x + (std::cos(randomAngle) * randomRadius);
    float const spawnY = playerPos.y + (std::sin(randomAngle) * randomRadius);

    return Vector<2>{ spawnX, spawnY };
}

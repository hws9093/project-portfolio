#pragma once

#include "Engine/Point.h"
#include "MonsterPool.h"

class MonsterSpawner final
{
public:
    void Start(int poolSize);
    void Update(Point const& playerPos);
    void Render();
    void End();

    inline MonsterPool& GetMonsterPool() { return Pool; }
    inline int GetSpawnLevel() const { return SpawnLevel; }
    bool ConsumeStageAnnouncement();
    void AllowStageSpawn();
    inline bool IsWaitingForStageStart() const { return WaitingForStageStart; }

private:
    MonsterPool Pool;
    float SpawnTimer = 0.0f;
    float SpawnInterval = 0.0f;
    int SpawnLevel = 1;
    int StageMonsterCount = 0;
    int StageSpawnedCount = 0;
    int StageSpecialMonsterType = -1;
    int StageSpecialMonsterCount = 0;
    int StageSpecialMonsterSpawnedCount = 0;
    bool WaitingForStageStart = false;
    bool StageAnnouncementPending = false;

    void BeginStage(int stage);
    bool SpawnMonster(Point const& playerPos);
    bool HasActiveMonster() const;
    int GetStageMonsterCount(int stage) const;
    float GetStageSpawnInterval(int stage) const;
    int GetSpecialMonsterType(int stage) const;
    int GetSpecialMonsterCount(int stage) const;
    int GetUnlockedMonsterTypeCount(int stage) const;
    int GetMonsterTypeWeight(int type, int stage) const;
    int GetMonsterTypeForStage(int stage) const;

    Vector<2> GetRandomSpawnPosition(Point const& playerPos);
};

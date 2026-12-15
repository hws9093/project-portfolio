#include "MonsterPool.h"

// 게임 시작 시 설정된 개수만큼 몬스터를 미리 메모리에 할당하고 초기화합니다
void MonsterPool::Initialize(int size)
{
    PoolSize = size;
    Pool.reserve(PoolSize);

    for (int i = 0; i < PoolSize; ++i)
    {
        Monster* newMonster = new Monster();
        newMonster->Start(); // Monster 내부에서 Active = false 처리가 진행됩니다
        Pool.push_back(newMonster);
    }
}

// 창고를 처음부터 순회하면서 현재 쉬고 있는(Active == false) 몬스터를 찾아 반환합니다
Monster* MonsterPool::GetAvailableMonster()
{
    for (int i = 0; i < PoolSize; ++i)
    {
        if (Pool[i]->IsActive() == false)
        {
            return Pool[i];
        }
    }

    // 만약 모든 몬스터가 이미 필드에 소환되어 쉴 새가 없다면 빈 포인터를 반환합니다
    return nullptr;
}

// 게임 종료 시 할당했던 몬스터 메모리를 안전하게 해제하여 메모리 누수를 방지합니다
void MonsterPool::Release()
{
    for (int i = 0; i < PoolSize; ++i)
    {
        if (Pool[i] != nullptr)
        {
            Pool[i]->End();
            delete Pool[i];
            Pool[i] = nullptr;
        }
    }
    Pool.clear();
}
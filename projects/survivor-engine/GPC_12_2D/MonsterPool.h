#pragma once

#include <vector>
#include "Monster.h"

class MonsterPool final
{
public:
    void Initialize(int size);
    void Release();

    Monster* GetAvailableMonster();

    inline std::vector<Monster*> const& GetPool() const { return Pool; }

private:
    std::vector<Monster*> Pool;
    int PoolSize = 0;
};
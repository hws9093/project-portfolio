#pragma once

#include <vector>

#include "Engine/Vector.h"

class Monster;

class TargetScanner final
{
public:
    void Start(float range);
    void Update(Vector<2> const& ownerLocation, std::vector<Monster*> const& monsters);

    inline Monster* GetNearestTarget() const { return NearestTarget; }

private:
    Monster* NearestTarget = nullptr;
    float Range = 0.0f;
};

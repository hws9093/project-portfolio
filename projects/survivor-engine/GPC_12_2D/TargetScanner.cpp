#include "Monster.h"
#include "TargetScanner.h"

void TargetScanner::Start(float range)
{
    Range = range;
    NearestTarget = nullptr;
}

void TargetScanner::Update(Vector<2> const& ownerLocation, std::vector<Monster*> const& monsters)
{
    NearestTarget = nullptr;

    float nearestDistanceSquare = Range * Range;

    for (Monster* monster : monsters)
    {
        if (monster == nullptr) continue;
        if (monster->CanCollide() == false) continue;

        auto& body = monster->GetBody();

        float const dx = body.Center.x - ownerLocation[0];
        float const dy = body.Center.y - ownerLocation[1];
        float const distanceSquare = dx * dx + dy * dy;

        if (distanceSquare <= nearestDistanceSquare)
        {
            nearestDistanceSquare = distanceSquare;
            NearestTarget = monster;
        }
    }
}

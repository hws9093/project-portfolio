#pragma once

#include <vector>

#include "Engine/Circle.h"
#include "Engine/Physics.h"
#include "Engine/Rendering.h"

class Monster;

struct MeleeInstance
{
    Engine::Rendering::Image::Component Image;
    Engine::Physics::Component<Circle> Body;
    Vector<2> WorldLocation = Vector<2>{ 0.0f, 0.0f };
    float AngleOffset = 0.0f;
};

class MeleeWeapon final
{
public:
    void Start();
    void ApplyStats(float damage, int count, int weaponId, float attackSpeedBonus);
    // Returns true only when at least one monster actually loses health.
    bool Update(Vector<2> const& ownerLocation, bool ownerFacingLeft, std::vector<Monster*> const& monsters);
    void Render();
    void End();

    inline bool IsActive() const { return Active; }

private:
    struct HitRecord
    {
        Monster* Target = nullptr;
        std::vector<float> InstanceTimers;
    };

    void ResizeInstances();
    void UpdateInstanceLocations(Vector<2> const& ownerLocation, bool ownerFacingLeft);
    void UpdateHitTimers(float delta);
    HitRecord& GetHitRecord(Monster* target);
    bool TryHitMonsters(Vector<2> const& ownerLocation, std::vector<Monster*> const& monsters);

    bool Active = false;
    float Damage = 0.0f;
    int Count = 0;
    int WeaponId = 0;

    float RotationAngle = 0.0f;
    float RotationSpeed = 0.0f;
    float OrbitRadius = 0.0f;
    float HitCooldown = 0.35f;

    Engine::Rendering::Image::Component HeldVisual;
    std::vector<MeleeInstance> Instances;
    std::vector<HitRecord> HitRecords;
};

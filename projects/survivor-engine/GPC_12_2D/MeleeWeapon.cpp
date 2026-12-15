#include <cmath>

#include "Engine/Time.h"
#include "MeleeWeapon.h"
#include "Monster.h"

namespace
{
    float const Pi = 3.14159265f;
    float const TwoPi = Pi * 2.0f;
    int const WeaponTypeCount = 3;
    float const BaseRotationSpeeds[WeaponTypeCount] = { -2.5f, 3.5f, -2.8f };
    float const OrbitRadii[WeaponTypeCount] = { 500.0f, 650.0f, 800.0f };
    char const* WeaponImages[WeaponTypeCount] =
    {
        "Image/Weapon0",
        "Image/Weapon1",
        "Image/Weapon2"
    };
    Vector<2> const WeaponVisualLength = Vector<2>{ 450.0f, 450.0f };
    float const WeaponHitRadius = 170.0f;
    float const HeldHandSideOffset = 85.0f;
    float const HeldHandVerticalOffset = -45.0f;
    float const HeldWeaponCenterDistance = 150.0f;

    float LengthSquare(Vector<2> const& vector)
    {
        return vector[0] * vector[0] + vector[1] * vector[1];
    }

    Vector<2> NormalizeSafe(Vector<2> const& vector, Vector<2> const& fallback)
    {
        float const lengthSquare = LengthSquare(vector);
        if (lengthSquare <= 0.0001f) return fallback;

        float const length = std::sqrt(lengthSquare);
        return Vector<2>{ vector[0] / length, vector[1] / length };
    }

    float ToDegree(float radian)
    {
        return radian * 180.0f / Pi;
    }
}

void MeleeWeapon::Start()
{
    Active = false;
    Damage = 0.0f;
    Count = 0;
    WeaponId = 0;
    RotationAngle = 0.0f;
    RotationSpeed = BaseRotationSpeeds[0];
    OrbitRadius = OrbitRadii[0];
    HeldVisual.Name = WeaponImages[0];
    HeldVisual.Length = WeaponVisualLength;
    Instances.clear();
    HitRecords.clear();
}

void MeleeWeapon::ApplyStats(float damage, int count, int weaponId, float attackSpeedBonus)
{
    if (damage < 0.0f) damage = 0.0f;
    if (count < 0) count = 0;
    if (weaponId < 0) weaponId = 0;
    if (weaponId >= WeaponTypeCount) weaponId = WeaponTypeCount - 1;
    if (attackSpeedBonus < 0.0f) attackSpeedBonus = 0.0f;

    bool const weaponChanged = WeaponId != weaponId;

    Damage = damage;
    Count = count;
    WeaponId = weaponId;
    RotationSpeed = BaseRotationSpeeds[WeaponId] * (1.0f + attackSpeedBonus);
    OrbitRadius = OrbitRadii[WeaponId];
    Active = Count > 0 && Damage > 0.0f;

    HeldVisual.Name = WeaponImages[WeaponId];
    HeldVisual.Length = WeaponVisualLength;
    ResizeInstances();

    if (weaponChanged == true)
    {
        HitRecords.clear();
    }
}

bool MeleeWeapon::Update(Vector<2> const& ownerLocation, bool ownerFacingLeft, std::vector<Monster*> const& monsters)
{
    if (Active == false) return false;

    float const delta = Engine::Time::Get::Delta();

    RotationAngle += RotationSpeed * delta;
    if (RotationAngle > TwoPi || RotationAngle < -TwoPi)
    {
        RotationAngle = std::fmod(RotationAngle, TwoPi);
    }

    UpdateHitTimers(delta);
    UpdateInstanceLocations(ownerLocation, ownerFacingLeft);
    return TryHitMonsters(ownerLocation, monsters);
}

void MeleeWeapon::Render()
{
    if (Active == false) return;

    for (MeleeInstance& instance : Instances)
    {
        instance.Image.Render();
    }

    HeldVisual.Render();
}

void MeleeWeapon::End()
{
    Active = false;
    Instances.clear();
    HitRecords.clear();
}

void MeleeWeapon::ResizeInstances()
{
    Instances.resize(static_cast<size_t>(Count));

    float const angleStep = Count > 0 ? TwoPi / static_cast<float>(Count) : 0.0f;

    for (int i = 0; i < Count; ++i)
    {
        MeleeInstance& instance = Instances[static_cast<size_t>(i)];

        instance.AngleOffset = angleStep * static_cast<float>(i);
        instance.Image.Name = WeaponImages[WeaponId];
        instance.Image.Length = WeaponVisualLength;
        instance.Body.Radius = WeaponHitRadius;
    }

    for (HitRecord& record : HitRecords)
    {
        record.InstanceTimers.resize(Instances.size(), 0.0f);
    }
}

void MeleeWeapon::UpdateInstanceLocations(Vector<2> const& ownerLocation, bool ownerFacingLeft)
{
    float const heldSide = ownerFacingLeft == true ? 1.0f : -1.0f;
    Vector<2> const heldDirection = NormalizeSafe
    (
        Vector<2>{ heldSide * 0.65f, -0.76f },
        Vector<2>{ heldSide, 0.0f }
    );
    Vector<2> const handLocation = Vector<2>
    {
        ownerLocation[0] + heldSide * HeldHandSideOffset,
        ownerLocation[1] + HeldHandVerticalOffset
    };

    HeldVisual.Location = Vector<2>
    {
        handLocation[0] + heldDirection[0] * HeldWeaponCenterDistance,
        handLocation[1] + heldDirection[1] * HeldWeaponCenterDistance
    };
    HeldVisual.Angle = ToDegree(std::atan2(heldDirection[1], heldDirection[0])) - 90.0f;

    for (MeleeInstance& instance : Instances)
    {
        float const finalAngle = RotationAngle + instance.AngleOffset;

        instance.WorldLocation = Vector<2>
        {
            ownerLocation[0] + std::cos(finalAngle) * OrbitRadius,
            ownerLocation[1] + std::sin(finalAngle) * OrbitRadius
        };

        instance.Body.Center = Point{ instance.WorldLocation[0], instance.WorldLocation[1] };
        instance.Image.Location = instance.WorldLocation;
        instance.Image.Angle = ToDegree(finalAngle) - 90.0f;
    }
}

void MeleeWeapon::UpdateHitTimers(float delta)
{
    for (HitRecord& record : HitRecords)
    {
        if (record.Target == nullptr || record.Target->IsActive() == false)
        {
            for (float& timer : record.InstanceTimers)
            {
                timer = 0.0f;
            }
            continue;
        }

        for (float& timer : record.InstanceTimers)
        {
            if (timer <= 0.0f) continue;

            timer -= delta;
            if (timer < 0.0f) timer = 0.0f;
        }
    }
}

MeleeWeapon::HitRecord& MeleeWeapon::GetHitRecord(Monster* target)
{
    for (HitRecord& record : HitRecords)
    {
        if (record.Target == target) return record;
    }

    HitRecord record;
    record.Target = target;
    record.InstanceTimers.resize(Instances.size(), 0.0f);
    HitRecords.push_back(record);

    return HitRecords.back();
}

bool MeleeWeapon::TryHitMonsters(Vector<2> const& ownerLocation, std::vector<Monster*> const& monsters)
{
    bool hit = false;
    for (Monster* monster : monsters)
    {
        if (monster == nullptr) continue;
        if (monster->CanCollide() == false) continue;

        HitRecord& record = GetHitRecord(monster);
        auto& monsterBody = monster->GetBody();

        for (size_t i = 0; i < Instances.size(); ++i)
        {
            MeleeInstance& instance = Instances[i];

            if (record.InstanceTimers[i] > 0.0f) continue;
            if (instance.Body.Collide(monsterBody) == false) continue;

            Vector<2> const knockbackDirection = NormalizeSafe
            (
                Vector<2>
                {
                    monsterBody.Center.x - ownerLocation[0],
                    monsterBody.Center.y - ownerLocation[1]
                },
                Vector<2>{ 1.0f, 0.0f }
            );

            record.InstanceTimers[i] = HitCooldown;
            float const previousHP = monster->GetHP();
            monster->OnDamage(Damage, knockbackDirection, 0.0f);
            hit = hit || monster->GetHP() < previousHP;

            if (monster->CanCollide() == false) break;
        }
    }
    return hit;
}

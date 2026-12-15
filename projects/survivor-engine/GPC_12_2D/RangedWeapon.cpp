#include <cmath>

#include "Engine/Time.h"
#include "Monster.h"
#include "RangedWeapon.h"

namespace
{
    float const Pi = 3.14159265f;
    int const ProjectilePoolSize = 128;
    float const ScanRange = 3200.0f;
    int const WeaponTypeCount = 3;
    int const WeaponSourceLeft[WeaponTypeCount] = { 19, 0, 38 };
    int const WeaponSourceTop = 10;
    int const WeaponSourceWidth = 18;
    int const WeaponSourceHeight = 9;
    float const EquippedVisualSideOffset = 120.0f;
    float const EquippedVisualForwardOffset = 70.0f;
    float const EquippedVisualBodyOffsetY = -75.0f;
    Vector<2> const EquippedVisualLength = Vector<2>{ 220.0f, 110.0f };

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

    float ToDegree(Vector<2> const& direction)
    {
        return std::atan2(direction[1], direction[0]) * 180.0f / Pi;
    }

    Vector<2> RotateDirection(Vector<2> const& direction, float degree)
    {
        float const radian = degree * Pi / 180.0f;
        float const cosine = std::cos(radian);
        float const sine = std::sin(radian);

        return Vector<2>
        {
            direction[0] * cosine - direction[1] * sine,
            direction[0] * sine + direction[1] * cosine
        };
    }
}

void RangedWeapon::Start()
{
    WeaponId = 0;
    ProjectileCount = 1;
    UpdateWeaponVisual();

    Scanner.Start(ScanRange);

    Projectiles.resize(ProjectilePoolSize);

    for (Projectile& projectile : Projectiles)
    {
        projectile.Start("Image/Bullet", Vector<2>{ 80.0f, 80.0f }, Point{ 70.0f, 70.0f });
    }

    AimDirection = Vector<2>{ 1.0f, 0.0f };
    FireTimer = 0.0f;
}

void RangedWeapon::ApplyStats(float damage, float fireInterval, int penetration, int weaponId, int projectileCount)
{
    if (fireInterval < 0.08f)
    {
        fireInterval = 0.08f;
    }

    if (penetration < 1)
    {
        penetration = 1;
    }

    if (weaponId < 0) weaponId = 0;
    if (weaponId >= WeaponTypeCount) weaponId = WeaponTypeCount - 1;
    if (projectileCount < 1) projectileCount = 1;

    Damage = damage;
    FireInterval = fireInterval;
    ProjectilePenetration = penetration;
    WeaponId = weaponId;
    ProjectileCount = projectileCount;
    UpdateWeaponVisual();
}

bool RangedWeapon::Update(Vector<2> const& ownerLocation, bool ownerFacingLeft, std::vector<Monster*> const& monsters)
{
    Scanner.Update(ownerLocation, monsters);
    UpdateAim(ownerLocation, ownerFacingLeft);
    bool const fired = TryFire(ownerLocation);

    for (Projectile& projectile : Projectiles)
    {
        projectile.Update();

        if (projectile.IsActive() == false) continue;

        for (Monster* monster : monsters)
        {
            if (monster == nullptr) continue;
            if (monster->CanCollide() == false) continue;
            if (projectile.GetBody().Collide(monster->GetBody()) == false) continue;

            monster->OnDamage(projectile.GetDamage(), projectile.GetDirection(), 0.0f);
            projectile.Hit();

            if (projectile.IsActive() == false) break;
        }
    }
    return fired;
}

void RangedWeapon::Render()
{
    for (Projectile& projectile : Projectiles)
    {
        projectile.Render();
    }

    EquippedVisual.Render();
}

void RangedWeapon::End()
{
    Projectiles.clear();
}

void RangedWeapon::UpdateWeaponVisual()
{
    int const sourceLeft = WeaponSourceLeft[WeaponId];

    EquippedVisual.Name = "Image/Props";
    EquippedVisual.Source.Enabled = true;
    EquippedVisual.Source.Left = sourceLeft;
    EquippedVisual.Source.Top = WeaponSourceTop;
    EquippedVisual.Source.Right = sourceLeft + WeaponSourceWidth;
    EquippedVisual.Source.Bottom = WeaponSourceTop + WeaponSourceHeight;
    EquippedVisual.Length = EquippedVisualLength;
    EquippedVisual.FlippedX = false;
    EquippedVisual.FlippedY = false;
}

void RangedWeapon::UpdateAim(Vector<2> const& ownerLocation, bool ownerFacingLeft)
{
    Monster* target = Scanner.GetNearestTarget();

    if (target != nullptr)
    {
        auto& targetBody = target->GetBody();
        Vector<2> const aim = Vector<2>{ targetBody.Center.x - ownerLocation[0], targetBody.Center.y - ownerLocation[1] };

        AimDirection = NormalizeSafe(aim, AimDirection);
    }
    else
    {
        AimDirection = Vector<2>{ ownerFacingLeft == true ? -1.0f : 1.0f, 0.0f };
    }

    float const sideDirection = AimDirection[0] < 0.0f ? -1.0f : 1.0f;

    EquippedVisual.Location[0] = ownerLocation[0] + sideDirection * EquippedVisualSideOffset +
        AimDirection[0] * EquippedVisualForwardOffset;
    EquippedVisual.Location[1] = ownerLocation[1] + EquippedVisualBodyOffsetY +
        AimDirection[1] * EquippedVisualForwardOffset;
    EquippedVisual.Angle = ToDegree(AimDirection);
    EquippedVisual.Length = EquippedVisualLength;
    EquippedVisual.FlippedY = AimDirection[0] < 0.0f;
}

bool RangedWeapon::TryFire(Vector<2> const& ownerLocation)
{
    FireTimer -= Engine::Time::Get::Delta();

    if (FireTimer > 0.0f) return false;
    if (Scanner.GetNearestTarget() == nullptr) return false;

    float const sideDirection = AimDirection[0] < 0.0f ? -1.0f : 1.0f;
    Vector<2> const muzzleLocation = Vector<2>
    {
        ownerLocation[0] + sideDirection * EquippedVisualSideOffset + AimDirection[0] * MuzzleDistance,
        ownerLocation[1] + EquippedVisualBodyOffsetY + AimDirection[1] * MuzzleDistance
    };

    float const spreadStep = 10.0f;
    float const firstAngle = -spreadStep * static_cast<float>(ProjectileCount - 1) * 0.5f;
    bool fired = false;

    for (int shot = 0; shot < ProjectileCount; ++shot)
    {
        Vector<2> const direction = RotateDirection
        (
            AimDirection,
            firstAngle + spreadStep * static_cast<float>(shot)
        );

        for (Projectile& projectile : Projectiles)
        {
            if (projectile.IsActive() == true) continue;

            projectile.Fire
            (
                muzzleLocation,
                direction,
                ProjectileSpeed,
                ProjectileMaxDistance,
                ProjectileLifeTime,
                Damage,
                ProjectilePenetration
            );
            fired = true;
            break;
        }
    }

    if (fired == true)
    {
        FireTimer = FireInterval;
    }
    return fired;
}

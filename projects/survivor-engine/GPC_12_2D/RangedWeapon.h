#pragma once

#include <vector>

#include "Engine/Rendering.h"
#include "Projectile.h"
#include "TargetScanner.h"

class Monster;

class RangedWeapon final
{
public:
    void Start();
    void ApplyStats(float damage, float fireInterval, int penetration, int weaponId, int projectileCount);
    // Reports an actual volley, not a timer tick or an empty target scan.
    bool Update(Vector<2> const& ownerLocation, bool ownerFacingLeft, std::vector<Monster*> const& monsters);
    void Render();
    void End();

    inline std::vector<Projectile>& GetProjectiles() { return Projectiles; }
    inline float GetDamage() const { return Damage; }
    inline bool HasTarget() const { return Scanner.GetNearestTarget() != nullptr; }
    inline bool IsFacingLeft() const { return AimDirection[0] < 0.0f; }

private:
    Engine::Rendering::Image::Component EquippedVisual;
    TargetScanner Scanner;
    std::vector<Projectile> Projectiles;

    Vector<2> AimDirection = Vector<2>{ 1.0f, 0.0f };

    float FireTimer = 0.0f;
    float FireInterval = 0.3f;
    float Damage = 18.0f;
    float ProjectileSpeed = 2600.0f;
    float ProjectileMaxDistance = 3000.0f;
    float ProjectileLifeTime = 1.4f;
    float MuzzleDistance = 170.0f;
    int ProjectilePenetration = 1;
    int WeaponId = 0;
    int ProjectileCount = 1;

private:
    void UpdateWeaponVisual();
    void UpdateAim(Vector<2> const& ownerLocation, bool ownerFacingLeft);
    bool TryFire(Vector<2> const& ownerLocation);
};

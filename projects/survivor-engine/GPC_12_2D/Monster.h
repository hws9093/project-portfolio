#pragma once

#include "Engine/Quadrangle.h"
#include "Engine/Physics.h"
#include "Engine/Rendering.h"
#include "Actor.h"

class Monster final : public Actor
{
public:
    enum class State
    {
        Inactive,
        Alive,
        Knockback,
        Dying
    };

    void Start() final override;
    void Update() final override;
    void Render();
    void End() final override;

    inline bool IsActive() const { return Active; }
    inline bool CanCollide() const { return Active == true && (CurrentState == State::Alive || CurrentState == State::Knockback) && HP > 0.0f; }
    inline void Despawn() { Active = false; CurrentState = State::Inactive; }

    void Spawn(Vector<2> const& spawnPosition, int level, int type);
    void OnDamage(float damage);
    void OnDamage(float damage, Vector<2> const& knockbackDirection, float knockbackPower);
    bool ConsumeReward();

    inline void SetTarget(Point const& target) { TargetLocation = target; }

    inline Engine::Rendering::Animation::Component const& GetSkin() const { return Skin; }
    inline Engine::Physics::Component<Quadrangle>& GetBody() { return Body; }

    inline float GetDamage() const { return Damage; }
    inline float GetHP() const { return HP; }
    inline int GetExperienceReward() const { return ExperienceReward; }
private:
    void UpdateAlive(float delta);
    void UpdateKnockback(float delta);
    void UpdateDying(float delta);
    void UpdateHitEffect(float delta);
    void StartDeath();
    void SetWalkAnimation();
    void SetHitAnimation();
    void SetDeathAnimation();

    Engine::Rendering::Animation::Component Skin;
    Engine::Physics::Component<Quadrangle> Body;

    State CurrentState = State::Inactive;

    float HP;
    float MaxHP;
    float Speed;
    float Damage;
    bool Active;

    int MonsterType;
    float DeathTimer;
    bool RewardReady = false;

    Vector<2> BaseSkinLength = Vector<2>{ 0.0f, 0.0f };
    Vector<2> KnockbackVelocity = Vector<2>{ 0.0f, 0.0f };
    float KnockbackTimer = 0.0f;
    float HitTimer = 0.0f;
    float HitScale = 1.0f;
    float HitFlashTimer = 0.0f;
    Vector<2> HitJoltDirection = Vector<2>{ 0.0f, 0.0f };
    float DamageInvincibleTimer = 0.0f;
    int ExperienceReward = 1;

    Point TargetLocation;
};

#include <cmath>

#include "Engine/Time.h"
#include "Monster.h"

namespace
{
    float const DeathDuration = 0.5f;
    float const HitEffectDuration = 0.12f;
    float const HitFlashDuration = 0.07f;
    float const DamageInvincibleDuration = 0.5f;
    float const InvincibleBlockEffectDuration = 0.18f;
    float const NormalHitScale = 1.03f;
    float const InvincibleBlockHitScale = 1.05f;
    float const HitJoltDistance = 18.0f;
    float const HitStunDuration = 0.10f;
    int const MonsterTypeCount = 4;
    int const BaseExperienceRewards[MonsterTypeCount] = { 1, 2, 4, 7 };

    int CalculateExperienceReward(int monsterType, int stage)
    {
        if (monsterType < 0 || monsterType >= MonsterTypeCount)
        {
            monsterType = 0;
        }

        int const stageBonus = stage > 0 ? (stage - 1) / 5 : 0;

        return BaseExperienceRewards[monsterType] + stageBonus;
    }

    float LengthSquare(Vector<2> const& vector)
    {
        return vector[0] * vector[0] + vector[1] * vector[1];
    }

    Vector<2> NormalizeSafe(Vector<2> const& vector)
    {
        float const lengthSquare = LengthSquare(vector);

        if (lengthSquare <= 0.0001f) return Vector<2>{ 0.0f, 0.0f };

        float const length = std::sqrt(lengthSquare);

        return Vector<2>{ vector[0] / length, vector[1] / length };
    }
}

void Monster::Start()
{
    {
        Skin.Duration = 0.75f;
        Skin.Repeatable = true;
        BaseSkinLength = Vector<2>{ 156.0f, 160.0f } * 3.0f;
        Skin.Length = BaseSkinLength;
    }
    {
        Body.Length = Point{ 250.0f, 400.0f };
    }
    {
        Active = false;
        CurrentState = State::Inactive;
        MonsterType = 0;
        DeathTimer = 0.0f;
        RewardReady = false;
        KnockbackVelocity = Vector<2>{ 0.0f, 0.0f };
        KnockbackTimer = 0.0f;
        HitTimer = 0.0f;
        HitScale = 1.0f;
        HitFlashTimer = 0.0f;
        HitJoltDirection = Vector<2>{ 0.0f, 0.0f };
        DamageInvincibleTimer = 0.0f;
        Speed = 0.0f;
        HP = 0.0f;
        MaxHP = 0.0f;
        Damage = 0.0f;
        ExperienceReward = 1;
        TargetLocation = Point{ 0.0f, 0.0f };
    }
}

void Monster::Update()
{
    if (Active == false) return;

    float const delta = Engine::Time::Get::Delta();

    if (DamageInvincibleTimer > 0.0f)
    {
        DamageInvincibleTimer -= delta;
        if (DamageInvincibleTimer < 0.0f)
        {
            DamageInvincibleTimer = 0.0f;
        }
    }

    switch (CurrentState)
    {
    case State::Alive:
        UpdateAlive(delta);
        break;
    case State::Knockback:
        UpdateKnockback(delta);
        break;
    case State::Dying:
        UpdateDying(delta);
        return;
    case State::Inactive:
    default:
        return;
    }

    UpdateHitEffect(delta);
    Skin.Render();
}

void Monster::End()
{
}

void Monster::Render()
{
    if (Active == false) return;

    Skin.Render();
}

void Monster::Spawn(Vector<2> const& spawnPosition, int level, int type)
{
    Active = true;
    CurrentState = State::Alive;
    DeathTimer = 0.0f;
    RewardReady = false;
    MonsterType = type;
    KnockbackVelocity = Vector<2>{ 0.0f, 0.0f };
    KnockbackTimer = 0.0f;
    HitTimer = 0.0f;
    HitScale = 1.0f;
    HitFlashTimer = 0.0f;
    HitJoltDirection = Vector<2>{ 0.0f, 0.0f };
    DamageInvincibleTimer = 0.0f;

    Skin.Duration = 0.75f;
    Skin.Playback = 0.0f;
    Skin.Repeatable = true;
    Skin.Length = BaseSkinLength;

    Body.Center.x = spawnPosition[0];
    Body.Center.y = spawnPosition[1];
    Skin.Location[0] = Body.Center.x;
    Skin.Location[1] = Body.Center.y;

    switch (MonsterType)
    {
    case 0:
        MaxHP = 55.0f + (level * 7.0f);
        HP = MaxHP;
        Speed = 600.0f + (level * 5.0f);
        Damage = 6.0f + (level * 0.1f);
        break;
    case 1:
        MaxHP = 65.0f + (level * 8.0f);
        HP = MaxHP;
        Speed = 650.0f + (level * 5.0f);
        Damage = 8.0f + (level * 0.1f);
        break;
    case 2:
        MaxHP = 150.0f + (level * 10.0f);
        HP = MaxHP;
        Speed = 700.0f + (level * 5.0f);
        Damage = 20.0f + (level * 0.1f);
        break;
    case 3:
        MaxHP = 110.0f + (level * 12.0f);
        HP = MaxHP;
        Speed = 800.0f + (level * 5.0f);
        Damage = 12.0f + (level * 0.1f);
        break;
    default:
        MonsterType = 0;
        MaxHP = 55.0f;
        HP = MaxHP;
        Speed = 600.0f;
        Damage = 6.0f;
        break;
    }

    ExperienceReward = CalculateExperienceReward(MonsterType, level);

    SetWalkAnimation();
}

void Monster::OnDamage(float damage)
{
    OnDamage(damage, Vector<2>{ 0.0f, 0.0f }, 0.0f);
}

void Monster::OnDamage(float damage, Vector<2> const& knockbackDirection, float knockbackPower)
{
    if (CanCollide() == false) return;

    Vector<2> direction = NormalizeSafe(knockbackDirection);
    if (LengthSquare(direction) <= 0.0001f)
    {
        direction = Vector<2>{ 0.0f, 1.0f };
    }

    if (MonsterType == 2 && DamageInvincibleTimer > 0.0f)
    {
        HitTimer = InvincibleBlockEffectDuration;
        HitScale = InvincibleBlockHitScale;
        HitJoltDirection = direction;
        return;
    }

    HP -= damage;

    if (HP <= 0.0f)
    {
        StartDeath();
        return;
    }

    HitTimer = HitEffectDuration;
    HitScale = NormalHitScale;
    HitFlashTimer = HitFlashDuration;
    HitJoltDirection = direction;

    if (MonsterType == 2)
    {
        DamageInvincibleTimer = DamageInvincibleDuration;
    }

    if (MonsterType == 3)
    {
        return;
    }

    (void)knockbackPower;
    KnockbackVelocity = Vector<2>{ 0.0f, 0.0f };
    KnockbackTimer = HitStunDuration;
    CurrentState = State::Knockback;
}

bool Monster::ConsumeReward()
{
    if (RewardReady == false) return false;

    RewardReady = false;
    return true;
}

void Monster::UpdateAlive(float delta)
{
    Vector<2> direction = Vector<2>{ TargetLocation.x - Body.Center.x, TargetLocation.y - Body.Center.y };

    if (LengthSquare(direction) > 0.0001f)
    {
        direction = NormalizeSafe(direction);

        if (direction[0] < 0.0f) Skin.Flipped = true;
        else Skin.Flipped = false;

        Body.Center.x += direction[0] * Speed * delta;
        Body.Center.y += direction[1] * Speed * delta;
    }

    Skin.Location[0] = Body.Center.x;
    Skin.Location[1] = Body.Center.y;
}

void Monster::UpdateKnockback(float delta)
{
    KnockbackTimer -= delta;

    Skin.Location[0] = Body.Center.x;
    Skin.Location[1] = Body.Center.y;

    if (KnockbackTimer <= 0.0f)
    {
        KnockbackVelocity = Vector<2>{ 0.0f, 0.0f };
        KnockbackTimer = 0.0f;
        CurrentState = State::Alive;
    }
}

void Monster::UpdateDying(float delta)
{
    DeathTimer -= delta;

    if (DeathTimer <= 0.0f)
    {
        Despawn();
        return;
    }

    Skin.Length = BaseSkinLength;
    Skin.Render();
}

void Monster::UpdateHitEffect(float delta)
{
    Skin.Location[0] = Body.Center.x;
    Skin.Location[1] = Body.Center.y;

    if (HitFlashTimer > 0.0f)
    {
        HitFlashTimer -= delta;
        if (HitFlashTimer < 0.0f)
        {
            HitFlashTimer = 0.0f;
        }
    }

    if (HitTimer > 0.0f)
    {
        HitTimer -= delta;
        Skin.Length = BaseSkinLength * HitScale;

        float effectRatio = HitTimer / HitEffectDuration;
        if (effectRatio < 0.0f) effectRatio = 0.0f;
        if (effectRatio > 1.0f) effectRatio = 1.0f;

        float const jolt = std::sin(effectRatio * 3.14159265f) * HitJoltDistance;

        Skin.Location[0] += HitJoltDirection[0] * jolt;
        Skin.Location[1] += HitJoltDirection[1] * jolt;
    }
    else
    {
        HitTimer = 0.0f;
        HitScale = 1.0f;
        Skin.Length = BaseSkinLength;
    }

    if (HitFlashTimer > 0.0f)
    {
        SetHitAnimation();
    }
    else
    {
        SetWalkAnimation();
    }
}

void Monster::StartDeath()
{
    HP = 0.0f;
    CurrentState = State::Dying;
    DeathTimer = DeathDuration;
    RewardReady = true;
    KnockbackVelocity = Vector<2>{ 0.0f, 0.0f };
    KnockbackTimer = 0.0f;
    HitTimer = 0.0f;
    HitScale = 1.0f;
    DamageInvincibleTimer = 0.0f;

    Skin.Length = BaseSkinLength;
    Skin.Duration = DeathDuration;
    Skin.Playback = 0.0f;
    Skin.Repeatable = false;

    SetDeathAnimation();
}

void Monster::SetWalkAnimation()
{
    switch (MonsterType)
    {
    case 0: Skin.Name = "Animation/Enemy/Enemy0_Walk"; break;
    case 1: Skin.Name = "Animation/Enemy/Enemy1_Walk"; break;
    case 2: Skin.Name = "Animation/Enemy/Enemy2_Walk"; break;
    case 3: Skin.Name = "Animation/Enemy/Enemy3_Walk"; break;
    default: Skin.Name = "Animation/Enemy/Enemy0_Walk"; break;
    }
}

void Monster::SetHitAnimation()
{
    switch (MonsterType)
    {
    case 0: Skin.Name = "Animation/Enemy/Enemy0_Walk_Hit"; break;
    case 1: Skin.Name = "Animation/Enemy/Enemy1_Walk_Hit"; break;
    case 2: Skin.Name = "Animation/Enemy/Enemy2_Walk_Hit"; break;
    case 3: Skin.Name = "Animation/Enemy/Enemy3_Walk_Hit"; break;
    default: Skin.Name = "Animation/Enemy/Enemy0_Walk_Hit"; break;
    }
}

void Monster::SetDeathAnimation()
{
    switch (MonsterType)
    {
    case 0: Skin.Name = "Animation/Enemy/Enemy0_Die"; break;
    case 1: Skin.Name = "Animation/Enemy/Enemy1_Die"; break;
    case 2: Skin.Name = "Animation/Enemy/Enemy2_Die"; break;
    case 3: Skin.Name = "Animation/Enemy/Enemy3_Die"; break;
    default: Skin.Name = "Animation/Enemy/Enemy0_Die"; break;
    }
}

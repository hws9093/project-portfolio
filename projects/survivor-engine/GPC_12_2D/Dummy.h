#pragma once

#include <string>

#include "Engine/Quadrangle.h"
#include "Engine/Physics.h"
#include "Engine/Rendering.h"

#include "Actor.h"
#include "CharacterData.h"

class Dummy final : public Actor
{
public:
    void  Start() final override;
    void Update() final override;
    void    End() final override;

public:
    void OnDamage(float damage);

    void HealFull();

    void ResetForGameStart();

    void ApplyCharacter(CharacterData const& character);

    void SetMoveSpeedBonus(float bonus);

    void SetFacingLeft(bool facingLeft);

    void ApplyCamera() const;

    void Render();

public:
    inline Engine::Rendering::Animation::Component const&
        GetSkin() const
    {
        return Skin;
    }

    inline Engine::Physics::Component<Quadrangle>&
        GetBody()
    {
        return Body;
    }

    inline bool IsDead() const
    {
        return IsDeadStatus;
    }

    inline bool IsFacingLeft() const
    {
        return Skin.Flipped;
    }

    inline float GetHP() const
    {
        return HP;
    }

    inline float GetMaxHP() const
    {
        return MaxHP;
    }

private:
    Engine::Rendering::Camera Camera;

    Engine::Rendering::Animation::Component Skin;

    Engine::Rendering::Image::Component Box;

    Engine::Physics::Component<Quadrangle> Body;

private:
    float HP = 0.0f;

    float MaxHP = 0.0f;

    float Speed = 0.0f;

    float BaseSpeed = 0.0f;

    float MoveSpeedBonus = 0.0f;

    float CharacterMoveSpeedMultiplier = 1.0f;

    std::string IdleAnimationName;

    std::string RunAnimationName;

    std::string DieAnimationName;

private:
    bool IsDeadStatus = false;

private:
    bool IsInvincible = false;

    float InvincibleTimer = 0.0f;

    float InvincibleDuration = 0.0f;
};

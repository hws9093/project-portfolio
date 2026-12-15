#include "Dummy.h"

#include "Engine/Input.h"
#include "Engine/Time.h"

void Dummy::Start()
{
    ApplyCharacter(CharacterDatabase::Get(0));

    // --------------------------------------------------------
    // Camera
    // --------------------------------------------------------

    Camera.Sight =
        Vector<2>
    {
        1280.0f,
        720.0f
    }
        *
        4.5f;

    // --------------------------------------------------------
    // Skin
    // --------------------------------------------------------

    Skin.Name =
        IdleAnimationName.c_str();

    Skin.Playback =
        0.0f;

    Skin.Duration =
        0.75f;

    Skin.Repeatable =
        true;

    Skin.Length =
        Vector<2>
    {
        156.0f,
        160.0f
    }
        *
        2.5f;

    // --------------------------------------------------------
    // Physics
    // --------------------------------------------------------

    Body.Length =
        Point
    {
        210.0f,
        330.0f
    };

    Body.Center =
        Point
    {
        0.0f,
        0.0f
    };

    // --------------------------------------------------------
    // Debug Box
    // --------------------------------------------------------

    Box.Name =
        "Image/GBB";

    Box.Length =
        Vector<2>
    {
        100.0f,
        150.0f
    }
        *
        2.5f;

    // --------------------------------------------------------
    // Stats
    // --------------------------------------------------------

    MaxHP =
        100.0f;

    HP =
        MaxHP;

    BaseSpeed =
        1200.0f;

    MoveSpeedBonus =
        0.0f;

    Speed =
        BaseSpeed
        *
        CharacterMoveSpeedMultiplier;

    IsDeadStatus =
        false;

    // --------------------------------------------------------
    // Invincible
    // --------------------------------------------------------

    IsInvincible =
        false;

    InvincibleTimer =
        0.0f;

    InvincibleDuration =
        1.0f;

    // --------------------------------------------------------
    // Transform
    // --------------------------------------------------------

    Skin.Location[0] =
        Body.Center.x;

    Skin.Location[1] =
        Body.Center.y;

    Box.Location =
        Skin.Location;

    Camera.Location =
        Skin.Location;
}

void Dummy::Update()
{
    // ========================================================
    // 무적 시간
    // ========================================================

    if
        (
            IsInvincible
            ==
            true
            )
    {
        InvincibleTimer -=
            Engine::Time::Get::Delta();

        if
            (
                InvincibleTimer
                <=
                0.0f
                )
        {
            IsInvincible =
                false;

            InvincibleTimer =
                0.0f;
        }
    }

    // ========================================================
    // 사망 상태에서는 이동 금지
    // ========================================================

    if
        (
            IsDeadStatus
            ==
            true
            )
    {
        return;
    }

    // ========================================================
    // Movement
    // ========================================================

    using namespace Engine;

    Vector<2> direction =
        Vector<2>();

    bool const isMoving =
        Input::Get::Key::Press('A')
        ||
        Input::Get::Key::Press('D')
        ||
        Input::Get::Key::Press('W')
        ||
        Input::Get::Key::Press('S');

    if
        (
            isMoving
            ==
            true
            )
    {
        Skin.Name =
            RunAnimationName.c_str();

        if
            (
                Input::Get::Key::Press('E')
                ==
                true
                )
        {
            Skin.Duration =
                0.25f;

            Speed =
                BaseSpeed
                *
                CharacterMoveSpeedMultiplier
                *
                (1.0f + MoveSpeedBonus)
                *
                2.0f;
        }
        else
        {
            Skin.Duration =
                1.0f;

            Speed =
                BaseSpeed
                *
                CharacterMoveSpeedMultiplier
                *
                (1.0f + MoveSpeedBonus);
        }
    }
    else
    {
        Skin.Name =
            IdleAnimationName.c_str();

        Skin.Duration =
            0.75f;

        Speed =
            BaseSpeed
            *
            CharacterMoveSpeedMultiplier
            *
            (1.0f + MoveSpeedBonus);
    }

    // --------------------------------------------------------
    // Direction
    // --------------------------------------------------------

    if
        (
            Input::Get::Key::Press('A')
            )
    {
        direction +=
        {
            -1.0f,
                0.0f
        };

        Skin.Flipped =
            true;
    }

    if
        (
            Input::Get::Key::Press('D')
            )
    {
        direction +=
        {
            +1.0f,
                0.0f
        };

        Skin.Flipped =
            false;
    }

    if
        (
            Input::Get::Key::Press('W')
            )
    {
        direction +=
        {
            0.0f,
                +1.0f
        };
    }

    if
        (
            Input::Get::Key::Press('S')
            )
    {
        direction +=
        {
            0.0f,
                -1.0f
        };
    }

    // --------------------------------------------------------
    // Move
    // --------------------------------------------------------

    if
        (
            direction[0] != 0.0f
            ||
            direction[1] != 0.0f
            )
    {
        Vector<2> const velocity =
            Normalize(direction)
            *
            Speed
            *
            Time::Get::Delta();

        Body.Center.x +=
            velocity[0];

        Body.Center.y +=
            velocity[1];
    }

    // ========================================================
    // Transform Sync
    // ========================================================

    Skin.Location[0] =
        Body.Center.x;

    Skin.Location[1] =
        Body.Center.y;

    Box.Location =
        Skin.Location;

    Camera.Location =
        Skin.Location;
}

void Dummy::Render()
{
    Camera.Set();

    Skin.Render();
}

void Dummy::ApplyCamera() const
{
    Camera.Set();
}

// ============================================================
// Damage
// ============================================================

void Dummy::OnDamage(float damage)
{
    if
        (
            damage
            <=
            0.0f
            )
    {
        return;
    }

    if
        (
            IsDeadStatus
            ==
            true
            )
    {
        return;
    }

    if
        (
            IsInvincible
            ==
            true
            )
    {
        return;
    }

    HP -=
        damage;

    if
        (
            HP
            <=
            0.0f
            )
    {
        HP =
            0.0f;

        IsDeadStatus =
            true;

        IsInvincible =
            false;

        InvincibleTimer =
            0.0f;

        // 사망 애니메이션
        Skin.Name =
            DieAnimationName.c_str();

        Skin.Playback =
            0.0f;

        Skin.Duration =
            1.0f;

        Skin.Repeatable =
            false;

        return;
    }

    // --------------------------------------------------------
    // 피격 후 잠시 무적
    // --------------------------------------------------------

    IsInvincible =
        true;

    InvincibleTimer =
        InvincibleDuration;
}

// ============================================================
// Heal
// ============================================================

void Dummy::HealFull()
{
    if
        (
            IsDeadStatus
            ==
            true
            )
    {
        return;
    }

    HP =
        MaxHP;
}

// ============================================================
// Game Start Reset
// ============================================================

void Dummy::ResetForGameStart()
{
    HP =
        MaxHP;

    IsDeadStatus =
        false;

    IsInvincible =
        false;

    InvincibleTimer =
        0.0f;

    Speed =
        BaseSpeed
        *
        CharacterMoveSpeedMultiplier
        *
        (1.0f + MoveSpeedBonus);

    Body.Center =
        Point
    {
        0.0f,
        0.0f
    };

    Skin.Name =
        IdleAnimationName.c_str();

    Skin.Playback =
        0.0f;

    Skin.Duration =
        0.75f;

    Skin.Repeatable =
        true;

    Skin.Flipped =
        false;

    Skin.Location[0] =
        Body.Center.x;

    Skin.Location[1] =
        Body.Center.y;

    Box.Location =
        Skin.Location;

    Camera.Location =
        Skin.Location;
}

// ============================================================
// Character
// ============================================================

void Dummy::ApplyCharacter(CharacterData const& character)
{
    IdleAnimationName = character.IdleAnimation;
    RunAnimationName = character.RunAnimation;
    DieAnimationName = character.DieAnimation;
    CharacterMoveSpeedMultiplier = character.MoveSpeedMultiplier;

    Skin.Name = IdleAnimationName.c_str();
    Skin.Playback = 0.0f;
    Skin.Duration = 0.75f;
    Skin.Repeatable = true;

    Speed =
        BaseSpeed
        *
        CharacterMoveSpeedMultiplier
        *
        (1.0f + MoveSpeedBonus);
}

// ============================================================
// Upgrade
// ============================================================

void Dummy::SetMoveSpeedBonus(float bonus)
{
    if
        (
            bonus
            <
            0.0f
            )
    {
        bonus =
            0.0f;
    }

    MoveSpeedBonus =
        bonus;

    Speed =
        BaseSpeed
        *
        CharacterMoveSpeedMultiplier
        *
        (1.0f + MoveSpeedBonus);
}

// ============================================================
// Facing
// ============================================================

void Dummy::SetFacingLeft(bool facingLeft)
{
    Skin.Flipped =
        facingLeft;
}

// ============================================================
// End
// ============================================================

void Dummy::End()
{
}

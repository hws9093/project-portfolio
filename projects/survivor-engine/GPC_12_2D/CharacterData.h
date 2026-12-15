#pragma once

#include <string>

enum class CharacterStartingWeapon
{
    Melee,
    Range
};

struct CharacterData
{
    int Id = 0;
    std::string Name;
    std::string Advantage;
    std::string StartingWeaponText;
    std::string IdleAnimation;
    std::string RunAnimation;
    std::string DieAnimation;
    float MoveSpeedMultiplier = 1.0f;
    float AttackSpeedMultiplier = 1.0f;
    float DamageMultiplier = 1.0f;
    int AdditionalWeaponCount = 0;
    int AdditionalPenetration = 0;
    CharacterStartingWeapon StartingWeapon = CharacterStartingWeapon::Melee;
};

class CharacterDatabase final
{
public:
    static int GetCount();
    static CharacterData const& Get(int characterId);
};

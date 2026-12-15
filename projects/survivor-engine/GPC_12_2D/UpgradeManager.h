#pragma once

#include <array>
#include <string>
#include <vector>

#include "Engine/Rendering.h"
#include "CharacterData.h"

enum class UpgradeItemType
{
    Melee,
    Range,
    AttackSpeed,
    MoveSpeed,
    Heal
};

struct UpgradeSelectionResult
{
    bool Selected = false;
    bool HealSelected = false;
};

class UpgradeManager final
{
public:
    void Start(CharacterStartingWeapon startingWeapon);
    void AddPendingUpgrade();
    UpgradeSelectionResult UpdateSelection();
    void RenderSelection();

    bool IsSelecting() const { return PendingUpgradeCount > 0; }

    bool IsRangeWeaponActive() const { return RangeWeaponActive; }
    float GetMeleeDamage() const { return MeleeDamage; }
    int GetMeleeCount() const { return MeleeCount; }
    int GetMeleeWeaponId() const { return MeleeWeaponId; }
    float GetRangeDamage() const { return RangeDamage; }
    float GetRangeFireInterval() const { return RangeFireInterval; }
    int GetRangePenetration() const { return RangePenetration; }
    int GetRangeWeaponId() const { return RangeWeaponId; }
    int GetRangeProjectileCount() const { return RangeProjectileCount; }
    float GetAttackSpeedBonus() const { return AttackSpeedBonus; }
    float GetMoveSpeedBonus() const { return MoveSpeedBonus; }

private:
    static int const ItemCount = 5;
    static int const OptionCount = 3;

    struct ItemData
    {
        int Id = 0;
        UpgradeItemType Type = UpgradeItemType::Melee;
        std::string Name;
        std::string IconName;
        float BaseDamage = 0.0f;
        float BaseFireInterval = 0.0f;
        std::vector<float> Rates;
        std::vector<int> CountValues;
    };

    struct ItemState
    {
        int Level = 0;
        bool Acquired = false;
    };

    void BuildItemData();
    void BuildSelectionOptions();
    unsigned int NextRandom();
    void SetupSelectionUI();
    void UpdateOptionIcon(int optionIndex, int itemId);
    void RecalculateStats();
    bool IsMaxLevel(int itemId) const;
    int GetMaxLevel(int itemId) const;
    int GetNextLevel(int itemId) const;
    int GetWeaponIndexForLevel(int level) const;
    int GetWeaponLocalLevel(int level) const;
    int GetMeleeCountForLevel(int level) const;
    int GetRangePenetrationForLevel(int level) const;
    int GetRangeProjectileCountForLevel(int level) const;
    float GetRate(int itemId, int level) const;
    int GetCountValue(int itemId, int level) const;
    UpgradeSelectionResult ApplyItem(int itemId);
    std::string BuildLevelText(int itemId) const;
    std::string BuildDescription(int itemId) const;
    bool IsCursorInsideOption(int optionIndex) const;
    float GetOptionCenterY(int optionIndex) const;

    std::array<ItemData, ItemCount> Items;
    std::array<ItemState, ItemCount> States;

    std::array<Engine::Rendering::Image::Test, OptionCount> OptionIcons;
    std::array<Engine::Rendering::Text::Component, OptionCount> NameTexts;
    std::array<Engine::Rendering::Text::Component, OptionCount> LevelTexts;
    std::array<Engine::Rendering::Text::Component, OptionCount> DescriptionTexts;

    Engine::Rendering::Text::Component TitleText;

    std::array<std::string, OptionCount> NameBuffers;
    std::array<std::string, OptionCount> LevelBuffers;
    std::array<std::string, OptionCount> DescriptionBuffers;
    std::string TitleBuffer;

    std::array<int, OptionCount> OptionItemIds = { -1, -1, -1 };
    int ActiveOptionCount = 0;
    unsigned int RandomState = 0xA341316Cu;

    int PendingUpgradeCount = 0;

    float MeleeDamage = 15.0f;
    int MeleeCount = 2;
    int MeleeWeaponId = 0;
    bool RangeWeaponActive = false;
    float RangeDamage = 18.0f;
    float RangeFireInterval = 0.3f;
    int RangePenetration = 1;
    int RangeWeaponId = 0;
    int RangeProjectileCount = 1;
    float AttackSpeedBonus = 0.0f;
    float MoveSpeedBonus = 0.0f;
};

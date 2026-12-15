#include <Windows.h>

#include <algorithm>
#include <cstdio>

#include "Engine/Input.h"
#include "UpgradeManager.h"

namespace
{
    int const MeleeItemId = 0;
    int const RangeItemId = 1;
    int const AttackSpeedItemId = 2;
    int const MoveSpeedItemId = 3;
    int const HealItemId = 4;

    long const PanelLeft = 345;
    long const PanelTop = 65;
    long const PanelRight = 935;
    long const PanelBottom = 655;
    long const OptionLeft = 380;
    long const OptionRight = 900;
    float const OptionStartY = 245.0f;
    float const OptionGap = 140.0f;
    float const OptionWidth = 520.0f;
    float const OptionHeight = 124.0f;
    float const IconCenterX = 450.0f;
    float const TextCenterX = 715.0f;
    float const TextAreaWidth = 340.0f;
    float const ScreenCenterX = 640.0f;
    float const MinRangeFireInterval = 0.08f;
    int const WeaponTypeCount = 3;
    int const BaseWeaponMaxLevel = 5;
    int const MaxWeaponUpgradeLevel = 7;

    float const MeleeBaseDamages[WeaponTypeCount] = { 15.0f, 20.0f, 25.0f };
    float const RangeBaseDamages[WeaponTypeCount] = { 18.0f, 22.0f, 26.0f };
    int const RangeProjectileCounts[WeaponTypeCount] = { 1, 2, 4 };
    int const IconCellSize = 18;
    int const IconCellStep = 19;
    int const MeleeIconRow = 0;
    int const RangeIconRow = 1;
    int const PassiveIconRow = 2;

    char const* MeleeWeaponNames[WeaponTypeCount] =
    {
        "\xBB\xF0",
        "\xBC\xE8\xBD\xBA\xB6\xFB",
        "\xB0\xEE\xB1\xAA\xC0\xCC"
    };
    char const* RangeWeaponNames[WeaponTypeCount] =
    {
        "\xBC\xD2\xC3\xD1",
        "\xB4\xF5\xBA\xED\x20\xB9\xE8\xB7\xB2\x20\xBC\xA6\xB0\xC7",
        "\xBE\xB2\xB8\xAE\x20\xB9\xE8\xB7\xB2\x20\xBC\xA6\xB0\xC7"
    };
    char const* AttackSpeedName = "\xC5\xD7\xC5\xA9\xB4\xCF\xC4\xC3\x20\xC0\xE5\xB0\xA9";
    char const* MoveSpeedName = "\xC5\xD7\xC5\xA9\xB4\xCF\xC4\xC3\x20\xBA\xCE\xC3\xF7";
    char const* HealName = "\xC0\xBD\xB7\xE1\xBC\xF6";
    char const* DamageLabel = "\xB5\xA5\xB9\xCC\xC1\xF6";
    char const* WeaponCountLabel = "\xB9\xAB\xB1\xE2\x20\xB0\xB3\xBC\xF6";
    char const* WeaponChangeLabel = "\xB9\xAB\xB1\xE2\x20\xBA\xAF\xB0\xE6";
    char const* ShotCountLabel = "\xB9\xDF\xBB\xE7\x20\xBC\xF6";
    char const* PenetrationLabel = "\xB0\xFC\xC5\xEB\xB7\xC2";
    char const* AttackSpeedLabel = "\xB0\xF8\xB0\xDD\xBC\xD3\xB5\xB5";
    char const* MoveSpeedLabel = "\xC0\xCC\xB5\xBF\xBC\xD3\xB5\xB5";
    char const* FullHealDescription = "\xC3\xBC\xB7\xC2\x20\xBF\xCF\xC0\xFC\x20\xC8\xB8\xBA\xB9";
    char const* LevelUpTitle =
        "\xC3\xE0\xC7\xCF\xC7\xD5\xB4\xCF\xB4\xD9\x21\n"
        "\xB7\xB9\xBA\xA7\xC0\xCC\x20\xBB\xF3\xBD\xC2\xC7\xDF\xBD\xC0\xB4\xCF\xB4\xD9\x2E";

    int ToPercent(float value)
    {
        return static_cast<int>(value * 100.0f + 0.5f);
    }

    std::string PercentString(char const* label, float value)
    {
        char buffer[64] = {};
        std::snprintf(buffer, sizeof(buffer), "%s +%d%%", label, ToPercent(value));
        return std::string(buffer);
    }
}

void UpgradeManager::Start(CharacterStartingWeapon startingWeapon)
{
    RandomState ^=
        static_cast<unsigned int>(GetTickCount());

    BuildItemData();

    for (ItemState& state : States)
    {
        state = ItemState();
    }

    int const startingItemId =
        startingWeapon == CharacterStartingWeapon::Range
        ? RangeItemId
        : MeleeItemId;

    States[startingItemId].Level = 1;
    States[startingItemId].Acquired = true;
    PendingUpgradeCount = 0;
    ActiveOptionCount = 0;
    OptionItemIds.fill(-1);

    SetupSelectionUI();
    RecalculateStats();
}

void UpgradeManager::AddPendingUpgrade()
{
    ++PendingUpgradeCount;

    if (PendingUpgradeCount == 1)
    {
        BuildSelectionOptions();
    }
}

void UpgradeManager::BuildSelectionOptions()
{
    std::vector<int> candidates;
    candidates.reserve(ItemCount);

    for (int itemId = 0; itemId < ItemCount; ++itemId)
    {
        if (IsMaxLevel(itemId) == true) continue;
        candidates.push_back(itemId);
    }

    for (int i = static_cast<int>(candidates.size()) - 1; i > 0; --i)
    {
        int const destination =
            static_cast<int>(NextRandom() % static_cast<unsigned int>(i + 1));

        std::swap(candidates[i], candidates[destination]);
    }

    OptionItemIds.fill(-1);
    ActiveOptionCount =
        static_cast<int>(candidates.size()) < OptionCount
        ? static_cast<int>(candidates.size())
        : OptionCount;

    for (int optionIndex = 0; optionIndex < ActiveOptionCount; ++optionIndex)
    {
        OptionItemIds[optionIndex] = candidates[optionIndex];
    }
}

unsigned int UpgradeManager::NextRandom()
{
    if (RandomState == 0)
    {
        RandomState = 0xA341316Cu;
    }

    RandomState ^= RandomState << 13;
    RandomState ^= RandomState >> 17;
    RandomState ^= RandomState << 5;

    return RandomState;
}

UpgradeSelectionResult UpgradeManager::UpdateSelection()
{
    if (IsSelecting() == false) return UpgradeSelectionResult();
    if (Engine::Input::Get::Key::Down(VK_LBUTTON) == false) return UpgradeSelectionResult();

    for (int optionIndex = 0; optionIndex < ActiveOptionCount; ++optionIndex)
    {
        if (IsCursorInsideOption(optionIndex) == false) continue;
        return ApplyItem(OptionItemIds[optionIndex]);
    }

    return UpgradeSelectionResult();
}

void UpgradeManager::RenderSelection()
{
    if (IsSelecting() == false) return;

    Engine::Rendering::Screen::Fill(0, 0, 0, 165);

    Engine::Rendering::Screen::FillRect
    (
        PanelLeft - 6,
        PanelTop - 6,
        PanelRight + 6,
        PanelBottom + 6,
        16,
        48,
        42,
        250
    );

    Engine::Rendering::Screen::FillRect
    (
        PanelLeft,
        PanelTop,
        PanelRight,
        PanelBottom,
        34,
        137,
        108,
        250
    );

    TitleBuffer = LevelUpTitle;
    TitleText.Text = TitleBuffer.c_str();
    TitleText.Render();

    for (int optionIndex = 0; optionIndex < ActiveOptionCount; ++optionIndex)
    {
        int const itemId = OptionItemIds[optionIndex];
        float const centerY = GetOptionCenterY(optionIndex);
        long const top = static_cast<long>(centerY - OptionHeight * 0.5f);
        long const bottom = static_cast<long>(centerY + OptionHeight * 0.5f);
        bool const hovered = IsCursorInsideOption(optionIndex);

        Engine::Rendering::Screen::FillRect
        (
            OptionLeft - 3,
            top - 3,
            OptionRight + 3,
            bottom + 3,
            hovered == true ? 255 : 62,
            hovered == true ? 216 : 78,
            hovered == true ? 102 : 76,
            255
        );

        Engine::Rendering::Screen::FillRect
        (
            OptionLeft,
            top,
            OptionRight,
            bottom,
            hovered == true ? 255 : 236,
            hovered == true ? 248 : 241,
            hovered == true ? 205 : 238,
            255
        );

        UpdateOptionIcon(optionIndex, itemId);
        OptionIcons[optionIndex].Render();

        if (itemId == MeleeItemId)
        {
            NameBuffers[optionIndex] = MeleeWeaponNames[GetWeaponIndexForLevel(GetNextLevel(itemId))];
        }
        else if (itemId == RangeItemId)
        {
            NameBuffers[optionIndex] = RangeWeaponNames[GetWeaponIndexForLevel(GetNextLevel(itemId))];
        }
        else
        {
            NameBuffers[optionIndex] = Items[itemId].Name;
        }
        NameTexts[optionIndex].Text = NameBuffers[optionIndex].c_str();
        NameTexts[optionIndex].Render();

        LevelBuffers[optionIndex] = BuildLevelText(itemId);
        LevelTexts[optionIndex].Text = LevelBuffers[optionIndex].c_str();
        LevelTexts[optionIndex].Render();

        DescriptionBuffers[optionIndex] = BuildDescription(itemId);
        DescriptionTexts[optionIndex].Text = DescriptionBuffers[optionIndex].c_str();
        DescriptionTexts[optionIndex].Render();
    }
}

void UpgradeManager::BuildItemData()
{
    Items[MeleeItemId] =
    {
        MeleeItemId,
        UpgradeItemType::Melee,
        MeleeWeaponNames[0],
        "Image/UI",
        15.0f,
        0.0f,
        { 0.0f, 0.25f, 0.50f, 0.80f, 1.15f },
        { 2, 4, 6, 8, 10 }
    };

    Items[RangeItemId] =
    {
        RangeItemId,
        UpgradeItemType::Range,
        RangeWeaponNames[0],
        "Image/UI",
        18.0f,
        0.30f,
        { 0.0f, 0.25f, 0.55f, 0.90f, 1.30f },
        { 1, 1, 2, 2, 3 }
    };

    Items[AttackSpeedItemId] =
    {
        AttackSpeedItemId,
        UpgradeItemType::AttackSpeed,
        AttackSpeedName,
        "Image/UI",
        0.0f,
        0.0f,
        { 0.15f, 0.30f, 0.50f, 0.75f, 1.00f },
        {}
    };

    Items[MoveSpeedItemId] =
    {
        MoveSpeedItemId,
        UpgradeItemType::MoveSpeed,
        MoveSpeedName,
        "Image/UI",
        0.0f,
        0.0f,
        { 0.10f, 0.20f, 0.35f, 0.50f, 0.70f },
        {}
    };

    Items[HealItemId] =
    {
        HealItemId,
        UpgradeItemType::Heal,
        HealName,
        "Image/UI",
        0.0f,
        0.0f,
        {},
        {}
    };
}

void UpgradeManager::SetupSelectionUI()
{
    TitleText.Font.Name = "Arial";
    TitleText.Font.Size = 27;
    TitleText.Font.Bold = true;
    TitleText.Color.Red = 255;
    TitleText.Color.Green = 255;
    TitleText.Color.Blue = 255;
    TitleText.Location = Vector<2>{ ScreenCenterX, 125.0f };
    TitleText.Length = Vector<2>{ 540.0f, 92.0f };
    TitleText.Centered = true;

    for (int optionIndex = 0; optionIndex < OptionCount; ++optionIndex)
    {
        float const centerY = GetOptionCenterY(optionIndex);

        OptionIcons[optionIndex].Name = "Image/UI";
        OptionIcons[optionIndex].Location = Vector<2>{ IconCenterX, centerY - 10.0f };
        OptionIcons[optionIndex].Length = Vector<2>{ 82.0f, 82.0f };
        OptionIcons[optionIndex].Source.Enabled = true;

        NameTexts[optionIndex].Font.Name = "Arial";
        NameTexts[optionIndex].Font.Size = 23;
        NameTexts[optionIndex].Font.Bold = true;
        NameTexts[optionIndex].Color.Red = 47;
        NameTexts[optionIndex].Color.Green = 47;
        NameTexts[optionIndex].Color.Blue = 47;
        NameTexts[optionIndex].Location = Vector<2>{ TextCenterX, centerY - 31.0f };
        NameTexts[optionIndex].Length = Vector<2>{ TextAreaWidth, 38.0f };

        LevelTexts[optionIndex].Font.Name = "Arial";
        LevelTexts[optionIndex].Font.Size = 16;
        LevelTexts[optionIndex].Font.Bold = true;
        LevelTexts[optionIndex].Color.Red = 54;
        LevelTexts[optionIndex].Color.Green = 139;
        LevelTexts[optionIndex].Color.Blue = 126;
        LevelTexts[optionIndex].Location = Vector<2>{ IconCenterX, centerY + 48.0f };
        LevelTexts[optionIndex].Length = Vector<2>{ 120.0f, 30.0f };
        LevelTexts[optionIndex].Centered = true;

        DescriptionTexts[optionIndex].Font.Name = "Arial";
        DescriptionTexts[optionIndex].Font.Size = 17;
        DescriptionTexts[optionIndex].Font.Bold = false;
        DescriptionTexts[optionIndex].Color.Red = 42;
        DescriptionTexts[optionIndex].Color.Green = 125;
        DescriptionTexts[optionIndex].Color.Blue = 113;
        DescriptionTexts[optionIndex].Location = Vector<2>{ TextCenterX, centerY + 18.0f };
        DescriptionTexts[optionIndex].Length = Vector<2>{ TextAreaWidth, 58.0f };
    }
}

void UpgradeManager::UpdateOptionIcon(int optionIndex, int itemId)
{
    Engine::Rendering::Image::Test& icon = OptionIcons[optionIndex];
    int column = 0;
    int row = PassiveIconRow;

    if (itemId == MeleeItemId)
    {
        column = GetWeaponIndexForLevel(GetNextLevel(itemId));
        row = MeleeIconRow;
    }
    else if (itemId == RangeItemId)
    {
        column = GetWeaponIndexForLevel(GetNextLevel(itemId));
        row = RangeIconRow;
    }
    else if (itemId == MoveSpeedItemId)
    {
        column = 1;
    }
    else if (itemId == HealItemId)
    {
        column = 2;
    }

    icon.Name = "Image/UI";
    icon.Source.Enabled = true;
    icon.Source.Left = column * IconCellStep;
    icon.Source.Top = row * IconCellStep;
    icon.Source.Right = icon.Source.Left + IconCellSize;
    icon.Source.Bottom = icon.Source.Top + IconCellSize;
}

void UpgradeManager::RecalculateStats()
{
    AttackSpeedBonus = GetRate(AttackSpeedItemId, States[AttackSpeedItemId].Level);

    MeleeDamage = MeleeBaseDamages[0];
    MeleeCount = 0;
    MeleeWeaponId = 0;

    RangeWeaponActive = false;
    RangeDamage = RangeBaseDamages[0];
    RangeFireInterval = Items[RangeItemId].BaseFireInterval;
    RangePenetration = 1;
    RangeWeaponId = 0;
    RangeProjectileCount = RangeProjectileCounts[0];

    int const meleeLevel = States[MeleeItemId].Level;
    if (meleeLevel > 0)
    {
        MeleeWeaponId = GetWeaponIndexForLevel(meleeLevel);
        MeleeDamage = MeleeBaseDamages[MeleeWeaponId] * (1.0f + GetRate(MeleeItemId, meleeLevel));
        MeleeCount = GetMeleeCountForLevel(meleeLevel);
    }

    int const rangeLevel = States[RangeItemId].Level;
    RangeWeaponActive = rangeLevel > 0;
    if (RangeWeaponActive == true)
    {
        RangeWeaponId = GetWeaponIndexForLevel(rangeLevel);
        float const interval = Items[RangeItemId].BaseFireInterval / (1.0f + AttackSpeedBonus);

        RangeDamage = RangeBaseDamages[RangeWeaponId] * (1.0f + GetRate(RangeItemId, rangeLevel));
        RangeFireInterval = interval < MinRangeFireInterval ? MinRangeFireInterval : interval;
        RangePenetration = GetRangePenetrationForLevel(rangeLevel);
        RangeProjectileCount = GetRangeProjectileCountForLevel(rangeLevel);
    }

    MoveSpeedBonus = GetRate(MoveSpeedItemId, States[MoveSpeedItemId].Level);
}

bool UpgradeManager::IsMaxLevel(int itemId) const
{
    if (Items[itemId].Type == UpgradeItemType::Heal) return false;

    return States[itemId].Level >= GetMaxLevel(itemId);
}

int UpgradeManager::GetMaxLevel(int itemId) const
{
    if (Items[itemId].Type == UpgradeItemType::Melee ||
        Items[itemId].Type == UpgradeItemType::Range)
    {
        return MaxWeaponUpgradeLevel;
    }

    return static_cast<int>(Items[itemId].Rates.size());
}

int UpgradeManager::GetNextLevel(int itemId) const
{
    if (Items[itemId].Type == UpgradeItemType::Heal) return 0;

    int const nextLevel = States[itemId].Level + 1;
    int const maxLevel = GetMaxLevel(itemId);

    if (nextLevel > maxLevel) return maxLevel;
    return nextLevel;
}

int UpgradeManager::GetWeaponIndexForLevel(int level) const
{
    if (level <= 0) return 0;
    if (level <= BaseWeaponMaxLevel) return 0;

    int weaponId = level - BaseWeaponMaxLevel;

    if (weaponId >= WeaponTypeCount)
    {
        weaponId = WeaponTypeCount - 1;
    }

    return weaponId;
}

int UpgradeManager::GetWeaponLocalLevel(int level) const
{
    if (level <= 0) return 0;
    if (level > BaseWeaponMaxLevel) return 1;

    return level;
}

int UpgradeManager::GetMeleeCountForLevel(int level) const
{
    if (level <= 0) return 0;
    if (GetWeaponIndexForLevel(level) > 0) return Items[MeleeItemId].CountValues.back();

    return GetCountValue(MeleeItemId, GetWeaponLocalLevel(level));
}

int UpgradeManager::GetRangePenetrationForLevel(int level) const
{
    if (level <= 0) return 1;
    if (GetWeaponIndexForLevel(level) > 0) return Items[RangeItemId].CountValues.back();

    return GetCountValue(RangeItemId, GetWeaponLocalLevel(level));
}

int UpgradeManager::GetRangeProjectileCountForLevel(int level) const
{
    return RangeProjectileCounts[GetWeaponIndexForLevel(level)];
}

float UpgradeManager::GetRate(int itemId, int level) const
{
    if (level <= 0) return 0.0f;

    int index = level - 1;

    if (Items[itemId].Type == UpgradeItemType::Melee ||
        Items[itemId].Type == UpgradeItemType::Range)
    {
        index = level > BaseWeaponMaxLevel
            ? BaseWeaponMaxLevel - 1
            : GetWeaponLocalLevel(level) - 1;
    }

    if (index < 0 || index >= static_cast<int>(Items[itemId].Rates.size())) return 0.0f;
    return Items[itemId].Rates[index];
}

int UpgradeManager::GetCountValue(int itemId, int level) const
{
    if (level <= 0) return 0;

    int const index = level - 1;

    if (index < 0 || index >= static_cast<int>(Items[itemId].CountValues.size())) return 0;
    return Items[itemId].CountValues[index];
}

UpgradeSelectionResult UpgradeManager::ApplyItem(int itemId)
{
    if (IsMaxLevel(itemId) == true) return UpgradeSelectionResult();

    UpgradeSelectionResult result;
    result.Selected = true;

    if (Items[itemId].Type == UpgradeItemType::Heal)
    {
        result.HealSelected = true;
    }
    else
    {
        ++States[itemId].Level;
        States[itemId].Acquired = true;
        RecalculateStats();
    }

    --PendingUpgradeCount;
    if (PendingUpgradeCount < 0)
    {
        PendingUpgradeCount = 0;
    }

    if (PendingUpgradeCount > 0)
    {
        BuildSelectionOptions();
    }
    else
    {
        ActiveOptionCount = 0;
        OptionItemIds.fill(-1);
    }

    return result;
}

std::string UpgradeManager::BuildLevelText(int itemId) const
{
    if (Items[itemId].Type == UpgradeItemType::Heal) return "FULL HP";
    if (IsMaxLevel(itemId) == true) return "MAX";

    int displayLevel = GetNextLevel(itemId);

    if (Items[itemId].Type == UpgradeItemType::Melee ||
        Items[itemId].Type == UpgradeItemType::Range)
    {
        displayLevel = GetWeaponLocalLevel(displayLevel);
    }

    char buffer[16] = {};
    std::snprintf(buffer, sizeof(buffer), "LV %02d", displayLevel);
    return std::string(buffer);
}

std::string UpgradeManager::BuildDescription(int itemId) const
{
    if (IsMaxLevel(itemId) == true) return "Fully Upgraded";

    int const nextLevel = GetNextLevel(itemId);

    switch (Items[itemId].Type)
    {
    case UpgradeItemType::Melee:
        if (States[itemId].Level > 0 &&
            GetWeaponIndexForLevel(States[itemId].Level) != GetWeaponIndexForLevel(nextLevel))
        {
            return std::string(WeaponChangeLabel) + "\n" +
                WeaponCountLabel + " " + std::to_string(GetMeleeCountForLevel(nextLevel));
        }

        return PercentString(DamageLabel, GetRate(itemId, nextLevel)) +
            "\n" + WeaponCountLabel + " " + std::to_string(GetMeleeCountForLevel(nextLevel));
    case UpgradeItemType::Range:
        if (States[itemId].Level > 0 &&
            GetWeaponIndexForLevel(States[itemId].Level) != GetWeaponIndexForLevel(nextLevel))
        {
            return std::string(WeaponChangeLabel) + "\n" +
                ShotCountLabel + " " + std::to_string(GetRangeProjectileCountForLevel(nextLevel)) +
                " / " + PenetrationLabel + " " + std::to_string(GetRangePenetrationForLevel(nextLevel));
        }

        return PercentString(DamageLabel, GetRate(itemId, nextLevel)) +
            "\n" + ShotCountLabel + " " + std::to_string(GetRangeProjectileCountForLevel(nextLevel)) +
            " / " + PenetrationLabel + " " + std::to_string(GetRangePenetrationForLevel(nextLevel));
    case UpgradeItemType::AttackSpeed:
        return PercentString(AttackSpeedLabel, GetRate(itemId, nextLevel));
    case UpgradeItemType::MoveSpeed:
        return PercentString(MoveSpeedLabel, GetRate(itemId, nextLevel));
    case UpgradeItemType::Heal:
        return FullHealDescription;
    default:
        return std::string();
    }
}

bool UpgradeManager::IsCursorInsideOption(int optionIndex) const
{
    long const x = Engine::Input::Get::Cursor::X();
    long const y = Engine::Input::Get::Cursor::Y();
    float const centerY = GetOptionCenterY(optionIndex);

    return x >= ScreenCenterX - OptionWidth * 0.5f &&
        x <= ScreenCenterX + OptionWidth * 0.5f &&
        y >= centerY - OptionHeight * 0.5f &&
        y <= centerY + OptionHeight * 0.5f;
}

float UpgradeManager::GetOptionCenterY(int optionIndex) const
{
    return OptionStartY + OptionGap * optionIndex;
}

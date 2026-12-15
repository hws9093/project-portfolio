#include "CharacterUnlockManager.h"

#include <filesystem>
#include <fstream>
#include <string>

namespace
{
    std::filesystem::path FindProjectRoot()
    {
        std::error_code error;
        std::filesystem::path const currentPath =
            std::filesystem::current_path(error);

        if (error)
        {
            return std::filesystem::path(".");
        }

        std::filesystem::path const candidates[] =
        {
            currentPath,
            currentPath / "GPC_12_2D",
            currentPath.parent_path() / "GPC_12_2D",
            currentPath.parent_path()
        };

        for (std::filesystem::path const& candidate : candidates)
        {
            error.clear();

            if (std::filesystem::is_directory(candidate / "Asset", error))
            {
                return candidate;
            }
        }

        return currentPath;
    }

    std::filesystem::path GetSaveFilePath()
    {
        return FindProjectRoot() / "Save" / "Unlock.dat";
    }
}

void CharacterUnlockManager::Start()
{
    Load();
}

bool CharacterUnlockManager::IsUnlocked(int characterId) const
{
    if (characterId < 0 || characterId >= CharacterCount)
    {
        return false;
    }

    return Unlocked[characterId];
}

bool CharacterUnlockManager::Unlock(int characterId)
{
    if (characterId < 0 || characterId >= CharacterCount)
    {
        return false;
    }

    if (Unlocked[characterId])
    {
        return false;
    }

    Unlocked[characterId] = true;
    return true;
}

void CharacterUnlockManager::Save() const
{
    std::filesystem::path const saveFilePath = GetSaveFilePath();

    std::error_code error;
    std::filesystem::create_directories(saveFilePath.parent_path(), error);

    if (error)
    {
        return;
    }

    std::ofstream output(saveFilePath, std::ios::trunc);

    if (!output.is_open())
    {
        return;
    }

    for (int characterId = 0; characterId < CharacterCount; ++characterId)
    {
        output
            << "Character"
            << characterId
            << '='
            << (Unlocked[characterId] ? 1 : 0)
            << '\n';
    }
}

void CharacterUnlockManager::Load()
{
    SetDefaults();

    std::ifstream input(GetSaveFilePath());

    if (!input.is_open())
    {
        Save();
        return;
    }

    std::array<bool, CharacterCount> loaded = {};
    std::array<bool, CharacterCount> seen = {};
    bool invalid = false;
    std::string line;

    while (std::getline(input, line))
    {
        if (!line.empty() && line.back() == '\r')
        {
            line.pop_back();
        }

        if (line.empty())
        {
            continue;
        }

        if
        (
            line.size() != 12
            ||
            line.compare(0, 9, "Character") != 0
            ||
            line[9] < '0'
            ||
            line[9] > '3'
            ||
            line[10] != '='
            ||
            (line[11] != '0' && line[11] != '1')
        )
        {
            invalid = true;
            break;
        }

        int const characterId = line[9] - '0';

        if (seen[characterId])
        {
            invalid = true;
            break;
        }

        seen[characterId] = true;
        loaded[characterId] = line[11] == '1';
    }

    for (bool const wasRead : seen)
    {
        if (!wasRead)
        {
            invalid = true;
        }
    }

    if (invalid || !loaded[0] || !loaded[1])
    {
        SetDefaults();
        Save();
        return;
    }

    Unlocked = loaded;
}

void CharacterUnlockManager::ResetForDebug()
{
    SetDefaults();
    Save();
}

void CharacterUnlockManager::SetDefaults()
{
    Unlocked = { true, true, false, false };
}

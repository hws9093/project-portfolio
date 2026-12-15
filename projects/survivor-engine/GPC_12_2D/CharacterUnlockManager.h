#pragma once

#include <array>

class CharacterUnlockManager final
{
public:
    static int constexpr CharacterCount = 4;

    void Start();

    bool IsUnlocked(int characterId) const;
    bool Unlock(int characterId);

    void Save() const;
    void Load();
    void ResetForDebug();

private:
    void SetDefaults();

private:
    std::array<bool, CharacterCount> Unlocked = { true, true, false, false };
};

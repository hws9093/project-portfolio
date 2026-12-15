#include "CharacterData.h"

#include <array>

namespace
{
    std::array<CharacterData, 4> const Characters =
    {
        CharacterData
        {
            0,
            "\xBA\xAD\xB3\xF3\xBA\xCE",
            "\xC0\xCC\xB5\xBF\xBC\xD3\xB5\xB5\x20\x31\x30\x25\x20\xC1\xF5\xB0\xA1",
            "START: SHOVEL",
            "Animation/Sonic/Walk",
            "Animation/Sonic/Run",
            "Animation/Sonic/Die",
            1.10f,
            1.0f,
            1.0f,
            0,
            0,
            CharacterStartingWeapon::Melee
        },
        CharacterData
        {
            1,
            "\xBA\xB8\xB8\xAE\xB3\xF3\xBA\xCE",
            "\xBF\xAC\xBB\xE7\xBC\xD3\xB5\xB5\x20\x31\x30\x25\x20\xC1\xF5\xB0\xA1",
            "\xBD\xC3\xC0\xDB\x3A\x20\xBC\xD2\xC3\xD1",
            "Animation/Farmer1/Farmer1_Idle",
            "Animation/Farmer1/Farmer1_Run",
            "Animation/Farmer1/Farmer1_Die",
            1.0f,
            1.10f,
            1.0f,
            0,
            0,
            CharacterStartingWeapon::Range
        },
        CharacterData
        {
            2,
            "\xB0\xA8\xC0\xDA\xB3\xF3\xBA\xCE",
            "\xB0\xF8\xB0\xDD\xB7\xC2\x20\x32\x30\x25\x20\xC1\xF5\xB0\xA1",
            "\xBD\xC3\xC0\xDB\x3A\x20\xBB\xF0",
            "Animation/Farmer2/Farmer2_Idle",
            "Animation/Farmer2/Farmer2_Run",
            "Animation/Farmer2/Farmer2_Die",
            1.0f,
            1.0f,
            1.20f,
            0,
            0,
            CharacterStartingWeapon::Melee
        },
        CharacterData
        {
            3,
            "\xC4\xE1\xB3\xF3\xBA\xCE",
            "\xC8\xB8\xC0\xFC\x2C\x20\xB0\xFC\xC5\xEB\x20\x31\x20\xC3\xDF\xB0\xA1",
            "\xBD\xC3\xC0\xDB\x3A\x20\xBC\xD2\xC3\xD1",
            "Animation/Farmer3/Farmer3_Idle",
            "Animation/Farmer3/Farmer3_Run",
            "Animation/Farmer3/Farmer3_Die",
            1.0f,
            1.0f,
            1.0f,
            1,
            1,
            CharacterStartingWeapon::Range
        }
    };
}

int CharacterDatabase::GetCount()
{
    return static_cast<int>(Characters.size());
}

CharacterData const& CharacterDatabase::Get(int characterId)
{
    if (characterId < 0 || characterId >= GetCount())
    {
        return Characters.front();
    }

    return Characters[characterId];
}

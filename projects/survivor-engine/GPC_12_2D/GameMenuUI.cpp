#include "GameMenuUI.h"
#include "CharacterData.h"
#include "Engine/Input.h"

#include <Windows.h>
#include <algorithm>

namespace
{
    Engine::Physics::Component<Point> GetCursorBody()
    {
        return Engine::Physics::Component<Point>(Point{
            static_cast<float>(Engine::Input::Get::Cursor::X()),
            static_cast<float>(Engine::Input::Get::Cursor::Y()) });
    }
}

void GameMenuUI::Start(CharacterUnlockManager const& unlocks)
{
    UICamera.Location = Vector<2>{ 640.0f, 360.0f };
    UICamera.Sight = Vector<2>{ 1280.0f, 720.0f };
    InputDelay = 0.35f;
    StartTitleImage.Name = "Image/Icon";
    StartTitleImage.Location = Vector<2>{ 640.0f, 610.0f };
    StartTitleImage.Length = Vector<2>{ 360.0f, 116.0f };
    RefreshCharacters(unlocks);

    DeadTitleImage.Name = "Image/dead";
    DeadTitleImage.Location = Vector<2>{ 640.0f, 550.0f };
    DeadTitleImage.Length = Vector<2>{ 330.0f, 98.0f };
    VictoryTitleImage.Name = "Image/survived";
    VictoryTitleImage.Location = Vector<2>{ 640.0f, 550.0f };
    VictoryTitleImage.Length = Vector<2>{ 414.0f, 78.0f };
    RetryButtonImage.Name = "Image/Button";
    RetryButtonImage.Location = Vector<2>{ 640.0f, 160.0f };
    RetryButtonImage.Length = Vector<2>{ 300.0f, 90.0f };
    RetryButtonText.Text = "RETRY";
    RetryButtonText.Font.Name = "Arial";
    RetryButtonText.Font.Size = 30;
    RetryButtonText.Font.Bold = true;
    RetryButtonText.Color = { 255, 255, 255 };
    RetryButtonText.Location = Vector<2>{ 640.0f, 588.0f };
    RetryButtonText.Length = Vector<2>{ 300.0f, 90.0f };
    RetryButtonText.Centered = true;
    RetryButtonBody.Center = Point{ 640.0f, 560.0f };
    RetryButtonBody.Length = Point{ 300.0f, 90.0f };
}

int GameMenuUI::UpdateCharacterSelection(float delta)
{
    InputDelay = (std::max)(0.0f, InputDelay - delta);
    if (InputDelay > 0.0f || !Engine::Input::Get::Key::Down(VK_LBUTTON)) return -1;

    auto const cursor = GetCursorBody();
    for (auto const& card : CharacterCards)
    {
        if (card.Unlocked && card.Body.Collide(cursor)) return card.CharacterId;
    }
    return -1;
}

bool GameMenuUI::IsRetryRequested() const
{
    return Engine::Input::Get::Key::Down('R') ||
        (Engine::Input::Get::Key::Down(VK_LBUTTON) && RetryButtonBody.Collide(GetCursorBody()));
}

void GameMenuUI::RenderStart()
{
    UICamera.Set();

    StartTitleImage.Render();

    auto const cursor = GetCursorBody();

    for (CharacterSelectCard& card : CharacterCards)
    {
        long const left = static_cast<long>(card.Body.Center.x - card.Body.Length.x * 0.5f);
        long const top = static_cast<long>(card.Body.Center.y - card.Body.Length.y * 0.5f);
        long const right = static_cast<long>(card.Body.Center.x + card.Body.Length.x * 0.5f);
        long const bottom = static_cast<long>(card.Body.Center.y + card.Body.Length.y * 0.5f);
        bool const hovered = card.Unlocked && card.Body.Collide(cursor);

        Engine::Rendering::Screen::FillRect(left - 5, top - 5, right + 5, bottom + 5,
            hovered ? 255 : 24, hovered ? 255 : 29, hovered ? 255 : 34, 245);

        Engine::Rendering::Screen::FillRect(left, top, right, bottom,
            card.Red, card.Green, card.Blue, 238);

        UICamera.Set();

        if (card.Unlocked)
        {
            card.Preview.Render();
        }

        card.NameText.Render();
        card.AdvantageText.Render();
    }
}

void GameMenuUI::RefreshCharacters(CharacterUnlockManager const& unlocks)
{
    constexpr float cardCenterX[CharacterCardCount] = { 440.0f, 840.0f, 440.0f, 840.0f };
    constexpr float cardCenterY[CharacterCardCount] = { 295.0f, 295.0f, 535.0f, 535.0f };

    unsigned char const cardColors[CharacterCardCount][3] =
    {
        { 72, 132, 216 },
        { 214, 99, 157 },
        { 129, 82, 229 },
        { 235, 111, 48 }
    };

    // 기존 멀티바이트 텍스트 렌더러에 맞춰 CP949 문자열을 유지한다.
    char const* lockedDescriptions[CharacterCardCount] =
    {
        "",
        "",
        "\xBD\xBA\xC5\xD7\xC0\xCC\xC1\xF6\x20\x31\x35\x20\xC5\xAC\xB8\xAE\xBE\xEE\x20\xBD\xC3\x20\xC7\xD5\xB7\xF9",
        "\x31\xC8\xB8\x20\xBB\xFD\xC1\xB8\x20\xBC\xBA\xB0\xF8\x20\xBD\xC3\x20\xC7\xD5\xB7\xF9"
    };

    for (int i = 0; i < CharacterCardCount; ++i)
    {
        CharacterData const& character = CharacterDatabase::Get(i);
        CharacterSelectCard& card = CharacterCards[i];

        card.CharacterId = character.Id;
        card.Unlocked = unlocks.IsUnlocked(character.Id);
        card.Red = card.Unlocked ? cardColors[i][0] : 142;
        card.Green = card.Unlocked ? cardColors[i][1] : 147;
        card.Blue = card.Unlocked ? cardColors[i][2] : 149;

        card.Body.Center = Point{ cardCenterX[i], cardCenterY[i] };
        card.Body.Length = Point{ 350.0f, 205.0f };

        card.Preview.Name = character.IdleAnimation.c_str();
        card.Preview.Playback = 0.0f;
        card.Preview.Duration = 0.75f;
        card.Preview.Repeatable = true;
        card.Preview.Flipped = false;
        // 이미지는 Y축 위쪽, 텍스트와 클릭 영역은 Y축 아래쪽 기준이다.
        card.Preview.Location = Vector<2>{ cardCenterX[i], 768.0f - cardCenterY[i] };
        card.Preview.Length = Vector<2>{ 72.0f, 80.0f };

        if (card.Unlocked)
        {
            card.NameValue = character.Name;
            card.AdvantageValue = character.Advantage;
        }
        else
        {
            card.NameValue = "?";
            card.AdvantageValue = lockedDescriptions[i];
        }

        card.NameText.Text = card.NameValue.c_str();
        card.NameText.Font.Name = "Arial";
        card.NameText.Font.Size = card.Unlocked ? 26 : 58;
        card.NameText.Font.Bold = true;
        card.NameText.Color.Red = card.Unlocked ? 255 : 18;
        card.NameText.Color.Green = card.Unlocked ? 255 : 18;
        card.NameText.Color.Blue = card.Unlocked ? 255 : 18;
        card.NameText.Location = Vector<2>
        {
            cardCenterX[i],
            cardCenterY[i] + (card.Unlocked ? 13.0f : -42.0f)
        };
        card.NameText.Length = Vector<2>{ 310.0f, card.Unlocked ? 42.0f : 72.0f };
        card.NameText.Centered = true;

        card.AdvantageText.Text = card.AdvantageValue.c_str();
        card.AdvantageText.Font.Name = "Arial";
        card.AdvantageText.Font.Size = card.Unlocked ? 19 : 18;
        card.AdvantageText.Font.Bold = true;
        card.AdvantageText.Color.Red = card.Unlocked ? 255 : 32;
        card.AdvantageText.Color.Green = card.Unlocked ? 255 : 32;
        card.AdvantageText.Color.Blue = card.Unlocked ? 255 : 32;
        card.AdvantageText.Location = Vector<2>
        {
            cardCenterX[i],
            cardCenterY[i] + (card.Unlocked ? 52.0f : 56.0f)
        };
        card.AdvantageText.Length = Vector<2>{ 320.0f, 54.0f };
        card.AdvantageText.Centered = true;
    }
}

void GameMenuUI::RenderResult(bool victory)
{
    UICamera.Set();
    if (victory) VictoryTitleImage.Render();
    else DeadTitleImage.Render();
    RetryButtonImage.Render();
    RetryButtonText.Render();
}

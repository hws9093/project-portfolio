#pragma once

#include <array>
#include <string>
#include "Engine/Rendering.h"
#include "Engine/Physics.h"
#include "Engine/Quadrangle.h"
#include "CharacterUnlockManager.h"

// 시작/결과 메뉴의 표시와 입력만 담당한다. 해금 및 게임 시작은 호출자가 결정한다.
class GameMenuUI final
{
public:
    GameMenuUI() = default;
    GameMenuUI(GameMenuUI const&) = delete;
    GameMenuUI& operator=(GameMenuUI const&) = delete;

    void Start(CharacterUnlockManager const& unlocks);
    void RefreshCharacters(CharacterUnlockManager const& unlocks);
    int UpdateCharacterSelection(float delta);
    bool IsRetryRequested() const;
    void RenderStart();
    void RenderResult(bool victory);

private:
    static constexpr int CharacterCardCount = CharacterUnlockManager::CharacterCount;
    struct CharacterSelectCard
    {
        int CharacterId = 0;
        unsigned char Red = 0, Green = 0, Blue = 0;
        bool Unlocked = false;
        Engine::Rendering::Animation::Component Preview;
        Engine::Rendering::Text::Component NameText;
        Engine::Rendering::Text::Component AdvantageText;
        Engine::Physics::Component<Quadrangle> Body;
        // Text::Component가 문자열을 복사하지 않으므로 메뉴가 버퍼를 소유한다.
        std::string NameValue;
        std::string AdvantageValue;
    };

    Engine::Rendering::Camera UICamera;
    Engine::Rendering::Image::Component StartTitleImage;
    Engine::Rendering::Image::Component DeadTitleImage;
    Engine::Rendering::Image::Component VictoryTitleImage;
    Engine::Rendering::Image::Component RetryButtonImage;
    Engine::Rendering::Text::Component RetryButtonText;
    Engine::Physics::Component<Quadrangle> RetryButtonBody;
    std::array<CharacterSelectCard, CharacterCardCount> CharacterCards;
    float InputDelay = 0.0f;
};

#pragma once

#include <string>
#include "Engine/Rendering.h"

// 일시적인 HUD 알림과 피격 연출을 담당한다. 해금/스테이지 규칙은 판단하지 않는다.
class GameFeedback final
{
public:
    void Start();
    void Update(float delta, bool advanceStage);
    void ShowStage(int stage);
    void ShowDamage();
    void ShowUnlock(std::string const& characterName);
    bool IsStageVisible() const { return StageTimer > 0.0f; }
    void RenderStage();
    void RenderDamage();
    void RenderUnlock();

private:
    Engine::Rendering::Camera UICamera;
    Engine::Rendering::Text::Component StageText;
    Engine::Rendering::Text::Component UnlockTitle;
    Engine::Rendering::Text::Component UnlockName;
    std::string StageValue;
    std::string UnlockValue;
    float StageTimer = 0.0f;
    float DamageTimer = 0.0f;
    float UnlockTimer = 0.0f;
};

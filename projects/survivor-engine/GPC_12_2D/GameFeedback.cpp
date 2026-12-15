#include "GameFeedback.h"

#include <algorithm>

namespace
{
    constexpr float StageDuration = 3.0f;
    constexpr float StageFadeDuration = 1.0f;
    constexpr float DamageDuration = 0.45f;
    constexpr float UnlockDuration = 5.0f;
}

void GameFeedback::Start()
{
    StageTimer = DamageTimer = UnlockTimer = 0.0f;
    UICamera.Location = Vector<2>{ 640.0f, 360.0f };
    UICamera.Sight = Vector<2>{ 1280.0f, 720.0f };

    StageText.Font.Name = "Arial";
    StageText.Font.Size = 54;
    StageText.Font.Bold = true;
    StageText.Color = { 255, 255, 255 };
    StageText.Location = Vector<2>{ 670.0f, 145.0f };
    StageText.Length = Vector<2>{ 240.0f, 110.0f };

    UnlockTitle.Text = "NEW CHARACTER!";
    UnlockTitle.Font.Name = "Arial";
    UnlockTitle.Font.Size = 23;
    UnlockTitle.Font.Bold = true;
    UnlockTitle.Color = { 255, 224, 96 };
    UnlockTitle.Location = Vector<2>{ 1065.0f, 112.0f };
    UnlockTitle.Length = Vector<2>{ 330.0f, 38.0f };
    UnlockTitle.Centered = true;

    UnlockName.Font.Name = "Arial";
    UnlockName.Font.Size = 21;
    UnlockName.Font.Bold = true;
    UnlockName.Color = { 255, 255, 255 };
    UnlockName.Location = Vector<2>{ 1065.0f, 153.0f };
    UnlockName.Length = Vector<2>{ 330.0f, 34.0f };
    UnlockName.Centered = true;
}

void GameFeedback::Update(float delta, bool advanceStage)
{
    // 업그레이드 중에는 스테이지 대기시간만 멈춘다. 알림과 피격 효과는 계속 사라진다.
    if (advanceStage) StageTimer = (std::max)(0.0f, StageTimer - delta);
    DamageTimer = (std::max)(0.0f, DamageTimer - delta);
    UnlockTimer = (std::max)(0.0f, UnlockTimer - delta);
}

void GameFeedback::ShowStage(int stage)
{
    StageValue = "Stage " + std::to_string(stage);
    StageTimer = StageDuration;
}

void GameFeedback::ShowDamage() { DamageTimer = DamageDuration; }

void GameFeedback::ShowUnlock(std::string const& characterName)
{
    UnlockValue = characterName;
    UnlockTimer = UnlockDuration;
}

void GameFeedback::RenderStage()
{
    if (!IsStageVisible()) return;
    auto const color = static_cast<unsigned char>(255.0f * std::clamp(StageTimer / StageFadeDuration, 0.0f, 1.0f));
    StageText.Color = { color, color, color };
    StageText.Text = StageValue.c_str();
    StageText.Render();
}

void GameFeedback::RenderDamage()
{
    if (DamageTimer <= 0.0f) return;
    auto const alpha = static_cast<unsigned char>(150.0f * std::clamp(DamageTimer / DamageDuration, 0.0f, 1.0f));
    Engine::Rendering::Screen::Fill(255, 0, 0, alpha);
}

void GameFeedback::RenderUnlock()
{
    if (UnlockTimer <= 0.0f) return;
    UICamera.Set();
    Engine::Rendering::Screen::FillRect(882, 82, 1248, 184, 19, 24, 29, 242);
    Engine::Rendering::Screen::FillRect(882, 82, 890, 184, 255, 207, 63, 255);
    UnlockTitle.Render();
    UnlockName.Text = UnlockValue.c_str();
    UnlockName.Render();
}

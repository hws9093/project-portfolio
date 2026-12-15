#include "GameHUD.h"

#include <cmath>
#include <cstdio>

namespace
{
    float const ExpBarX = 640.0f;
    float const ExpBarY = 24.0f;
    float const ExpBarWidth = 920.0f;
    float const ExpBarHeight = 20.0f;

    float const PlayerHealthOffsetY = 265.0f;
    float const PlayerHealthBarWidth = 300.0f;
    float const PlayerHealthBarHeight = 24.0f;
}

void GameHUD::Start()
{
    ExpBarBackground.Name = "Image/HUD/BarBackground";
    ExpBarBackground.Location = Vector<2>{ ExpBarX, ExpBarY };
    ExpBarBackground.Length = Vector<2>{ ExpBarWidth + 16.0f, ExpBarHeight + 10.0f };

    ExpBarFill.Name = "Image/HUD/ExpFill";
    ExpBarFill.Location = Vector<2>{ ExpBarX, ExpBarY };
    ExpBarFill.Length = Vector<2>{ ExpBarWidth, ExpBarHeight };

    KillText.Font.Name = "Arial";
    KillText.Font.Size = 26;
    KillText.Font.Bold = true;
    KillText.Color.Red = 255;
    KillText.Color.Green = 255;
    KillText.Color.Blue = 255;
    KillText.Location = Vector<2>{ 120.0f, 62.0f };
    KillText.Length = Vector<2>{ 200.0f, 50.0f };

    TimerText.Font.Name = "Arial";
    TimerText.Font.Size = 30;
    TimerText.Font.Bold = true;
    TimerText.Color.Red = 255;
    TimerText.Color.Green = 255;
    TimerText.Color.Blue = 255;
    TimerText.Location = Vector<2>{ 690.0f, 62.0f };
    TimerText.Length = Vector<2>{ 180.0f, 50.0f };

    LevelText.Font.Name = "Arial";
    LevelText.Font.Size = 26;
    LevelText.Font.Bold = true;
    LevelText.Color.Red = 255;
    LevelText.Color.Green = 255;
    LevelText.Color.Blue = 255;
    LevelText.Location = Vector<2>{ 1210.0f, 62.0f };
    LevelText.Length = Vector<2>{ 170.0f, 50.0f };

    PlayerHealthBackground.Name = "Image/HUD/BarBackground";
    PlayerHealthBackground.Length = Vector<2>{ PlayerHealthBarWidth + 18.0f, PlayerHealthBarHeight + 10.0f };

    PlayerHealthFill.Name = "Image/HUD/HealthFill";
    PlayerHealthFill.Length = Vector<2>{ PlayerHealthBarWidth, PlayerHealthBarHeight };
}

void GameHUD::RenderScreen(int level, int killCount, int experience, int requiredExperience, float gameTime)
{
    float const experienceRatio = requiredExperience <= 0
        ? 0.0f
        : Clamp01(static_cast<float>(experience) / static_cast<float>(requiredExperience));

    float const fillWidth = ExpBarWidth * experienceRatio;

    ExpBarBackground.Render();

    if (fillWidth > 0.0f)
    {
        ExpBarFill.Length = Vector<2>{ fillWidth, ExpBarHeight };
        ExpBarFill.Location = Vector<2>{ ExpBarX - ExpBarWidth * 0.5f + fillWidth * 0.5f, ExpBarY };
        ExpBarFill.Render();
    }

    KillString = "KILL " + std::to_string(killCount);
    KillText.Text = KillString.c_str();
    KillText.Render();

    TimerString = FormatTime(gameTime);
    TimerText.Text = TimerString.c_str();
    TimerText.Render();

    LevelString = "LV. " + std::to_string(level);
    LevelText.Text = LevelString.c_str();
    LevelText.Render();
}

void GameHUD::RenderPlayerHealth(Point const& playerPosition, float health, float maxHealth)
{
    float const healthRatio = maxHealth <= 0.0f ? 0.0f : Clamp01(health / maxHealth);
    float const fillWidth = PlayerHealthBarWidth * healthRatio;
    float const barY = playerPosition.y + PlayerHealthOffsetY;

    PlayerHealthBackground.Location = Vector<2>{ playerPosition.x, barY };
    PlayerHealthBackground.Render();

    if (fillWidth <= 0.0f) return;

    PlayerHealthFill.Length = Vector<2>{ fillWidth, PlayerHealthBarHeight };
    PlayerHealthFill.Location = Vector<2>
    {
        playerPosition.x - PlayerHealthBarWidth * 0.5f + fillWidth * 0.5f,
        barY
    };
    PlayerHealthFill.Render();
}

float GameHUD::Clamp01(float value)
{
    if (value < 0.0f) return 0.0f;
    if (value > 1.0f) return 1.0f;
    return value;
}

std::string GameHUD::FormatTime(float gameTime)
{
    if (gameTime < 0.0f)
    {
        gameTime = 0.0f;
    }

    int const totalSeconds =
        static_cast<int>(std::ceil(gameTime));
    int const minutes = totalSeconds / 60;
    int const seconds = totalSeconds % 60;

    char buffer[16] = {};
    std::snprintf(buffer, sizeof(buffer), "%02d:%02d", minutes, seconds);

    return std::string(buffer);
}

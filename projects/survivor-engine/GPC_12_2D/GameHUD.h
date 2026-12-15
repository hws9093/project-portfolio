#pragma once

#include <string>

#include "Engine/Point.h"
#include "Engine/Rendering.h"

class GameHUD final
{
public:
    void Start();
    void RenderScreen(int level, int killCount, int experience, int requiredExperience, float gameTime);
    void RenderPlayerHealth(Point const& playerPosition, float health, float maxHealth);

private:
    static float Clamp01(float value);
    static std::string FormatTime(float gameTime);

    Engine::Rendering::Image::Test ExpBarBackground;
    Engine::Rendering::Image::Test ExpBarFill;

    Engine::Rendering::Text::Component LevelText;
    Engine::Rendering::Text::Component KillText;
    Engine::Rendering::Text::Component TimerText;

    Engine::Rendering::Image::Component PlayerHealthBackground;
    Engine::Rendering::Image::Component PlayerHealthFill;

    std::string LevelString;
    std::string KillString;
    std::string TimerString;
};

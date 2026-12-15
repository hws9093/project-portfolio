#pragma once

#include "Engine/Game.h"
#include "AudioManager.h"
#include "Scene.h"

#include <memory>

class Demo final : public Engine::Game
{
public:
    void  Start() final override;
    void Update() final override;
    void    End() final override;

private:
    AudioManager Audio;
    std::unique_ptr<Scene> CurrentScene;
};

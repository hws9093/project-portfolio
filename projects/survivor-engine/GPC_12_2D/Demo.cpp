#include "Demo.h"

#include "Test.h"
#include "Engine/Time.h"

void Demo::Start()
{
    Audio.Start();
    CurrentScene = std::make_unique<Test>(Audio);
    CurrentScene->Start();
}

void Demo::Update()
{
    Audio.Update(Engine::Time::Get::Delta());
    Scene* const next = CurrentScene->Update();

    if (next != nullptr)
    {
        CurrentScene->End();
        CurrentScene.reset(next);
        CurrentScene->Start();
    }
}

void Demo::End()
{
    if (CurrentScene) CurrentScene->End();
    CurrentScene.reset();
    Audio.End();
}

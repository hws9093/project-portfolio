#include "App.h"

#include <Windows.h>

#include <exception>

int main()
{
    try
    {
        App app;
        app.Initialize(GetModuleHandleW(nullptr));
        return app.Run();
    }
    catch (const std::exception& exception)
    {
        MessageBoxA(nullptr, exception.what(), "Application Error", MB_ICONERROR | MB_OK);
        return -1;
    }
}


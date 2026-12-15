#pragma once

#include <Windows.h>

class Window
{
public:
    bool Initialize(HINSTANCE instance, int width, int height, const wchar_t* title);
    bool ProcessMessages();

    HWND GetHandle() const { return m_hwnd; }
    int GetWidth() const { return m_width; }
    int GetHeight() const { return m_height; }

private:
    static LRESULT CALLBACK StaticWindowProc(HWND hwnd, UINT message, WPARAM wParam, LPARAM lParam);
    LRESULT WindowProc(UINT message, WPARAM wParam, LPARAM lParam);

    HINSTANCE m_instance = nullptr;
    HWND m_hwnd = nullptr;
    int m_width = 0;
    int m_height = 0;
};


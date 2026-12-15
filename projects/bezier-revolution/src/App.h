#pragma once

#include "BezierRevolvedSurfaceGenerator.h"
#include "Camera.h"
#include "Mesh.h"
#include "Renderer.h"
#include "Window.h"

#include <Windows.h>

#include <array>
#include <cstdint>

class App
{
public:
    bool Initialize(HINSTANCE instance);
    int Run();

private:
    enum class ViewMode
    {
        Perspective,
        Top,
        Front,
        Side
    };

    void Update(float deltaTime);
    void Render();
    void RebuildMesh();
    void RebuildDebugLineMesh();
    BezierRevolvedSurfaceSettings CreateCurrentSettings() const;
    void ResetParameters();
    void ResetCamera();
    void ApplyViewMode(ViewMode viewMode);
    void CyclePreset();
    void UpdateMouseOrbit();
    void UpdateWindowTitle();

    bool IsKeyDown(int virtualKey) const;
    bool IsKeyPressedOnce(int virtualKey);

    Window m_window;
    Renderer m_renderer;
    Camera m_camera;
    Mesh m_surfaceMesh;
    Mesh m_debugLineMesh;

    std::array<bool, 256> m_previousKeyDown = {};
    POINT m_previousMousePosition = {};
    bool m_isOrbitDragging = false;

    std::uint32_t m_profileSegments = 48;
    std::uint32_t m_radialSegments = 32;
    std::uint32_t m_presetIndex = 0;

    ViewMode m_viewMode = ViewMode::Perspective;
    bool m_debugEnabled = true;
    bool m_showGrid = true;
};


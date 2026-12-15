#include "App.h"

#include <DirectXMath.h>

#include <algorithm>
#include <array>
#include <chrono>
#include <cmath>
#include <iostream>
#include <sstream>
#include <vector>

using namespace DirectX;

namespace
{
    constexpr int WindowWidth = 1280;
    constexpr int WindowHeight = 720;

    constexpr std::uint32_t DefaultProfileSegments = 48;
    constexpr std::uint32_t DefaultRadialSegments = 32;

    constexpr std::uint32_t MinProfileSegments = 8;
    constexpr std::uint32_t MaxProfileSegments = 160;
    constexpr std::uint32_t MinRadialSegments = 8;
    constexpr std::uint32_t MaxRadialSegments = 128;

    constexpr float CircleKappa = 0.55228475f;
    constexpr float FloorGridY = -2.4f;
    constexpr float AxisLength = 4.8f;
    constexpr float GridHalfSize = 4.5f;
    constexpr float GridStep = 0.5f;

    constexpr DirectX::XMFLOAT3 DebugLineNormal(-0.35f, 0.75f, -0.55f);

    struct SurfacePreset
    {
        const wchar_t* name;
        bool capStart;
        bool capEnd;
        bool closedProfile;
        std::vector<BezierProfileSegment> profile;
    };

    const std::array<SurfacePreset, 5> SurfacePresets = {
        SurfacePreset{
            L"Sphere",
            false,
            false,
            false,
            {
                BezierProfileSegment{
                    Math::Vec2(0.0f, -1.55f),
                    Math::Vec2(CircleKappa * 1.55f, -1.55f),
                    Math::Vec2(1.55f, -CircleKappa * 1.55f),
                    Math::Vec2(1.55f, 0.0f)
                },
                BezierProfileSegment{
                    Math::Vec2(1.55f, 0.0f),
                    Math::Vec2(1.55f, CircleKappa * 1.55f),
                    Math::Vec2(CircleKappa * 1.55f, 1.55f),
                    Math::Vec2(0.0f, 1.55f)
                }
            }
        },
        SurfacePreset{
            L"Ellipsoid",
            false,
            false,
            false,
            {
                BezierProfileSegment{
                    Math::Vec2(0.0f, -2.0f),
                    Math::Vec2(CircleKappa * 1.05f, -2.0f),
                    Math::Vec2(1.05f, -CircleKappa * 2.0f),
                    Math::Vec2(1.05f, 0.0f)
                },
                BezierProfileSegment{
                    Math::Vec2(1.05f, 0.0f),
                    Math::Vec2(1.05f, CircleKappa * 2.0f),
                    Math::Vec2(CircleKappa * 1.05f, 2.0f),
                    Math::Vec2(0.0f, 2.0f)
                }
            }
        },
        SurfacePreset{
            L"Torus",
            false,
            false,
            true,
            {
                BezierProfileSegment{
                    Math::Vec2(1.85f, 0.0f),
                    Math::Vec2(1.85f, CircleKappa * 0.48f),
                    Math::Vec2(1.37f + CircleKappa * 0.48f, 0.48f),
                    Math::Vec2(1.37f, 0.48f)
                },
                BezierProfileSegment{
                    Math::Vec2(1.37f, 0.48f),
                    Math::Vec2(1.37f - CircleKappa * 0.48f, 0.48f),
                    Math::Vec2(0.89f, CircleKappa * 0.48f),
                    Math::Vec2(0.89f, 0.0f)
                },
                BezierProfileSegment{
                    Math::Vec2(0.89f, 0.0f),
                    Math::Vec2(0.89f, -CircleKappa * 0.48f),
                    Math::Vec2(1.37f - CircleKappa * 0.48f, -0.48f),
                    Math::Vec2(1.37f, -0.48f)
                },
                BezierProfileSegment{
                    Math::Vec2(1.37f, -0.48f),
                    Math::Vec2(1.37f + CircleKappa * 0.48f, -0.48f),
                    Math::Vec2(1.85f, -CircleKappa * 0.48f),
                    Math::Vec2(1.85f, 0.0f)
                }
            }
        },
        SurfacePreset{
            L"Paraboloid",
            false,
            false,
            false,
            {
                BezierProfileSegment{
                    Math::Vec2(0.0f, -1.55f),
                    Math::Vec2(0.35f, -1.55f),
                    Math::Vec2(0.92f, -0.15f),
                    Math::Vec2(1.62f, 1.55f)
                }
            }
        },
        SurfacePreset{
            L"ConeFrustum",
            true,
            true,
            false,
            {
                BezierProfileSegment{
                    Math::Vec2(1.45f, -1.55f),
                    Math::Vec2(1.15f, -0.52f),
                    Math::Vec2(0.82f, 0.52f),
                    Math::Vec2(0.52f, 1.55f)
                }
            }
        }
    };

    Vertex MakeDebugVertex(const Math::Vec3& position, const DirectX::XMFLOAT4& color)
    {
        Vertex vertex = {};
        vertex.position = Math::ToFloat3(position);
        vertex.normal = DebugLineNormal;
        vertex.color = color;
        return vertex;
    }

    void AddLine(
        std::vector<Vertex>& vertices,
        std::vector<std::uint32_t>& indices,
        const Math::Vec3& start,
        const Math::Vec3& end,
        const DirectX::XMFLOAT4& color)
    {
        const std::uint32_t baseIndex = static_cast<std::uint32_t>(vertices.size());
        vertices.push_back(MakeDebugVertex(start, color));
        vertices.push_back(MakeDebugVertex(end, color));
        indices.push_back(baseIndex);
        indices.push_back(baseIndex + 1);
    }

    void AddCrossMarker(
        std::vector<Vertex>& vertices,
        std::vector<std::uint32_t>& indices,
        const Math::Vec3& center,
        float size,
        const DirectX::XMFLOAT4& color)
    {
        AddLine(vertices, indices, center + Math::Vec3(-size, 0.0f, 0.0f), center + Math::Vec3(size, 0.0f, 0.0f), color);
        AddLine(vertices, indices, center + Math::Vec3(0.0f, -size, 0.0f), center + Math::Vec3(0.0f, size, 0.0f), color);
        AddLine(vertices, indices, center + Math::Vec3(0.0f, 0.0f, -size), center + Math::Vec3(0.0f, 0.0f, size), color);
    }

    Math::Vec3 ProfilePointToWorld(const Math::Vec2& profilePoint)
    {
        return Math::Vec3(profilePoint.x, profilePoint.y, 0.0f);
    }

    void AddAxisLabelX(
        std::vector<Vertex>& vertices,
        std::vector<std::uint32_t>& indices,
        const Math::Vec3& origin,
        float size,
        const DirectX::XMFLOAT4& color)
    {
        AddLine(vertices, indices, origin + Math::Vec3(0.0f, -size, -size), origin + Math::Vec3(0.0f, size, size), color);
        AddLine(vertices, indices, origin + Math::Vec3(0.0f, size, -size), origin + Math::Vec3(0.0f, -size, size), color);
    }

    void AddAxisLabelY(
        std::vector<Vertex>& vertices,
        std::vector<std::uint32_t>& indices,
        const Math::Vec3& origin,
        float size,
        const DirectX::XMFLOAT4& color)
    {
        AddLine(vertices, indices, origin + Math::Vec3(-size, 0.0f, -size), origin, color);
        AddLine(vertices, indices, origin + Math::Vec3(size, 0.0f, -size), origin, color);
        AddLine(vertices, indices, origin, origin + Math::Vec3(0.0f, 0.0f, size), color);
    }

    void AddAxisLabelZ(
        std::vector<Vertex>& vertices,
        std::vector<std::uint32_t>& indices,
        const Math::Vec3& origin,
        float size,
        const DirectX::XMFLOAT4& color)
    {
        AddLine(vertices, indices, origin + Math::Vec3(-size, size, 0.0f), origin + Math::Vec3(size, size, 0.0f), color);
        AddLine(vertices, indices, origin + Math::Vec3(size, size, 0.0f), origin + Math::Vec3(-size, -size, 0.0f), color);
        AddLine(vertices, indices, origin + Math::Vec3(-size, -size, 0.0f), origin + Math::Vec3(size, -size, 0.0f), color);
    }
}

bool App::Initialize(HINSTANCE instance)
{
    m_window.Initialize(instance, WindowWidth, WindowHeight, L"Bezier Revolved Surface");
    m_renderer.Initialize(m_window.GetHandle(), m_window.GetWidth(), m_window.GetHeight());

    ResetParameters();
    ResetCamera();
    RebuildMesh();
    return true;
}

int App::Run()
{
    auto previousTime = std::chrono::high_resolution_clock::now();

    while (m_window.ProcessMessages())
    {
        const auto currentTime = std::chrono::high_resolution_clock::now();
        const std::chrono::duration<float> elapsed = currentTime - previousTime;
        previousTime = currentTime;

        Update(elapsed.count());
        Render();
    }

    return 0;
}

void App::Update(float deltaTime)
{
    bool shouldRebuildMesh = false;

    if (IsKeyPressedOnce('1'))
    {
        m_profileSegments = std::max(MinProfileSegments, m_profileSegments - 4);
        shouldRebuildMesh = true;
    }

    if (IsKeyPressedOnce('2'))
    {
        m_profileSegments = std::min(MaxProfileSegments, m_profileSegments + 4);
        shouldRebuildMesh = true;
    }

    if (IsKeyPressedOnce('3'))
    {
        m_radialSegments = std::max(MinRadialSegments, m_radialSegments - 4);
        shouldRebuildMesh = true;
    }

    if (IsKeyPressedOnce('4'))
    {
        m_radialSegments = std::min(MaxRadialSegments, m_radialSegments + 4);
        shouldRebuildMesh = true;
    }

    if (IsKeyPressedOnce('R'))
    {
        ResetParameters();
        ResetCamera();
        shouldRebuildMesh = true;
    }

    if (IsKeyPressedOnce('P'))
    {
        CyclePreset();
        shouldRebuildMesh = true;
    }

    if (IsKeyPressedOnce('W'))
    {
        m_renderer.SetWireframe(!m_renderer.IsWireframe());
        UpdateWindowTitle();
    }

    if (IsKeyPressedOnce('D'))
    {
        m_debugEnabled = !m_debugEnabled;
        RebuildDebugLineMesh();
        UpdateWindowTitle();
    }

    if (IsKeyPressedOnce('G'))
    {
        m_showGrid = !m_showGrid;
        RebuildDebugLineMesh();
        UpdateWindowTitle();
    }

    if (IsKeyPressedOnce(VK_F1))
    {
        ApplyViewMode(ViewMode::Perspective);
    }

    if (IsKeyPressedOnce(VK_F2))
    {
        ApplyViewMode(ViewMode::Top);
    }

    if (IsKeyPressedOnce(VK_F3))
    {
        ApplyViewMode(ViewMode::Front);
    }

    if (IsKeyPressedOnce(VK_F4))
    {
        ApplyViewMode(ViewMode::Side);
    }

    if (IsKeyPressedOnce(VK_ESCAPE))
    {
        PostMessageW(m_window.GetHandle(), WM_CLOSE, 0, 0);
    }

    if (shouldRebuildMesh)
    {
        RebuildMesh();
    }

    const float moveSpeed = 3.0f * deltaTime;
    const float rotateSpeed = 1.4f * deltaTime;

    if (IsKeyDown('I'))
    {
        m_camera.MoveForward(moveSpeed);
    }

    if (IsKeyDown('K'))
    {
        m_camera.MoveForward(-moveSpeed);
    }

    if (IsKeyDown('J'))
    {
        m_camera.MoveRight(-moveSpeed);
    }

    if (IsKeyDown('L'))
    {
        m_camera.MoveRight(moveSpeed);
    }

    if (IsKeyDown('U'))
    {
        m_camera.MoveUp(-moveSpeed);
    }

    if (IsKeyDown('O'))
    {
        m_camera.MoveUp(moveSpeed);
    }

    if (IsKeyDown(VK_OEM_PLUS) || IsKeyDown(VK_ADD))
    {
        m_camera.Zoom(-moveSpeed * 4.0f);
    }

    if (IsKeyDown(VK_OEM_MINUS) || IsKeyDown(VK_SUBTRACT))
    {
        m_camera.Zoom(moveSpeed * 4.0f);
    }

    if (IsKeyDown(VK_UP))
    {
        m_camera.Rotate(-rotateSpeed, 0.0f);
        m_viewMode = ViewMode::Perspective;
        UpdateWindowTitle();
    }

    if (IsKeyDown(VK_DOWN))
    {
        m_camera.Rotate(rotateSpeed, 0.0f);
        m_viewMode = ViewMode::Perspective;
        UpdateWindowTitle();
    }

    if (IsKeyDown(VK_LEFT))
    {
        m_camera.Rotate(0.0f, -rotateSpeed);
        m_viewMode = ViewMode::Perspective;
        UpdateWindowTitle();
    }

    if (IsKeyDown(VK_RIGHT))
    {
        m_camera.Rotate(0.0f, rotateSpeed);
        m_viewMode = ViewMode::Perspective;
        UpdateWindowTitle();
    }

    UpdateMouseOrbit();
}

void App::Render()
{
    m_renderer.Render(m_surfaceMesh, m_debugLineMesh, m_camera);
}

void App::RebuildMesh()
{
    const BezierRevolvedSurfaceSettings settings = CreateCurrentSettings();
    const BezierRevolvedMeshData meshData = BezierRevolvedSurfaceGenerator::Generate(settings);

    m_surfaceMesh.Upload(m_renderer.GetDevice(), meshData.vertices, meshData.indices);
    RebuildDebugLineMesh();
    UpdateWindowTitle();

    std::cout
        << "[BezierRevolvedSurface] preset=" << (m_presetIndex + 1)
        << ", N_profile=" << m_profileSegments
        << ", M_radial=" << m_radialSegments
        << ", vertex count=" << m_surfaceMesh.GetVertexCount()
        << ", triangle count=" << m_surfaceMesh.GetTriangleCount()
        << '\n';
}

void App::RebuildDebugLineMesh()
{
    if (!m_debugEnabled)
    {
        m_debugLineMesh.Clear();
        return;
    }

    const BezierRevolvedSurfaceSettings settings = CreateCurrentSettings();
    const std::vector<RevolvedProfileSample> samples = BezierRevolvedSurfaceGenerator::GenerateProfileSamples(settings);

    std::vector<Vertex> vertices;
    std::vector<std::uint32_t> indices;
    vertices.reserve(2048);
    indices.reserve(2048);

    const XMFLOAT4 xAxisColor(1.0f, 0.18f, 0.16f, 1.0f);
    const XMFLOAT4 yAxisColor(0.18f, 0.9f, 0.25f, 1.0f);
    const XMFLOAT4 zAxisColor(0.22f, 0.48f, 1.0f, 1.0f);
    const XMFLOAT4 gridColor(0.18f, 0.2f, 0.22f, 1.0f);
    const XMFLOAT4 profileColor(1.0f, 0.95f, 0.15f, 1.0f);
    const XMFLOAT4 controlLineColor(0.72f, 0.72f, 0.68f, 1.0f);
    const XMFLOAT4 controlPointColor(1.0f, 0.72f, 0.18f, 1.0f);
    const XMFLOAT4 tangentColor(1.0f, 0.2f, 0.12f, 1.0f);

    AddLine(vertices, indices, Math::Vec3(0.0f, 0.0f, 0.0f), Math::Vec3(AxisLength, 0.0f, 0.0f), xAxisColor);
    AddLine(vertices, indices, Math::Vec3(0.0f, 0.0f, 0.0f), Math::Vec3(0.0f, AxisLength, 0.0f), yAxisColor);
    AddLine(vertices, indices, Math::Vec3(0.0f, 0.0f, 0.0f), Math::Vec3(0.0f, 0.0f, AxisLength), zAxisColor);
    AddAxisLabelX(vertices, indices, Math::Vec3(AxisLength + 0.28f, 0.0f, 0.0f), 0.12f, xAxisColor);
    AddAxisLabelY(vertices, indices, Math::Vec3(0.0f, AxisLength + 0.28f, 0.0f), 0.12f, yAxisColor);
    AddAxisLabelZ(vertices, indices, Math::Vec3(0.0f, 0.0f, AxisLength + 0.28f), 0.12f, zAxisColor);

    if (m_showGrid)
    {
        const int gridLineCount = static_cast<int>((GridHalfSize * 2.0f) / GridStep);
        for (int i = 0; i <= gridLineCount; ++i)
        {
            const float value = -GridHalfSize + static_cast<float>(i) * GridStep;
            AddLine(vertices, indices, Math::Vec3(-GridHalfSize, FloorGridY, value), Math::Vec3(GridHalfSize, FloorGridY, value), gridColor);
            AddLine(vertices, indices, Math::Vec3(value, FloorGridY, -GridHalfSize), Math::Vec3(value, FloorGridY, GridHalfSize), gridColor);
        }
    }

    AddLine(vertices, indices, Math::Vec3(0.0f, -2.2f, 0.0f), Math::Vec3(0.0f, 2.2f, 0.0f), yAxisColor);

    for (const BezierProfileSegment& segment : settings.profile)
    {
        AddLine(vertices, indices, ProfilePointToWorld(segment.p0), ProfilePointToWorld(segment.p1), controlLineColor);
        AddLine(vertices, indices, ProfilePointToWorld(segment.p1), ProfilePointToWorld(segment.p2), controlLineColor);
        AddLine(vertices, indices, ProfilePointToWorld(segment.p2), ProfilePointToWorld(segment.p3), controlLineColor);

        constexpr float pointSize = 0.065f;
        AddCrossMarker(vertices, indices, ProfilePointToWorld(segment.p0), pointSize, controlPointColor);
        AddCrossMarker(vertices, indices, ProfilePointToWorld(segment.p1), pointSize, controlPointColor);
        AddCrossMarker(vertices, indices, ProfilePointToWorld(segment.p2), pointSize, controlPointColor);
        AddCrossMarker(vertices, indices, ProfilePointToWorld(segment.p3), pointSize, controlPointColor);
    }

    if (samples.size() >= 2)
    {
        for (std::size_t i = 0; i + 1 < samples.size(); ++i)
        {
            AddLine(vertices, indices, ProfilePointToWorld(samples[i].point), ProfilePointToWorld(samples[i + 1].point), profileColor);
        }

        if (settings.closedProfile)
        {
            AddLine(vertices, indices, ProfilePointToWorld(samples.back().point), ProfilePointToWorld(samples.front().point), profileColor);
        }
    }

    const std::uint32_t tangentSampleCount = 10;
    constexpr float tangentLength = 0.28f;
    constexpr float arrowHeadLength = 0.07f;
    constexpr float arrowHeadWidth = 0.035f;
    for (std::uint32_t i = 0; i <= tangentSampleCount; ++i)
    {
        const float t = static_cast<float>(i) / static_cast<float>(tangentSampleCount);
        const Math::Vec2 point = BezierRevolvedSurfaceGenerator::EvaluateProfile(settings, t);
        const Math::Vec2 derivative = Math::Normalize(
            BezierRevolvedSurfaceGenerator::EvaluateProfileDerivative(settings, t),
            Math::Vec2(1.0f, 0.0f));

        const Math::Vec3 start = ProfilePointToWorld(point);
        const Math::Vec3 tangent(derivative.x, derivative.y, 0.0f);
        const Math::Vec3 tip = start + tangent * tangentLength;
        const Math::Vec3 side(-tangent.y, tangent.x, 0.0f);
        const Math::Vec3 arrowBase = tip - tangent * arrowHeadLength;

        AddLine(vertices, indices, start, tip, tangentColor);
        AddLine(vertices, indices, tip, arrowBase + side * arrowHeadWidth, tangentColor);
        AddLine(vertices, indices, tip, arrowBase - side * arrowHeadWidth, tangentColor);
    }

    m_debugLineMesh.Upload(m_renderer.GetDevice(), vertices, indices);
}

BezierRevolvedSurfaceSettings App::CreateCurrentSettings() const
{
    BezierRevolvedSurfaceSettings settings;
    const SurfacePreset& preset = SurfacePresets[m_presetIndex];

    settings.profileSegments = m_profileSegments;
    settings.radialSegments = m_radialSegments;
    settings.capStart = preset.capStart;
    settings.capEnd = preset.capEnd;
    settings.closedProfile = preset.closedProfile;
    settings.profile = preset.profile;

    return settings;
}

void App::ResetParameters()
{
    m_profileSegments = DefaultProfileSegments;
    m_radialSegments = DefaultRadialSegments;
    m_presetIndex = 0;
    m_debugEnabled = true;
    m_showGrid = true;
}

void App::ResetCamera()
{
    m_camera.SetLens(XM_PIDIV4, static_cast<float>(WindowWidth) / static_cast<float>(WindowHeight), 0.1f, 100.0f);
    ApplyViewMode(ViewMode::Perspective);
}

void App::ApplyViewMode(ViewMode viewMode)
{
    m_viewMode = viewMode;

    const XMFLOAT3 target(0.0f, 0.0f, 0.0f);
    switch (m_viewMode)
    {
    case ViewMode::Perspective:
        m_camera.SetLookAt(XMFLOAT3(4.5f, 3.5f, -7.0f), target, XMFLOAT3(0.0f, 1.0f, 0.0f));
        break;

    case ViewMode::Top:
        m_camera.SetLookAt(XMFLOAT3(0.0f, 8.0f, 0.0f), target, XMFLOAT3(0.0f, 0.0f, 1.0f));
        break;

    case ViewMode::Front:
        m_camera.SetLookAt(XMFLOAT3(0.0f, 0.0f, -8.0f), target, XMFLOAT3(0.0f, 1.0f, 0.0f));
        break;

    case ViewMode::Side:
        m_camera.SetLookAt(XMFLOAT3(-8.0f, 0.0f, 0.0f), target, XMFLOAT3(0.0f, 1.0f, 0.0f));
        break;
    }

    UpdateWindowTitle();
}

void App::CyclePreset()
{
    m_presetIndex = (m_presetIndex + 1) % static_cast<std::uint32_t>(SurfacePresets.size());
}

void App::UpdateMouseOrbit()
{
    POINT currentMousePosition = {};
    GetCursorPos(&currentMousePosition);
    ScreenToClient(m_window.GetHandle(), &currentMousePosition);

    const bool isLeftButtonDown = IsKeyDown(VK_LBUTTON) && GetForegroundWindow() == m_window.GetHandle();
    if (!isLeftButtonDown)
    {
        m_isOrbitDragging = false;
        return;
    }

    if (!m_isOrbitDragging)
    {
        m_previousMousePosition = currentMousePosition;
        m_isOrbitDragging = true;
        return;
    }

    const int deltaX = currentMousePosition.x - m_previousMousePosition.x;
    const int deltaY = currentMousePosition.y - m_previousMousePosition.y;
    m_previousMousePosition = currentMousePosition;

    if (deltaX == 0 && deltaY == 0)
    {
        return;
    }

    constexpr float mouseRotateSpeed = 0.006f;
    m_camera.Rotate(static_cast<float>(deltaY) * mouseRotateSpeed, static_cast<float>(deltaX) * mouseRotateSpeed);
    if (m_viewMode != ViewMode::Perspective)
    {
        m_viewMode = ViewMode::Perspective;
        UpdateWindowTitle();
    }
}

void App::UpdateWindowTitle()
{
    const wchar_t* viewModeText = L"Perspective";
    switch (m_viewMode)
    {
    case ViewMode::Perspective:
        viewModeText = L"Perspective";
        break;
    case ViewMode::Top:
        viewModeText = L"Top";
        break;
    case ViewMode::Front:
        viewModeText = L"Front";
        break;
    case ViewMode::Side:
        viewModeText = L"Side";
        break;
    }

    std::wstringstream title;
    title
        << L"Mode=Bezier Revolved Surface"
        << L" | Preset=" << SurfacePresets[m_presetIndex].name
        << L" | N_profile=" << m_profileSegments
        << L" | M_radial=" << m_radialSegments
        << L" | Vertices=" << m_surfaceMesh.GetVertexCount()
        << L" | Triangles=" << m_surfaceMesh.GetTriangleCount()
        << L" | " << (m_renderer.IsWireframe() ? L"Wireframe" : L"Solid")
        << L" | Debug=" << (m_debugEnabled ? L"On" : L"Off")
        << L" | ViewMode=" << viewModeText;

    SetWindowTextW(m_window.GetHandle(), title.str().c_str());
}

bool App::IsKeyDown(int virtualKey) const
{
    return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
}

bool App::IsKeyPressedOnce(int virtualKey)
{
    const bool isDown = IsKeyDown(virtualKey);
    const bool wasDown = m_previousKeyDown[static_cast<std::size_t>(virtualKey)];
    m_previousKeyDown[static_cast<std::size_t>(virtualKey)] = isDown;
    return isDown && !wasDown;
}

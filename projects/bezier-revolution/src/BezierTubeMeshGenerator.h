#pragma once

#include "Math.h"
#include "Mesh.h"

#include <cstdint>
#include <vector>

struct BezierSegment
{
    Math::Vec3 p0;
    Math::Vec3 p1;
    Math::Vec3 p2;
    Math::Vec3 p3;
};

struct BezierTubeSettings
{
    std::uint32_t curveSegments = 32;
    std::uint32_t radialSegments = 24;
    float tubeRadius = 0.15f;
    bool closedLoop = false;
    bool capEnds = true;

    std::vector<BezierSegment> segments = {
        BezierSegment{
            Math::Vec3(-3.0f, -0.8f, -1.5f),
            Math::Vec3(-1.5f, 2.2f, 2.5f),
            Math::Vec3(1.4f, -1.8f, -2.2f),
            Math::Vec3(3.0f, 0.9f, 1.4f)
        }
    };
};

struct BezierTubeMeshData
{
    std::vector<Vertex> vertices;
    std::vector<std::uint32_t> indices;
};

struct BezierFrame
{
    float t = 0.0f;
    Math::Vec3 center;
    Math::Vec3 tangent;
    Math::Vec3 normal;
    Math::Vec3 binormal;
};

class BezierTubeMeshGenerator
{
public:
    static BezierTubeMeshData Generate(const BezierTubeSettings& settings);
    static Math::Vec3 EvaluateCubicBezier(const BezierTubeSettings& settings, float t);
    static Math::Vec3 EvaluateCubicBezierDerivative(const BezierTubeSettings& settings, float t);
    static Math::Vec3 EvaluateCubicBezier(const BezierSegment& segment, float t);
    static Math::Vec3 EvaluateCubicBezierDerivative(const BezierSegment& segment, float t);
    static std::vector<BezierFrame> GenerateFrames(const BezierTubeSettings& settings);
};

#pragma once

#include "Math.h"
#include "Mesh.h"

#include <cstdint>
#include <vector>

struct BezierProfileSegment
{
    Math::Vec2 p0;
    Math::Vec2 p1;
    Math::Vec2 p2;
    Math::Vec2 p3;
};

struct BezierRevolvedSurfaceSettings
{
    std::uint32_t profileSegments = 48;
    std::uint32_t radialSegments = 32;
    bool capStart = true;
    bool capEnd = true;
    bool closedProfile = false;
    std::vector<BezierProfileSegment> profile;
};

struct RevolvedProfileSample
{
    float t = 0.0f;
    Math::Vec2 point;
    Math::Vec2 derivative;
};

struct BezierRevolvedMeshData
{
    std::vector<Vertex> vertices;
    std::vector<std::uint32_t> indices;
};

class BezierRevolvedSurfaceGenerator
{
public:
    static BezierRevolvedMeshData Generate(const BezierRevolvedSurfaceSettings& settings);
    static std::vector<RevolvedProfileSample> GenerateProfileSamples(const BezierRevolvedSurfaceSettings& settings);

    static Math::Vec2 EvaluateCubicBezier(const BezierProfileSegment& segment, float t);
    static Math::Vec2 EvaluateCubicBezierDerivative(const BezierProfileSegment& segment, float t);
    static Math::Vec2 EvaluateProfile(const BezierRevolvedSurfaceSettings& settings, float globalT);
    static Math::Vec2 EvaluateProfileDerivative(const BezierRevolvedSurfaceSettings& settings, float globalT);
};

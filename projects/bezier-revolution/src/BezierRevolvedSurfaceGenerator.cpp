#include "BezierRevolvedSurfaceGenerator.h"

#include <algorithm>
#include <cmath>

using Math::Vec2;
using Math::Vec3;

namespace
{
    constexpr float RadiusEpsilon = 0.0005f;

    const std::vector<BezierProfileSegment>& GetProfile(const BezierRevolvedSurfaceSettings& settings)
    {
        static const std::vector<BezierProfileSegment> fallbackProfile = {
            BezierProfileSegment{
                Vec2(0.0f, -1.6f),
                Vec2(0.8837f, -1.6f),
                Vec2(1.6f, -0.8837f),
                Vec2(1.6f, 0.0f)
            },
            BezierProfileSegment{
                Vec2(1.6f, 0.0f),
                Vec2(1.6f, 0.8837f),
                Vec2(0.8837f, 1.6f),
                Vec2(0.0f, 1.6f)
            }
        };

        return settings.profile.empty() ? fallbackProfile : settings.profile;
    }

    void ResolveProfileT(
        const BezierRevolvedSurfaceSettings& settings,
        float globalT,
        std::size_t& segmentIndex,
        float& localT)
    {
        const std::vector<BezierProfileSegment>& profile = GetProfile(settings);
        const float clampedT = std::clamp(globalT, 0.0f, 1.0f);
        const float scaledT = clampedT * static_cast<float>(profile.size());

        segmentIndex = std::min<std::size_t>(
            static_cast<std::size_t>(scaledT),
            profile.size() - 1);
        localT = scaledT - static_cast<float>(segmentIndex);

        if (clampedT >= 1.0f)
        {
            localT = 1.0f;
        }
    }

    Vertex MakeVertex(const Vec3& position, const Vec3& normal, float heightFactor)
    {
        Vertex vertex = {};
        vertex.position = Math::ToFloat3(position);
        vertex.normal = Math::ToFloat3(normal);
        vertex.color = DirectX::XMFLOAT4(
            0.62f + 0.20f * heightFactor,
            0.46f + 0.28f * (1.0f - heightFactor),
            0.82f - 0.26f * heightFactor,
            1.0f);
        return vertex;
    }
}

Vec2 BezierRevolvedSurfaceGenerator::EvaluateCubicBezier(const BezierProfileSegment& segment, float t)
{
    const float u = 1.0f - t;

    // Cubic Bezier profile curve:
    // C(t) = (1 - t)^3 P0
    //      + 3(1 - t)^2 t P1
    //      + 3(1 - t)t^2 P2
    //      + t^3 P3
    //
    // Here C(t) = (r(t), y(t)), where r is radius from the Y axis
    // and y is vertical height.
    return (u * u * u) * segment.p0
        + (3.0f * u * u * t) * segment.p1
        + (3.0f * u * t * t) * segment.p2
        + (t * t * t) * segment.p3;
}

Vec2 BezierRevolvedSurfaceGenerator::EvaluateCubicBezierDerivative(const BezierProfileSegment& segment, float t)
{
    const float u = 1.0f - t;

    // Parametric derivative of the profile:
    // C'(t) = 3(1 - t)^2(P1 - P0)
    //       + 6(1 - t)t(P2 - P1)
    //       + 3t^2(P3 - P2)
    //
    // C'(t) = (dr/dt, dy/dt) is the tangent of the 2D profile.
    // It is later converted into a 3D surface normal for Lambert lighting.
    return (3.0f * u * u) * (segment.p1 - segment.p0)
        + (6.0f * u * t) * (segment.p2 - segment.p1)
        + (3.0f * t * t) * (segment.p3 - segment.p2);
}

Vec2 BezierRevolvedSurfaceGenerator::EvaluateProfile(const BezierRevolvedSurfaceSettings& settings, float globalT)
{
    std::size_t segmentIndex = 0;
    float localT = 0.0f;
    ResolveProfileT(settings, globalT, segmentIndex, localT);
    return EvaluateCubicBezier(GetProfile(settings)[segmentIndex], localT);
}

Vec2 BezierRevolvedSurfaceGenerator::EvaluateProfileDerivative(const BezierRevolvedSurfaceSettings& settings, float globalT)
{
    std::size_t segmentIndex = 0;
    float localT = 0.0f;
    ResolveProfileT(settings, globalT, segmentIndex, localT);
    return EvaluateCubicBezierDerivative(GetProfile(settings)[segmentIndex], localT);
}

std::vector<RevolvedProfileSample> BezierRevolvedSurfaceGenerator::GenerateProfileSamples(
    const BezierRevolvedSurfaceSettings& settings)
{
    const std::uint32_t profileSegments = std::max<std::uint32_t>(2, settings.profileSegments);
    const std::uint32_t sampleCount = settings.closedProfile ? profileSegments : profileSegments + 1;

    std::vector<RevolvedProfileSample> samples;
    samples.reserve(sampleCount);

    for (std::uint32_t profileIndex = 0; profileIndex < sampleCount; ++profileIndex)
    {
        const float t = static_cast<float>(profileIndex) / static_cast<float>(profileSegments);

        RevolvedProfileSample sample = {};
        sample.t = t;
        sample.point = EvaluateProfile(settings, t);
        sample.point.x = std::max(sample.point.x, 0.0f);
        sample.derivative = EvaluateProfileDerivative(settings, t);
        samples.push_back(sample);
    }

    return samples;
}

BezierRevolvedMeshData BezierRevolvedSurfaceGenerator::Generate(const BezierRevolvedSurfaceSettings& settings)
{
    const std::uint32_t radialSegments = std::max<std::uint32_t>(3, settings.radialSegments);
    const std::vector<RevolvedProfileSample> samples = GenerateProfileSamples(settings);

    BezierRevolvedMeshData meshData;
    meshData.vertices.reserve(samples.size() * radialSegments + radialSegments * 2 + 2);
    const bool closedProfile = settings.closedProfile && samples.size() > 2;
    meshData.indices.reserve(samples.size() * radialSegments * 6 + radialSegments * 6);

    float minY = samples.front().point.y;
    float maxY = samples.front().point.y;
    for (const RevolvedProfileSample& sample : samples)
    {
        minY = std::min(minY, sample.point.y);
        maxY = std::max(maxY, sample.point.y);
    }

    const float heightRange = std::max(maxY - minY, 0.001f);

    for (const RevolvedProfileSample& sample : samples)
    {
        const float radius = std::max(sample.point.x, 0.0f);
        const float height = sample.point.y;
        const float heightFactor = (height - minY) / heightRange;

        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            const float theta = 2.0f * Math::Pi * static_cast<float>(radialIndex) / static_cast<float>(radialSegments);
            const float cosTheta = std::cos(theta);
            const float sinTheta = std::sin(theta);

            // Surface of revolution:
            // vertex = (r(t)cos(theta), y(t), r(t)sin(theta))
            const Vec3 position(radius * cosTheta, height, radius * sinTheta);

            // Let C'(t) = (dr/dt, dy/dt). The profile tangent lifted to 3D is
            // (dr cos(theta), dy, dr sin(theta)). The rotation tangent is
            // (-r sin(theta), 0, r cos(theta)). Their cross product reduces to
            // the outward normal direction (dy cos(theta), -dr, dy sin(theta)).
            const Vec2 derivative = sample.derivative;
            const Vec3 normal = Math::Normalize(
                Vec3(derivative.y * cosTheta, -derivative.x, derivative.y * sinTheta),
                Vec3(cosTheta, 0.0f, sinTheta));

            meshData.vertices.push_back(MakeVertex(position, normal, heightFactor));
        }
    }

    const std::uint32_t profileRingCount = static_cast<std::uint32_t>(samples.size());
    const std::uint32_t profileConnectionCount = closedProfile ? profileRingCount : profileRingCount - 1;
    for (std::uint32_t profileIndex = 0; profileIndex < profileConnectionCount; ++profileIndex)
    {
        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            const std::uint32_t nextProfileIndex = (profileIndex + 1) % profileRingCount;
            const std::uint32_t current = profileIndex * radialSegments + radialIndex;
            const std::uint32_t currentNext = profileIndex * radialSegments + ((radialIndex + 1) % radialSegments);
            const std::uint32_t next = nextProfileIndex * radialSegments + radialIndex;
            const std::uint32_t nextNext = nextProfileIndex * radialSegments + ((radialIndex + 1) % radialSegments);

            meshData.indices.push_back(current);
            meshData.indices.push_back(next);
            meshData.indices.push_back(currentNext);

            meshData.indices.push_back(currentNext);
            meshData.indices.push_back(next);
            meshData.indices.push_back(nextNext);
        }
    }

    const RevolvedProfileSample& startSample = samples.front();
    if (!closedProfile && settings.capStart && startSample.point.x > RadiusEpsilon)
    {
        const float heightFactor = (startSample.point.y - minY) / heightRange;
        const std::uint32_t centerIndex = static_cast<std::uint32_t>(meshData.vertices.size());
        meshData.vertices.push_back(MakeVertex(Vec3(0.0f, startSample.point.y, 0.0f), Vec3(0.0f, -1.0f, 0.0f), heightFactor));

        const std::uint32_t ringBase = static_cast<std::uint32_t>(meshData.vertices.size());
        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            const Vertex& source = meshData.vertices[radialIndex];
            meshData.vertices.push_back(MakeVertex(
                Vec3(source.position.x, source.position.y, source.position.z),
                Vec3(0.0f, -1.0f, 0.0f),
                heightFactor));
        }

        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            meshData.indices.push_back(centerIndex);
            meshData.indices.push_back(ringBase + radialIndex);
            meshData.indices.push_back(ringBase + ((radialIndex + 1) % radialSegments));
        }
    }

    const RevolvedProfileSample& endSample = samples.back();
    if (!closedProfile && settings.capEnd && endSample.point.x > RadiusEpsilon)
    {
        const float heightFactor = (endSample.point.y - minY) / heightRange;
        const std::uint32_t lastRingBase = (profileRingCount - 1) * radialSegments;
        const std::uint32_t centerIndex = static_cast<std::uint32_t>(meshData.vertices.size());
        meshData.vertices.push_back(MakeVertex(Vec3(0.0f, endSample.point.y, 0.0f), Vec3(0.0f, 1.0f, 0.0f), heightFactor));

        const std::uint32_t ringBase = static_cast<std::uint32_t>(meshData.vertices.size());
        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            const Vertex& source = meshData.vertices[lastRingBase + radialIndex];
            meshData.vertices.push_back(MakeVertex(
                Vec3(source.position.x, source.position.y, source.position.z),
                Vec3(0.0f, 1.0f, 0.0f),
                heightFactor));
        }

        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            meshData.indices.push_back(centerIndex);
            meshData.indices.push_back(ringBase + ((radialIndex + 1) % radialSegments));
            meshData.indices.push_back(ringBase + radialIndex);
        }
    }

    return meshData;
}

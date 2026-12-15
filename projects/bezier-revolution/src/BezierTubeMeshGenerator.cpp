#include "BezierTubeMeshGenerator.h"

#include <algorithm>
#include <cmath>

using Math::Vec3;

namespace
{
    const std::vector<BezierSegment>& GetSegments(const BezierTubeSettings& settings)
    {
        static const std::vector<BezierSegment> fallbackSegments = {
            BezierSegment{
                Vec3(-3.0f, -0.8f, -1.5f),
                Vec3(-1.5f, 2.2f, 2.5f),
                Vec3(1.4f, -1.8f, -2.2f),
                Vec3(3.0f, 0.9f, 1.4f)
            }
        };

        return settings.segments.empty() ? fallbackSegments : settings.segments;
    }

    void ResolveSegmentT(
        const BezierTubeSettings& settings,
        float globalT,
        std::size_t& segmentIndex,
        float& localT)
    {
        const std::vector<BezierSegment>& segments = GetSegments(settings);
        const float clampedT = std::clamp(globalT, 0.0f, 1.0f);
        const float scaledT = clampedT * static_cast<float>(segments.size());

        segmentIndex = std::min<std::size_t>(
            static_cast<std::size_t>(scaledT),
            segments.size() - 1);
        localT = scaledT - static_cast<float>(segmentIndex);

        if (clampedT >= 1.0f)
        {
            localT = 1.0f;
        }
    }

    Vec3 ChooseInitialNormal(const Vec3& tangent)
    {
        const Vec3 worldUp(0.0f, 1.0f, 0.0f);
        const Vec3 worldRight(1.0f, 0.0f, 0.0f);

        const float upAlignment = std::abs(Math::Dot(tangent, worldUp));
        const Vec3 reference = upAlignment > 0.95f ? worldRight : worldUp;

        // normal and binormal must be perpendicular to the tangent so that
        // the circular cross section lies on a plane normal to B'(t).
        return Math::Normalize(Math::Cross(reference, tangent), worldRight);
    }

    Vertex MakeTubeVertex(const Vec3& position, const Vec3& normal, float colorT)
    {
        Vertex vertex = {};
        vertex.position = Math::ToFloat3(position);
        vertex.normal = Math::ToFloat3(normal);
        vertex.color = DirectX::XMFLOAT4(
            0.18f + 0.58f * colorT,
            0.72f - 0.22f * colorT,
            0.95f - 0.30f * colorT,
            1.0f);
        return vertex;
    }
}

Vec3 BezierTubeMeshGenerator::EvaluateCubicBezier(const BezierTubeSettings& settings, float t)
{
    std::size_t segmentIndex = 0;
    float localT = 0.0f;
    ResolveSegmentT(settings, t, segmentIndex, localT);
    return EvaluateCubicBezier(GetSegments(settings)[segmentIndex], localT);
}

Vec3 BezierTubeMeshGenerator::EvaluateCubicBezierDerivative(const BezierTubeSettings& settings, float t)
{
    std::size_t segmentIndex = 0;
    float localT = 0.0f;
    ResolveSegmentT(settings, t, segmentIndex, localT);
    return EvaluateCubicBezierDerivative(GetSegments(settings)[segmentIndex], localT);
}

Vec3 BezierTubeMeshGenerator::EvaluateCubicBezier(const BezierSegment& segment, float t)
{
    const float u = 1.0f - t;

    // Cubic Bezier curve:
    // B(t) = (1 - t)^3 P0
    //      + 3(1 - t)^2 t P1
    //      + 3(1 - t)t^2 P2
    //      + t^3 P3
    return (u * u * u) * segment.p0
        + (3.0f * u * u * t) * segment.p1
        + (3.0f * u * t * t) * segment.p2
        + (t * t * t) * segment.p3;
}

Vec3 BezierTubeMeshGenerator::EvaluateCubicBezierDerivative(const BezierSegment& segment, float t)
{
    const float u = 1.0f - t;

    // Parametric derivative:
    // B'(t) = 3(1 - t)^2(P1 - P0)
    //       + 6(1 - t)t(P2 - P1)
    //       + 3t^2(P3 - P2)
    //
    // This derivative is the actual tangent direction used to orient each
    // circular cross section of the 3D tube mesh.
    return (3.0f * u * u) * (segment.p1 - segment.p0)
        + (6.0f * u * t) * (segment.p2 - segment.p1)
        + (3.0f * t * t) * (segment.p3 - segment.p2);
}

BezierTubeMeshData BezierTubeMeshGenerator::Generate(const BezierTubeSettings& settings)
{
    const std::vector<BezierSegment>& segments = GetSegments(settings);
    const std::uint32_t radialSegments = std::max<std::uint32_t>(3, settings.radialSegments);
    const float radius = std::max(settings.tubeRadius, 0.001f);

    BezierTubeMeshData meshData;
    const std::vector<BezierFrame> frames = GenerateFrames(settings);
    const bool closedLoop = settings.closedLoop && frames.size() > 2;

    meshData.vertices.reserve(frames.size() * radialSegments + radialSegments * 2 + 2);
    meshData.indices.reserve((frames.size() + 2) * radialSegments * 6);

    for (const BezierFrame& frame : frames)
    {
        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            const float theta = 2.0f * Math::Pi * static_cast<float>(radialIndex) / static_cast<float>(radialSegments);
            const float cosTheta = std::cos(theta);
            const float sinTheta = std::sin(theta);

            // Circular cross-section vertex:
            // vertex = center + radius * (cos(theta) * N + sin(theta) * B_frame)
            const Vec3 radialDirection = Math::Normalize(cosTheta * frame.normal + sinTheta * frame.binormal);
            const Vec3 position = frame.center + radius * radialDirection;

            meshData.vertices.push_back(MakeTubeVertex(position, radialDirection, frame.t));
        }
    }

    const std::uint32_t ringCount = static_cast<std::uint32_t>(frames.size());
    const std::uint32_t connectionCount = closedLoop ? ringCount : ringCount - 1;
    for (std::uint32_t ringIndex = 0; ringIndex < connectionCount; ++ringIndex)
    {
        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            const std::uint32_t nextRingIndex = (ringIndex + 1) % ringCount;
            const std::uint32_t current = ringIndex * radialSegments + radialIndex;
            const std::uint32_t currentNext = ringIndex * radialSegments + ((radialIndex + 1) % radialSegments);
            const std::uint32_t next = nextRingIndex * radialSegments + radialIndex;
            const std::uint32_t nextNext = nextRingIndex * radialSegments + ((radialIndex + 1) % radialSegments);

            // Two triangles connect each quad between neighboring circular sections.
            meshData.indices.push_back(current);
            meshData.indices.push_back(next);
            meshData.indices.push_back(currentNext);

            meshData.indices.push_back(currentNext);
            meshData.indices.push_back(next);
            meshData.indices.push_back(nextNext);
        }
    }

    if (!closedLoop && settings.capEnds && !frames.empty())
    {
        const BezierFrame& startFrame = frames.front();
        const std::uint32_t startCenterIndex = static_cast<std::uint32_t>(meshData.vertices.size());
        meshData.vertices.push_back(MakeTubeVertex(startFrame.center, startFrame.tangent * -1.0f, 0.0f));

        const std::uint32_t startRingBase = static_cast<std::uint32_t>(meshData.vertices.size());
        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            const Vertex& source = meshData.vertices[radialIndex];
            meshData.vertices.push_back(MakeTubeVertex(
                Vec3(source.position.x, source.position.y, source.position.z),
                startFrame.tangent * -1.0f,
                0.0f));
        }

        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            meshData.indices.push_back(startCenterIndex);
            meshData.indices.push_back(startRingBase + ((radialIndex + 1) % radialSegments));
            meshData.indices.push_back(startRingBase + radialIndex);
        }

        const BezierFrame& endFrame = frames.back();
        const std::uint32_t lastRingBase = (ringCount - 1) * radialSegments;
        const std::uint32_t endCenterIndex = static_cast<std::uint32_t>(meshData.vertices.size());
        meshData.vertices.push_back(MakeTubeVertex(endFrame.center, endFrame.tangent, 1.0f));

        const std::uint32_t endRingBase = static_cast<std::uint32_t>(meshData.vertices.size());
        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            const Vertex& source = meshData.vertices[lastRingBase + radialIndex];
            meshData.vertices.push_back(MakeTubeVertex(
                Vec3(source.position.x, source.position.y, source.position.z),
                endFrame.tangent,
                1.0f));
        }

        for (std::uint32_t radialIndex = 0; radialIndex < radialSegments; ++radialIndex)
        {
            meshData.indices.push_back(endCenterIndex);
            meshData.indices.push_back(endRingBase + radialIndex);
            meshData.indices.push_back(endRingBase + ((radialIndex + 1) % radialSegments));
        }
    }

    (void)segments;

    return meshData;
}

std::vector<BezierFrame> BezierTubeMeshGenerator::GenerateFrames(const BezierTubeSettings& settings)
{
    const std::vector<BezierSegment>& segments = GetSegments(settings);
    const std::uint32_t curveSegments = std::max<std::uint32_t>(1, settings.curveSegments);

    std::vector<BezierFrame> frames;
    frames.reserve(static_cast<std::size_t>(curveSegments) * segments.size() + 1);

    Vec3 previousNormal;
    bool hasPreviousFrame = false;

    for (std::size_t segmentIndex = 0; segmentIndex < segments.size(); ++segmentIndex)
    {
        for (std::uint32_t sampleIndex = 0; sampleIndex <= curveSegments; ++sampleIndex)
        {
            if (segmentIndex > 0 && sampleIndex == 0)
            {
                continue;
            }

            if (settings.closedLoop && segmentIndex == segments.size() - 1 && sampleIndex == curveSegments)
            {
                continue;
            }

            const float localT = static_cast<float>(sampleIndex) / static_cast<float>(curveSegments);
            const float globalT = (static_cast<float>(segmentIndex) + localT) / static_cast<float>(segments.size());
            const Vec3 center = EvaluateCubicBezier(segments[segmentIndex], localT);

            // B'(t) gives the direction in which the current cubic segment moves.
            // Normalizing it creates the tangent axis T of the tube section.
            const Vec3 tangent = Math::Normalize(
                EvaluateCubicBezierDerivative(segments[segmentIndex], localT),
                Vec3(1.0f, 0.0f, 0.0f));

            Vec3 normal;
            if (!hasPreviousFrame)
            {
                normal = ChooseInitialNormal(tangent);
                hasPreviousFrame = true;
            }
            else
            {
                // Move the previous section normal onto the current plane
                // perpendicular to T. This keeps the rings from twisting suddenly
                // across both samples and Bezier segment boundaries.
                normal = previousNormal - tangent * Math::Dot(previousNormal, tangent);
                if (Math::LengthSquared(normal) < Math::Epsilon)
                {
                    normal = ChooseInitialNormal(tangent);
                }
                else
                {
                    normal = Math::Normalize(normal);
                }
            }

            const Vec3 binormal = Math::Normalize(Math::Cross(tangent, normal), Vec3(0.0f, 0.0f, 1.0f));
            previousNormal = normal;

            BezierFrame frame = {};
            frame.t = globalT;
            frame.center = center;
            frame.tangent = tangent;
            frame.normal = normal;
            frame.binormal = binormal;
            frames.push_back(frame);
        }
    }

    return frames;
}

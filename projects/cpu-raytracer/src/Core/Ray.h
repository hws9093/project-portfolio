#pragma once

#include "Math/Vec3.h"

namespace rt
{
class Ray
{
public:
    Vec3 origin;
    Vec3 direction;

    Ray() = default;

    Ray(const Vec3& rayOrigin, const Vec3& rayDirection)
        : origin(rayOrigin), direction(rayDirection)
    {
    }

    Vec3 At(double t) const
    {
        // P(t) = O + tD
        return origin + t * direction;
    }
};
} // namespace rt

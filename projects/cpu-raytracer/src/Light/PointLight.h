#pragma once

#include "Math/Vec3.h"

namespace rt
{
struct PointLight
{
    Vec3 position;
    Vec3 color;
    double intensity;

    PointLight(const Vec3& lightPosition, const Vec3& lightColor, double lightIntensity)
        : position(lightPosition), color(lightColor), intensity(lightIntensity)
    {
    }
};
} // namespace rt

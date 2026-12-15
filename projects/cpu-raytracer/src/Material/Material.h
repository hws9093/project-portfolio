#pragma once

#include <algorithm>

#include "Math/Vec3.h"

namespace rt
{
struct Material
{
    Vec3 baseColor{1.0, 1.0, 1.0};
    double reflectivity = 0.0;
    double diffuseCoefficient = 1.0;
    double ambientCoefficient = 0.08;

    Material() = default;

    Material(const Vec3& color, double reflection, double diffuse, double ambient = 0.08)
        : baseColor(color),
          reflectivity(std::clamp(reflection, 0.0, 1.0)),
          diffuseCoefficient(std::clamp(diffuse, 0.0, 1.0)),
          ambientCoefficient(std::clamp(ambient, 0.0, 1.0))
    {
    }
};
} // namespace rt

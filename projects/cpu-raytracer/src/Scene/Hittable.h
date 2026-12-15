#pragma once

#include "Core/Ray.h"
#include "Scene/HitRecord.h"

namespace rt
{
class Hittable
{
public:
    virtual ~Hittable() = default;

    virtual bool Hit(const Ray& ray, double tMin, double tMax, HitRecord& record) const = 0;
};
} // namespace rt

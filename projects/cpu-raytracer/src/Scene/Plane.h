#pragma once

#include <cmath>
#include <string>

#include "Scene/Hittable.h"

namespace rt
{
class Plane final : public Hittable
{
public:
    Plane(const std::string& planeName, const Vec3& planePoint, const Vec3& planeNormal, const Material& planeMaterial)
        : name(planeName),
          point(planePoint),
          normal(planeNormal.Normalized()),
          material(planeMaterial)
    {
    }

    bool Hit(const Ray& ray, double tMin, double tMax, HitRecord& record) const override
    {
        const double denominator = Vec3::Dot(ray.direction, normal);
        if (std::abs(denominator) < kEpsilon)
        {
            return false;
        }

        // (O + tD - P0) dot N = 0  ->  t = (P0 - O) dot N / (D dot N)
        const double t = Vec3::Dot(point - ray.origin, normal) / denominator;
        if (t <= tMin || t > tMax)
        {
            return false;
        }

        record.t = t;
        record.hitPoint = ray.At(t);
        record.SetFaceNormal(ray, normal);
        record.material = material;
        record.objectName = name;
        record.objectType = "Plane";
        record.sphereDebug = SphereQuadraticDebug{};
        return true;
    }

private:
    std::string name;
    Vec3 point;
    Vec3 normal;
    Material material;
};
} // namespace rt

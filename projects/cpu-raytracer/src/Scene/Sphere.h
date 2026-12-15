#pragma once

#include <cmath>
#include <string>

#include "Scene/Hittable.h"

namespace rt
{
class Sphere final : public Hittable
{
public:
    Sphere(const std::string& sphereName, const Vec3& sphereCenter, double sphereRadius, const Material& sphereMaterial)
        : name(sphereName),
          center(sphereCenter),
          radius(sphereRadius),
          material(sphereMaterial)
    {
    }

    bool Hit(const Ray& ray, double tMin, double tMax, HitRecord& record) const override
    {
        const Vec3 oc = ray.origin - center;

        // Substitute P(t) = O + tD into |P - C|^2 = r^2.
        const double a = Vec3::Dot(ray.direction, ray.direction);
        const double b = 2.0 * Vec3::Dot(oc, ray.direction);
        const double c = Vec3::Dot(oc, oc) - radius * radius;
        const double discriminant = b * b - 4.0 * a * c;

        if (std::abs(a) < kEpsilon || discriminant < 0.0)
        {
            return false;
        }

        const double sqrtDiscriminant = std::sqrt(discriminant);
        const double denominator = 2.0 * a;

        double root = (-b - sqrtDiscriminant) / denominator;
        if (root <= tMin || root > tMax)
        {
            root = (-b + sqrtDiscriminant) / denominator;
            if (root <= tMin || root > tMax)
            {
                return false;
            }
        }

        record.t = root;
        record.hitPoint = ray.At(record.t);
        const Vec3 outwardNormal = (record.hitPoint - center).Normalized();
        record.SetFaceNormal(ray, outwardNormal);
        record.material = material;
        record.objectName = name;
        record.objectType = "Sphere";
        record.sphereDebug = SphereQuadraticDebug{true, a, b, c, discriminant};
        return true;
    }

private:
    std::string name;
    Vec3 center;
    double radius;
    Material material;
};
} // namespace rt

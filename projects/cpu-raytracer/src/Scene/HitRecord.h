#pragma once

#include <string>

#include "Core/Ray.h"
#include "Material/Material.h"
#include "Math/Vec3.h"

namespace rt
{
struct SphereQuadraticDebug
{
    bool hasData = false;
    double a = 0.0;
    double b = 0.0;
    double c = 0.0;
    double discriminant = 0.0;
};

struct HitRecord
{
    double t = 0.0;
    Vec3 hitPoint;
    Vec3 normal;
    Material material;
    std::string objectName;
    std::string objectType;
    bool frontFace = true;
    SphereQuadraticDebug sphereDebug;

    void SetFaceNormal(const Ray& ray, const Vec3& outwardNormal)
    {
        frontFace = Vec3::Dot(ray.direction, outwardNormal) < 0.0;
        normal = frontFace ? outwardNormal : -outwardNormal;
    }
};
} // namespace rt

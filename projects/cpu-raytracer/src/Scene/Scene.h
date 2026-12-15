#pragma once

#include <memory>
#include <vector>

#include "Light/PointLight.h"
#include "Scene/Hittable.h"

namespace rt
{
class Scene
{
public:
    void AddObject(std::unique_ptr<Hittable> object)
    {
        objects.push_back(std::move(object));
    }

    void AddLight(const PointLight& light)
    {
        lights.push_back(light);
    }

    bool Hit(const Ray& ray, double tMin, double tMax, HitRecord& closestRecord) const
    {
        HitRecord tempRecord;
        bool hitAnything = false;
        double closestSoFar = tMax;

        for (const auto& object : objects)
        {
            if (object && object->Hit(ray, tMin, closestSoFar, tempRecord))
            {
                hitAnything = true;
                closestSoFar = tempRecord.t;
                closestRecord = tempRecord;
            }
        }

        return hitAnything;
    }

    const std::vector<PointLight>& GetLights() const
    {
        return lights;
    }

private:
    std::vector<std::unique_ptr<Hittable>> objects;
    std::vector<PointLight> lights;
};
} // namespace rt

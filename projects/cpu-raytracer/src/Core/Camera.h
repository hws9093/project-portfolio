#pragma once

#include "Core/Ray.h"
#include "Math/Vec3.h"

namespace rt
{
class Camera
{
public:
    Camera(const Vec3& position, const Vec3& lookAt, const Vec3& worldUp, double verticalFovDegrees, double aspectRatio)
        : origin(position)
    {
        const double theta = DegreesToRadians(verticalFovDegrees);
        viewportHalfHeight = std::tan(theta / 2.0);
        viewportHalfWidth = aspectRatio * viewportHalfHeight;

        forward = (lookAt - position).Normalized();
        right = Vec3::Cross(forward, worldUp).Normalized();
        if (right.NearZero())
        {
            right = Vec3(1.0, 0.0, 0.0);
        }

        up = Vec3::Cross(right, forward).Normalized();
    }

    Ray GetRay(double u, double v) const
    {
        const double horizontalOffset = (2.0 * u - 1.0) * viewportHalfWidth;
        const double verticalOffset = (1.0 - 2.0 * v) * viewportHalfHeight;
        const Vec3 direction = (forward + horizontalOffset * right + verticalOffset * up).Normalized();
        return Ray(origin, direction);
    }

private:
    Vec3 origin;
    Vec3 forward;
    Vec3 right;
    Vec3 up;
    double viewportHalfWidth = 1.0;
    double viewportHalfHeight = 1.0;
};
} // namespace rt

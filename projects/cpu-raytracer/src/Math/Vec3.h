#pragma once

#include <algorithm>
#include <cmath>
#include <ostream>

namespace rt
{
constexpr double kPi = 3.14159265358979323846;
constexpr double kEpsilon = 1.0e-4;

class Vec3
{
public:
    double x;
    double y;
    double z;

    constexpr Vec3() : x(0.0), y(0.0), z(0.0) {}
    constexpr Vec3(double xValue, double yValue, double zValue)
        : x(xValue), y(yValue), z(zValue)
    {
    }

    constexpr Vec3 operator-() const
    {
        return Vec3(-x, -y, -z);
    }

    constexpr Vec3 operator+(const Vec3& other) const
    {
        return Vec3(x + other.x, y + other.y, z + other.z);
    }

    constexpr Vec3 operator-(const Vec3& other) const
    {
        return Vec3(x - other.x, y - other.y, z - other.z);
    }

    constexpr Vec3 operator*(double scalar) const
    {
        return Vec3(x * scalar, y * scalar, z * scalar);
    }

    constexpr Vec3 operator*(const Vec3& other) const
    {
        return Vec3(x * other.x, y * other.y, z * other.z);
    }

    constexpr Vec3 operator/(double scalar) const
    {
        return Vec3(x / scalar, y / scalar, z / scalar);
    }

    Vec3& operator+=(const Vec3& other)
    {
        x += other.x;
        y += other.y;
        z += other.z;
        return *this;
    }

    Vec3& operator-=(const Vec3& other)
    {
        x -= other.x;
        y -= other.y;
        z -= other.z;
        return *this;
    }

    Vec3& operator*=(double scalar)
    {
        x *= scalar;
        y *= scalar;
        z *= scalar;
        return *this;
    }

    Vec3& operator/=(double scalar)
    {
        x /= scalar;
        y /= scalar;
        z /= scalar;
        return *this;
    }

    double LengthSquared() const
    {
        return Dot(*this, *this);
    }

    double Length() const
    {
        return std::sqrt(LengthSquared());
    }

    Vec3 Normalized() const
    {
        const double length = Length();
        if (length < kEpsilon)
        {
            return Vec3(0.0, 0.0, 0.0);
        }

        return *this / length;
    }

    bool NearZero() const
    {
        return std::abs(x) < kEpsilon && std::abs(y) < kEpsilon && std::abs(z) < kEpsilon;
    }

    static double Dot(const Vec3& left, const Vec3& right)
    {
        return left.x * right.x + left.y * right.y + left.z * right.z;
    }

    static Vec3 Cross(const Vec3& left, const Vec3& right)
    {
        return Vec3(
            left.y * right.z - left.z * right.y,
            left.z * right.x - left.x * right.z,
            left.x * right.y - left.y * right.x);
    }
};

inline Vec3 operator*(double scalar, const Vec3& vector)
{
    return vector * scalar;
}

inline Vec3 Clamp(const Vec3& value, double minValue = 0.0, double maxValue = 1.0)
{
    return Vec3(
        std::clamp(value.x, minValue, maxValue),
        std::clamp(value.y, minValue, maxValue),
        std::clamp(value.z, minValue, maxValue));
}

inline Vec3 Reflect(const Vec3& incomingDirection, const Vec3& normal)
{
    return incomingDirection - 2.0 * Vec3::Dot(incomingDirection, normal) * normal;
}

inline double DegreesToRadians(double degrees)
{
    return degrees * kPi / 180.0;
}

inline std::ostream& operator<<(std::ostream& out, const Vec3& value)
{
    out << "(" << value.x << ", " << value.y << ", " << value.z << ")";
    return out;
}
} // namespace rt

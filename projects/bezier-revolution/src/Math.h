#pragma once

#include <DirectXMath.h>
#include <cmath>

namespace Math
{
    constexpr float Pi = 3.14159265358979323846f;
    constexpr float Epsilon = 1.0e-6f;

    struct Vec2
    {
        float x = 0.0f;
        float y = 0.0f;

        Vec2() = default;

        Vec2(float xValue, float yValue)
            : x(xValue), y(yValue)
        {
        }
    };

    struct Vec3
    {
        float x = 0.0f;
        float y = 0.0f;
        float z = 0.0f;

        Vec3() = default;

        Vec3(float xValue, float yValue, float zValue)
            : x(xValue), y(yValue), z(zValue)
        {
        }
    };

    inline Vec2 operator+(const Vec2& lhs, const Vec2& rhs)
    {
        return Vec2(lhs.x + rhs.x, lhs.y + rhs.y);
    }

    inline Vec2 operator-(const Vec2& lhs, const Vec2& rhs)
    {
        return Vec2(lhs.x - rhs.x, lhs.y - rhs.y);
    }

    inline Vec2 operator*(const Vec2& value, float scalar)
    {
        return Vec2(value.x * scalar, value.y * scalar);
    }

    inline Vec2 operator*(float scalar, const Vec2& value)
    {
        return value * scalar;
    }

    inline Vec2 operator/(const Vec2& value, float scalar)
    {
        return Vec2(value.x / scalar, value.y / scalar);
    }

    inline Vec3 operator+(const Vec3& lhs, const Vec3& rhs)
    {
        return Vec3(lhs.x + rhs.x, lhs.y + rhs.y, lhs.z + rhs.z);
    }

    inline Vec3 operator-(const Vec3& lhs, const Vec3& rhs)
    {
        return Vec3(lhs.x - rhs.x, lhs.y - rhs.y, lhs.z - rhs.z);
    }

    inline Vec3 operator*(const Vec3& value, float scalar)
    {
        return Vec3(value.x * scalar, value.y * scalar, value.z * scalar);
    }

    inline Vec3 operator*(float scalar, const Vec3& value)
    {
        return value * scalar;
    }

    inline Vec3 operator/(const Vec3& value, float scalar)
    {
        return Vec3(value.x / scalar, value.y / scalar, value.z / scalar);
    }

    inline float Dot(const Vec3& lhs, const Vec3& rhs)
    {
        return lhs.x * rhs.x + lhs.y * rhs.y + lhs.z * rhs.z;
    }

    inline float Dot(const Vec2& lhs, const Vec2& rhs)
    {
        return lhs.x * rhs.x + lhs.y * rhs.y;
    }

    inline Vec3 Cross(const Vec3& lhs, const Vec3& rhs)
    {
        return Vec3(
            lhs.y * rhs.z - lhs.z * rhs.y,
            lhs.z * rhs.x - lhs.x * rhs.z,
            lhs.x * rhs.y - lhs.y * rhs.x);
    }

    inline float LengthSquared(const Vec3& value)
    {
        return Dot(value, value);
    }

    inline float LengthSquared(const Vec2& value)
    {
        return Dot(value, value);
    }

    inline float Length(const Vec3& value)
    {
        return std::sqrt(LengthSquared(value));
    }

    inline float Length(const Vec2& value)
    {
        return std::sqrt(LengthSquared(value));
    }

    inline Vec2 Normalize(const Vec2& value, const Vec2& fallback = Vec2(1.0f, 0.0f))
    {
        const float length = Length(value);
        if (length < Epsilon)
        {
            return fallback;
        }

        return value / length;
    }

    inline Vec3 Normalize(const Vec3& value, const Vec3& fallback = Vec3(1.0f, 0.0f, 0.0f))
    {
        const float length = Length(value);
        if (length < Epsilon)
        {
            return fallback;
        }

        return value / length;
    }

    inline DirectX::XMFLOAT3 ToFloat3(const Vec3& value)
    {
        return DirectX::XMFLOAT3(value.x, value.y, value.z);
    }
}

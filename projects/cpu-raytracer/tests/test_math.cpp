#include <cmath>
#include <iostream>
#include <limits>
#include <memory>
#include <stdexcept>

#include "Core/Ray.h"
#include "Core/Renderer.h"
#include "Material/Material.h"
#include "Scene/Plane.h"
#include "Scene/Scene.h"
#include "Scene/Sphere.h"

using namespace rt;

namespace
{
void ExpectNear(double actual, double expected, double tolerance, const char* message)
{
    if (std::abs(actual - expected) > tolerance)
    {
        throw std::runtime_error(message);
    }
}

void ExpectVecNear(const Vec3& actual, const Vec3& expected, double tolerance, const char* message)
{
    ExpectNear(actual.x, expected.x, tolerance, message);
    ExpectNear(actual.y, expected.y, tolerance, message);
    ExpectNear(actual.z, expected.z, tolerance, message);
}

void TestVec3()
{
    const Vec3 a(1.0, 2.0, 3.0);
    const Vec3 b(4.0, -2.0, 0.5);

    ExpectVecNear(a + b, Vec3(5.0, 0.0, 3.5), 1.0e-9, "Vec3 addition failed.");
    ExpectVecNear(a - b, Vec3(-3.0, 4.0, 2.5), 1.0e-9, "Vec3 subtraction failed.");
    ExpectNear(Vec3::Dot(a, b), 1.5, 1.0e-9, "Vec3 dot product failed.");
    ExpectNear(Vec3(3.0, 4.0, 0.0).Length(), 5.0, 1.0e-9, "Vec3 length failed.");
    ExpectVecNear(Vec3(0.0, 3.0, 4.0).Normalized(), Vec3(0.0, 0.6, 0.8), 1.0e-9, "Vec3 normalization failed.");
    ExpectVecNear(Vec3(0.0, 0.0, 0.0).Normalized(), Vec3(0.0, 0.0, 0.0), 1.0e-9, "Zero vector normalization failed.");
}

void TestRay()
{
    const Ray ray(Vec3(1.0, 2.0, 3.0), Vec3(0.0, 0.0, -2.0));
    ExpectVecNear(ray.At(2.5), Vec3(1.0, 2.0, -2.0), 1.0e-9, "Ray At(t) failed.");
}

void TestSphere()
{
    const Material material(Vec3(1.0, 0.0, 0.0), 0.0, 1.0);
    HitRecord record;

    const Sphere frontSphere("front", Vec3(0.0, 0.0, -5.0), 1.0, material);
    const Ray forwardRay(Vec3(0.0, 0.0, 0.0), Vec3(0.0, 0.0, -1.0));
    if (!frontSphere.Hit(forwardRay, kEpsilon, 100.0, record))
    {
        throw std::runtime_error("Sphere front hit failed.");
    }
    ExpectNear(record.t, 4.0, 1.0e-9, "Sphere front hit t failed.");

    const Sphere tangentSphere("tangent", Vec3(1.0, 0.0, -5.0), 1.0, material);
    if (!tangentSphere.Hit(forwardRay, kEpsilon, 100.0, record))
    {
        throw std::runtime_error("Sphere tangent hit failed.");
    }
    ExpectNear(record.t, 5.0, 1.0e-9, "Sphere tangent t failed.");
    ExpectNear(record.sphereDebug.discriminant, 0.0, 1.0e-9, "Sphere tangent discriminant failed.");

    const Sphere missSphere("miss", Vec3(3.0, 0.0, -5.0), 1.0, material);
    if (missSphere.Hit(forwardRay, kEpsilon, 100.0, record))
    {
        throw std::runtime_error("Sphere miss test failed.");
    }

    const Sphere behindSphere("behind", Vec3(0.0, 0.0, 5.0), 1.0, material);
    if (behindSphere.Hit(forwardRay, kEpsilon, 100.0, record))
    {
        throw std::runtime_error("Sphere behind-camera test failed.");
    }
}

void TestPlane()
{
    const Material material(Vec3(0.5, 0.5, 0.5), 0.0, 1.0);
    const Plane plane("floor", Vec3(0.0, -1.0, 0.0), Vec3(0.0, 1.0, 0.0), material);

    HitRecord record;
    const Ray downwardRay(Vec3(0.0, 0.0, 0.0), Vec3(0.0, -1.0, 0.0));
    if (!plane.Hit(downwardRay, kEpsilon, 100.0, record))
    {
        throw std::runtime_error("Plane normal hit failed.");
    }
    ExpectNear(record.t, 1.0, 1.0e-9, "Plane hit t failed.");

    const Ray parallelRay(Vec3(0.0, 0.0, 0.0), Vec3(1.0, 0.0, 0.0));
    if (plane.Hit(parallelRay, kEpsilon, 100.0, record))
    {
        throw std::runtime_error("Plane parallel test failed.");
    }

    const Plane epsilonPlane("epsilon", Vec3(0.0, -kEpsilon, 0.0), Vec3(0.0, 1.0, 0.0), material);
    if (epsilonPlane.Hit(downwardRay, kEpsilon, 100.0, record))
    {
        throw std::runtime_error("Plane tMin boundary test failed.");
    }
}

void TestReflection()
{
    const Vec3 incoming = Vec3(1.0, -1.0, 0.0).Normalized();
    const Vec3 normal(0.0, 1.0, 0.0);
    const Vec3 reflected = Renderer::Reflect(incoming, normal);
    ExpectVecNear(reflected, Vec3(1.0, 1.0, 0.0).Normalized(), 1.0e-9, "Reflection vector failed.");
}

void TestSceneClosestHitAndShadowRange()
{
    const Material material(Vec3(1.0, 1.0, 1.0), 0.0, 1.0);
    Scene scene;
    scene.AddObject(std::make_unique<Sphere>("far", Vec3(0.0, 0.0, -6.0), 1.0, material));
    scene.AddObject(std::make_unique<Sphere>("near", Vec3(0.0, 0.0, -3.0), 1.0, material));

    HitRecord record;
    const Ray ray(Vec3(0.0, 0.0, 0.0), Vec3(0.0, 0.0, -1.0));
    if (!scene.Hit(ray, kEpsilon, std::numeric_limits<double>::infinity(), record))
    {
        throw std::runtime_error("Scene closest hit failed.");
    }
    if (record.objectName != "near")
    {
        throw std::runtime_error("Scene did not select the closest positive t.");
    }

    Scene behindLightScene;
    behindLightScene.AddObject(std::make_unique<Sphere>("behind_light", Vec3(0.0, 0.0, -5.0), 0.5, material));
    if (behindLightScene.Hit(ray, kEpsilon, 3.0 - kEpsilon, record))
    {
        throw std::runtime_error("Shadow range test failed for object behind the light.");
    }

    Scene blockerScene;
    blockerScene.AddObject(std::make_unique<Sphere>("blocker", Vec3(0.0, 0.0, -2.0), 0.5, material));
    if (!blockerScene.Hit(ray, kEpsilon, 3.0 - kEpsilon, record))
    {
        throw std::runtime_error("Shadow range test failed for blocker before the light.");
    }
}
} // namespace

int main()
{
    try
    {
        TestVec3();
        TestRay();
        TestSphere();
        TestPlane();
        TestReflection();
        TestSceneClosestHitAndShadowRange();
        std::cout << "All math tests passed.\n";
        return 0;
    }
    catch (const std::exception& exception)
    {
        std::cerr << "Test failed: " << exception.what() << "\n";
        return 1;
    }
}

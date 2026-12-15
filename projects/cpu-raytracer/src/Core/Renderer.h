#pragma once

#include <algorithm>
#include <chrono>
#include <filesystem>
#include <fstream>
#include <iomanip>
#include <iostream>
#include <limits>
#include <random>
#include <stdexcept>
#include <string>
#include <vector>

#include "Core/Camera.h"
#include "Scene/Scene.h"

namespace rt
{
struct RenderSettings
{
    int width = 800;
    int height = 450;
    int samplesPerPixel = 4;
    int maxDepth = 3;
    unsigned int randomSeed = 1337;
    std::string outputFile = "output/render.ppm";
    bool debugPixel = false;
    int debugX = 0;
    int debugY = 0;
};

struct RenderResult
{
    int width = 0;
    int height = 0;
    int samplesPerPixel = 0;
    int maxDepth = 0;
    double renderTimeSeconds = 0.0;
    std::string outputFile;
    std::string previewFile;
};

struct DebugContext
{
    bool enabled = false;
    std::ostream* out = nullptr;
};

class Renderer
{
public:
    RenderResult Render(const Scene& scene, const Camera& camera, const RenderSettings& settings, std::ostream& debugOut = std::cout) const
    {
        if (settings.width <= 0 || settings.height <= 0)
        {
            throw std::runtime_error("Width and height must be positive.");
        }
        if (settings.samplesPerPixel <= 0)
        {
            throw std::runtime_error("samplesPerPixel must be positive.");
        }

        std::vector<Vec3> frameBuffer(static_cast<size_t>(settings.width) * static_cast<size_t>(settings.height));
        std::mt19937 randomEngine(settings.randomSeed);
        std::uniform_real_distribution<double> jitter(0.0, 1.0);

        const auto startTime = std::chrono::steady_clock::now();

        for (int y = 0; y < settings.height; ++y)
        {
            for (int x = 0; x < settings.width; ++x)
            {
                Vec3 accumulatedColor;
                for (int sample = 0; sample < settings.samplesPerPixel; ++sample)
                {
                    double offsetX = 0.5;
                    double offsetY = 0.5;

                    if (settings.samplesPerPixel > 1)
                    {
                        offsetX = jitter(randomEngine);
                        offsetY = jitter(randomEngine);
                    }

                    const bool isDebugSample = settings.debugPixel && x == settings.debugX && y == settings.debugY && sample == 0;
                    if (isDebugSample)
                    {
                        offsetX = 0.5;
                        offsetY = 0.5;
                    }

                    const double u = (static_cast<double>(x) + offsetX) / static_cast<double>(settings.width);
                    const double v = (static_cast<double>(y) + offsetY) / static_cast<double>(settings.height);
                    const Ray primaryRay = camera.GetRay(u, v);

                    DebugContext debugContext;
                    if (isDebugSample)
                    {
                        debugContext.enabled = true;
                        debugContext.out = &debugOut;
                        debugOut << "===== Math Debug Pixel (" << x << ", " << y << ") =====\n";
                        debugOut << "Ray Origin: " << primaryRay.origin << "\n";
                        debugOut << "Ray Direction: " << primaryRay.direction << "\n";
                    }

                    accumulatedColor += TraceRay(primaryRay, scene, 0, settings.maxDepth, &debugContext);
                }

                frameBuffer[static_cast<size_t>(y) * static_cast<size_t>(settings.width) + static_cast<size_t>(x)] =
                    Clamp(accumulatedColor / static_cast<double>(settings.samplesPerPixel));
            }
        }

        SaveAsPpm(settings.outputFile, frameBuffer, settings.width, settings.height);
        const std::string previewFile = ReplaceExtension(settings.outputFile, ".bmp");
        SaveAsBmp(previewFile, frameBuffer, settings.width, settings.height);

        const auto endTime = std::chrono::steady_clock::now();
        const std::chrono::duration<double> elapsed = endTime - startTime;

        return RenderResult{
            settings.width,
            settings.height,
            settings.samplesPerPixel,
            settings.maxDepth,
            elapsed.count(),
            settings.outputFile,
            previewFile};
    }

    static Vec3 Reflect(const Vec3& incomingDirection, const Vec3& normal)
    {
        return rt::Reflect(incomingDirection.Normalized(), normal.Normalized()).Normalized();
    }

private:
    Vec3 TraceRay(const Ray& ray, const Scene& scene, int depth, int maxDepth, DebugContext* debugContext) const
    {
        HitRecord hitRecord;
        if (!scene.Hit(ray, kEpsilon, std::numeric_limits<double>::infinity(), hitRecord))
        {
            if (debugContext && debugContext->enabled && debugContext->out)
            {
                *debugContext->out << "[Depth " << depth << "] Hit Object: none\n";
            }
            return BackgroundColor(ray);
        }

        if (debugContext && debugContext->enabled && debugContext->out)
        {
            *debugContext->out << "[Depth " << depth << "] Hit Object: "
                               << hitRecord.objectName << " (" << hitRecord.objectType << ")\n";
            if (hitRecord.sphereDebug.hasData)
            {
                *debugContext->out << "Sphere quadratic a: " << hitRecord.sphereDebug.a << "\n";
                *debugContext->out << "Sphere quadratic b: " << hitRecord.sphereDebug.b << "\n";
                *debugContext->out << "Sphere quadratic c: " << hitRecord.sphereDebug.c << "\n";
                *debugContext->out << "Sphere discriminant: " << hitRecord.sphereDebug.discriminant << "\n";
            }
            *debugContext->out << "Selected t: " << hitRecord.t << "\n";
            *debugContext->out << "Hit Point: " << hitRecord.hitPoint << "\n";
            *debugContext->out << "Normal Vector: " << hitRecord.normal << "\n";
        }

        const Vec3 localColor = CalculateLighting(scene, hitRecord, debugContext);
        const double reflectivity = std::clamp(hitRecord.material.reflectivity, 0.0, 1.0);

        if (reflectivity <= 0.0 || depth >= maxDepth)
        {
            return localColor;
        }

        const Vec3 reflectionDirection = Reflect(ray.direction, hitRecord.normal);
        const Vec3 reflectionOrigin = hitRecord.hitPoint + hitRecord.normal * kEpsilon;
        const Ray reflectionRay(reflectionOrigin, reflectionDirection);

        if (debugContext && debugContext->enabled && debugContext->out)
        {
            *debugContext->out << "Incoming Direction: " << ray.direction.Normalized() << "\n";
            *debugContext->out << "Reflection Direction: " << reflectionDirection << "\n";
            *debugContext->out << "Current Depth: " << depth << "\n";
        }

        const Vec3 reflectedColor = TraceRay(reflectionRay, scene, depth + 1, maxDepth, debugContext);
        return (1.0 - reflectivity) * localColor + reflectivity * reflectedColor;
    }

    Vec3 CalculateLighting(const Scene& scene, const HitRecord& hitRecord, DebugContext* debugContext) const
    {
        Vec3 color = hitRecord.material.baseColor * hitRecord.material.ambientCoefficient;

        for (const PointLight& light : scene.GetLights())
        {
            const Vec3 toLight = light.position - hitRecord.hitPoint;
            const double lightDistance = toLight.Length();
            if (lightDistance < kEpsilon)
            {
                continue;
            }

            const Vec3 lightDirection = toLight / lightDistance;
            const double nDotL = Vec3::Dot(hitRecord.normal, lightDirection);
            const double lambertBrightness = std::max(0.0, nDotL);
            bool inShadow = false;
            if (lambertBrightness > 0.0)
            {
                inShadow = IsInShadow(scene, hitRecord.hitPoint, hitRecord.normal, lightDirection, lightDistance);
            }
            const double visibleBrightness = inShadow ? 0.0 : lambertBrightness;

            if (debugContext && debugContext->enabled && debugContext->out)
            {
                *debugContext->out << "Light Direction: " << lightDirection << "\n";
                *debugContext->out << "N dot L: " << nDotL << "\n";
                *debugContext->out << "Calculated Brightness: " << visibleBrightness << "\n";
                *debugContext->out << "In Shadow: " << (inShadow ? "true" : "false") << "\n";
            }

            color += hitRecord.material.baseColor *
                     light.color *
                     (visibleBrightness * light.intensity * hitRecord.material.diffuseCoefficient);
        }

        return Clamp(color);
    }

    bool IsInShadow(
        const Scene& scene,
        const Vec3& hitPoint,
        const Vec3& normal,
        const Vec3& lightDirection,
        double lightDistance) const
    {
        if (lightDistance <= kEpsilon)
        {
            return false;
        }

        const Ray shadowRay(hitPoint + normal * kEpsilon, lightDirection);
        HitRecord shadowHit;
        return scene.Hit(shadowRay, kEpsilon, lightDistance - kEpsilon, shadowHit);
    }

    Vec3 BackgroundColor(const Ray& ray) const
    {
        const Vec3 unitDirection = ray.direction.Normalized();
        const double t = 0.5 * (unitDirection.y + 1.0);
        return (1.0 - t) * Vec3(0.04, 0.05, 0.07) + t * Vec3(0.45, 0.65, 0.95);
    }

    void SaveAsPpm(const std::string& outputFile, const std::vector<Vec3>& frameBuffer, int width, int height) const
    {
        const std::filesystem::path outputPath(outputFile);
        const std::filesystem::path parentPath = outputPath.parent_path();
        if (!parentPath.empty())
        {
            std::filesystem::create_directories(parentPath);
        }

        std::ofstream file(outputFile, std::ios::out | std::ios::trunc);
        if (!file)
        {
            throw std::runtime_error("Failed to open output file: " + outputFile);
        }

        file << "P3\n";
        file << width << " " << height << "\n";
        file << "255\n";

        for (const Vec3& pixelColor : frameBuffer)
        {
            const Vec3 clampedColor = Clamp(pixelColor);
            const int r = static_cast<int>(255.999 * clampedColor.x);
            const int g = static_cast<int>(255.999 * clampedColor.y);
            const int b = static_cast<int>(255.999 * clampedColor.z);
            file << r << ' ' << g << ' ' << b << '\n';
        }

        if (!file)
        {
            throw std::runtime_error("Failed while writing output file: " + outputFile);
        }
    }

    std::string ReplaceExtension(const std::string& filePath, const std::string& extension) const
    {
        std::filesystem::path path(filePath);
        path.replace_extension(extension);
        return path.string();
    }

    void WriteLittleEndianUInt16(std::ofstream& file, unsigned int value) const
    {
        file.put(static_cast<char>(value & 0xFF));
        file.put(static_cast<char>((value >> 8) & 0xFF));
    }

    void WriteLittleEndianUInt32(std::ofstream& file, unsigned int value) const
    {
        file.put(static_cast<char>(value & 0xFF));
        file.put(static_cast<char>((value >> 8) & 0xFF));
        file.put(static_cast<char>((value >> 16) & 0xFF));
        file.put(static_cast<char>((value >> 24) & 0xFF));
    }

    void SaveAsBmp(const std::string& outputFile, const std::vector<Vec3>& frameBuffer, int width, int height) const
    {
        const std::filesystem::path outputPath(outputFile);
        const std::filesystem::path parentPath = outputPath.parent_path();
        if (!parentPath.empty())
        {
            std::filesystem::create_directories(parentPath);
        }

        std::ofstream file(outputFile, std::ios::out | std::ios::binary | std::ios::trunc);
        if (!file)
        {
            throw std::runtime_error("Failed to open BMP output file: " + outputFile);
        }

        const int bytesPerPixel = 3;
        const int rowStride = width * bytesPerPixel;
        const int paddedRowStride = (rowStride + 3) & ~3;
        const int pixelDataSize = paddedRowStride * height;
        const int fileHeaderSize = 14;
        const int dibHeaderSize = 40;
        const int fileSize = fileHeaderSize + dibHeaderSize + pixelDataSize;

        file.put('B');
        file.put('M');
        WriteLittleEndianUInt32(file, static_cast<unsigned int>(fileSize));
        WriteLittleEndianUInt16(file, 0);
        WriteLittleEndianUInt16(file, 0);
        WriteLittleEndianUInt32(file, static_cast<unsigned int>(fileHeaderSize + dibHeaderSize));

        WriteLittleEndianUInt32(file, static_cast<unsigned int>(dibHeaderSize));
        WriteLittleEndianUInt32(file, static_cast<unsigned int>(width));
        WriteLittleEndianUInt32(file, static_cast<unsigned int>(height));
        WriteLittleEndianUInt16(file, 1);
        WriteLittleEndianUInt16(file, 24);
        WriteLittleEndianUInt32(file, 0);
        WriteLittleEndianUInt32(file, static_cast<unsigned int>(pixelDataSize));
        WriteLittleEndianUInt32(file, 2835);
        WriteLittleEndianUInt32(file, 2835);
        WriteLittleEndianUInt32(file, 0);
        WriteLittleEndianUInt32(file, 0);

        const std::vector<unsigned char> padding(static_cast<size_t>(paddedRowStride - rowStride), 0);
        for (int y = height - 1; y >= 0; --y)
        {
            for (int x = 0; x < width; ++x)
            {
                const Vec3 color = Clamp(frameBuffer[static_cast<size_t>(y) * static_cast<size_t>(width) + static_cast<size_t>(x)]);
                const unsigned char r = static_cast<unsigned char>(255.999 * color.x);
                const unsigned char g = static_cast<unsigned char>(255.999 * color.y);
                const unsigned char b = static_cast<unsigned char>(255.999 * color.z);
                file.put(static_cast<char>(b));
                file.put(static_cast<char>(g));
                file.put(static_cast<char>(r));
            }

            if (!padding.empty())
            {
                file.write(reinterpret_cast<const char*>(padding.data()), static_cast<std::streamsize>(padding.size()));
            }
        }

        if (!file)
        {
            throw std::runtime_error("Failed while writing BMP output file: " + outputFile);
        }
    }
};
} // namespace rt

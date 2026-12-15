#include <filesystem>
#include <fstream>
#include <iomanip>
#include <iostream>
#include <memory>
#include <sstream>
#include <stdexcept>
#include <string>
#include <utility>
#include <vector>

#include "Core/Camera.h"
#include "Core/Renderer.h"
#include "Material/Material.h"
#include "Scene/Plane.h"
#include "Scene/Scene.h"
#include "Scene/Sphere.h"

using namespace rt;

namespace
{
struct ProgramOptions
{
    RenderSettings settings;
    bool showHelp = false;
    bool debugCenter = false;
    std::string experiment;
};

struct ExperimentRow
{
    std::string experiment;
    std::string type;
    std::string value;
    int width = 0;
    int height = 0;
    long long pixels = 0;
    double renderTimeSeconds = 0.0;
    std::string outputFile;
};

int ParseInt(const std::string& text, const std::string& optionName)
{
    size_t parsedCharacters = 0;
    int value = 0;
    try
    {
        value = std::stoi(text, &parsedCharacters);
    }
    catch (const std::exception&)
    {
        throw std::runtime_error("Invalid integer for " + optionName + ": " + text);
    }

    if (parsedCharacters != text.size())
    {
        throw std::runtime_error("Invalid integer for " + optionName + ": " + text);
    }

    return value;
}

unsigned int ParseUnsignedInt(const std::string& text, const std::string& optionName)
{
    size_t parsedCharacters = 0;
    unsigned long value = 0;
    try
    {
        value = std::stoul(text, &parsedCharacters);
    }
    catch (const std::exception&)
    {
        throw std::runtime_error("Invalid unsigned integer for " + optionName + ": " + text);
    }

    if (parsedCharacters != text.size())
    {
        throw std::runtime_error("Invalid unsigned integer for " + optionName + ": " + text);
    }

    return static_cast<unsigned int>(value);
}

bool IsSupportedSpp(int samplesPerPixel)
{
    return samplesPerPixel == 1 || samplesPerPixel == 4 || samplesPerPixel == 16 || samplesPerPixel == 64;
}

bool IsSupportedExperiment(const std::string& experiment)
{
    return experiment == "depth" || experiment == "spp" || experiment == "resolution" || experiment == "all";
}

std::string RequireValue(int& index, int argc, char* argv[], const std::string& optionName)
{
    if (index + 1 >= argc)
    {
        throw std::runtime_error("Missing value after " + optionName);
    }

    ++index;
    return argv[index];
}

ProgramOptions ParseArguments(int argc, char* argv[])
{
    ProgramOptions options;

    for (int i = 1; i < argc; ++i)
    {
        const std::string arg = argv[i];

        if (arg == "--help" || arg == "-h")
        {
            options.showHelp = true;
        }
        else if (arg == "--width")
        {
            options.settings.width = ParseInt(RequireValue(i, argc, argv, arg), arg);
        }
        else if (arg == "--height")
        {
            options.settings.height = ParseInt(RequireValue(i, argc, argv, arg), arg);
        }
        else if (arg == "--spp")
        {
            options.settings.samplesPerPixel = ParseInt(RequireValue(i, argc, argv, arg), arg);
        }
        else if (arg == "--depth")
        {
            options.settings.maxDepth = ParseInt(RequireValue(i, argc, argv, arg), arg);
        }
        else if (arg == "--seed")
        {
            options.settings.randomSeed = ParseUnsignedInt(RequireValue(i, argc, argv, arg), arg);
        }
        else if (arg == "--output")
        {
            options.settings.outputFile = RequireValue(i, argc, argv, arg);
        }
        else if (arg == "--experiment")
        {
            options.experiment = RequireValue(i, argc, argv, arg);
            if (!IsSupportedExperiment(options.experiment))
            {
                throw std::runtime_error("Unsupported experiment: " + options.experiment);
            }
        }
        else if (arg == "--debug-pixel")
        {
            const std::string value = RequireValue(i, argc, argv, arg);
            options.settings.debugPixel = true;
            if (value == "center")
            {
                options.debugCenter = true;
            }
            else
            {
                options.settings.debugX = ParseInt(value, "--debug-pixel x");
                options.settings.debugY = ParseInt(RequireValue(i, argc, argv, "--debug-pixel y"), "--debug-pixel y");
            }
        }
        else
        {
            throw std::runtime_error("Unknown option: " + arg);
        }
    }

    if (options.settings.width <= 0 || options.settings.height <= 0)
    {
        throw std::runtime_error("Width and height must be positive.");
    }
    if (!IsSupportedSpp(options.settings.samplesPerPixel))
    {
        throw std::runtime_error("Supported --spp values are 1, 4, 16, 64.");
    }
    if (options.settings.maxDepth < 0)
    {
        throw std::runtime_error("--depth must be 0 or greater.");
    }
    if (options.debugCenter)
    {
        options.settings.debugX = options.settings.width / 2;
        options.settings.debugY = options.settings.height / 2;
    }
    if (options.settings.debugPixel &&
        (options.settings.debugX < 0 || options.settings.debugX >= options.settings.width ||
         options.settings.debugY < 0 || options.settings.debugY >= options.settings.height))
    {
        throw std::runtime_error("Debug pixel is outside the image bounds.");
    }

    return options;
}

void PrintHelp()
{
    std::cout
        << "Educational CPU Raytracer\n"
        << "\n"
        << "Basic rendering:\n"
        << "  raytracer\n"
        << "  raytracer --width 800 --height 450 --spp 4 --depth 3\n"
        << "\n"
        << "Math debug:\n"
        << "  raytracer --debug-pixel center\n"
        << "  raytracer --debug-pixel 400 225\n"
        << "\n"
        << "Experiments:\n"
        << "  raytracer --experiment depth\n"
        << "  raytracer --experiment spp\n"
        << "  raytracer --experiment resolution\n"
        << "  raytracer --experiment all\n"
        << "\n"
        << "Options:\n"
        << "  --width <int>       image width\n"
        << "  --height <int>      image height\n"
        << "  --spp <1|4|16|64>   samples per pixel\n"
        << "  --depth <int>       max reflection depth\n"
        << "  --seed <int>        deterministic random seed\n"
        << "  --output <path>     output PPM path\n";
}

Scene BuildDefaultScene()
{
    Scene scene;

    const Material redDiffuse(Vec3(1.00, 0.03, 0.02), 0.00, 1.00);
    const Material blueMirror(Vec3(0.03, 0.16, 1.00), 0.96, 0.74);
    const Material greenSemiReflective(Vec3(0.02, 0.95, 0.18), 0.58, 0.90);
    const Material goldReflective(Vec3(1.00, 0.72, 0.10), 0.68, 0.88);
    const Material floorMaterial(Vec3(0.86, 0.82, 0.72), 0.34, 0.82);
    const Material backWallMaterial(Vec3(0.16, 0.18, 0.28), 0.18, 0.82);
    const Material leftWallMaterial(Vec3(0.68, 0.07, 0.06), 0.08, 0.92);
    const Material rightWallMaterial(Vec3(0.05, 0.13, 0.56), 0.16, 0.86);

    scene.AddObject(std::make_unique<Sphere>("Large front red diffuse sphere", Vec3(-1.70, -0.02, -3.00), 1.06, redDiffuse));
    scene.AddObject(std::make_unique<Sphere>("Deep blue mirror sphere", Vec3(0.82, -0.30, -2.70), 0.78, blueMirror));
    scene.AddObject(std::make_unique<Sphere>("Floating green reflective sphere", Vec3(0.15, 0.78, -4.85), 0.72, greenSemiReflective));
    scene.AddObject(std::make_unique<Sphere>("Small gold reflective sphere", Vec3(2.05, -0.58, -4.05), 0.50, goldReflective));
    scene.AddObject(std::make_unique<Plane>("Bright reflective floor plane", Vec3(0.0, -1.08, 0.0), Vec3(0.0, 1.0, 0.0), floorMaterial));
    scene.AddObject(std::make_unique<Plane>("Dark back wall plane", Vec3(0.0, 0.0, -6.80), Vec3(0.0, 0.0, 1.0), backWallMaterial));
    scene.AddObject(std::make_unique<Plane>("Red left wall plane", Vec3(-3.45, 0.0, 0.0), Vec3(1.0, 0.0, 0.0), leftWallMaterial));
    scene.AddObject(std::make_unique<Plane>("Blue right wall plane", Vec3(3.45, 0.0, 0.0), Vec3(-1.0, 0.0, 0.0), rightWallMaterial));

    scene.AddLight(PointLight(Vec3(-2.70, 5.30, -0.40), Vec3(1.0, 0.86, 0.62), 1.55));
    scene.AddLight(PointLight(Vec3(2.80, 2.45, -3.15), Vec3(0.35, 0.62, 1.0), 0.62));

    return scene;
}

Camera BuildDefaultCamera(int width, int height)
{
    const double aspectRatio = static_cast<double>(width) / static_cast<double>(height);
    return Camera(
        Vec3(0.05, 0.92, 1.95),
        Vec3(0.05, -0.12, -4.15),
        Vec3(0.0, 1.0, 0.0),
        58.0,
        aspectRatio);
}

RenderResult RenderSingleImage(const RenderSettings& settings)
{
    const Scene scene = BuildDefaultScene();
    const Camera camera = BuildDefaultCamera(settings.width, settings.height);
    const Renderer renderer;
    return renderer.Render(scene, camera, settings);
}

void PrintRenderResult(const RenderResult& result)
{
    std::cout << std::fixed << std::setprecision(4);
    std::cout << "Rendered " << result.width << "x" << result.height
              << ", spp=" << result.samplesPerPixel
              << ", maxDepth=" << result.maxDepth
              << ", time=" << result.renderTimeSeconds << "s"
              << ", output=" << result.outputFile
              << ", preview=" << result.previewFile << "\n";
}

void AppendRow(std::vector<ExperimentRow>& rows, const std::string& experiment, const std::string& type, const std::string& value, const RenderResult& result)
{
    rows.push_back(ExperimentRow{
        experiment,
        type,
        value,
        result.width,
        result.height,
        static_cast<long long>(result.width) * static_cast<long long>(result.height),
        result.renderTimeSeconds,
        result.outputFile});
}

void RunDepthExperiment(const RenderSettings& baseSettings, std::vector<ExperimentRow>& rows)
{
    const std::vector<int> depths{0, 1, 2, 3, 5};
    for (int depth : depths)
    {
        RenderSettings settings = baseSettings;
        settings.maxDepth = depth;
        settings.outputFile = "output/experiment_depth_maxDepth_" + std::to_string(depth) + ".ppm";
        const RenderResult result = RenderSingleImage(settings);
        PrintRenderResult(result);
        AppendRow(rows, "reflection_depth", "maxDepth", std::to_string(depth), result);
    }
}

void RunSppExperiment(const RenderSettings& baseSettings, std::vector<ExperimentRow>& rows)
{
    const std::vector<int> samples{1, 4, 16, 64};
    for (int spp : samples)
    {
        RenderSettings settings = baseSettings;
        settings.samplesPerPixel = spp;
        settings.outputFile = "output/experiment_spp_" + std::to_string(spp) + ".ppm";
        const RenderResult result = RenderSingleImage(settings);
        PrintRenderResult(result);
        AppendRow(rows, "samples", "spp", std::to_string(spp), result);
    }
}

void RunResolutionExperiment(const RenderSettings& baseSettings, std::vector<ExperimentRow>& rows)
{
    const std::vector<std::pair<int, int>> resolutions{
        {400, 225},
        {800, 450},
        {1280, 720}};

    for (const auto& resolution : resolutions)
    {
        RenderSettings settings = baseSettings;
        settings.width = resolution.first;
        settings.height = resolution.second;
        settings.outputFile = "output/experiment_resolution_" +
                              std::to_string(settings.width) + "x" + std::to_string(settings.height) + ".ppm";
        const RenderResult result = RenderSingleImage(settings);
        PrintRenderResult(result);
        AppendRow(rows, "resolution", "resolution", std::to_string(settings.width) + "x" + std::to_string(settings.height), result);
    }
}

void WriteExperimentCsv(const std::vector<ExperimentRow>& rows, const std::string& csvPath)
{
    const std::filesystem::path outputPath(csvPath);
    if (!outputPath.parent_path().empty())
    {
        std::filesystem::create_directories(outputPath.parent_path());
    }

    std::ofstream csv(csvPath, std::ios::out | std::ios::trunc);
    if (!csv)
    {
        throw std::runtime_error("Failed to open experiment CSV: " + csvPath);
    }

    csv << "experiment,type,value,width,height,pixels,render_time_seconds,output_file\n";
    csv << std::fixed << std::setprecision(6);
    for (const ExperimentRow& row : rows)
    {
        csv << row.experiment << ','
            << row.type << ','
            << row.value << ','
            << row.width << ','
            << row.height << ','
            << row.pixels << ','
            << row.renderTimeSeconds << ','
            << row.outputFile << '\n';
    }
}

void RunExperiment(const ProgramOptions& options)
{
    std::vector<ExperimentRow> rows;

    if (options.experiment == "depth" || options.experiment == "all")
    {
        RunDepthExperiment(options.settings, rows);
    }
    if (options.experiment == "spp" || options.experiment == "all")
    {
        RunSppExperiment(options.settings, rows);
    }
    if (options.experiment == "resolution" || options.experiment == "all")
    {
        RunResolutionExperiment(options.settings, rows);
    }

    WriteExperimentCsv(rows, "experiments/results.csv");
    std::cout << "Experiment CSV: experiments/results.csv\n";
}
} // namespace

int main(int argc, char* argv[])
{
    try
    {
        const ProgramOptions options = ParseArguments(argc, argv);

        if (options.showHelp)
        {
            PrintHelp();
            return 0;
        }

        if (!options.experiment.empty())
        {
            RunExperiment(options);
            return 0;
        }

        const RenderResult result = RenderSingleImage(options.settings);
        PrintRenderResult(result);
        return 0;
    }
    catch (const std::exception& exception)
    {
        std::cerr << "Error: " << exception.what() << "\n";
        std::cerr << "Use --help to see available options.\n";
        return 1;
    }
}

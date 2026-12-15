#pragma once

#include <Windows.h>
#include <mmreg.h>
#include <filesystem>
#include <vector>

// WAV 해석만 담당한다. 재생 장치와 게임 상태에는 의존하지 않는다.
struct WaveFile
{
    WAVEFORMATEXTENSIBLE Format = {};
    std::vector<BYTE> Samples;

    bool Load(std::filesystem::path const& path);
};

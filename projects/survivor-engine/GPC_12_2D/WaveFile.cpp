#include "WaveFile.h"

#include <mmsystem.h>
#include <ks.h>
#include <ksmedia.h>
#include <memory>
#include <cstdint>
#include <type_traits>

#pragma comment(lib, "winmm.lib")

namespace
{
    struct MmioCloser
    {
        void operator()(HMMIO file) const { mmioClose(file, 0); }
    };

    bool IsSupportedFormat(WAVEFORMATEXTENSIBLE const& format)
    {
        WAVEFORMATEX const& wave = format.Format;
        bool pcm = wave.wFormatTag == WAVE_FORMAT_PCM;
        bool floatingPoint = wave.wFormatTag == WAVE_FORMAT_IEEE_FLOAT;

        if (wave.wFormatTag == WAVE_FORMAT_EXTENSIBLE && wave.cbSize == 22)
        {
            pcm = IsEqualGUID(format.SubFormat, KSDATAFORMAT_SUBTYPE_PCM);
            floatingPoint = IsEqualGUID(format.SubFormat, KSDATAFORMAT_SUBTYPE_IEEE_FLOAT);
            if (format.Samples.wValidBitsPerSample > wave.wBitsPerSample) return false;
        }

        bool const validBits = (pcm && (wave.wBitsPerSample == 8 || wave.wBitsPerSample == 16 ||
            wave.wBitsPerSample == 24 || wave.wBitsPerSample == 32)) ||
            (floatingPoint && wave.wBitsPerSample == 32);
        if (!validBits || wave.nChannels == 0 || wave.nChannels > 8 ||
            wave.nSamplesPerSec < 1000 || wave.nSamplesPerSec > 200000) return false;

        unsigned int const blockSize = wave.nChannels * (wave.wBitsPerSample / 8);
        return wave.nBlockAlign == blockSize &&
            wave.nAvgBytesPerSec == wave.nSamplesPerSec * blockSize;
    }
}

bool WaveFile::Load(std::filesystem::path const& path)
{
    Format = {};
    Samples.clear();

    std::error_code error;
    auto const fileSize = std::filesystem::file_size(path, error);
    // 잘못된 청크 크기로 과도한 메모리를 할당하지 않도록 로딩 상한을 둔다.
    if (error || fileSize < 12 || fileSize > 64 * 1024 * 1024) return false;

    std::wstring fileName = path.wstring();
    std::unique_ptr<std::remove_pointer_t<HMMIO>, MmioCloser> file(
        mmioOpenW(fileName.data(), nullptr, MMIO_READ | MMIO_ALLOCBUF));
    if (!file) return false;

    MMCKINFO riff = {};
    riff.fccType = mmioFOURCC('W', 'A', 'V', 'E');
    if (mmioDescend(file.get(), &riff, nullptr, MMIO_FINDRIFF) != MMSYSERR_NOERROR ||
        static_cast<uint64_t>(riff.dwDataOffset) + riff.cksize > fileSize) return false;

    MMCKINFO chunk = {};
    chunk.ckid = mmioFOURCC('f', 'm', 't', ' ');
    if (mmioDescend(file.get(), &chunk, &riff, MMIO_FINDCHUNK) != MMSYSERR_NOERROR ||
        chunk.cksize < 16 || chunk.cksize > sizeof(Format)) return false;

    WAVEFORMATEXTENSIBLE format = {};
    if (mmioRead(file.get(), reinterpret_cast<HPSTR>(&format), chunk.cksize) !=
        static_cast<LONG>(chunk.cksize)) return false;
    if (chunk.cksize > 16 && (chunk.cksize < 18 || 18u + format.Format.cbSize > chunk.cksize))
        return false;
    if (!IsSupportedFormat(format)) return false;

    // RIFF API를 사용해 부가 청크와 홀수 길이 패딩을 건너뛴다.
    if (mmioSeek(file.get(), riff.dwDataOffset + 4, SEEK_SET) == -1) return false;
    chunk = {};
    chunk.ckid = mmioFOURCC('d', 'a', 't', 'a');
    if (mmioDescend(file.get(), &chunk, &riff, MMIO_FINDCHUNK) != MMSYSERR_NOERROR ||
        chunk.cksize == 0 || chunk.cksize % format.Format.nBlockAlign != 0 ||
        static_cast<uint64_t>(chunk.dwDataOffset) + chunk.cksize > fileSize) return false;

    std::vector<BYTE> samples(chunk.cksize);
    if (mmioRead(file.get(), reinterpret_cast<HPSTR>(samples.data()), chunk.cksize) !=
        static_cast<LONG>(chunk.cksize)) return false;

    Format = format;
    Samples = std::move(samples);
    return true;
}

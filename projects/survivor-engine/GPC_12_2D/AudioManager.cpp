#include "AudioManager.h"
#include "AudioSettings.h"
#include "WaveFile.h"

#include <xaudio2.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <string>

#pragma comment(lib, "xaudio2.lib")
#pragma comment(lib, "ole32.lib")

namespace
{
    constexpr size_t EffectCount = static_cast<size_t>(SoundEffect::Count);

    struct EffectDefinition
    {
        std::array<char const*, 2> Files;
        float Gain;
        float Cooldown;
        bool Combat;
    };

    constexpr std::array<EffectDefinition, EffectCount> Definitions = {{
        {{ "Dead.wav", nullptr }, 0.9f, 0.2f, false},
        {{ "Hit0.wav", "Hit1.wav" }, 0.8f, 0.12f, true},
        {{ "Melee0.wav", "Melee1.wav" }, 0.5f, AudioSettings::MeleeCooldown, true},
        {{ "Range.wav", nullptr }, 0.65f, AudioSettings::ShotCooldown, true},
        {{ "LevelUp.wav", nullptr }, 0.85f, 0.25f, false},
        {{ "Lose.wav", nullptr }, 0.8f, 0.5f, false},
        {{ "Select.wav", nullptr }, 0.75f, 0.08f, false},
        {{ "Win.wav", nullptr }, 0.8f, 0.5f, false}
    }};

    float ClampVolume(float value)
    {
        return std::isfinite(value) ? std::clamp(value, 0.0f, 1.0f) : 0.0f;
    }

    void ReportAudioError(std::string const& message)
    {
        OutputDebugStringA(("[Audio] " + message + "\n").c_str());
    }

    std::filesystem::path FindAudioDirectory()
    {
        std::error_code error;
        std::array<std::filesystem::path, 3> candidates = { "Audio", "GPC_12_2D/Audio", {} };
        std::array<wchar_t, 32768> executable = {};
        DWORD const length = GetModuleFileNameW(nullptr, executable.data(),
            static_cast<DWORD>(executable.size()));
        if (length > 0 && length < executable.size())
        {
            candidates[2] = std::filesystem::path(executable.data()).parent_path().parent_path() /
                "GPC_12_2D/Audio";
        }
        for (auto const& candidate : candidates)
        {
            if (!candidate.empty() && std::filesystem::is_directory(candidate, error)) return candidate;
        }
        return "Audio";
    }

    struct VoiceDeleter
    {
        void operator()(IXAudio2Voice* voice) const { voice->DestroyVoice(); }
    };

    struct AudioClip
    {
        WaveFile Wave;
        std::array<std::unique_ptr<IXAudio2SourceVoice, VoiceDeleter>, AudioSettings::VoicesPerClip> Voices;

        void Load(IXAudio2& engine, std::filesystem::path const& path, int voiceCount)
        {
            if (!Wave.Load(path))
            {
                ReportAudioError("Cannot load WAV: " + path.u8string());
                return;
            }
            CreateVoices(engine, voiceCount);
        }

        void CreateVoices(IXAudio2& engine, int voiceCount)
        {
            if (Wave.Samples.empty()) return;
            for (int i = 0; i < voiceCount; ++i)
            {
                IXAudio2SourceVoice* voice = nullptr;
                if (FAILED(engine.CreateSourceVoice(&voice, &Wave.Format.Format)))
                {
                    ReportAudioError("Cannot create source voice.");
                    break;
                }
                Voices[i].reset(voice);
            }
        }

        bool Play(float volume, bool loop)
        {
            for (auto const& voice : Voices)
            {
                if (!voice) continue;
                XAUDIO2_VOICE_STATE state = {};
                voice->GetState(&state, XAUDIO2_VOICE_NOSAMPLESPLAYED);
                if (state.BuffersQueued != 0) continue;

                XAUDIO2_BUFFER buffer = {};
                buffer.AudioBytes = static_cast<UINT32>(Wave.Samples.size());
                buffer.pAudioData = Wave.Samples.data();
                buffer.Flags = XAUDIO2_END_OF_STREAM;
                buffer.LoopCount = loop ? XAUDIO2_LOOP_INFINITE : 0;
                if (FAILED(voice->SetVolume(volume)) || FAILED(voice->SubmitSourceBuffer(&buffer)))
                    return false;
                if (SUCCEEDED(voice->Start())) return true;
                voice->FlushSourceBuffers();
                return false;
            }
            // 채널이 가득 차면 이전 소리를 끊거나 새 채널을 할당하지 않는다.
            return false;
        }

        void SetVolume(float volume)
        {
            for (auto const& voice : Voices) if (voice) voice->SetVolume(volume);
        }

        void Stop()
        {
            for (auto const& voice : Voices)
            {
                if (!voice) continue;
                voice->Stop();
                voice->FlushSourceBuffers();
            }
        }

        void ReleaseVoices()
        {
            for (auto& voice : Voices) voice.reset();
        }
    };

    struct EffectCue
    {
        std::array<AudioClip, 2> Variants;
        size_t NextVariant = 0;
        float CooldownRemaining = 0.0f;
    };
}

struct AudioManager::Implementation
{
    IXAudio2* Engine = nullptr;
    std::unique_ptr<IXAudio2MasteringVoice, VoiceDeleter> Master;
    AudioClip Music;
    std::array<EffectCue, EffectCount> Effects;
    bool OwnsCom = false;
    bool MusicPlaying = false;
    bool MusicDucked = false;
    float MasterVolume = AudioSettings::MasterVolume;
    float MusicVolume = AudioSettings::MusicVolume;
    float EffectsVolume = AudioSettings::EffectsVolume;

    ~Implementation()
    {
        // XAudio2가 샘플 메모리를 참조하므로 보이스를 먼저 파괴해야 한다.
        for (auto& cue : Effects) for (auto& clip : cue.Variants) clip.ReleaseVoices();
        Music.ReleaseVoices();
        Master.reset();
        if (Engine) Engine->Release();
        if (OwnsCom) CoUninitialize();
    }

    float GetMusicGain() const
    {
        return MusicVolume * (MusicDucked ? AudioSettings::UpgradeMusicMultiplier : 1.0f);
    }
};

AudioManager::AudioManager() = default;
AudioManager::~AudioManager() = default;

bool AudioManager::Start(std::filesystem::path const& audioDirectory)
{
    if (IsReady()) return true;
    auto implementation = std::make_unique<Implementation>();
    HRESULT const comResult = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    implementation->OwnsCom = SUCCEEDED(comResult);
    if (FAILED(comResult) && comResult != RPC_E_CHANGED_MODE)
    {
        ReportAudioError("COM initialization failed. Continuing without audio.");
        return false;
    }
    if (FAILED(XAudio2Create(&implementation->Engine)))
    {
        ReportAudioError("XAudio2 initialization failed. Continuing without audio.");
        return false;
    }
    IXAudio2MasteringVoice* master = nullptr;
    if (FAILED(implementation->Engine->CreateMasteringVoice(&master)))
    {
        ReportAudioError("No output device. Continuing without audio.");
        return false;
    }
    implementation->Master.reset(master);
    master->SetVolume(implementation->MasterVolume);

    auto const directory = audioDirectory.empty() ? FindAudioDirectory() : audioDirectory;
    implementation->Music.Load(*implementation->Engine, directory / "BGM.wav", 1);
    for (size_t i = 0; i < EffectCount; ++i)
    {
        for (size_t variant = 0; variant < Definitions[i].Files.size(); ++variant)
        {
            char const* file = Definitions[i].Files[variant];
            if (file) implementation->Effects[i].Variants[variant].Load(
                *implementation->Engine, directory / file, AudioSettings::VoicesPerClip);
        }
    }
    Impl = std::move(implementation);
    return true;
}

void AudioManager::Update(float delta)
{
    if (!Impl || !std::isfinite(delta) || delta <= 0.0f) return;
    for (auto& cue : Impl->Effects)
        cue.CooldownRemaining = (std::max)(0.0f, cue.CooldownRemaining - delta);
}

void AudioManager::End() { Impl.reset(); }
bool AudioManager::IsReady() const { return Impl != nullptr; }

bool AudioManager::PlayMusic()
{
    if (!Impl) return false;
    if (Impl->MusicPlaying) return true;
    if (!Impl->Music.Voices[0]) Impl->Music.CreateVoices(*Impl->Engine, 1);
    Impl->MusicPlaying = Impl->Music.Play(Impl->GetMusicGain(), true);
    return Impl->MusicPlaying;
}

void AudioManager::StopMusic()
{
    if (!Impl) return;
    // Stop/Flush는 오디오 스레드에 반영되기 전까지 현재 버퍼를 남길 수 있다.
    // 드문 씬 전환에서는 보이스를 해제해 즉시 재시작해도 이전 루프가 남지 않게 한다.
    Impl->Music.ReleaseVoices();
    Impl->MusicPlaying = false;
}

bool AudioManager::Play(SoundEffect effect)
{
    size_t const index = static_cast<size_t>(effect);
    if (!Impl || index >= EffectCount) return false;
    EffectCue& cue = Impl->Effects[index];
    if (cue.CooldownRemaining > 0.0f) return false;

    auto const& definition = Definitions[index];
    size_t const variantCount = definition.Files[1] ? 2 : 1;
    for (size_t attempt = 0; attempt < variantCount; ++attempt)
    {
        size_t const variant = (cue.NextVariant + attempt) % variantCount;
        if (!cue.Variants[variant].Play(Impl->EffectsVolume * definition.Gain, false)) continue;
        cue.CooldownRemaining = definition.Cooldown;
        cue.NextVariant = (variant + 1) % variantCount;
        return true;
    }
    return false;
}

void AudioManager::StopEffects()
{
    if (!Impl) return;
    for (auto& cue : Impl->Effects)
    {
        for (auto& clip : cue.Variants) clip.Stop();
        cue.CooldownRemaining = 0.0f;
    }
}

void AudioManager::StopCombatEffects()
{
    if (!Impl) return;
    for (size_t i = 0; i < EffectCount; ++i)
    {
        if (!Definitions[i].Combat) continue;
        for (auto& clip : Impl->Effects[i].Variants) clip.Stop();
        Impl->Effects[i].CooldownRemaining = 0.0f;
    }
}

void AudioManager::SetMusicDucked(bool ducked)
{
    if (!Impl || Impl->MusicDucked == ducked) return;
    Impl->MusicDucked = ducked;
    Impl->Music.SetVolume(Impl->GetMusicGain());
}

void AudioManager::SetMasterVolume(float volume)
{
    if (!Impl) return;
    Impl->MasterVolume = ClampVolume(volume);
    Impl->Master->SetVolume(Impl->MasterVolume);
}

void AudioManager::SetMusicVolume(float volume)
{
    if (!Impl) return;
    Impl->MusicVolume = ClampVolume(volume);
    Impl->Music.SetVolume(Impl->GetMusicGain());
}

void AudioManager::SetEffectsVolume(float volume)
{
    if (!Impl) return;
    Impl->EffectsVolume = ClampVolume(volume);
    for (size_t i = 0; i < EffectCount; ++i)
        for (auto& clip : Impl->Effects[i].Variants)
            clip.SetVolume(Impl->EffectsVolume * Definitions[i].Gain);
}

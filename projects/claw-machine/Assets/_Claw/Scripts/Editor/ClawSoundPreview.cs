using System.IO;
using UnityEditor;
using UnityEngine;

namespace Claw.EditorTools
{
    /// <summary>코드로 만든 기계 소리를 WAV로 저장해 Play 없이 들어 볼 수 있게 한다(Tools/SoundPreview/).</summary>
    public static class ClawSoundPreview
    {
        const string Folder = "Tools/SoundPreview";

        [MenuItem("Claw/5. 기계 소리 미리듣기 WAV 저장")]
        public static void Export()
        {
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.wav")) File.Delete(old);
            Save("1_coin_insert", ProceduralAudio.CoinInsert());
            Save("2_credit_beep", ProceduralAudio.CreditBeep());
            Save("3_start_whoosh", ProceduralAudio.StartWhoosh());
            Save("4_start_chime", ProceduralAudio.StartChime());
            Save("5_machine_tune", ProceduralAudio.MachineTune());
            Save("6_drop_tick", ProceduralAudio.Beep(1200f, 0.06f));
            Save("6b_drop_sweep", ProceduralAudio.ChipSweep(950f, 220f, 1.7f, 0f, 0f, 0.5f));
            Save("7b_winch_loop", ProceduralAudio.WinchLoop());
            Save("7c_rumble_loop", ProceduralAudio.RumbleLoop());
            Save("7_land_thud", ProceduralAudio.LandThud());
            Save("8_win_jingle", ProceduralAudio.ArcadeJingle(true));
            Save("9_fail_jingle", ProceduralAudio.FailJingle());
            Save("10_bill_change", ProceduralAudio.BillChange());
            Save("0_round_sequence", Sequence());
            SaveRumbleVariants();
            Debug.Log("[ClawSoundPreview] 저장: " + Path.GetFullPath(Folder));
        }

        const int SampleRate = 44100;

        static void SaveRumbleVariants()
        {
            const float length = 4f, fade = 0.12f;
            var motor = Pack("claw_movement_v1");
            foreach (var style in ProceduralAudio.RumbleVariants)
            {
                var mix = new float[SampleRate * (int)length];
                Add(mix, ProceduralAudio.RumbleLoop(style), 0f, 0.9f, length: length, fadeIn: fade, fadeOut: fade);
                Add(mix, motor, 0f, 0.3f, length: length, fadeIn: fade, fadeOut: fade);
                var preview = AudioClip.Create(style.PreviewName, mix.Length, 1, SampleRate, false);
                preview.SetData(mix, 0);
                Save(style.PreviewName, preview);
            }
        }

        /// <summary>
        /// 게임 속 한 판 그대로: 동전(스륵·팅·떨어짐·잘그락) → 뜨든 → 슈우웅 → 차임 → 기계 음악 6초
        /// → 틱(음악 멈춤) → 집게 하강(줄 모터 + 슈우웅) → 쿵·집게 닫힘 → 상승(윈치 위이잉) → 출구로 '쿠구구궁' → 집게 열림.
        /// </summary>
        static AudioClip Sequence()
        {
            var mix = new float[SampleRate * 18];
            Add(mix, ProceduralAudio.CoinInsert(), 0f, 0.9f);
            Add(mix, ProceduralAudio.CreditBeep(), ClawAudio.CreditAt, 0.6f);
            Add(mix, ProceduralAudio.StartWhoosh(), ClawAudio.WhooshAt, 0.6f);
            Add(mix, ProceduralAudio.StartChime(), ClawAudio.ChimeAt, 0.45f);
            float drop = ClawAudio.TuneAt + 6f;
            Add(mix, ProceduralAudio.MachineTune(), ClawAudio.TuneAt, 0.3f, length: drop - ClawAudio.TuneAt + 0.35f, fadeIn: 0.6f, fadeOut: 0.35f);
            // 하강
            Add(mix, ProceduralAudio.Beep(1200f, 0.06f), drop, 0.5f);
            Add(mix, Pack("button_v2"), drop, 0.35f);
            const float descend = 1.7f, grab = 0.45f, rise = 2.3f;
            Add(mix, Pack("claw_down_v1"), drop + 0.05f, 0.6f, length: descend, fadeIn: 0.05f, fadeOut: 0.08f);
            Add(mix, ProceduralAudio.ChipSweep(950f, 220f, descend, 0f, 0f, 0.5f), drop + 0.05f, 0.22f);
            // 바닥·인형에 닿음
            float land = drop + 0.05f + descend;
            Add(mix, ProceduralAudio.LandThud(), land, 0.8f);
            Add(mix, Pack("SFX_impactmechanical01"), land + 0.05f, 0.6f);
            // 상승
            float up = land + grab;
            Add(mix, Pack("claw_down_v1"), up, 0.4f, length: rise, fadeIn: 0.08f, fadeOut: 0.1f, pitchFrom: 0.9f, pitchTo: 1f);
            Add(mix, ProceduralAudio.WinchLoop(), up, 0.45f, length: rise, fadeIn: 0.08f, fadeOut: 0.08f, pitchFrom: 0.8f, pitchTo: 1.15f);
            // 출구로 옮김: 레일 위 '쿠구구궁' + 이동 모터
            float carry = up + rise + 0.15f;
            const float carryLength = 1.8f;
            Add(mix, ProceduralAudio.RumbleLoop(), carry, 0.9f, length: carryLength, fadeIn: 0.05f, fadeOut: 0.12f);
            Add(mix, Pack("claw_movement_v1"), carry, 0.3f, length: carryLength, fadeIn: 0.1f, fadeOut: 0.12f);
            Add(mix, Pack("SFX_impactmechanical02"), carry + carryLength + 0.1f, 0.6f);
            // 인형을 못 뽑고 제자리로 돌아오면 실패 '띠로리~'
            float fail = carry + carryLength + 0.6f;
            Add(mix, Pack("lose_sound_v2"), fail, 0.8f);
            Add(mix, ProceduralAudio.FailJingle(), fail, 0.45f);
            var result = AudioClip.Create("round_sequence", mix.Length, 1, SampleRate, false);
            result.SetData(mix, 0);
            return result;
        }

        /// <summary>at초부터 clip을 섞는다. length를 주면 그 길이만큼 반복(루프)하고 앞뒤를 페이드한다.</summary>
        static void Add(float[] mix, AudioClip clip, float at, float gain, float length = -1f, float fadeIn = 0f, float fadeOut = 0f,
            float pitchFrom = 1f, float pitchTo = 1f)
        {
            if (clip == null) return;
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            int ch = clip.channels;
            float step = clip.frequency / (float)SampleRate;
            int frames = clip.samples;
            int count = length > 0f ? (int)(length * SampleRate) : (int)(frames / step);
            double pos = 0;
            int start = (int)(at * SampleRate);
            for (int i = 0; i < count && start + i < mix.Length; i++)
            {
                int src = (int)pos % frames;
                pos += step * Mathf.Lerp(pitchFrom, pitchTo, i / (float)count);
                float x = 0f;
                for (int c = 0; c < ch; c++) x += data[src * ch + c];
                x /= ch;
                float t = i / (float)SampleRate, total = count / (float)SampleRate;
                float env = 1f;
                if (fadeIn > 0f) env *= Mathf.Clamp01(t / fadeIn);
                if (fadeOut > 0f) env *= Mathf.Clamp01((total - t) / fadeOut);
                mix[start + i] += x * gain * env;
            }
        }

        /// <summary>무료 팩 효과음을 파일 이름으로 찾는다(대소문자 무시).</summary>
        static AudioClip Pack(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:AudioClip"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.Equals(Path.GetFileNameWithoutExtension(path), name, System.StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            Debug.LogWarning("[ClawSoundPreview] 팩 소리 없음: " + name);
            return null;
        }

        static void Save(string name, AudioClip clip)
        {
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            using var w = new BinaryWriter(File.Create(Path.Combine(Folder, name + ".wav")));
            int bytes = data.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1);
            w.Write((short)clip.channels); w.Write(clip.frequency); w.Write(clip.frequency * clip.channels * 2);
            w.Write((short)(clip.channels * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var x in data) w.Write((short)(Mathf.Clamp(x, -1f, 1f) * 32767));
        }
    }
}

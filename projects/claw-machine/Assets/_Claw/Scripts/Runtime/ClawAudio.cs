using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 기계 사운드. 저작권 걱정 없이 무료 팩 효과음 + 코드로 합성한 원곡·전자음만 쓴다.
    /// 판 흐름: 동전 '팅' → 인식 '뜨든' → 기계 켜짐 '슈우웅' → 시작 차임 → 판 중 기계 음악(잔잔한 원곡 루프)
    /// → 하강 버튼 '틱'(음악 멈춤) → '슈우웅' 하강음 → 바닥·인형에 닿으면 '쿵' → 윈치 '위이잉' 상승
    /// → 출구로 옮길 때 '쿠구구궁'. 하강음·윈치는 실제 줄 길이에 맞춰 음높이가 움직인다.
    /// </summary>
    public class ClawAudio : MonoBehaviour
    {
        public ClawMachine machine;
        [Header("클립(비우면 코드로 만든 소리)")]
        [Tooltip("집게 좌우·앞뒤 이동 모터")] public AudioClip motorLoop;
        [Tooltip("줄 감기(하강·상승) 모터")] public AudioClip ropeLoop;
        [Tooltip("판 시작(카드·코인 투입)")] public AudioClip roundStart;
        [Tooltip("하강 버튼")] public AudioClip dropPress;
        public AudioClip clawClose;
        public AudioClip clawOpen;
        public AudioClip touch;
        [Tooltip("ㄴ자 이동 중 꺾는 곳·출구에서 '탁' 멈추는 소리")] public AudioClip cornerStop;
        public AudioClip prizeDrop;
        public AudioClip success;
        [Tooltip("인형 없이 판이 끝남")] public AudioClip lose;
        [Tooltip("(사용 안 함) 기계별 대기 음악")] public AudioClip attractMusic;
        [Tooltip("동전이 투입구로 들어가 굴러 떨어지는 소리")] public AudioClip coinInsert;
        [Tooltip("동전이 인식되어 크레딧이 올라가는 '띠링'")] public AudioClip creditBeep;
        [Tooltip("하강 버튼 '틱'")] public AudioClip dropBeep;
        [Tooltip("집게가 바닥·인형에 닿는 '쿵'")] public AudioClip landThud;
        [Tooltip("동전 인식 뒤 기계가 켜지는 '슈우웅'")] public AudioClip startWhoosh;
        [Tooltip("판 시작 차임")] public AudioClip startJingle;
        [Tooltip("판 중 기계 음악(루프)")] public AudioClip machineTune;
        [Tooltip("성공 멜로디")] public AudioClip winJingle;
        [Tooltip("실패 '띠로리~'")] public AudioClip failJingle;
        [Tooltip("지폐 교환기: 지폐 빨려 들어감 + 동전 쏟아짐")] public AudioClip billChange;
        [Header("볼륨")]
        [Range(0f, 1f)] public float motorVolume = 0.3f;
        [Tooltip("집게 내리고 올리는 줄 감기 모터 소리 크기")]
        [Range(0f, 1f)] public float ropeVolume = 0.6f;
        [Range(0f, 1f)] public float sfxVolume = 0.8f;
        [Range(0f, 1f)] public float jingleVolume = 0.45f;
        [Range(0f, 1f)] public float tuneVolume = 0.3f;
        [Range(0f, 1f)] public float chipVolume = 0.22f;
        [Min(0.01f)] public float musicFadeOut = 0.35f;
        [Tooltip("남은 시간이 이 초 이하면 음악이 빨라지고 매초 카운트다운 '삑'")]
        public float hurrySeconds = 5f;
        [Range(1f, 1.3f)] public float hurryPitch = 1.12f;
        [Header("칩 전자음(Hz)")]
        public float dropStartHz = 950f;
        public float dropEndHz = 220f;
        [Header("상승 윈치 '위이잉'·이동 '쿠구구궁'")]
        [Tooltip("집게를 감아 올리는 윈치 모터 소리 크기")]
        [Range(0f, 1f)] public float winchVolume = 0.45f;
        [Tooltip("올라가기 시작할 때 → 다 올라왔을 때 윈치 재생 속도(음높이)")]
        public float winchStartPitch = 0.8f, winchEndPitch = 1.15f;
        [Tooltip("인형을 들고 출구로 갈 때·제자리로 돌아올 때 '쿠구구궁' 소리 크기")]
        [Range(0f, 1f)] public float rumbleVolume = 0.9f;

        const float ChipBaseHz = 440f;
        /// <summary>동전 투입 뒤 각 소리가 시작하는 시각(초). 미리듣기 WAV도 같은 값을 쓴다.</summary>
        public const float CreditAt = 0.5f, WhooshAt = 0.7f, ChimeAt = 1.35f, TuneAt = 1.85f;
        AudioSource _motor, _rope, _sfx, _jingle, _tune, _chip, _winch, _rumble;
        bool _wonThisRound;
        int _lastCountdown = -1;
        AudioClip _countdownBeep;
        public bool Hurrying { get; private set; }
        float _chipTarget;

        public bool JinglePlaying => _jingle != null && _jingle.isPlaying;
        public bool TunePlaying => _tune != null && _tune.isPlaying && _tune.volume > 0.01f;
        public bool ChipActive => _chip != null && _chip.isPlaying && _chipTarget > 0f;
        /// <summary>칩 전자음의 현재 기본 음높이(비브라토 제외, Hz).</summary>
        public float ChipFrequency { get; private set; }
        /// <summary>상승 중 윈치 모터가 돌고 있는지, 그 재생 속도(올라갈수록 커짐).</summary>
        public bool WinchActive => _winch != null && _winch.isPlaying && _winchTarget > 0f;
        public float WinchPitch => _winch != null ? _winch.pitch : 0f;
        /// <summary>출구로 옮기거나 돌아올 때 '쿠구구궁'이 나고 있는지.</summary>
        public bool RumbleActive => _rumble != null && _rumble.isPlaying && _rumbleTarget > 0f;
        float _winchTarget, _rumbleTarget;

        /// <summary>코드로 만든 소리는 기계마다 새로 만들지 않고 한 번 만들어 모든 기계가 같이 쓴다(매장에 기계가 많아 시작이 느려지지 않게).</summary>
        static readonly System.Collections.Generic.Dictionary<string, AudioClip> SharedClips = new System.Collections.Generic.Dictionary<string, AudioClip>();

        static AudioClip Shared(string key, System.Func<AudioClip> make)
        {
            if (SharedClips.TryGetValue(key, out var clip) && clip != null) return clip;
            clip = make();
            SharedClips[key] = clip;
            return clip;
        }

        void Awake()
        {
            if (motorLoop == null) motorLoop = Shared("MotorHum()", () => ProceduralAudio.MotorHum());
            if (ropeLoop == null) ropeLoop = Shared("MotorHum()", () => ProceduralAudio.MotorHum());
            if (roundStart == null) roundStart = Shared("Clack(0.12f, 1600f)", () => ProceduralAudio.Clack(0.12f, 1600f));
            if (dropPress == null) dropPress = Shared("Clack(0.06f, 700f)", () => ProceduralAudio.Clack(0.06f, 700f));
            if (clawClose == null) clawClose = Shared("Clack(0.09f, 900f)", () => ProceduralAudio.Clack(0.09f, 900f));
            if (clawOpen == null) clawOpen = Shared("Clack(0.07f, 1300f)", () => ProceduralAudio.Clack(0.07f, 1300f));
            if (touch == null) touch = Shared("Thud(0.08f, 180f)", () => ProceduralAudio.Thud(0.08f, 180f));
            if (prizeDrop == null) prizeDrop = Shared("Thud(0.25f, 120f)", () => ProceduralAudio.Thud(0.25f, 120f));
            if (success == null) success = Shared("Fanfare()", () => ProceduralAudio.Fanfare());
            if (lose == null) lose = Shared("Thud(0.4f, 90f)", () => ProceduralAudio.Thud(0.4f, 90f));
            if (coinInsert == null) coinInsert = Shared("CoinInsert()", () => ProceduralAudio.CoinInsert());
            if (creditBeep == null) creditBeep = Shared("CreditBeep()", () => ProceduralAudio.CreditBeep());
            if (dropBeep == null) dropBeep = Shared("Beep(1200f, 0.06f)", () => ProceduralAudio.Beep(1200f, 0.06f));
            if (landThud == null) landThud = Shared("LandThud()", () => ProceduralAudio.LandThud());
            if (startWhoosh == null) startWhoosh = Shared("StartWhoosh()", () => ProceduralAudio.StartWhoosh());
            if (startJingle == null) startJingle = Shared("StartChime()", () => ProceduralAudio.StartChime());
            if (machineTune == null) machineTune = Shared("MachineTune()", () => ProceduralAudio.MachineTune());
            if (winJingle == null) winJingle = Shared("ArcadeJingle(true)", () => ProceduralAudio.ArcadeJingle(true));
            if (failJingle == null) failJingle = Shared("FailJingle()", () => ProceduralAudio.FailJingle());
            if (billChange == null) billChange = Shared("BillChange()", () => ProceduralAudio.BillChange());

            _motor = NewLoop(motorLoop, 0.8f);
            _rope = NewLoop(ropeLoop, 0.8f);
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0.4f;
            // 기계 앞판 스피커: 기계 쪽에서 들리되 매장 반대편까지는 작게
            _jingle = Speaker(false);
            _tune = Speaker(true);
            _tune.clip = machineTune;
            _chip = Speaker(true);
            _chip.clip = Shared("SquareLoop(ChipBaseHz)", () => ProceduralAudio.SquareLoop(ChipBaseHz));
            _countdownBeep = Shared("Beep(1760f, 0.08f)", () => ProceduralAudio.Beep(1760f, 0.08f));
            _winch = Speaker(true);
            _winch.clip = Shared("WinchLoop()", () => ProceduralAudio.WinchLoop());
            _rumble = Speaker(true);
            _rumble.clip = Shared("RumbleLoop()", () => ProceduralAudio.RumbleLoop());
        }

        AudioSource Speaker(bool loop)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0.85f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.2f;
            src.maxDistance = 10f;
            src.volume = 0f;
            return src;
        }

        void Start()
        {
            if (machine != null)
            {
                machine.PrizeWon += _ => _wonThisRound = true;
                machine.RoundFinished += OnRoundFinished;
            }
        }

        AudioSource NewLoop(AudioClip clip, float spatial)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = spatial;
            src.volume = 0f;
            return src;
        }

        void Update()
        {
            if (machine == null || _motor == null) return;
            float dt = Time.deltaTime;
            var state = machine.State;
            float h = Mathf.Clamp01(machine.GantrySpeed / Mathf.Max(0.01f, machine.tuning.gantryMaxSpeed));
            float v = Mathf.Clamp01(machine.RopeSpeed / Mathf.Max(0.01f, machine.tuning.dropSpeed));
            Drive(_motor, h, 0.85f, 1.1f, motorVolume);
            bool rising = state == ClawState.Ascending;
            Drive(_rope, v, rising ? 0.9f : 1f, rising ? 1f : 1.12f, ropeVolume);

            // 시작 멜로디·판 중 음악은 집게를 내리면 줄이며 끈다.
            if (state != ClawState.Moving)
            {
                if (_jingle.isPlaying && _jingle.clip == startJingle) FadeOut(_jingle, jingleVolume, dt);
                if (_tune.isPlaying) FadeOut(_tune, tuneVolume, dt);
            }
            else if (_tune.isPlaying) _tune.volume = Mathf.MoveTowards(_tune.volume, tuneVolume, tuneVolume / 0.6f * dt); // 차임 위로 서서히

            // 시간이 얼마 안 남으면 음악을 빠르게, 매초 '삑'
            Hurrying = state == ClawState.Moving && machine.TimeLeft > 0f && machine.TimeLeft <= hurrySeconds;
            _tune.pitch = Mathf.MoveTowards(_tune.pitch, Hurrying ? hurryPitch : 1f, dt * 0.5f);
            int second = Hurrying ? Mathf.CeilToInt(machine.TimeLeft) : -1;
            if (Hurrying && second != _lastCountdown) PlayOne(_countdownBeep, 0.5f);
            _lastCountdown = second;

            UpdateChip(state, dt);
            UpdateCarry(state, h, dt);
        }

        /// <summary>상승: 윈치 모터 '위이잉'(올라갈수록 음이 올라감). 출구로 옮김·복귀: 레일 위 '쿠구구궁'.</summary>
        void UpdateCarry(ClawState state, float h, float dt)
        {
            var t = machine.tuning;
            float up = 1f - Mathf.InverseLerp(t.restRopeLength, t.maxRopeLength, machine.RopeLength);
            _winchTarget = state == ClawState.Ascending ? winchVolume : 0f;
            _winch.pitch = Mathf.Lerp(winchStartPitch, winchEndPitch, up);
            Fade(_winch, _winchTarget, winchVolume / 0.08f * dt);

            bool carrying = (state == ClawState.MovingToExit || state == ClawState.Returning) && h > 0.05f;
            _rumbleTarget = carrying ? rumbleVolume * Mathf.Lerp(0.6f, 1f, h) : 0f;
            Fade(_rumble, _rumbleTarget, rumbleVolume / 0.12f * dt);
        }

        static void Fade(AudioSource src, float target, float rate)
        {
            if (target > 0f && !src.isPlaying) src.Play();
            src.volume = Mathf.MoveTowards(src.volume, target, rate);
            if (target <= 0f && src.volume <= 0f && src.isPlaying) src.Stop();
        }

        void UpdateChip(ClawState state, float dt)
        {
            var t = machine.tuning;
            float depth = Mathf.InverseLerp(t.restRopeLength, t.maxRopeLength, machine.RopeLength);
            float hz = 0f;
            if (state == ClawState.Descending)
                hz = Mathf.Lerp(dropStartHz, dropEndHz, Mathf.SmoothStep(0f, 1f, depth)); // 슈우웅
            _chipTarget = hz > 0f ? chipVolume : 0f;
            if (hz > 0f)
            {
                ChipFrequency = hz;
                _chip.pitch = hz / ChipBaseHz;
                if (!_chip.isPlaying) _chip.Play();
            }
            // 짧은 페이드 인·아웃(뚝 끊기지 않게)
            _chip.volume = Mathf.MoveTowards(_chip.volume, _chipTarget, chipVolume / 0.04f * dt);
            if (_chipTarget <= 0f && _chip.volume <= 0f && _chip.isPlaying) _chip.Stop();
        }

        void FadeOut(AudioSource src, float full, float dt)
        {
            src.volume = Mathf.MoveTowards(src.volume, 0f, full / musicFadeOut * dt);
            if (src.volume <= 0f) src.Stop();
        }

        void Drive(AudioSource src, float amount, float minPitch, float maxPitch, float volume)
        {
            float targetVol = amount > 0.02f ? volume * Mathf.Lerp(0.6f, 1f, amount) : 0f;
            src.volume = Mathf.MoveTowards(src.volume, targetVol, Time.deltaTime * 6f);
            src.pitch = Mathf.Lerp(minPitch, maxPitch, amount);
            if (src.volume > 0.001f && !src.isPlaying) src.Play();
            else if (src.volume <= 0.001f && src.isPlaying) src.Pause();
        }

        Coroutine _startRoutine;

        /// <summary>동전이 투입구로 들어가는 순간: 잘그락 떨어짐 → 바닥에 닿을 때 '딸깍 띠-링'(크레딧).</summary>
        public void PlayCoinInsert() => StartCoroutine(CoinSounds());

        System.Collections.IEnumerator CoinSounds()
        {
            PlayOne(coinInsert, 0.9f);
            yield return new WaitForSeconds(CreditAt);
            PlayOne(creditBeep, 0.6f);
        }

        public void OnStateChanged(ClawState prev, ClawState next)
        {
            if (prev == ClawState.Idle && next == ClawState.Moving)
            {
                _wonThisRound = false;
                if (_startRoutine != null) StopCoroutine(_startRoutine);
                _startRoutine = StartCoroutine(StartSequence());
            }
            if (prev == ClawState.Moving && next == ClawState.Descending)
            {
                if (_startRoutine != null) StopCoroutine(_startRoutine); // 시작 멜로디 전이면 음악을 시작하지 않는다
                _startRoutine = null;
                PlayOne(dropBeep, 0.6f); // 틱
                PlayOne(dropPress, 0.4f);
            }
            if (next == ClawState.Grabbing)
            {
                PlayOne(landThud, 1f); // 쿵
                PlayOne(clawClose, 0.8f);
            }
            if (next == ClawState.Releasing) PlayOne(clawOpen);
        }

        System.Collections.IEnumerator StartSequence()
        {
            // 판 시작: 슈우웅(기계 켜짐) → 시작 차임 → 차임 끝음 위로 판 중 음악.
            // 동전을 넣으면 WhooshAt초 뒤에 판이 시작되어 동전 소리와 이어진다.
            PlayOne(startWhoosh, 0.6f);
            PlayOne(roundStart, 0.3f);
            yield return new WaitForSeconds(ChimeAt - WhooshAt);
            if (machine != null && machine.State != ClawState.Moving) yield break;
            PlayJingle(startJingle);
            yield return new WaitForSeconds(TuneAt - ChimeAt);
            if (machine != null && machine.State != ClawState.Moving) yield break;
            _tune.volume = 0f;
            _tune.time = 0f;
            _tune.Play();
        }

        void OnRoundFinished()
        {
            if (!_wonThisRound)
            {
                PlayOne(lose, 1f);
                PlayJingle(failJingle);
            }
            _wonThisRound = false;
        }

        public void PlayTouch() => PlayOne(touch, 0.6f);

        /// <summary>출구로 가다 꺾는 곳·출구에서 '탁' 멈추는 소리. 빠를수록 크다.</summary>
        public void PlayCornerStop(float speed)
        {
            if (cornerStop == null) cornerStop = Shared("CornerStop()", ProceduralAudio.CornerStop);
            PlayOne(cornerStop, Mathf.Lerp(0.5f, 1.1f, Mathf.InverseLerp(0.05f, 0.35f, speed)));
        }
        public void PlayDrop() => PlayOne(prizeDrop);

        public void PlaySuccess()
        {
            PlayOne(success, 1.2f);
            PlayJingle(winJingle);
        }

        void PlayJingle(AudioClip clip)
        {
            if (clip == null || _jingle == null) return;
            _jingle.Stop();
            _jingle.clip = clip;
            _jingle.volume = jingleVolume;
            _jingle.Play();
        }

        void PlayOne(AudioClip c, float scale = 1f)
        {
            if (c != null && _sfx != null) _sfx.PlayOneShot(c, sfxVolume * scale);
        }
    }

    /// <summary>임시 효과음 생성(외부 파일 없이 동작 확인용).</summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;

        public static AudioClip MotorHum()
        {
            int n = Rate; // 1초 루프
            var d = new float[n];
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = 0.5f * Mathf.Sin(2 * Mathf.PI * 120f * t) + 0.25f * Mathf.Sin(2 * Mathf.PI * 240f * t)
                          + 0.12f * Mathf.Sin(2 * Mathf.PI * 360f * t) + 0.08f * (float)(rng.NextDouble() * 2 - 1);
                d[i] = s * 0.35f;
            }
            return Make("motor_hum", d);
        }

        /// <summary>낮게 깔리는 갈색 잡음(2초 루프, 양 끝을 교차 페이드).</summary>
        public static AudioClip RoomTone()
        {
            int n = Rate * 2, fade = Rate / 5;
            var d = new float[n + fade];
            var rng = new System.Random(11);
            float b = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                b = Mathf.Clamp(b + (float)(rng.NextDouble() * 2 - 1) * 0.02f, -1f, 1f) * 0.998f;
                d[i] = b * 0.6f;
            }
            var loop = new float[n];
            for (int i = 0; i < n; i++)
            {
                loop[i] = d[i];
                if (i < fade) loop[i] = Mathf.Lerp(d[n + i], d[i], i / (float)fade);
            }
            return Make("room_tone", loop);
        }

        public static AudioClip Clack(float length, float freq)
        {
            int n = (int)(Rate * length);
            var d = new float[n];
            var rng = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 60f);
                d[i] = env * (0.6f * Mathf.Sin(2 * Mathf.PI * freq * t) + 0.4f * (float)(rng.NextDouble() * 2 - 1));
            }
            return Make("clack", d);
        }

        /// <summary>갠트리가 끝 멈춤쇠에 '탁' 부딪히는 소리: 짧은 금속 딸깍 + 낮은 '툭' + 작은 떨림.</summary>
        public static AudioClip CornerStop()
        {
            const float length = 0.22f;
            int n = (int)(Rate * length);
            var d = new float[n];
            var rng = new System.Random(11);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float click = Mathf.Exp(-t * 90f) * (0.5f * Mathf.Sin(2 * Mathf.PI * 1250f * t) + 0.5f * (float)(rng.NextDouble() * 2 - 1));
                float knock = Mathf.Exp(-t * 28f) * Mathf.Sin(2 * Mathf.PI * (110f - 40f * t / length) * t);
                float rattle = Mathf.Exp(-t * 14f) * 0.12f * Mathf.Sin(2 * Mathf.PI * 2600f * t) * Mathf.Sin(2 * Mathf.PI * 31f * t);
                d[i] = 0.55f * click + 0.75f * knock + rattle;
            }
            return Make("corner_stop", d);
        }

        public static AudioClip Thud(float length, float freq)
        {
            int n = (int)(Rate * length);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 18f);
                float f = freq * (1f - 0.5f * t / length);
                d[i] = env * 0.9f * Mathf.Sin(2 * Mathf.PI * f * t);
            }
            return Make("thud", d);
        }

        /// <summary>
        /// 오락실 뽑기 기계풍 원곡 멜로디. 16분음표로 빠르게 올라간 뒤(빠라라라) 화음으로 치고(밤) 짧게 끊는다(빠).
        /// 같은 리듬을 음을 바꿔 두 번 반복하고, 성공 버전은 마지막을 높게 길게 끈다.
        /// </summary>
        public static AudioClip ArcadeJingle(bool win)
        {
            const float s16 = 0.082f;
            // (시작 박, 길이 박, 음 높이들(MIDI)) — 박 단위는 16분음표
            var notes = new System.Collections.Generic.List<(float at, float len, int[] keys)>();
            void Phrase(float at, int a, int b, int c, int d, int[] bam, int pa)
            {
                notes.Add((at, 1, new[] { a })); notes.Add((at + 1, 1, new[] { b }));
                notes.Add((at + 2, 1, new[] { c })); notes.Add((at + 3, 1, new[] { d }));
                notes.Add((at + 4, 2, bam));
                notes.Add((at + 6.5f, 1.2f, new[] { pa }));
            }
            Phrase(0, 79, 81, 84, 88, new[] { 76, 84, 91 }, 86);
            Phrase(9, 81, 84, 86, 89, new[] { 77, 86, 93 }, win ? 91 : 88);
            float tail = 18;
            if (win)
            {
                notes.Add((tail, 1, new[] { 84 })); notes.Add((tail + 1, 1, new[] { 88 }));
                notes.Add((tail + 2, 1, new[] { 91 })); notes.Add((tail + 3, 1, new[] { 93 }));
                notes.Add((tail + 4, 8, new[] { 84, 88, 91, 96 }));
                tail += 12;
            }
            int n = (int)(Rate * (tail * s16 + 0.6f));
            var d = new float[n];
            foreach (var (at, len, keys) in notes)
            {
                int start = (int)(Rate * at * s16);
                float dur = len * s16 * 0.92f;
                int count = Mathf.Min(n - start, (int)(Rate * (dur + 0.12f)));
                bool accent = keys.Length > 1;
                foreach (int key in keys)
                {
                    float f = 440f * Mathf.Pow(2f, (key - 69) / 12f);
                    for (int i = 0; i < count; i++)
                    {
                        float t = i / (float)Rate;
                        float env = Mathf.Min(1f, t / 0.004f) * (t < dur ? Mathf.Exp(-t * (accent ? 4f : 7f)) : Mathf.Exp(-dur * 7f) * Mathf.Exp(-(t - dur) * 40f));
                        float ph = 2 * Mathf.PI * f * t;
                        // 25% 펄스파 근사(칩튠 느낌)
                        float wave = Mathf.Sin(ph) + 0.7f * Mathf.Sin(2 * ph) + 0.33f * Mathf.Sin(3 * ph) + 0.18f * Mathf.Sin(5 * ph);
                        d[start + i] += env * wave * (0.16f / keys.Length) * (accent ? 1.4f : 1f);
                    }
                }
                if (accent)
                {
                    var rng = new System.Random(start);
                    int hit = Mathf.Min(n - start, Rate / 12);
                    for (int i = 0; i < hit; i++)
                        d[start + i] += (float)(rng.NextDouble() * 2 - 1) * 0.12f * Mathf.Exp(-i / (float)Rate * 45f);
                }
            }
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(d[i], -0.95f, 0.95f);
            return Make(win ? "arcade_jingle_win" : "arcade_jingle", d);
        }

        // ───────── 합성용 공통: 음 하나 그리기 ─────────
        public enum Wave { Sine, Triangle, Square, Pulse }

        static float Osc(Wave w, float phase)
        {
            float ph = phase - Mathf.Floor(phase);
            switch (w)
            {
                case Wave.Triangle: return 1f - 4f * Mathf.Abs(ph - 0.5f);
                case Wave.Square: return ph < 0.5f ? 0.7f : -0.7f;
                case Wave.Pulse: return ph < 0.25f ? 0.8f : -0.27f;
                default: return Mathf.Sin(2f * Mathf.PI * ph);
            }
        }

        /// <summary>at초부터 len초 동안 음 하나를 더한다. decay는 유지 중 지수 감쇠(초당), release는 끝난 뒤 꼬리.</summary>
        static void Note(float[] d, float at, float len, float hz, Wave w, float gain,
            float attack = 0.005f, float release = 0.03f, float decay = 0f, float hzEnd = -1f, float vibrato = 0f)
        {
            int start = Mathf.RoundToInt(at * Rate);
            int count = Mathf.RoundToInt((len + release) * Rate);
            float phase = 0f;
            for (int i = 0; i < count && start + i < d.Length; i++)
            {
                if (start + i < 0) continue;
                float t = i / (float)Rate;
                float f = hzEnd > 0f ? Mathf.Lerp(hz, hzEnd, Mathf.Clamp01(t / len)) : hz;
                if (vibrato > 0f) f *= 1f + vibrato * Mathf.Sin(2f * Mathf.PI * 5.5f * t) * Mathf.Clamp01((t - 0.12f) * 4f);
                phase += f / Rate;
                float env = Mathf.Min(1f, t / Mathf.Max(attack, 1e-4f)) * Mathf.Exp(-decay * Mathf.Min(t, len));
                if (t > len) env *= Mathf.Exp(-(t - len) / Mathf.Max(release, 1e-4f) * 4f);
                d[start + i] += Osc(w, phase) * gain * env;
            }
        }

        static void Noise(float[] d, float at, float len, float gain, float decay, int seed, float smooth = 0f)
        {
            var rng = new System.Random(seed);
            int start = Mathf.RoundToInt(at * Rate);
            float lp = 0f;
            for (int i = 0; i < len * Rate && start + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float x = (float)(rng.NextDouble() * 2 - 1);
                lp = smooth > 0f ? lp + (x - lp) * (1f - smooth) : x;
                d[start + i] += lp * gain * Mathf.Exp(-t * decay) * Mathf.Min(1f, t / 0.002f);
            }
        }

        static AudioClip Finish(string name, float[] d)
        {
            for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp(d[i], -0.95f, 0.95f);
            return Make(name, d);
        }

        /// <summary>금속끼리 부딪히는 짧은 '짤'(무작위 배음 두 개 + 딸깍 잡음).</summary>
        static void Clink(float[] d, float at, float gain, System.Random rng, float minHz = 2500f, float maxHz = 6500f)
        {
            float f1 = minHz + (float)rng.NextDouble() * (maxHz - minHz);
            float f2 = f1 * (1.45f + (float)rng.NextDouble() * 0.5f);
            float ring = 0.03f + (float)rng.NextDouble() * 0.06f;
            Note(d, at, 0.003f, f1, Wave.Sine, gain, 0.0008f, ring);
            Note(d, at, 0.003f, f2, Wave.Sine, gain * 0.5f, 0.0008f, ring * 0.7f);
            Noise(d, at, 0.006f, gain * 0.8f, 700f, rng.Next());
        }

        /// <summary>
        /// 동전 투입: 투입구에 밀어 넣는 '스륵' → 맑은 '팅' → 안쪽 통로로 떨어지며 부딪힘
        /// → 동전통의 동전 더미 위로 '잘그락' 쏟아짐(약 1.1초).
        /// </summary>
        public static AudioClip CoinInsert()
        {
            var d = new float[(int)(Rate * 1.15f)];
            var rng = new System.Random(42);
            // 스륵: 투입구 고무·금속에 동전이 미끄러져 들어감
            Noise(d, 0f, 0.07f, 0.09f, 25f, 1, smooth: 0.55f);
            Clink(d, 0.01f, 0.05f, rng, 4000f, 7000f);
            // 팅: 투입구 금속에 맑게 울림
            const float ting = 0.06f;
            Note(d, ting, 0.02f, 3150f, Wave.Sine, 0.2f, 0.001f, 0.35f);
            Note(d, ting, 0.02f, 5080f, Wave.Sine, 0.1f, 0.001f, 0.25f);
            Note(d, ting, 0.02f, 7420f, Wave.Sine, 0.05f, 0.001f, 0.15f);
            Noise(d, ting, 0.01f, 0.2f, 400f, 2);
            // 안쪽 통로로 떨어지며 벽에 부딪힘(점점 빨라짐)
            float at = 0.2f, gap = 0.09f;
            for (int k = 0; k < 5; k++)
            {
                Clink(d, at, 0.12f - k * 0.012f, rng, 2200f, 4800f);
                at += gap;
                gap *= 0.72f;
            }
            // 동전통: 바닥에 '툭' + 동전 더미 위로 '잘그락'
            float land = at + 0.02f;
            Note(d, land, 0.03f, 170f, Wave.Sine, 0.22f, 0.002f, 0.08f, hzEnd: 120f);
            Noise(d, land, 0.05f, 0.1f, 60f, 30, smooth: 0.4f);
            for (int k = 0; k < 18; k++)
            {
                // 처음엔 촘촘하고 크게, 뒤로 갈수록 드문드문 작게
                float u = (float)rng.NextDouble();
                float t = land + 0.32f * u * u;
                float g = 0.11f * (1f - 0.8f * u);
                Clink(d, t, g, rng, 2600f, 7000f);
            }
            return Finish("coin_insert", d);
        }

        /// <summary>미리듣기용: 칩 전자음 음높이 변화(슈우웅·위위윙)를 고정 길이로 그린다.</summary>
        public static AudioClip ChipSweep(float fromHz, float toHz, float length, float vibratoHz, float vibratoDepth, float gain)
        {
            var d = new float[(int)(Rate * (length + 0.05f))];
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float x = Mathf.Clamp01(t / length);
                float hz = Mathf.Lerp(fromHz, toHz, fromHz > toHz ? Mathf.SmoothStep(0f, 1f, x) : x);
                hz *= 1f + vibratoDepth * Mathf.Sin(2f * Mathf.PI * vibratoHz * t);
                phase += hz / Rate;
                float env = Mathf.Min(1f, t / 0.04f) * Mathf.Clamp01((length - t) / 0.04f + (t < length ? 0f : 0f));
                d[i] = Osc(Wave.Pulse, phase) * gain * env;
            }
            return Finish("chip_sweep", d);
        }

        /// <summary>
        /// 동전 인식: 동전이 바닥에 닿는 순간 기계 안 계전기 '딸깍' → 맑은 '띠-링'이 울리고 메아리처럼 번진다.
        /// 동전 잘그락 꼬리와 겹쳐 이어지도록 부드러운 삼각파를 쓴다.
        /// </summary>
        public static AudioClip CreditBeep()
        {
            var d = new float[(int)(Rate * 0.8f)];
            Noise(d, 0f, 0.012f, 0.25f, 300f, 21);
            Note(d, 0.002f, 0.004f, 1900f, Wave.Sine, 0.08f, 0.0005f, 0.02f);
            for (int echo = 0; echo < 3; echo++)
            {
                float at = 0.03f + echo * 0.11f, g = 0.17f * Mathf.Pow(0.45f, echo);
                Note(d, at, 0.06f, 1047f, Wave.Triangle, g, 0.003f, 0.04f);
                Note(d, at + 0.07f, 0.12f, 1568f, Wave.Triangle, g, 0.003f, 0.25f, decay: 4f);
                Note(d, at + 0.07f, 0.12f, 3136f, Wave.Sine, g * 0.25f, 0.003f, 0.15f, decay: 6f);
            }
            return Finish("credit_beep", d);
        }

        /// <summary>시작 '슈우웅': 동전 꼬리 밑에서 서서히 차오르며 음이 쭉 올라간다(끝은 차임과 겹친다).</summary>
        public static AudioClip StartWhoosh()
        {
            var d = new float[(int)(Rate * 1.0f)];
            Note(d, 0f, 0.75f, 220f, Wave.Triangle, 0.11f, 0.3f, 0.2f, hzEnd: 1320f);
            Note(d, 0f, 0.75f, 440f, Wave.Sine, 0.07f, 0.3f, 0.2f, hzEnd: 2640f);
            Note(d, 0f, 0.75f, 110f, Wave.Pulse, 0.04f, 0.35f, 0.15f, hzEnd: 660f);
            Noise(d, 0f, 0.85f, 0.05f, 2.5f, 3, smooth: 0.88f);
            return Finish("start_whoosh", d);
        }

        /// <summary>시작 차임: 맑은 종소리로 도·미·솔·도 올라가고 마지막 음을 길게 울린다(그 위로 기계 음악이 들어온다).</summary>
        public static AudioClip StartChime()
        {
            var d = new float[(int)(Rate * 1.8f)];
            int[] keys = { 84, 88, 91, 96 };
            for (int k = 0; k < keys.Length; k++)
            {
                float hz = 440f * Mathf.Pow(2f, (keys[k] - 69) / 12f);
                bool last = k == keys.Length - 1;
                float at = k * 0.13f;
                Note(d, at, last ? 0.9f : 0.12f, hz, Wave.Sine, 0.2f, 0.002f, last ? 0.5f : 0.3f, decay: last ? 1.8f : 5f);
                Note(d, at, last ? 0.9f : 0.12f, hz * 2f, Wave.Sine, 0.06f, 0.002f, 0.25f, decay: 6f);
            }
            return Finish("start_chime", d);
        }

        /// <summary>버튼 '틱'(사각파).</summary>
        public static AudioClip Beep(float freq, float length)
        {
            var d = new float[(int)(Rate * (length + 0.03f))];
            Note(d, 0f, length, freq, Wave.Square, 0.3f, 0.002f, 0.01f);
            return Finish("beep", d);
        }

        /// <summary>칩 전자음용 25% 펄스파 루프(재생 속도로 음높이를 바꾼다).</summary>
        public static AudioClip SquareLoop(float freq)
        {
            const int cycles = 50;
            int n = Mathf.RoundToInt(Rate * cycles / freq);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Osc(Wave.Pulse, i * freq / Rate) * 0.6f;
            return Make("chip_square", d);
        }

        /// <summary>'쿵': 집게가 바닥·인형에 크게 부딪힘. 깊은 저음(95→38Hz) + 둔탁한 충격 + 집게 금속 덜컹.</summary>
        public static AudioClip LandThud()
        {
            var d = new float[(int)(Rate * 0.65f)];
            var rng = new System.Random(77);
            Note(d, 0f, 0.35f, 95f, Wave.Sine, 0.95f, 0.002f, 0.15f, decay: 7f, hzEnd: 38f);
            Note(d, 0f, 0.08f, 190f, Wave.Triangle, 0.35f, 0.001f, 0.05f, decay: 30f, hzEnd: 90f);
            Noise(d, 0f, 0.14f, 0.5f, 30f, 9, smooth: 0.6f);
            Noise(d, 0f, 0.02f, 0.3f, 200f, 10);
            Clink(d, 0.004f, 0.14f, rng, 700f, 1500f);
            Clink(d, 0.05f, 0.08f, rng, 900f, 1800f);
            Clink(d, 0.11f, 0.04f, rng, 900f, 1800f);
            return Finish("land_thud", d);
        }

        /// <summary>윈치 모터 루프(1초): 굵은 톱니파 100Hz + 기어 맥동 20Hz + 높은 모터 휘파람.</summary>
        public static AudioClip WinchLoop()
        {
            var d = new float[Rate];
            var rng = new System.Random(5);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, x = 0f;
                for (int k = 1; k <= 6; k++) x += Mathf.Sin(2f * Mathf.PI * 100f * k * t) / k;
                float ripple = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 20f * t);
                lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.3f;
                d[i] = (x * 0.22f * ripple + 0.05f * Mathf.Sin(2f * Mathf.PI * 760f * t) + lp * 0.08f * ripple) * 0.9f;
            }
            return Make("winch_loop", d);
        }

        public readonly struct RumbleStyle
        {
            public readonly string PreviewName;
            public readonly float BeatSpacing, GungRelease, GroupRest, MotorHz, TimingJitter, StrengthJitter;
            public readonly int Groups, Seed, ShortBeats;

            public RumbleStyle(string previewName, float beatSpacing, float gungRelease, float groupRest, float motorHz,
                float timingJitter, float strengthJitter, int groups, int seed, int shortBeats = 3)
            {
                PreviewName = previewName;
                BeatSpacing = beatSpacing;
                GungRelease = gungRelease;
                GroupRest = groupRest;
                MotorHz = motorHz;
                TimingJitter = Mathf.Clamp(timingJitter, 0f, 0.3f);
                StrengthJitter = Mathf.Clamp01(strengthJitter);
                Groups = groups;
                Seed = seed;
                ShortBeats = shortBeats;
            }
        }

        /// <summary>간격과 세기가 불규칙한 4그룹을 담은 약 2.85초 기본 루프 설정.</summary>
        public static readonly RumbleStyle DefaultRumble = new RumbleStyle("rumble_E_irregular",
            0.10f, 0.28f, 0.12f, 63f, 0.25f, 0.3f, 4, 105);

        public static readonly RumbleStyle[] RumbleVariants =
        {
            new RumbleStyle("rumble_A_veryslow", 0.16f, 0.40f, 0.20f, 55f, 0.08f, 0.08f, 2, 101),
            new RumbleStyle("rumble_B_slow", 0.12f, 0.32f, 0.14f, 60f, 0.08f, 0.08f, 2, 102),
            new RumbleStyle("rumble_C_current", 0.09f, 0.26f, 0.178f, 66.7f, 0f, 0f, 1, 91),
            new RumbleStyle("rumble_D_fast", 0.065f, 0.18f, 0.08f, 72f, 0.08f, 0.08f, 3, 104),
            DefaultRumble,
            new RumbleStyle("rumble_F_continuous", 0.075f, 0f, 0f, 68f, 0.2f, 0.35f, 1, 106, shortBeats: 20),
        };

        /// <summary>연속 모터 위에 불규칙한 네 그룹이 이어지는 약 2.85초 루프.</summary>
        public static AudioClip RumbleLoop() => RumbleLoop(DefaultRumble);

        /// <summary>박 간격과 강약을 조절할 수 있는 레일 모터 루프.</summary>
        public static AudioClip RumbleLoop(RumbleStyle style)
        {
            const float attack = 0.012f;
            const float turn = 2f * Mathf.PI;
            const float noiseFollow = 0.045f;
            if (style.Groups < 1 || style.ShortBeats < 1 || style.MotorHz <= 0f || style.GungRelease < 0f ||
                style.GroupRest < 0f || !(style.BeatSpacing * (1f - 2f * style.TimingJitter) > attack))
                throw new System.ArgumentOutOfRangeException(nameof(style));

            bool hasGung = style.GungRelease > 0f;
            int beatsPerGroup = style.ShortBeats + (hasGung ? 1 : 0);
            float groupLength = style.ShortBeats * style.BeatSpacing + style.GroupRest;
            if (hasGung) groupLength += attack + style.GungRelease;
            var d = new float[Mathf.RoundToInt(Rate * style.Groups * groupLength)];
            float loopLength = d.Length / (float)Rate;
            int motorCycles = Mathf.Max(1, Mathf.RoundToInt(style.MotorHz * loopLength));
            float motorHz = motorCycles * Rate / (float)d.Length;

            // 잡음 시퀀스를 박 배치와 분리해 기본 루프의 파형도 그대로 유지한다.
            var timingRng = new System.Random(style.Seed + 1);
            var rng = new System.Random(style.Seed);
            var beats = new (float Start, float Release, float Strength)[beatsPerGroup * style.Groups];
            float shortRelease = 0.066f * (style.BeatSpacing / 0.09f);
            for (int i = 0; i < beats.Length; i++)
            {
                int beatInGroup = i % beatsPerGroup;
                bool finalBeat = hasGung && beatInGroup == style.ShortBeats;
                float at = i / beatsPerGroup * groupLength + beatInGroup * style.BeatSpacing;
                if (i > 0) at += (float)(timingRng.NextDouble() * 2 - 1) * style.TimingJitter * style.BeatSpacing;
                float strength = 1f + (float)(timingRng.NextDouble() * 2 - 1) * style.StrengthJitter;
                beats[i] = (at, finalBeat ? style.GungRelease : shortRelease, (finalBeat ? 1f : 0.9f) * strength);
            }
            for (int i = 0; i < beats.Length; i++)
            {
                float nextAt = i + 1 < beats.Length ? beats[i + 1].Start : loopLength;
                beats[i].Release = Mathf.Min(beats[i].Release, nextAt - beats[i].Start - attack);
            }

            float noiseLow = 0f, noiseBody = 0f;
            int beatIndex = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                if (beatIndex + 1 < beats.Length && t >= beats[beatIndex + 1].Start) beatIndex++;
                var step = beats[beatIndex];
                float beatTime = t - step.Start;
                float release = step.Release;
                float beat = Mathf.SmoothStep(0f, 1f, beatTime / attack)
                           * Mathf.SmoothStep(1f, 0f, (beatTime - attack) / release);
                float load = beat * step.Strength;

                // 음높이는 박마다 ±4.5% 흔들리고, 박이 끝날 때 원래 위상으로 돌아온다.
                float beatDuration = attack + release;
                float beatPhase = turn * Mathf.Clamp01(beatTime / beatDuration);
                float phase = turn * motorCycles * (i / (float)d.Length);
                phase += motorHz * 0.045f * beatDuration * (1f - Mathf.Cos(beatPhase));

                float motor = 0f;
                for (int k = 1; k <= 4; k++) motor += Mathf.Sin(k * phase) / k;

                // 두 번 저역통과한 잡음으로 덜컹거림을 보태고, 박 사이에는 모터만 남긴다.
                float noise = (float)(rng.NextDouble() * 2 - 1);
                noiseLow += (noise - noiseLow) * noiseFollow;
                noiseBody += (noiseLow - noiseBody) * noiseFollow;
                d[i] = motor * 0.33f * Mathf.LerpUnclamped(0.55f, 1f, load) + noiseBody * 0.6f * load;
            }
            return Finish("rumble_loop", d);
        }

        /// <summary>실패 '띠로리~': 반음씩 내려가다 마지막 음을 떨며 길게 끈다(칩 전자음).</summary>
        public static AudioClip FailJingle()
        {
            var d = new float[(int)(Rate * 1.6f)];
            float[] hz = { 392f, 370f, 349f };
            for (int k = 0; k < hz.Length; k++)
            {
                Note(d, k * 0.2f, 0.17f, hz[k], Wave.Pulse, 0.17f, 0.004f, 0.03f);
                Note(d, k * 0.2f, 0.17f, hz[k] * 0.5f, Wave.Triangle, 0.12f, 0.004f, 0.03f);
            }
            Note(d, 0.6f, 0.75f, 330f, Wave.Pulse, 0.17f, 0.004f, 0.2f, decay: 0.8f, hzEnd: 300f, vibrato: 0.035f);
            Note(d, 0.6f, 0.75f, 165f, Wave.Triangle, 0.12f, 0.004f, 0.2f, decay: 0.8f, hzEnd: 150f);
            return Finish("fail_jingle", d);
        }

        /// <summary>지폐 교환기: 지폐가 '위잉' 빨려 들어감 → 확인 '삑' → 동전이 받침에 '촤르륵' 쏟아짐.</summary>
        public static AudioClip BillChange()
        {
            var d = new float[(int)(Rate * 1.6f)];
            var rng = new System.Random(13);
            Note(d, 0f, 0.55f, 140f, Wave.Square, 0.08f, 0.03f, 0.05f, hzEnd: 180f);
            Noise(d, 0f, 0.55f, 0.06f, 1f, 31, smooth: 0.8f);
            Note(d, 0.62f, 0.07f, 1760f, Wave.Square, 0.1f, 0.002f, 0.02f);
            Noise(d, 0.75f, 0.02f, 0.2f, 200f, 32);
            for (int k = 0; k < 14; k++)
            {
                float u = (float)rng.NextDouble();
                Clink(d, 0.78f + 0.5f * u * u, 0.14f * (1f - 0.7f * u), rng, 2200f, 6000f);
            }
            return Finish("bill_change", d);
        }

        /// <summary>
        /// 판 중 기계 음악(원곡): A단조 150bpm 8마디 루프. 시간에 쫓기는 인형뽑기 기계 느낌.
        /// 화성 Am–F–G–E(E장조로 계속 앞으로 미는 느낌), 16분 아르페지오, 8분 베이스 펄스,
        /// 매 박 킥 + 2·4박 스네어 + 16분 하이햇, 펄스파 멜로디.
        /// </summary>
        public static AudioClip MachineTune()
        {
            const float bpm = 150f;
            float beat = 60f / bpm, eighth = beat / 2f, sixteenth = beat / 4f;
            const int bars = 8;
            var d = new float[Mathf.RoundToInt(Rate * beat * 4 * bars)];
            float Hz(int key) => 440f * Mathf.Pow(2f, (key - 69) / 12f);
            int[,] melody =
            {
                { 81, 81, 84, -1, 83, 81, 79, 81 },
                { 77, -1, 81, -1, 84, 0, 83, 81 },
                { 79, -1, 83, -1, 86, 0, 84, 83 },
                { 80, 0, 83, 0, 88, 0, 86, 83 },
                { 81, 84, 88, 84, 81, 84, 88, 89 },
                { 89, 0, 88, 86, 84, 0, 81, -1 },
                { 86, 0, 84, 83, 79, 0, 83, 86 },
                { 88, 0, 0, -1, 80, 83, 86, 88 },
            };
            int[][] chords = { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 59, 62 }, new[] { 52, 56, 59 } };
            for (int bar = 0; bar < bars; bar++)
            {
                float barAt = bar * beat * 4;
                var chord = chords[bar % 4];
                // 멜로디(펄스파, 또렷하게)
                for (int k = 0; k < 8; k++)
                {
                    int key = melody[bar, k];
                    if (key <= 0) continue;
                    int len = 1;
                    while (k + len < 8 && melody[bar, k + len] == 0) len++;
                    Note(d, barAt + k * eighth, eighth * len * 0.8f, Hz(key), Wave.Pulse, 0.13f, 0.003f, 0.03f, decay: 1.5f);
                }
                // 16분 아르페지오(화음을 위아래로 빠르게)
                int[] order = { 0, 1, 2, 1 };
                for (int k = 0; k < 16; k++)
                    Note(d, barAt + k * sixteenth, sixteenth * 0.6f, Hz(chord[order[k % 4]] + 12 + (k >= 8 ? 12 : 0)), Wave.Square, 0.03f, 0.002f, 0.02f, decay: 8f);
                // 8분 베이스 펄스(근음, 박 끝은 옥타브)
                int root = chord[0] - 24;
                for (int k = 0; k < 8; k++)
                {
                    Note(d, barAt + k * eighth, eighth * 0.7f, Hz(k % 2 == 1 ? root + 12 : root), Wave.Pulse, 0.12f, 0.002f, 0.02f, decay: 4f);
                    Note(d, barAt + k * eighth, eighth * 0.7f, Hz(root), Wave.Triangle, 0.14f, 0.002f, 0.02f, decay: 3f);
                }
                // 드럼: 매 박 킥, 2·4박 스네어, 16분 하이햇(박 머리 강하게)
                for (int b = 0; b < 4; b++)
                {
                    float at = barAt + b * beat;
                    Note(d, at, 0.11f, 130f, Wave.Sine, 0.38f, 0.002f, 0.03f, decay: 20f, hzEnd: 50f);
                    if (b % 2 == 1)
                    {
                        Note(d, at, 0.05f, 220f, Wave.Triangle, 0.12f, 0.002f, 0.02f, decay: 30f, hzEnd: 170f);
                        Noise(d, at, 0.12f, 0.13f, 30f, bar * 8 + b, smooth: 0.2f);
                    }
                    for (int h = 0; h < 4; h++)
                        Noise(d, at + h * sixteenth, 0.025f, h == 2 ? 0.045f : 0.025f, 150f, 300 + bar * 16 + b * 4 + h);
                }
                // 4마디마다 끝에 스네어 몰아치기
                if (bar % 4 == 3)
                    for (int h = 0; h < 4; h++)
                        Noise(d, barAt + 3 * beat + h * sixteenth, 0.06f, 0.06f + h * 0.02f, 45f, 900 + bar * 4 + h, smooth: 0.2f);
            }
            return Finish("machine_tune", d);
        }

        public static AudioClip Fanfare()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            float noteLen = 0.13f;
            int n = (int)(Rate * (noteLen * notes.Length + 0.5f));
            var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int start = (int)(Rate * noteLen * k);
                float len = k == notes.Length - 1 ? 0.6f : noteLen;
                int cnt = Mathf.Min(n - start, (int)(Rate * len));
                for (int i = 0; i < cnt; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Min(1f, t * 80f) * Mathf.Exp(-t * (k == notes.Length - 1 ? 3f : 10f));
                    d[start + i] += env * 0.4f * (Mathf.Sin(2 * Mathf.PI * notes[k] * t) + 0.3f * Mathf.Sin(4 * Mathf.PI * notes[k] * t));
                }
            }
            return Make("fanfare", d);
        }

        static AudioClip Make(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}

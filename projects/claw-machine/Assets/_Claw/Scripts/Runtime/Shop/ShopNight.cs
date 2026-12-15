using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Claw
{
    [Serializable]
    public sealed class ShopGhostVisual
    {
        public GhostDef definition;
        public GameObject model, face;
        public Vector3 eyeLocal, faceEyeLocal;
        public bool coinSounds;
    }

    [DefaultExecutionOrder(100)]
    public sealed class ShopNight : MonoBehaviour
    {
        public GameObject presentationRoot, auraTemplate, talismanTemplate;
        public ShopGhostVisual[] ghosts;
        public SpiritSight sight;
        public Volume awarenessVolume;
        public AudioSource sound, voice, changerSound;

        sealed class Actor
        {
            public NightGhost entry;
            public GhostData data;
            public ShopGhostVisual visual;
            public GameObject model;
            public Renderer[] renderers;
            public AudioSource source;
            public PossessedPrize prize;
            public bool discovered, sealedGhost, visible;
            public float nextStep, nextCount, shakeUntil, shakeForce;
            public int lastShakeRound = -1;
        }

        readonly List<Actor> _actors = new();
        readonly List<string> _inView = new();
        readonly List<string> _exits = new();
        readonly NightRoundProgress[] _completedRound = new NightRoundProgress[1];
        ShopRun _run;
        NightRoundProgress[] _rounds;
        Actor _escaping;
        bool _sealing, _giveUp;
        float _sealScale, _failureUntil, _nextChanger;
        int _giveUpStep;
        bool _wasLooking;

        public bool BlocksInput => _sealing || _giveUpStep > 0 || _failureUntil > 0f;
        public bool Sealing => _sealing;
        public float SealBaseScale => _sealScale;
        public int Scares { get; private set; }
        public string ShownGhostId => _actors.Count > 0 ? _actors[0].entry.ghostId : null;

        public DayScript MainStory() => DayScript.MainStory(
            ghosts.Length > 1 ? ghosts[1].definition.data : null,
            ghosts.Length > 0 ? ghosts[0].definition.data : null);

        public void Begin(ShopRun run)
        {
            _run = run;
            Scares = 0;
            _escaping = null;
            _wasLooking = false;
            enabled = true;
            sight.ExternallyDriven = true;
            SetPresentationActive(true);
            sight.Usable = false;
            sight.Frozen = false;
            sight.SetAwareness(0f);
            awarenessVolume.weight = 0f;
            foreach (var entry in run.Cycle.State.night.roster)
            {
                if (entry.status is not (GhostStatus.Active or GhostStatus.Wandering)) continue;
                var data = run.Cycle.Story.FindGhost(entry.ghostId);
                var visual = Array.Find(ghosts, item => item.definition.data.id == entry.ghostId) ?? ghosts[0];
                var model = Instantiate(visual.model, presentationRoot.transform);
                model.SetActive(true);
                var actor = new Actor
                {
                    entry = entry, data = data, visual = visual, model = model,
                    renderers = model.GetComponentsInChildren<Renderer>(true), visible = true,
                    source = model.AddComponent<AudioSource>(), nextStep = Time.time + BalanceConfig.GhostApproachInterval,
                    nextCount = Time.time + BalanceConfig.GhostApproachInterval
                };
                actor.source.spatialBlend = 1f;
                actor.source.minDistance = 0.6f;
                actor.source.maxDistance = 11f;
                var cabinet = entry.machineId.HasValue ? run.cabinets[entry.machineId.Value] : null;
                Vector3 start = cabinet != null ? cabinet.machine.standPoint.position : run.changer.transform.position;
                if (cabinet == null) start -= run.changer.transform.forward * 0.8f;
                Place(actor, start);
                Show(actor, false);
                if (cabinet != null)
                {
                    foreach (var pair in cabinet.Displayed)
                    {
                        if (pair.Value.possessedBy != entry.ghostId) continue;
                        Attach(actor, cabinet, pair.Key);
                        break;
                    }
                }
                _actors.Add(actor);
            }
            _nextChanger = Time.time + BalanceConfig.ChangerCoinInterval;
            if (run.Cycle.Night.IsQuiet)
            {
                changerSound.PlayOneShot(HorrorAudio.CoinDrop(), 0.42f);
                run.hud.Say("…교환기 안에서 동전이 한 번 울렸다.", 2.5f);
            }
            else Say(VoiceLines.NightStart);
        }

        void Attach(Actor actor, ShopPrizes cabinet, Prize prize)
        {
            var possessed = prize.gameObject.AddComponent<PossessedPrize>();
            actor.prize = possessed;
            possessed.machine = cabinet.machine;
            possessed.watcher = _run.player.transform;
            possessed.sight = sight;
            var record = _run.Cycle.State.ghosts.Find(ghost => ghost.ghostId == actor.entry.ghostId);
            possessed.Configure(actor.data, record?.strength ?? 0);
            var visual = Instantiate(auraTemplate, prize.transform);
            visual.SetActive(true);
            possessed.aura = visual.GetComponentsInChildren<Renderer>(true);
            possessed.auraLight = visual.GetComponentInChildren<Light>(true);
            possessed.talisman = Instantiate(talismanTemplate, prize.transform);
            possessed.talisman.SetActive(false);
            foreach (var renderer in possessed.aura) renderer.enabled = false;
            if (possessed.auraLight != null) possessed.auraLight.enabled = false;

            var shake = Array.Find(actor.data.resistances, resistance => resistance.kind == ResistanceKind.Shake);
            if (shake == null) return;
            void Shake()
            {
                int round = _run.Cycle.Night.RemainingAttempts(actor.entry.machineId.Value);
                if (actor.lastShakeRound == round) return;
                actor.lastShakeRound = round;
                if (DaySeed.Fraction(_run.Cycle.State.slotSeed, _run.Cycle.State.day, "ghost-shake-" + actor.entry.ghostId, round)
                    >= shake.chancePerRound) return;
                actor.shakeUntil = Time.time + shake.duration;
                actor.shakeForce = shake.force * NightRules.ResistanceMultiplier(record?.strength ?? 0);
                cabinet.machine.clawBody.AddForce(Vector3.down * actor.shakeForce, ForceMode.VelocityChange);
                actor.source.PlayOneShot(HorrorAudio.Creak(), 0.7f);
            }
            if (shake.shakeTrigger == ResistanceKind.Pull) possessed.PulledDown += Shake;
            else if (shake.shakeTrigger == ResistanceKind.Dodge) possessed.Dodged += Shake;
        }

        public bool QueueExit(int index, Prize prize, string ghostId)
        {
            if (_run.Cycle.Phase != DayPhase.Night || string.IsNullOrEmpty(ghostId)) return false;
            _exits.Add(ghostId);
            var body = prize.Body;
            var chute = _run.cabinets[index].machine.GetComponentInChildren<ExitChute>();
            body.isKinematic = true;
            if (chute != null && chute.prizeTray != null) body.position = chute.prizeTray.position;
            return true;
        }

        public void RoundFinished(int machineId, float idleSeconds, bool sleeping)
        {
            _completedRound[0] = new NightRoundProgress
                { machineId = machineId, idle = true, allPrizesSleeping = sleeping, idleSeconds = idleSeconds };
            _rounds = _completedRound;
        }

        public void Tick(bool phoneOpen)
        {
            if (_failureUntil > 0f)
            {
                if (_escaping != null) MoveAway(_escaping);
                if (Time.time >= _failureUntil) Finish();
                return;
            }
            if (_sealing || _giveUpStep > 0 || _run.Cycle.Phase != DayPhase.Night) return;
            var cycle = _run.Cycle;
            sight.Usable = !phoneOpen && _actors.Count > 0;
            bool looking = sight.Usable && (sight.SimulatedHold || SpiritSight.KeyHeld);
            _inView.Clear();
            foreach (var actor in _actors)
                if (actor.entry.status == GhostStatus.Active && InView(actor)) _inView.Add(actor.entry.ghostId);
            bool awarenessWasFull = sight.Awareness >= BalanceConfig.AwarenessFull;
            sight.Tick(Time.deltaTime, NightRules.AwarenessRise(cycle.State.night, cycle.Story, cycle.State.ghosts, _inView));
            awarenessVolume.weight = sight.Awareness;
            float awareness = awarenessWasFull ? BalanceConfig.AwarenessFull : sight.Awareness;
            var next = cycle.EvaluateNightFrame(awareness, _exits.Count > 0 ? _exits : null, _rounds, _giveUp);
            _exits.Clear();
            _rounds = null;
            _giveUp = false;
            Respond(next);
            if (next is NightAction.Failed or NightAction.SealPrompt) return;
            foreach (var actor in _actors)
            {
                if (actor.sealedGhost) continue;
                Show(actor, looking);
                if (looking && !actor.discovered && InView(actor))
                {
                    actor.discovered = true;
                    if (actor.data.dialogueIds.Length == 0) Say(VoiceLines.GhostFound);
                    else Say(actor.data.dialogueIds[0]);
                }
                if (!actor.visual.coinSounds) continue;
                if (!looking && (_wasLooking || Time.time >= actor.nextStep)) Approach(actor);
                if (Time.time >= actor.nextCount)
                {
                    actor.nextCount = Time.time + BalanceConfig.GhostCountInterval;
                    actor.source.PlayOneShot(HorrorAudio.ChildCoinCount(), 0.55f);
                    if (Time.time >= _nextChanger)
                    {
                        changerSound.PlayOneShot(HorrorAudio.CoinDrop(), 0.48f);
                        _nextChanger = Time.time + BalanceConfig.ChangerCoinInterval;
                    }
                }
            }
            _wasLooking = looking;
        }

        public bool Door()
        {
            if (BlocksInput) return false;
            if (_exits.Count > 0 || _rounds != null) return false;
            if (_run.Cycle.Night.CanLeave && _run.Cycle.FinishNightAtDoor())
            {
                Finish();
                return true;
            }
            _giveUpStep = 1;
            _run.SetNightControl(false);
            ShowGiveUp();
            return true;
        }

        void ShowGiveUp() => _run.hud.ShowGiveUp(_giveUpStep == 2, () => ConfirmGiveUp(), CancelGiveUp);

        public bool ConfirmGiveUp()
        {
            if (_giveUpStep == 0 || _run.IsPaused) return false;
            if (_giveUpStep == 1)
            {
                _giveUpStep = 2;
                ShowGiveUp();
            }
            else
            {
                _giveUpStep = 0;
                _giveUp = true;
                _run.hud.HideDialog();
                Tick(false);
            }
            return true;
        }

        void CancelGiveUp()
        {
            if (_run.IsPaused) return;
            _giveUpStep = 0;
            _run.hud.HideDialog();
            _run.SetNightControl(true);
        }

        public bool Seal()
        {
            if (!_sealing || _run.IsPaused) return false;
            string id = _run.Cycle.Night.GhostToSeal;
            var next = _run.Cycle.SealNightPrize();
            var actor = _actors.Find(item => item.entry.ghostId == id);
            if (actor != null && actor.entry.status == GhostStatus.Sealed)
            {
                actor.sealedGhost = true;
                actor.prize?.Seal();
                Show(actor, false);
                sound.PlayOneShot(HorrorAudio.Seal(), 0.46f);
                Say(VoiceLines.Seal);
            }
            ReleaseSeal();
            _run.hud.HideDialog();
            Respond(next);
            if (!BlocksInput && _run.Cycle.Phase == DayPhase.Night) _run.SetNightControl(true);
            return true;
        }

        void Respond(NightAction action)
        {
            if (action == NightAction.SealPrompt)
            {
                _run.ClosePhone();
                _run.SetNightControl(false);
                _sealScale = Time.timeScale;
                Time.timeScale = 0f;
                _sealing = true;
                _run.hud.ShowSeal(_run.Cycle.State.tools.talisman, () => Seal());
            }
            else if (action == NightAction.Failed) StartFailure();
        }

        void StartFailure()
        {
            _run.ClosePhone();
            _run.SetNightControl(false);
            _run.hud.HideDialog();
            _run.StopNightRound();
            sight.Usable = false;
            sight.Tick(0f, 0f);
            foreach (var actor in _actors)
            {
                Show(actor, false);
                if (actor.prize != null) actor.prize.enabled = false;
            }
            var failure = _run.Cycle.State.night.nightFailed;
            string line = failure switch
            {
                NightFailure.AwarenessFull => VoiceLines.AwarenessFail,
                NightFailure.NoTalisman => VoiceLines.Miss,
                NightFailure.NoAttempts => VoiceLines.Exhausted,
                _ => VoiceLines.GiveUp
            };
            if (failure == NightFailure.AwarenessFull)
            {
                Actor nearest = null;
                float distance = float.PositiveInfinity;
                foreach (var actor in _actors)
                {
                    if (actor.sealedGhost || actor.entry.status != GhostStatus.Escaped) continue;
                    float d = (actor.model.transform.position - sight.eye.transform.position).sqrMagnitude;
                    if (d >= distance) continue;
                    distance = d;
                    nearest = actor;
                }
                if (nearest != null) ShowFace(nearest.visual, _run.lighting);
                Scares++;
                sound.PlayOneShot(HorrorAudio.Scream(), 0.87f);
            }
            else if (failure == NightFailure.NoTalisman)
            {
                _escaping = _actors.Find(actor => actor.entry.ghostId == _run.Cycle.Night.MissedAtExit);
                if (_escaping != null)
                {
                    if (_escaping.prize != null)
                    {
                        Place(_escaping, _escaping.prize.transform.position);
                        _escaping.prize.gameObject.SetActive(false);
                    }
                    Show(_escaping, true);
                    _escaping.source.PlayOneShot(HorrorAudio.Whisper(2), 0.6f);
                }
            }
            Say(line);
            _failureUntil = Time.time + (failure == NightFailure.AwarenessFull
                ? BalanceConfig.NightScareSeconds : BalanceConfig.NightFailureSeconds);
        }

        void MoveAway(Actor actor)
        {
            var pos = actor.model.transform.position;
            var direction = pos - sight.eye.transform.position;
            direction.y = 0f;
            actor.model.transform.position = pos + direction.normalized * (BalanceConfig.GhostEscapeSpeed * Time.deltaTime);
        }

        public void ShowFace(ShopGhostVisual visual, ShopModeLighting lighting)
        {
            var face = visual.face;
            if (face == null) return;
            lighting.DimFlashlightForScare();
            var eye = sight.eye.transform;
            var rotation = Quaternion.LookRotation(-eye.forward, eye.up);
            face.transform.SetPositionAndRotation(eye.position + eye.forward * BalanceConfig.ScareFaceDistance
                - rotation * visual.faceEyeLocal, rotation);
            face.SetActive(true);
        }

        public void SetPresentationActive(bool active)
        {
            presentationRoot.SetActive(active);
            sight.eye.GetUniversalAdditionalCameraData().renderPostProcessing = active;
        }

        void Place(Actor actor, Vector3 position)
        {
            position.y = 0.02f;
            Vector3 to = _run.player.transform.position - position;
            to.y = 0f;
            actor.model.transform.SetPositionAndRotation(position,
                to.sqrMagnitude > 0.001f ? Quaternion.LookRotation(to) : Quaternion.identity);
        }

        void Approach(Actor actor)
        {
            actor.nextStep = Time.time + BalanceConfig.GhostApproachInterval;
            Vector3 from = actor.model.transform.position;
            Vector3 to = _run.player.transform.position - from;
            to.y = 0f;
            float step = Mathf.Min(BalanceConfig.GhostApproachStep, to.magnitude - BalanceConfig.GhostStandOff);
            if (step <= 0f) return;
            if (Physics.Raycast(from + Vector3.up * 0.55f, to.normalized, step + 0.12f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;
            Place(actor, from + to.normalized * step);
            actor.source.PlayOneShot(HorrorAudio.BareSteps(), 0.72f);
        }

        bool InView(Actor actor)
        {
            var point = sight.eye.WorldToViewportPoint(actor.model.transform.TransformPoint(actor.visual.eyeLocal));
            return point.z > 0f && point.x > 0f && point.x < 1f && point.y > 0f && point.y < 1f;
        }

        static void Show(Actor actor, bool visible)
        {
            if (actor.visible == visible) return;
            actor.visible = visible;
            foreach (var renderer in actor.renderers) renderer.enabled = visible;
            if (actor.prize == null) return;
            foreach (var renderer in actor.prize.aura) renderer.enabled = visible;
            if (actor.prize.auraLight != null) actor.prize.auraLight.enabled = visible;
        }

        public void Say(string id)
        {
            if (VoiceLines.TryGetSubtitle(id, out var subtitle)) _run.hud.Say(subtitle, 2.5f);
            var clip = VoiceLines.LoadClip(id);
            if (clip != null && voice != null) voice.PlayOneShot(clip);
        }

        void LateUpdate()
        {
            if (_run == null || _run.IsPaused || BlocksInput) return;
            foreach (var actor in _actors)
                if (Time.time < actor.shakeUntil)
                {
                    float t = Time.time * 68f;
                    sight.eye.transform.Rotate(Mathf.Sin(t) * actor.shakeForce * 0.5f, 0f,
                        Mathf.Cos(t * 0.88f) * actor.shakeForce);
                    break;
                }
            _run.lighting.ApplyNightFlashlight(_run.cameraRig.AtMachine, sight.Weight);
        }

        void Finish()
        {
            _failureUntil = 0f;
            _giveUpStep = 0;
            ReleaseSeal();
            foreach (var actor in _actors)
            {
                if (actor.prize != null)
                {
                    if (actor.prize.Prize.Won) actor.prize.gameObject.SetActive(false);
                    if (actor.prize.aura.Length > 0 && actor.prize.aura[0] != null)
                        Destroy(actor.prize.aura[0].transform.parent.gameObject);
                    Destroy(actor.prize.talisman);
                    Destroy(actor.prize);
                }
                Destroy(actor.model);
            }
            _actors.Clear();
            foreach (var visual in ghosts) visual.face.SetActive(false);
            SetPresentationActive(false);
            _run.lighting.ApplyNightFlashlight(false, 0f);
            _run.ShowNightResult();
            enabled = false;
        }

        void ReleaseSeal()
        {
            if (!_sealing) return;
            _sealing = false;
            Time.timeScale = _sealScale;
        }

        void OnDestroy() => ReleaseSeal();
    }
}

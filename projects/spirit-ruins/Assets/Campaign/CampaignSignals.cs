using UnityEngine;

namespace SpiritRuins.Campaign
{
    internal enum FieldSound { Step, Land, MissedStomp, Rebound, ChangeSpirit, Unavailable, Shatter, Device, Gold, Warning, Release, Result, Purchase, Jump, Coin, Relic, Beacon }

    public partial class CampaignStage
    {
        // Short signatures have separate envelopes so a warning remains distinct from
        // a collectible or a menu confirmation even when several cues share a beat.
        private static readonly int[][] SignalNotes={
            new[]{33},new[]{41,36},new[]{39,31},new[]{52,64},new[]{76,83},
            new[]{45,42},new[]{83,62,40},new[]{62,69,74},new[]{83,90,95},new[]{92,94},
            new[]{62,66,69,74},new[]{64,67,71,76},new[]{76,81}};
        private static readonly float[] NoteLengths={.035f,.045f,.065f,.065f,.065f,.045f,.060f,.065f,.065f,.12f,.12f,.1f,.070f};
        private static readonly AudioClip[] SignalClips=new AudioClip[(int)FieldSound.Beacon+1];
        private float nextFootfall;
        private float nextDeniedSound;
        private bool hittingEnemy, wasFighting;

        internal void Signal(FieldSound signal)
        {
            if(!effects || SpiritRuins.Title.TitleSession.EffectsVolume<=0)return;
            if(signal==FieldSound.Unavailable)
            {
                if(Time.unscaledTime<nextDeniedSound)return;
                nextDeniedSound=Time.unscaledTime+.55f;
            }
            int index=(int)signal;
            if(!SignalClips[index])SignalClips[index]=MakeSignal(signal);
            if (signal == FieldSound.Warning)
            {
                if (!warningVoice)
                {
                    warningVoice = gameObject.AddComponent<AudioSource>();
                    warningVoice.playOnAwake = false;
                    warningVoice.priority = 32;
                }
                warningVoice.volume = SpiritRuins.Title.TitleSession.EffectsVolume;
                warningVoice.PlayOneShot(SignalClips[index]);
            }
            else Cue(SignalClips[index]);
        }

        private static AudioClip MakeSignal(FieldSound kind)
        {
            // Field actions are short material sounds. Reserve melodic intervals for guardian
            // warnings, spirit changes and the conclusion of a fight.
            switch(kind)
            {
                case FieldSound.Jump: return MakeFoley(kind,.105f,150,82,.033f,.11f,18);
                case FieldSound.Coin: return MakeFoley(kind,.055f,1370,1360,.105f,.015f,72);
                case FieldSound.Gold: return MakeFoley(kind,.13f,1700,1690,.13f,.012f,27);
                case FieldSound.Device: return MakeFoley(kind,.18f,155,64,.17f,.15f,23);
                case FieldSound.Relic: return MakeFoley(kind,.13f,440,410,.12f,.05f,29);
                case FieldSound.Beacon: return MakeFoley(kind,.12f,385,310,.095f,.06f,31);
                case FieldSound.Unavailable: return MakeFoley(kind,.04f,145,100,.045f,.03f,89);
                case FieldSound.Rebound: return MakeFoley(kind,.095f,123,188,.12f,.07f,35);
            }
            const int rate=22050;
            int index=(int)kind;
            int[] notes=SignalNotes[index];
            int frames=Mathf.RoundToInt(NoteLengths[index]*rate);
            var data=new float[frames*notes.Length];
            bool rough=kind==FieldSound.Step || kind==FieldSound.Land || kind==FieldSound.MissedStomp || kind==FieldSound.Shatter;
            float level=kind==FieldSound.Step?.055f:kind==FieldSound.Warning?.46f:.18f;
            var grain=new System.Random(index+1);
            for(int n=0;n<notes.Length;n++)
            {
                float frequency=440*Mathf.Pow(2,(notes[n]-69)/12f);
                for(int f=0;f<frames;f++)
                {
                    float position=f/(float)frames;
                    float phase=2*Mathf.PI*frequency*f/rate;
                    float tone=.78f*Mathf.Sin(phase)+.22f*Mathf.Sin(phase*2);
                    if(rough)tone=.60f*tone+.40f*((float)grain.NextDouble()*2-1);
                    float envelope=Mathf.Min(1,f/(rate*.003f))*Mathf.Pow(1-position,2);
                    data[n*frames+f]=level*tone*envelope;
                }
            }
            var clip=AudioClip.Create(kind.ToString(),data.Length,1,rate,false);
            clip.SetData(data,0);return clip;
        }

        private static AudioClip MakeFoley(FieldSound kind,float seconds,float startHz,float endHz,
            float bodyLevel,float noiseLevel,float decay)
        {
            const int rate=22050;
            var pcm=new float[Mathf.CeilToInt(seconds*rate)];
            var random=new System.Random(97+(int)kind);
            float phase=0,noise=0;
            for(int i=0;i<pcm.Length;i++)
            {
                float t=i/(float)rate;
                phase+=2*Mathf.PI*Mathf.Lerp(startHz,endHz,t/seconds)/rate;
                noise=Mathf.Lerp(noise,(float)random.NextDouble()*2-1,.32f);
                float body=Mathf.Sin(phase)+.23f*Mathf.Sin(phase*2.71f);
                float envelope=Mathf.Min(1,t/.002f)*Mathf.Exp(-decay*t)*Mathf.Clamp01((seconds-t)/.009f);
                pcm[i]=envelope*(bodyLevel*body+noiseLevel*noise);
            }
            var clip=AudioClip.Create(kind.ToString(),pcm.Length,1,rate,false);
            clip.SetData(pcm,0);
            return clip;
        }

        private float warningAt = float.NegativeInfinity;

        private AudioSource warningVoice;
        private bool actionMixDucked;

        private float ActionGain => !actionMixDucked ? 1f :
            Mathf.Lerp(.36f, 1f, Mathf.InverseLerp(.24f, .39f, Time.unscaledTime-warningAt));

        // The action bus also carries voices started before the telegraph, such as a
        // landing or hit. Lowering just the gain of future PlayOneShots misses those.
        private void UpdateWarningMix()
        {
            if (!actionMixDucked) return;
            ApplyEffectsVolume();
            if (ActionGain >= 1f) actionMixDucked = false;
        }

        private void ApplyEffectsVolume()
        {
            float volume = SpiritRuins.Title.TitleSession.EffectsVolume;
            if(effects) effects.volume = volume * ActionGain;
            if(warningVoice) warningVoice.volume = volume;
        }

        internal float WarningMusicGain
        {
            get
            {
                float age = Time.unscaledTime - warningAt;
                if (age >= .39f) return 1f;
                if (age < .016f) return Mathf.Lerp(1f, .40f, age / .016f);
                return Mathf.Lerp(.40f, 1f, Mathf.InverseLerp(.24f, .39f, age));
            }
        }

        internal void WarnOfGuardianAttack(float lead)
        {
            if (!effects || SpiritRuins.Title.TitleSession.EffectsVolume <= 0) return;
            warningAt = Time.unscaledTime;
            actionMixDucked = true;
            UpdateWarningMix();
            Signal(FieldSound.Warning);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            CampaignMixCapture.Mark(this, arena, lead, SignalClips[(int)FieldSound.Warning]);
#endif
        }

        private void FieldAudio()
        {
            if(Record.ending || panel!="" || Time.timeScale==0)return;
            if(motor.IsGrounded && Mathf.Abs(body.velocity.x)>1.5f && Time.time>=nextFootfall)
            {
                nextFootfall=Time.time+Mathf.Clamp(.85f/Mathf.Abs(body.velocity.x),.22f,.40f);
                Signal(FieldSound.Step);
            }
            if(!arena)return;
            bool combat=arena.ShowGuardHud;
            if(wasFighting && !combat && arena.Defeated)Signal(FieldSound.Release);
            wasFighting=combat;
        }
    }
}

using UnityEngine;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        private GuardianClimaxBurst climaxBurst;
        private GuardianArenaRelic arenaRelic;
        private static AudioClip winchSound, chainBreakSound;
        private static readonly AudioClip[] climaxSounds = new AudioClip[7];
        private static readonly string[] climaxSoundNames = { "Gather", "Fault", "Surge", "Ember", "Gale", "Hollow", "Prism" };
        private static readonly string[] strikeSoundNames = { "", "StoneHeel", "WaterJet", "KilnFist", "SailCut", "ShadowFold", "LensCast" };
        private static readonly string[] counterSoundNames = { "", "FootingBreak", "DrainOpen", "PipeRupture", "BrakeBell", "ShadowWeight", "PrismReturn" };
        private static readonly AudioClip[] strikeSounds = new AudioClip[7];
        private static readonly AudioClip[] counterSounds = new AudioClip[7];

        private static AudioClip GuardianSound(AudioClip[] cache,string[] names,int index)
        {
            if(!cache[index])cache[index]=Resources.Load<AudioClip>("GuardianClimax/"+names[index]);
            return cache[index];
        }

        internal void PlayGuardianStrike(int element,float gain) =>
            Cue(GuardianSound(strikeSounds,strikeSoundNames,element),gain);

        internal void PlayGuardianCounter() => Cue(GuardianSound(counterSounds,counterSoundNames,chapter));

        private void PrepareKingAltar()
        {
            if (chapter != 7 || !arena) return;
            if (!arenaRelic) CreateArenaRelic();
            arenaRelic.RestoreKing(arena, arena.Defeated);
        }

        private void CreateArenaRelic()
        {
            arenaRelic = new GameObject("Guardian altar mechanism").AddComponent<GuardianArenaRelic>();
            arenaRelic.transform.SetParent(transform, false);
        }

        internal void PlayGuardianClimax(int element, int beat, Vector2 contact,bool countered=false)
        {
            if (!climaxBurst)
            {
                climaxBurst = new GameObject("Guardian spirit burst").AddComponent<GuardianClimaxBurst>();
                climaxBurst.transform.SetParent(transform, false);
            }
            if (!arenaRelic) CreateArenaRelic();
            arenaRelic.Strike(arena, chapter, beat);
            climaxBurst.Play(arena, element, beat, contact);
            GuardianImpulse(element, beat, contact);
            int sound = beat == 0 ? 0 : element;
            // The broken pipe, dry sluice and collapsed footing no longer launch their last blow.
            // In the wind and shadow rooms an attack still passes the player at the outskirts.
            if(!countered || chapter==7 || chapter==4 || chapter==5)
                Cue(GuardianSound(climaxSounds,climaxSoundNames,sound),countered && chapter!=7?.50f:1f);
            if (chapter == 7 && beat == 0)
            {
                if (!winchSound) winchSound = Resources.Load<AudioClip>("GuardianClimax/Winch");
                Cue(winchSound);
            }
            if (chapter == 7 && beat == 4 && countered)
            {
                if (!chainBreakSound) chainBreakSound = Resources.Load<AudioClip>("GuardianClimax/ChainBreak");
                Cue(chainBreakSound);
            }
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            CampaignMovieCapture.MarkClimax(element, beat);
#endif
        }
    }

    // One local emitter per arena. The gathering fragments converge at the actor,
    // then each impact restarts the emitter at the actual hazard's origin.
    internal sealed class GuardianClimaxBurst : MonoBehaviour
    {
        private const int Chips = 11;
        private static readonly Sprite[,] parts = new Sprite[6, 3];
        private static Texture2D atlas;
        private readonly SpriteRenderer[] fragments = new SpriteRenderer[Chips];
        private SpriteRenderer wave, core;
        private CampaignBoss owner;
        private int element, beat;
        private float start;

        private static Sprite Part(int element, int piece)
        {
            int row = element - 1;
            if (parts[row,piece]) return parts[row,piece];
            if (!atlas) atlas = Resources.Load<Texture2D>("GuardianClimax/Fragments");
            var rect = new Rect(piece * 24, atlas.height - element * 24, 24, 24);
            return parts[row,piece] = Sprite.Create(atlas, rect, Vector2.one * .5f, 24, 0, SpriteMeshType.FullRect);
        }

        private SpriteRenderer Layer(string label, int order)
        {
            var sprite = new GameObject(label).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(transform, false);
            sprite.sortingOrder = order;
            return sprite;
        }

        internal void Play(CampaignBoss boss, int type, int step, Vector2 contact)
        {
            if (!wave)
            {
                wave = Layer("Resonance rim", 6);
                core = Layer("Fracture core", 9);
                for (int i = 0; i < Chips; i++) fragments[i] = Layer("Spirit splinter", 7);
            }
            owner = boss;
            element = type;
            beat = step;
            start = Time.time;
            transform.position = contact;
            wave.sprite = Part(type, 1);
            core.sprite = Part(type, 2);
            for (int i = 0; i < Chips; i++) fragments[i].sprite = Part(type, i % 4 == 1 ? 2 : 0);
            gameObject.SetActive(true);
            Draw(0);
        }

        private void Update()
        {
            float progress = (Time.time - start) / (beat == 0 ? 1.35f : .51f);
            if (!owner || !owner.Fighting || progress >= 1)
            {
                gameObject.SetActive(false);
                return;
            }
            if (beat == 0 && owner.Actor) transform.position = owner.Actor.VisualBounds.center;
            Draw(progress);
        }

        private void Draw(float t)
        {
            bool gather = beat == 0;
            float spread = 1 - (1 - t) * (1 - t);
            float radius = gather ? Mathf.Lerp(1.56f, .22f, t * t) : Mathf.Lerp(.12f, 1.55f, spread);
            float alpha = gather ? .40f + .50f*t : 1 - Mathf.SmoothStep(0, 1, t);
            float aspect = gather ? .96f : element == 1 || element == 2 ? .42f : .73f;
            wave.transform.localScale = new Vector3(2*radius, 2*radius*aspect, 1);
            wave.color = new Color(1,1,1,alpha*.80f);
            wave.transform.localRotation = Quaternion.Euler(0, 0, gather ? 18*t : 0);
            core.transform.localScale = Vector3.one * (gather ? .24f+.65f*t*t : 1.22f*(1-spread));
            core.color = new Color(1,1,1,Mathf.Min(1,alpha+.1f));
            for (int i=0; i<Chips; i++)
            {
                float lane = i/(float)Chips;
                float phase = 2*Mathf.PI*lane + beat*.27f + (gather ? (1-t)*.64f : 0);
                var ray = new Vector2(Mathf.Cos(phase), Mathf.Sin(phase));
                float distance = radius*(.72f + .23f*((i*7)%5));
                Vector2 pos = new Vector2(ray.x, ray.y*(gather ? .84f : .72f))*distance;
                if (!gather && (element==1 || element==3)) pos.y += .42f*Mathf.Sin(t*Mathf.PI);
                var shard = fragments[i];
                shard.transform.localPosition = pos;
                shard.transform.localRotation = Quaternion.Euler(0,0,phase*Mathf.Rad2Deg-37+(gather ? 180 : 0));
                float size = (i%3 == 0 ? .48f : .34f) * (gather ? .8f+t*.35f : 1.2f-.56f*t);
                shard.transform.localScale = Vector3.one*size;
                shard.color = new Color(1,1,1,alpha);
            }
        }
    }
}

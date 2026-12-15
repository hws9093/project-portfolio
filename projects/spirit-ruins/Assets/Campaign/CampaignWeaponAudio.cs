using UnityEngine;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        private static AudioClip[] slashTakes, spiritCasts, monsterHits, guardianHits;
        private static AudioClip[] elementalHits, swingAlternates, hitAlternates;
        private readonly bool[] nextSwingAlt=new bool[7], nextHitAlt=new bool[7];
        private int monsterTake, guardianTake;
        private static AssetBundle weaponPack;
        private float lastContactSound = float.NegativeInfinity;

        private static void PrepareWeaponAudio()
        {
            if (spiritCasts != null) return;
            string path=System.IO.Path.Combine(Application.streamingAssetsPath,"spirit-weapons.art");
            if(System.IO.File.Exists(path))weaponPack=AssetBundle.LoadFromFile(path);
            slashTakes=LoadWeaponBank("Swing",0,7);
            elementalHits=LoadWeaponBank("Hit",0,7);
            swingAlternates=LoadWeaponBank("SwingAlt",0,7);
            hitAlternates=LoadWeaponBank("HitAlt",0,7);
            spiritCasts=LoadWeaponBank("Cast",1,6);
            monsterHits=LoadCombatClips("Hit1","Hit2","Hit3");
            guardianHits=LoadCombatClips("Guard1","Guard2","Guard3");
        }

        private static AudioClip[] LoadWeaponBank(string family,int first,int count)
        {
            var clips=new AudioClip[count];
            for(int i=0;i<count;i++)
            {
                string key="SpiritWeapons/"+family+(first+i);
                clips[i]=weaponPack?weaponPack.LoadAsset<AudioClip>("Assets/Campaign/Resources/"+key+".wav"):Resources.Load<AudioClip>(key);
            }
            return clips;
        }

        private static AudioClip[] LoadCombatClips(params string[] names)
        {
            var clips = new AudioClip[names.Length];
            for (int i = 0; i < names.Length; ++i)
                clips[i] = Resources.Load<AudioClip>("CombatFoley/" + names[i]);
            return clips;
        }

        private static AudioClip NextTake(AudioClip[] takes, ref int index)
        {
            AudioClip clip = takes[index];
            index = (index + 1) % takes.Length;
            return clip;
        }

        internal void PlaySwing(int style)
        {
            Cue(nextSwingAlt[style]?swingAlternates[style]:slashTakes[style]);
            nextSwingAlt[style]=!nextSwingAlt[style];
        }

        internal void PlayWeaponContact(bool guardian,int style=-1)
        {
            if (!effects || SpiritRuins.Title.TitleSession.EffectsVolume <= 0) return;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            if (!guardian) CampaignMovieCapture.MarkEnemyHit(chapter);
#endif
            // A piercing bolt can damage a whole cluster on one physics step.
            if (Time.time - lastContactSound < .045f) return;
            lastContactSound = Time.time;
            if(style>=0)
            {
                Cue(nextHitAlt[style]?hitAlternates[style]:elementalHits[style],guardian?1f:.86f);
                nextHitAlt[style]=!nextHitAlt[style];
                return;
            }
            Cue(guardian ? NextTake(guardianHits, ref guardianTake) : NextTake(monsterHits, ref monsterTake));
        }
    }
}

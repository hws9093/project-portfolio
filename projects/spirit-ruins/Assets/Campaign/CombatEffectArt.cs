using UnityEngine;

namespace SpiritRuins.Campaign
{
    internal static class CombatEffectArt
    {
        internal const int Ripple = 7;
        internal const int ShadowCloak = 8;
        internal const int WaterBolt = 18, FireWard = 19;
        private const int Width = 32, Height = 24, Forms = 9, Frames = 4;
        private static readonly Sprite[,] sprites = new Sprite[FireWard + 1, Frames];
        private static Texture2D atlas;

        // Authored in right-facing sprite coordinates. Pivot data below uses top-left pixels.
        private static readonly string[][] weaponPixels =
        {
            // Chipped bone knife
            new[]{"........................","........................","...................hee..","..............hhhhhhe...","..........ehhhmmmmme....","........gghmmmmmeee.....","..ggggggggmeeeee........","..hggggggee.............",".........ge.............","........................","........................","........................"},
            // Bedrock knuckles
            new[]
            {
                "................................",
                "................................",
                "................................",
                ".....................eeeee......",
                "..............eeeeeeehhhhmee....",
                ".............eeeeeemhmmmmmmee...",
                "...........eeehhllemmmmmmmeeee..",
                "......eeeeeehhlllmemmmmmmmllle..",
                "....eeesssehllllmmeeeemeelmmmm..",
                ".eeeelllsmllllmmmmmseeeeemmmmme.",
                ".esllmmesmmmlmmmmmmmmleeemmmmme.",
                ".elmmmmessmmmmmmmlhhllmeeeemeee.",
                ".esmmmmessmmmmmmhhllllmmmelllme.",
                ".eemmmmesssmmmlhllllmmmmmemmmme.",
                ".eemmssesssmsllllllmmmmmemmmmme.",
                ".eemssessssssssmlmmmmmmmeeemeee.",
                ".eesssessessssmmmmmmmmmmsseeee..",
                "..eeeeeseeeessssssmssssssseee...",
                "...e........essssssssssseeee....",
                ".............eessssssseee.......",
                "...............eeeeeeee.........",
                "................................",
                "................................",
                "................................"
            },
            null, // Water is drawn from the moving lash's knots.
            // Cinder talons
            new[]
            {
                "................................",
                "................................",
                "................................",
                "................................",
                "...................eeeeee.......",
                "................eeelllmmmee.....",
                ".............eeehhlmmeeeeeeee...",
                "............eehhmmeee...........",
                "..........eeelmmee.....eeeee....",
                ".........eeelmee.eeellllllmme...",
                "....eeeeleemeeeeemhhhmmmeeeeeee.",
                ".eeeemmlmmmeeesellmmeeeee.......",
                ".esgsemmmmmmeemmeee.............",
                ".esgsemmmmmmeeeee.....eeeee.....",
                ".eesgsemmmssssseehhlllllmmme....",
                ".eesgsesssssseehhmmmmmeeeeeee...",
                ".eesssessseemllmmeeeee.......e..",
                "...eeeeseeeeeeeeee..............",
                "........e...e...................",
                "................................",
                "................................",
                "................................",
                "................................",
                "................................"
            },
            // Gale shuriken
            new[]
            {
                "...........................",
                "..................e........",
                ".................ee........",
                "................hhe........",
                "..............ehmme........",
                ".............ehlmme........",
                "............ehlmme.........",
                "...........ehmlmme.........",
                ".eeeee....ehmlmme..........",
                "..ehmmee..eeeeeee..........",
                "...hmmmmeeemhhhheee........",
                "...ehlmmmemhmmemmehe.......",
                "....ehllmemme..mmemhe......",
                ".....ehmleme...emelmhe.....",
                "......ehmemm..elmemllhe....",
                ".......ehemmeelmmemmmlhe...",
                "........eeemmmmmeeemmmmh...",
                "..........eeeeeee..eemmhe..",
                "..........emmlmhe....eeeee.",
                ".........emmlmhe...........",
                ".........emmlhe............",
                "........emmlhe.............",
                "........emmhe..............",
                "........ehh................",
                "........ee.................",
                "........e..................",
                "..........................."
            },
            // Chained sickle head
            new[]
            {
                "................................",
                "................................",
                "................eeeeee..........",
                "........e.....eeessssmeee.......",
                "........eeeeeeeesmllllmsse......",
                ".........egssssmmllllllllsee....",
                ".........eshgmmlllmmmlmmmlsse...",
                "..........essgmlmllppphllmmme...",
                ".........eesgslmhhhllllhhlmmse..",
                ".........eesgslhsseeeeellhlmme..",
                "........eeegsllss.......llhmmse.",
                ".......eeeesssse.........lhlmme.",
                "......eesgessse..........lllmme.",
                "......esgselee...........lhlmme.",
                ".....eemsssee............lhlmse.",
                "....eemmssee.............lhmme..",
                "...eeggsmee.............ehlmse..",
                "...eegggme..............lhmme...",
                "..elllsee..............ehsme....",
                ".ele.sse...............lse......",
                ".ege.ses..............ee........",
                ".esggss..............e..........",
                "....e...........................",
                "................................"
            },
            // Sun shield
            new[]
            {
                "........................",
                "..............e.........",
                "............eeme........",
                "....e.....eemmpmeeeee...",
                "....emeeeeemmlhlmmmmmse.",
                "....emlpppmllhhhllllmse.",
                "....emlhlllhhphlhhllpse.",
                "....emlhphhhpmhlllllhse.",
                ".....elhpppppmhlllglhse.",
                ".....emhpppphlhllgglhse.",
                "....eemlgpppmlmlggglhse.",
                "..eeeemlggghmlmgggglhse.",
                "..essemlhgggmpmmmmgllse.",
                "..essemlhmmlllmggglllse.",
                "..esseemhhhgmlmglllmle..",
                "..esssemlhhhmlmllllmse..",
                "..eeeeeslhhhhmhllllmse..",
                "....e.eemlhhhmhlllhse...",
                ".......eslhhhmhllhmse...",
                ".......eeslhhhlllhse....",
                "........esmlhhlllmse....",
                "........eesmhhllmse.....",
                ".........eeslhlmse......",
                "..........esmlmse.......",
                "...........esms.........",
                ".............e..........",
                "........................"
            },
        };
        // Outline, shadow, body, light, highlight, specular, binding / fittings.
        private static readonly int[,] weaponColors =
        {
            { 0x312735,0x736666,0xCABA9C,0xDBCDB5,0xEEE2C3,0xFFF5DB,0x76554B },
            { 0x342C38,0x72554E,0xB38965,0xDAC391,0xF1DBAC,0xFFF4CB,0x906C53 },
            { 0x233A51,0x28687D,0x389EAF,0x70DCCF,0xC9FFF2,0xEDFFF5,0x779AAB },
            { 0x432D3A,0x873C46,0xD95839,0xFF963F,0xFFD777,0xFFEDAE,0xBE8359 },
            { 0x233D43,0x32746C,0x60AD8A,0x8CD7A4,0xDAF7C2,0xF0FFE3,0xA0CA83 },
            { 0x272434,0x3F354E,0x535975,0x8596B1,0xB7CED7,0xE0EBDF,0x9F799A },
            { 0x382F39,0x6F4C45,0xAE7949,0xD6AB69,0xE6DDB5,0xFFF2CC,0x7D9188 },
        };

        private static readonly Sprite[,] meleeWeapons = new Sprite[7, Frames];
        private static readonly Vector2[] grips =
        {
            new Vector2(4.5f,6.5f), new Vector2(5.5f,12.5f), new Vector2(3.5f,12.5f),
            new Vector2(4.5f,13.5f), new Vector2(13.5f,13.5f), new Vector2(4.5f,19.5f),
            new Vector2(5.5f,13.5f)
        };

        internal static Sprite MeleeWeapon(int style, int frame = 0)
        {
            if (style == 2) return WaterLashArt.SpriteAt(frame);
            // Rigid weapons rotate or translate with the wrist. Reuse their texture
            // for repeated poses and only allocate another when the artwork changes.
            if (frame != 2 || (style != 1 && style != 3 && style != 6))
                frame = 0;
            if (meleeWeapons[style,frame]) return meleeWeapons[style,frame];
            var rows = weaponPixels[style];
            int width = rows[0].Length, height = rows.Length;
            var pixels = new Color32[width * height];
            const string colors = "esmlhpg";
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    char ink = rows[y][x];
                    int index = colors.IndexOf(ink);
                    if (index < 0) continue;
                    // A brief glint marks the striking face at full extension.
                    if (frame == 2 && ((style == 1 && ink == 'l' && x >= 25) ||
                        (style == 3 && ink == 'h') || (style == 6 && ink == 'h' && x >= 16)))
                        index = colors.IndexOf('p');
                    int rgb = weaponColors[style,index];
                    if (style == 0 && ink == 'g' && x % 3 == 0) rgb = 0xCFAF85;
                    pixels[(height - 1 - y) * width + x] =
                        new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            var pivot = new Vector2(grips[style].x / width, 1f - grips[style].y / height);
            return meleeWeapons[style,frame] = Sprite.Create(texture, new Rect(0,0,width,height),
                pivot, style == 0 ? 16 : 23, 0, SpriteMeshType.FullRect);
        }

        private static readonly Sprite[] fireballs = new Sprite[4];
        internal static Sprite Fireball(int frame)
        {
            int phase = frame % fireballs.Length;
            if (fireballs[phase]) return fireballs[phase];
            string[] shape = {
                "................", "................", "........rrr.....", "..r....rooor....",
                "...orrroooyyor..", ".rooooooyyywwor.", "rrrooyyyyywwwyr.", "...rrrooyyyyyr..",
                "..rr..rroooor...", ".........rrr....", "................", "................"
            };
            var texture = new Texture2D(16,12,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var pixels = new Color32[192];
            for(int y=0;y<12;y++)
                for(int x=0;x<16;x++)
                {
                    int lift=x<7 ? (phase==1?1:phase==3?-1:0) : 0;
                    int row=Mathf.Clamp(y+lift,0,11);
                    switch(shape[row][x])
                    {
                        case 'r': pixels[(11-y)*16+x]=new Color32(155,48,51,255);break;
                        case 'o': pixels[(11-y)*16+x]=new Color32(251,106,46,255);break;
                        case 'y': pixels[(11-y)*16+x]=new Color32(255,193,71,255);break;
                        case 'w': pixels[(11-y)*16+x]=new Color32(255,245,173,255);break;
                    }
                }
            texture.SetPixels32(pixels);texture.Apply(false,true);
            return fireballs[phase]=Sprite.Create(texture,new Rect(0,0,16,12),Vector2.one*.5f,16,0,SpriteMeshType.FullRect);
        }

        internal static Sprite Frame(int form, int frame, bool warning = false)
        {
            int row = form + (warning ? Forms : 0);
            int column = frame % Frames;
            if (sprites[row,column]) return sprites[row,column];
            if (!atlas) atlas = Resources.Load<Texture2D>("CombatEffects");
            var region = new Rect(column * Width, atlas.height - (row + 1) * Height, Width, Height);
            var sprite = Sprite.Create(atlas, region, Vector2.one * .5f, Width, 0, SpriteMeshType.FullRect);
            sprites[row,column] = sprite;
            return sprite;
        }

        private static readonly Sprite[,] lanceFrames=new Sprite[2,4];
        private static Texture2D lanceSheet;

        internal static Sprite HeartLance(int frame,bool warning)
        {
            int row=warning?0:1, column=frame%4;
            if(!lanceFrames[row,column])
            {
                if(!lanceSheet)lanceSheet=Resources.Load<Texture2D>("GuardianClimax/HeartLance");
                lanceFrames[row,column]=Sprite.Create(lanceSheet,new Rect(column*26,row*104,26,104),
                    Vector2.one*.5f,26,0,SpriteMeshType.FullRect);
            }
            return lanceFrames[row,column];
        }

        internal static void Fit(Transform view, Vector2 size)
        {
            view.localScale = new Vector3(size.x, size.y * Width / Height, 1);
        }
    }
}

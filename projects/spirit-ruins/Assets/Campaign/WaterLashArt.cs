// 면접 공부 · 물 채찍의 애니메이션 프레임과 꺾이는 점에서 시각 궤적을 만든다. 공격 판정 흐름은 FieldStrike를 함께 본다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // 객체를 생성하지 않고 클래스 이름으로 공통 기능을 사용한다.
    internal static class WaterLashArt
    {
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const int PixelsPerUnit=23;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        internal const float FirstContact=.43f;

        private sealed class Pose
        {
            // 진행 단계 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            public readonly float phase;
            public readonly Vector2[] knots;
            public readonly RectInt canvas;
            // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            public Sprite sprite;

            // Pixel pairs trace one cord from the knotted grip to the free tip, y up.
            public Pose(float phase,params int[] coordinates)
            {
                // 진행 단계 처리에 사용할 this.phase의 상태를 갱신한다.
                this.phase=phase;
                knots=new Vector2[coordinates.Length/2];
                int left=0,right=0,bottom=0,top=0;
                // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                for(int i=0;i<knots.Length;i++)
                {
                    int x=coordinates[2*i], y=coordinates[2*i+1];
                    knots[i]=new Vector2(x,y);
                    left=Mathf.Min(left,x); right=Mathf.Max(right,x);
                    bottom=Mathf.Min(bottom,y); top=Mathf.Max(top,y);
                }
                canvas=new RectInt(left-4,bottom-4,right-left+9,top-bottom+9);
            }
        }

        // The hump rolls from the wrist over the head and out along the cast.
        // Its leading strand keeps folding back until the last part of the throw.
        // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly Pose[] poses={
            new Pose(0,      0,0, 4,3, 10,4, 15,0, 15,-6, 9,-10, 3,-9, 1,-4, 4,-1, 7,-2),
            new Pose(.08f,   0,0, 0,5, 5,11, 5,16, 0,17, -5,12, -6,5, -8,0, -13,0),
            new Pose(.17f,   0,0, -3,4, -6,11, -11,16, -18,15, -22,9, -21,2, -17,-1, -13,1),
            new Pose(.25f,   0,0, 4,4, 8,12, 7,18, 1,21, -6,18, -10,10, -14,5, -18,5),
            new Pose(.34f,   0,0, 6,1, 13,8, 15,15, 11,19, 6,16, 5,10, 7,3, 4,-2, -2,-4),
            new Pose(FirstContact,0,0, 7,-1, 13,3, 19,11, 21,16, 17,18, 13,15, 13,9, 15,2, 19,-3),
            new Pose(.51f,   0,0, 7,-2, 14,-3, 22,0, 28,8, 31,12, 34,11, 35,6, 33,0, 30,-4),
            new Pose(.61f,   0,0, 7,-2, 18,-3, 29,-1, 36,5, 40,6, 43,4, 45,1, 46,-4),
            new Pose(.69f,   0,0, 7,-1, 17,1, 27,4, 36,3, 41,0, 43,-4, 42,-8, 39,-11),
            new Pose(.78f,   0,0, 4,3, 12,4, 19,1, 26,-5, 32,-6, 35,-3, 34,1, 30,3, 26,1),
            new Pose(.88f,   0,0, 3,4, 8,5, 14,1, 18,-6, 16,-11, 10,-12, 6,-9, 7,-5, 11,-5)
        };

        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal static int FrameCount => poses.Length;

        // 공격 진행도에 맞는 채찍 그림의 프레임을 고른다.
        internal static int FrameAt(float phase)
        {
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=poses.Length-1;i>0;i--)
                // 'phase>=poses[i].phase'이 성립할 때 이 분기의 처리를 실행한다.
                if(phase>=poses[i].phase)return i;
            return 0;
        }

        // 채찍 끝 위치를 구한다.
        internal static Vector2 Tip(int frame)
        {
            var knots=poses[frame].knots;
            return knots[knots.Length-1]/PixelsPerUnit;
        }

        // The loop can rise above the wrist or curl behind it before the tip
        // moves forward. Probe its body as well as the tip near solid scenery.
        // 채찍 중간 점을 구해 곡선과 벽 검사가 끝점 하나에만 의존하지 않도록 한다.
        internal static Vector2[] Knots(int frame) => poses[frame].knots;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal static float PixelSize => 1f/PixelsPerUnit;

        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Color32 edge=new Color32(31,64,85,255);
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Color32 current=new Color32(56,168,180,255);
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Color32 surface=new Color32(118,226,219,255);
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Color32 foam=new Color32(220,255,246,255);
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Color32 binding=new Color32(134,155,150,255);

        internal static Sprite SpriteAt(int frame)
        {
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var pose=poses[frame];
            // 'pose.sprite'이 성립할 때 이 분기의 처리를 실행한다.
            if(pose.sprite)return pose.sprite;
            var canvas=pose.canvas;
            var pixels=new Color32[canvas.width*canvas.height];
            var knots=pose.knots;
            Vector2 origin=new Vector2(canvas.xMin,canvas.yMin);
            // Rasterize the same spline several times: silhouette, water, thin
            // reflected rim. A curved narrow tail is legible at native field size.
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int layer=0;layer<3;layer++)
            {
                // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                for(int i=0;i<knots.Length-1;i++)
                {
                    var a=knots[Mathf.Max(i-1,0)]; var b=knots[i];
                    var c=knots[i+1]; var d=knots[Mathf.Min(i+2,knots.Length-1)];
                    int samples=Mathf.CeilToInt(Vector2.Distance(b,c)*2);
                    // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                    for(int j=0;j<=samples;j++)
                    {
                        float t=j/(float)samples;
                        float u=(i+t)/(knots.Length-1);
                        // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                        var point=Catmull(a,b,c,d,t)-origin;
                        // 'layer==0'이 성립할 때 이 분기의 처리를 실행한다.
                        if(layer==0)
                        {
                            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                            int radius=u<.09f?2:u<.79f?1:0;
                            Stamp(pixels,canvas.width,point,radius,edge);
                        }
                        else if(layer==1)
                        {
                            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                            var color=u<.085f?binding:u<.69f?current:surface;
                            Stamp(pixels,canvas.width,point,u>=.095f && u<.44f?1:0,color);
                        }
                        else if((u>.09f && u<.72f) || u>.93f)
                        {
                            // 'u<.72f'이 성립할 때 이 분기의 처리를 실행한다.
                            if(u<.72f)point.y+=1;
                            Stamp(pixels,canvas.width,point,0,u>.93f || c.y>=b.y?foam:surface);
                        }
                    }
                }
            }
            var texture=new Texture2D(canvas.width,canvas.height,TextureFormat.RGBA32,false)
                {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            var pivot=new Vector2((.5f-origin.x)/canvas.width,(.5f-origin.y)/canvas.height);
            // 화면 표현 처리에 사용할 pose.sprite의 상태를 갱신한다.
            pose.sprite=Sprite.Create(texture,new Rect(0,0,canvas.width,canvas.height),pivot,PixelsPerUnit,0,SpriteMeshType.FullRect);
            return pose.sprite;
        }

        // 이웃 점들을 고려해 지나가는 매끄러운 곡선의 위치를 계산한다.
        private static Vector2 Catmull(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float t)
            =>.5f*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);

        // 그림을 구성하는 픽셀 작업을 수행한다.
        private static void Stamp(Color32[] pixels,int width,Vector2 p,int radius,Color32 color)
        {
            int x=Mathf.RoundToInt(p.x), y=Mathf.RoundToInt(p.y);
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int dy=-radius;dy<=radius;dy++)
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int dx=-radius;dx<=radius;dx++)
                // 'dx*dx+dy*dy<=radius*radius'이 성립할 때 이 분기의 처리를 실행한다.
                if(dx*dx+dy*dy<=radius*radius)pixels[(y+dy)*width+x+dx]=color;
        }
    }
}

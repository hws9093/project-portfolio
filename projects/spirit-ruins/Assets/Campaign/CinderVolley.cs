// 면접 공부 · 불꽃 세 갈래의 경로를 검사한다. 세 갈래가 공유하는 HashSet으로 한 발사에서 같은 적에게 피해가 반복되지 않게 한다.
// System.Collections.Generic의 타입을 전체 이름 없이 사용한다.
using System.Collections.Generic;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // Three tines from one swing. Their paths are independent, but the claw can
    // inflict fire skill damage only once on any given creature.
    // GameObject에 붙이며 Unity가 정해진 시점에 이 클래스의 메서드를 호출한다.
    public sealed class CinderVolley : MonoBehaviour
    {
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const int FireElement = 3;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float Lifetime = .46f;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float SpellDamageMultiplier = 1.8f;
        // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static Sprite slashSprite;

        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly SpriteRenderer[] blades = new SpriteRenderer[3];
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly Vector2[] velocities = new Vector2[3];
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly HashSet<CampaignEnemy> damagedEnemies = new HashSet<CampaignEnemy>();
        private CampaignStage stage;
        private CampaignEnemy[] enemies;
        private CampaignBoss guardian;
        private bool struckGuardian;
        // 식별과 필터 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int platformMask;
        private float age;

        // 한 번의 발사에 필요한 방향과 시작 위치 등을 준비한다.
        internal static void Launch(CampaignStage stage, CampaignEnemy[] enemies, CampaignBoss guardian,
                                    Vector2 clawTip, int facing)
        {
            var volley = new GameObject("Cinder claw").AddComponent<CinderVolley>();
            volley.transform.SetParent(stage.transform, false);
            volley.stage = stage;
            volley.enemies = enemies;
            volley.guardian = guardian;
            // 식별과 필터 처리에 사용할 volley.platformMask의 상태를 갱신한다.
            volley.platformMask = LayerMask.GetMask("Platform");
            var wrist = stage.Body.position + new Vector2(facing * .18f, .59f);
            // '!slashSprite'이 성립할 때 이 분기의 처리를 실행한다.
            if (!slashSprite) slashSprite = MakeSlash();
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < volley.blades.Length; i++)
            {
                int lane = i - 1;
                var blade = new GameObject("Claw trail " + i).AddComponent<SpriteRenderer>();
                blade.transform.SetParent(volley.transform, false);
                // 화면 표현 처리에 사용할 blade.sprite의 상태를 갱신한다.
                blade.sprite = slashSprite;
                blade.sortingOrder = 7;
                blade.flipX = facing < 0;
                // 속도 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                var velocity = new Vector2(facing * (lane == 0 ? 9.6f : 8.5f), lane * 1.85f);
                blade.transform.rotation = Quaternion.Euler(0, 0,
                    Mathf.Atan2(velocity.y, Mathf.Abs(velocity.x)) * Mathf.Rad2Deg * facing);
                // 위치 또는 방향 처리에 사용할 blade.transform.position의 상태를 갱신한다.
                blade.transform.position = wrist;
                volley.blades[i] = blade;
                volley.velocities[i] = velocity;
                Vector2 start = clawTip + new Vector2(lane == 0 ? facing * .06f : 0, lane * .13f);
                volley.Advance(blade, start);
            }
        }

        // 고정된 물리 간격에 맞춰 갱신하는 진입점이다.
        private void FixedUpdate()
        {
            age += Time.fixedDeltaTime;
            // 'age >= Lifetime || stage.JustRespawned || stage.Record.ending'이 성립할 때 이 분기의 처리를 실행한다.
            if (age >= Lifetime || stage.JustRespawned || stage.Record.ending)
            {
                Cancel();
                return;
            }

            bool visible = false;
            float fade = Mathf.Clamp01((Lifetime - age) / .08f);
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < blades.Length; i++)
            {
                var blade = blades[i];
                // '!blade.enabled'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if (!blade.enabled) continue;
                // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                var endPosition = (Vector2)blade.transform.position + velocities[i] * Time.fixedDeltaTime;
                Advance(blade, endPosition);
                // 화면 표현 처리에 사용할 blade.color의 상태를 갱신한다.
                blade.color = new Color(1f, 1f, 1f, fade);
                visible |= blade.enabled;
            }
            // '!visible'이 성립할 때 이 분기의 처리를 실행한다.
            if (!visible) Cancel();
        }

        // 불꽃이 직전 위치부터 이번 위치까지 이동한 구간에서 벽과 명중 후보를 확인한다.
        private void Advance(SpriteRenderer blade, Vector2 endPosition)
        {
            // 직전 위치부터 이번 위치까지 검사하기 위해 불꽃을 이동시키기 전에 시작점을 기록한다.
            Vector2 startPosition = blade.transform.position;
            // 끝점만 조사하면 빠른 불꽃이 틱 사이에 얇은 벽을 넘을 수 있어 이동 선분 전체를 확인한다.
            var wallHit = Physics2D.Linecast(startPosition, endPosition, platformMask);
            // 'wallHit.collider'이 성립할 때 이 분기의 처리를 실행한다.
            if (wallHit.collider)
                // 벽을 맞혔으면 이번 틱의 구간을 충돌점까지 잘라 벽 너머가 진행 경로에 포함되지 않게 한다.
                endPosition = wallHit.point;
            // 위치 또는 방향 처리에 사용할 blade.transform.position의 상태를 갱신한다.
            blade.transform.position = endPosition;
            // 직전 위치와 현재 위치 사이를 판정 범위로 잡고 불꽃의 폭과 높이 여유를 더한다.
            var hitBounds = new Bounds((startPosition + endPosition) * .5f, new Vector3(
                Mathf.Abs(endPosition.x - startPosition.x) + .38f, Mathf.Abs(endPosition.y - startPosition.y) + .21f, 1f));
            // 한 발사에서 아직 피해를 주지 않은 보스가 있으면 이번 불꽃의 판정을 보스에게 넘긴다.
            if (!struckGuardian && guardian && guardian.ReceiveFieldStrike(FireElement, hitBounds, startPosition, SpellDamageMultiplier))
                // 보스가 실제로 판정을 받아들였을 때만 이번 발사에서 다시 피해를 주지 않도록 기록한다.
                struckGuardian = true;
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach (CampaignEnemy enemy in enemies)
            {
                // | !enemy.isActiveAndEnabled)|제거되었거나 전투에 참여하지 않는 적에 충돌 검사를 하지 않는다.
                if (!enemy || !enemy.isActiveAndEnabled)
                    continue;
                // 이번 발사에서 이미 피해를 준 적은 다음 불꽃 가지에서 다시 처리하지 않는다.
                if (damagedEnemies.Contains(enemy))
                    continue;
                // 적 콜라이더와 공격 범위가 겹치는지, 접촉점까지 벽이 없는지 확인한 뒤 피해를 시도한다.
                if (!CanReachEnemy(enemy, hitBounds, startPosition))
                    continue;

                // 적의 피해 메서드가 성공한 경우에만 적중으로 센다. 이미 피해를 받은 적을 기록하는 기준이 된다.
                if (enemy.ReceiveSpell(FireElement, SpellDamageMultiplier))
                    // 실제로 피해가 적용된 적을 기록한다. 실패한 명중 시도는 피해 기록에 넣지 않는다.
                    damagedEnemies.Add(enemy);
            }
            // 'wallHit.collider'이 성립할 때 이 분기의 처리를 실행한다.
            if (wallHit.collider)
            {
                // 충돌한 지형이 덩굴 장치라면 불꽃에 반응할 수 있도록 게임 진행 쪽에 넘긴다.
                stage.IgniteVine(wallHit.collider);
                // 벽에 닿은 이 불꽃 가지의 표시를 끈다.
                blade.enabled = false;
            }
        }

        // 공격 후보의 접촉 지점을 구해 벽이 사이에 있는지 추가로 검사한다.
        private bool CanReachEnemy(CampaignEnemy enemy, Bounds hitBounds, Vector2 startPosition)
        {
            // 불꽃 구간 근처에 있는 적만 세부 콜라이더 계산을 하도록 가로 거리로 먼저 거른다.
            float distanceX = Mathf.Abs(enemy.transform.position.x - hitBounds.center.x);
            // 'distanceX > hitBounds.extents.x + 2f'이 성립할 때 이 분기의 처리를 실행한다.
            if (distanceX > hitBounds.extents.x + 2f)
                return false;

            // 대상 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Collider2D enemyCollider = enemy.GetComponent<Collider2D>();
            // | !enemyCollider.enabled || !hitBounds.Intersects(enemyCollider.bounds))|활성 콜라이더가 없거나 두 외접 범위가 겹치지 않으면 정밀 경로 검사가 필요 없다.
            if (!enemyCollider || !enemyCollider.enabled || !hitBounds.Intersects(enemyCollider.bounds))
                return false;

            // 적의 중심 대신 불꽃 시작점에 가장 가까운 콜라이더 점을 경로의 도착점으로 사용한다.
            Vector2 contact = enemyCollider.ClosestPoint(startPosition);
            // 접촉점과 시작점이 사실상 같으면 길이가 거의 0인 선분을 다시 조사할 필요가 없다.
            if ((contact - startPosition).sqrMagnitude <= 0.0001f)
                return true;

            // 시작점부터 접촉점까지 벽이 없는 경우에만 이 적에게 불꽃이 도달했다고 판단한다.
            return !Physics2D.Linecast(startPosition, contact, platformMask).collider;
        }

        // 종료한 투사체가 더 이동하거나 판정하지 않도록 제거한다.
        public void Cancel()
        {
            enabled = false;
            // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
            gameObject.SetActive(false);
            // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
            Destroy(gameObject);
        }

        private static Sprite MakeSlash()
        {
            string[] strokes = {
                "..................+",
                "...............+OW.",
                "............+oOWWw.",
                "........+ooOOWWwo..",
                "......+oOwwwwwo....",
                "...++ooOOoooo+.....",
                ".+ooo+++...........",
                "+.................."
            };
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int width = strokes[0].Length, height = strokes.Length;
            var pixels = new Color32[width * height];
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int y = 0; y < height; y++)
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int x = 0; x < width; x++)
            {
                Color32 ink;
                // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
                switch (strokes[y][x])
                {
                    case '+': ink = new Color32(153, 47, 54, 255); break;
                    case 'o': ink = new Color32(228, 69, 35, 255); break;
                    case 'O': ink = new Color32(255, 124, 43, 255); break;
                    case 'w': ink = new Color32(255, 189, 72, 255); break;
                    case 'W': ink = new Color32(255, 240, 166, 255); break;
                    default: continue;
                }
                pixels[(height - y - 1) * width + x] = ink;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f,
                24f, 0, SpriteMeshType.FullRect);
        }
    }
}

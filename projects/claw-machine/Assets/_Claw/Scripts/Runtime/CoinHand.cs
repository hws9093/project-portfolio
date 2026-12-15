using System;
using System.Collections;
using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 1인칭 손으로 동전을 집어 투입구에 넣는 짧은 애니메이션.
    /// 화면 오른쪽 아래에서 손이 나와 동전을 세워 들고 → 투입구 위로 가서 → 꾹 밀어 넣고 → 손을 거둔다.
    /// </summary>
    [DefaultExecutionOrder(10)] // CameraRig가 이번 프레임의 카메라 자세를 정한 뒤 소매를 배치한다.
    public class CoinHand : MonoBehaviour
    {
        public Camera eye;
        [Tooltip("넣는 동안 시선을 투입구로 끌어당길 카메라(선택)")] public CameraRig rig;
        public bool steerCamera = true;
        [Tooltip("손이 투입구까지 가는 시간(초)")] public float reachTime = 0.38f;
        [Tooltip("동전을 밀어 넣는 시간(초)")] public float pushTime = 0.14f;
        [Tooltip("손을 거두는 시간(초)")] public float retractTime = 0.3f;

        static readonly Vector3 WristLocal = new Vector3(0f, 0f, -0.115f);
        static readonly Vector3 ShoulderLocal = new Vector3(0.30f, -0.42f, -0.10f);
        const float SleeveWristDiameter = 0.055f;
        const float SleeveElbowDiameter = 0.072f;
        const float UpperArmShoulderDiameter = 0.085f;
        // 팔 길이는 고정한다(늘어나지 않음). 손이 멀리 가면 어깨가 따라 앞으로 나온다(몸을 숙이는 느낌).
        public const float ForearmLength = 0.27f;
        public const float UpperArmLength = 0.30f;

        Transform _hand, _coin, _bill;
        Arm _arm;
        readonly System.Collections.Generic.List<Mesh> _sleeveMeshes = new();
        public bool Busy { get; private set; }
        public bool RightArmVisible => _hand != null && _hand.gameObject.activeInHierarchy;
        public Pose WristPose => new(_hand.TransformPoint(WristLocal), _hand.rotation);

        /// <summary>동전이 투입구 안으로 사라지는 순간까지 걸리는 시간.</summary>
        public float InsertMoment => reachTime + pushTime;

        void Build()
        {
            if (_hand != null) return;
            _hand = CreateHandModel("CoinHand", null);
            _arm = new Arm(_hand, _sleeveMeshes);
            foreach (var r in _hand.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 500원 동전(지름 26.5mm, 두께 2mm). 원기둥을 옆으로 눕혀 면이 좌우(±X)를 보게 세운다.
            _coin = Shapes.Visual(PrimitiveType.Cylinder, null, Vector3.zero, new Vector3(0.0265f, 0.001f, 0.0265f),
                ClawMaterials.Lit(new Color(0.86f, 0.86f, 0.88f), 0.85f, 1f), "Coin").transform;
            _coin.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 천원권(136 × 68mm, 푸른색). 길이 방향(로컬 Z)으로 지폐 투입구에 들어간다.
            _bill = Shapes.Visual(PrimitiveType.Cube, null, Vector3.zero, new Vector3(0.068f, 0.0012f, 0.136f),
                ClawMaterials.Lit(new Color(0.55f, 0.72f, 0.86f), 0.2f), "Bill1000").transform;
            Shapes.Visual(PrimitiveType.Cube, _bill, new Vector3(0, 0.6f, 0.15f), new Vector3(0.7f, 0.2f, 0.35f),
                ClawMaterials.Lit(new Color(0.3f, 0.45f, 0.65f), 0.2f), "Portrait");
            _bill.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _hand.gameObject.SetActive(false);
            _coin.gameObject.SetActive(false);
            _bill.gameObject.SetActive(false);
        }

        internal static Material SleeveMaterial() => ClawMaterials.Lit(new Color(0.75f, 0.12f, 0.16f), 0.25f);
        internal static Material SkinMaterial() => ClawMaterials.Lit(new Color(0.96f, 0.78f, 0.66f), 0.3f);

        internal static Transform CreateHandModel(string name, Transform parent)
        {
            var skin = SkinMaterial();
            var hand = Shapes.Empty(parent, name, Vector3.zero).transform;
            Shapes.Visual(PrimitiveType.Sphere, hand, new Vector3(0, 0, -0.048f), new Vector3(0.072f, 0.024f, 0.09f), skin, "Palm");
            Shapes.Visual(PrimitiveType.Capsule, hand, WristLocal + Vector3.forward * 0.01f, new Vector3(0.045f, 0.03f, 0.045f),
                skin, "Wrist", Quaternion.Euler(90f, 0, 0));
            for (int i = 0; i < 3; i++)
                Shapes.Visual(PrimitiveType.Capsule, hand, new Vector3(-0.012f + i * 0.02f, -0.012f, 0f),
                    new Vector3(0.017f, 0.03f, 0.017f), skin, "Finger", Quaternion.Euler(70f, 0, 0));
            Shapes.Visual(PrimitiveType.Capsule, hand, new Vector3(-0.036f, -0.004f, -0.01f), new Vector3(0.019f, 0.028f, 0.019f),
                skin, "Thumb", Quaternion.Euler(80f, -35f, 0));
            return hand;
        }

        /// <summary>한쪽(-Y)은 startDiameter, 다른 쪽(+Y)은 endDiameter로 좁아지는 소매 원기둥.</summary>
        static Transform BuildSleeve(Transform parent, System.Collections.Generic.List<Mesh> meshes,
            Material material, string name, float startDiameter, float endDiameter)
        {
            var seg = Shapes.Visual(PrimitiveType.Cylinder, parent, Vector3.zero, Vector3.one, material, name).transform;
            var filter = seg.GetComponent<MeshFilter>();
            var mesh = Instantiate(filter.sharedMesh);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            // 기본 원기둥의 Y 범위는 -1~1이다. 상하 캡의 법선은 유지한다.
            float sideNormalY = (startDiameter - endDiameter) * 0.25f;
            for (int i = 0; i < vertices.Length; i++)
            {
                var vertex = vertices[i];
                float diameter = Mathf.Lerp(startDiameter, endDiameter, (vertex.y + 1f) * 0.5f);
                vertices[i] = new Vector3(vertex.x * diameter, vertex.y, vertex.z * diameter);
                if (Mathf.Abs(normals[i].y) < 0.5f)
                    normals[i] = new Vector3(normals[i].x, sideNormalY, normals[i].z).normalized;
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            meshes.Add(mesh);
            return seg;
        }

        void LateUpdate()
        {
            if (Busy && RightArmVisible && eye != null) _arm.Place(eye.transform, WristPose.position, 1f);
        }

        internal sealed class Arm
        {
            readonly Transform _forearm, _upperArm, _elbow;

            public Arm(Transform hand, System.Collections.Generic.List<Mesh> meshes)
            {
                var sleeve = SleeveMaterial();
                _forearm = BuildSleeve(hand, meshes, sleeve, "Sleeve", SleeveElbowDiameter, SleeveWristDiameter);
                _upperArm = BuildSleeve(hand, meshes, sleeve, "UpperArm", UpperArmShoulderDiameter, SleeveElbowDiameter);
                _elbow = Shapes.Visual(PrimitiveType.Sphere, hand, Vector3.zero,
                    Vector3.one * SleeveElbowDiameter, sleeve, "Elbow").transform;
            }

            public void Place(Transform eye, Vector3 wrist, float side)
            {
                var shoulder = eye.TransformPoint(new Vector3(ShoulderLocal.x * side, ShoulderLocal.y, ShoulderLocal.z));
                var elbow = SolveElbow(ref shoulder, wrist, eye.right * (side * 0.5f) - eye.up);
                PlaceSegment(_forearm, elbow, wrist);
                PlaceSegment(_upperArm, shoulder, elbow);
                _elbow.position = elbow;
            }
        }

        /// <summary>
        /// 두 마디 팔(위팔·아래팔 길이 고정)의 팔꿈치 위치. 손목이 팔 길이보다 멀면 어깨를 손목 쪽으로 끌어온다.
        /// </summary>
        public static Vector3 SolveElbow(ref Vector3 shoulder, Vector3 wrist, Vector3 pole)
        {
            const float u = UpperArmLength, f = ForearmLength;
            var toWrist = wrist - shoulder;
            float d = toWrist.magnitude;
            var dir = d > 1e-4f ? toWrist / d : Vector3.forward;
            float maxD = (u + f) * 0.98f, minD = Mathf.Abs(u - f) + 0.02f;
            if (d > maxD) { shoulder = wrist - dir * maxD; d = maxD; }
            else if (d < minD) { shoulder = wrist - dir * minD; d = minD; }
            float a = (u * u - f * f + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, u * u - a * a));
            var bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.down;
            return shoulder + dir * a + bend.normalized * h;
        }

        /// <summary>원기둥 -Y 끝을 from, +Y 끝을 to에 맞춘다(기본 원기둥 높이 2).</summary>
        static void PlaceSegment(Transform seg, Vector3 from, Vector3 to)
        {
            var span = to - from;
            seg.SetPositionAndRotation(from + span * 0.5f, Quaternion.FromToRotation(Vector3.up, span));
            seg.localScale = new Vector3(1f, span.magnitude * 0.5f, 1f);
        }

        /// <summary>
        /// 지폐 투입구(slot: 위가 +Y)의 정면에서 천원권을 밀어 넣는다. 반쯤 넣으면 기계가 빨아들이고,
        /// 완전히 들어간 순간 inserted를 부른다.
        /// </summary>
        public bool InsertBill(Transform slot, Action inserted, ShopPlayHands controls = null)
        {
            if (Busy) return false;
            if (slot == null || eye == null)
            {
                inserted?.Invoke();
                return true;
            }
            Build();
            StartCoroutine(RunBill(slot, inserted, controls));
            return true;
        }

        IEnumerator RunBill(Transform slot, Action inserted, ShopPlayHands controls)
        {
            var start = BeginTransfer(slot, controls);
            _bill.gameObject.SetActive(true);
            var flat = slot.rotation;
            // 투입 방향은 슬롯 축을 따라 플레이어가 서 있는 쪽에서 안쪽으로 향한다.
            float insertSign = Vector3.Dot(slot.forward, slot.position - eye.transform.position) < 0f ? -1f : 1f;
            var intoSlot = slot.forward * insertSign;
            var front = slot.position - intoSlot * 0.11f;
            var half = slot.position - intoSlot * 0.035f;
            var gone = slot.position + intoSlot * 0.08f;
            var gripLocal = new Vector3(0.031f * insertSign, 0.003f, -0.057f * insertSign);
            if (start.HasValue)
            {
                PlaceBill(front, flat, gripLocal, slot.up, 1f);
                BlendFromWrist(start.Value, _bill, 0f);
                yield return null;
            }
            float t = 0f;
            while (t < reachTime)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / reachTime);
                if (start.HasValue)
                {
                    PlaceBill(front, flat, gripLocal, slot.up, 1f);
                    BlendFromWrist(start.Value, _bill, u);
                }
                else
                {
                    var (pos, rot) = Rest();
                    PlaceBill(Vector3.Lerp(pos, front, u), Quaternion.Slerp(rot * Quaternion.Euler(-90f, 0, 0), flat, u),
                        gripLocal, slot.up, u);
                }
                yield return null;
            }
            t = 0f;
            while (t < pushTime * 1.5f)
            {
                t += Time.deltaTime;
                PlaceBill(Vector3.Lerp(front, half, Mathf.SmoothStep(0f, 1f, t / (pushTime * 1.5f))), flat,
                    gripLocal, slot.up, 1f);
                yield return null;
            }
            // 손을 놓으면 기계가 지폐를 '위잉' 빨아들인다.
            var handFrom = new Pose(_hand.position, _hand.rotation);
            t = 0f;
            const float pull = 0.45f;
            bool done = false;
            while (t < Mathf.Max(pull, retractTime))
            {
                t += Time.deltaTime;
                _bill.position = Vector3.Lerp(half, gone, Mathf.Clamp01(t / pull));
                if (!done && t >= pull)
                {
                    done = true;
                    _bill.gameObject.SetActive(false);
                    inserted?.Invoke();
                }
                float u = Mathf.SmoothStep(0f, 1f, t / retractTime);
                Retract(handFrom, controls, start.HasValue, u);
                yield return null;
            }
            if (!done)
            {
                _bill.gameObject.SetActive(false);
                inserted?.Invoke();
            }
            EndTransfer(slot, controls, start.HasValue);
        }

        /// <summary>지폐 뒤쪽 오른쪽을 엄지가 위로 오도록 잡는다.</summary>
        void PlaceBill(Vector3 billPos, Quaternion billRot, Vector3 gripLocal, Vector3 up, float reach)
        {
            _bill.SetPositionAndRotation(billPos, billRot);
            var billGrip = billPos + billRot * gripLocal;
            var shoulder = eye.transform.TransformPoint(ShoulderLocal);
            var gripRotation = Quaternion.LookRotation(billGrip - shoulder, up) * Quaternion.Euler(0f, 0f, -55f);
            var restRotation = eye.transform.rotation * Quaternion.Euler(10f, -40f, -55f);
            var handRot = Quaternion.Slerp(restRotation, gripRotation, reach);
            var pinchLocal = new Vector3(-0.023f, -0.004f, 0.005f);
            _hand.SetPositionAndRotation(billGrip - handRot * pinchLocal, handRot);
        }

        /// <summary>slot(투입구, 위가 +Y)에 동전을 넣는다. 동전이 사라지는 순간 inserted를 부른다.</summary>
        public bool Insert(Transform slot, Action inserted, ShopPlayHands controls = null)
        {
            if (Busy) return false;
            if (slot == null || eye == null)
            {
                inserted?.Invoke();
                return true;
            }
            Build();
            StartCoroutine(Run(slot, inserted, controls));
            return true;
        }

        IEnumerator Run(Transform slot, Action inserted, ShopPlayHands controls)
        {
            var start = BeginTransfer(slot, controls);
            _coin.gameObject.SetActive(true);
            // 동전 면이 틈과 나란하게: 틈은 슬롯 로컬 Z 방향, 동전 면 법선은 슬롯 X
            var coinUpright = slot.rotation * Quaternion.Euler(0, 0, 90f);
            var above = slot.position + slot.up * 0.045f;
            var inside = slot.position - slot.up * 0.02f;

            if (start.HasValue)
            {
                Place(above, coinUpright, slot);
                BlendFromWrist(start.Value, _coin, 0f);
                yield return null;
            }
            float t = 0f;
            while (t < reachTime)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / reachTime);
                if (start.HasValue)
                {
                    Place(above, coinUpright, slot);
                    BlendFromWrist(start.Value, _coin, u);
                }
                else
                {
                    var (pos, rot) = Rest();
                    Place(Vector3.Lerp(pos, above, u), Quaternion.Slerp(rot, coinUpright, u), slot);
                }
                yield return null;
            }
            t = 0f;
            while (t < pushTime)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / pushTime);
                Place(Vector3.Lerp(above, inside, u), coinUpright, slot);
                yield return null;
            }
            _coin.gameObject.SetActive(false);
            inserted?.Invoke();
            var handFrom = new Pose(_hand.position, _hand.rotation);
            t = 0f;
            while (t < retractTime)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / retractTime);
                Retract(handFrom, controls, start.HasValue, u);
                yield return null;
            }
            EndTransfer(slot, controls, start.HasValue);
        }

        Pose? BeginTransfer(Transform slot, ShopPlayHands controls)
        {
            Busy = true;
            var start = controls != null ? controls.TakeRightHand() : null;
            if (steerCamera && rig != null) rig.Focus = slot;
            if (start.HasValue) SetWristPose(start.Value);
            _hand.gameObject.SetActive(true);
            return start;
        }

        void EndTransfer(Transform slot, ShopPlayHands controls, bool startedAtLever)
        {
            if (startedAtLever && controls != null && controls.LeverReturnWrist is Pose wrist) SetWristPose(wrist);
            _hand.gameObject.SetActive(false);
            if (steerCamera && rig != null && rig.Focus == slot) rig.Focus = null;
            Busy = false;
            if (controls != null) controls.ReleaseRightHand();
        }

        void Retract(Pose from, ShopPlayHands controls, bool startedAtLever, float amount)
        {
            var (pos, rot) = RetractedPose();
            if (startedAtLever && controls != null && controls.LeverReturnWrist is Pose wrist)
            {
                rot = wrist.rotation;
                pos = wrist.position - rot * WristLocal;
            }
            _hand.SetPositionAndRotation(Vector3.Lerp(from.position, pos, amount), Quaternion.Slerp(from.rotation, rot, amount));
        }

        void BlendFromWrist(Pose start, Transform payment, float amount)
        {
            var target = WristPose;
            var localPosition = _hand.InverseTransformPoint(payment.position);
            var localRotation = Quaternion.Inverse(_hand.rotation) * payment.rotation;
            SetWristPose(new Pose(Vector3.Lerp(start.position, target.position, amount),
                Quaternion.Slerp(start.rotation, target.rotation, amount)));
            payment.SetPositionAndRotation(_hand.TransformPoint(localPosition), _hand.rotation * localRotation);
        }

        void SetWristPose(Pose pose)
        {
            _hand.SetPositionAndRotation(pose.position - pose.rotation * WristLocal, pose.rotation);
        }

        /// <summary>손을 꺼내 든 기본 자세: 화면 오른쪽 아래, 동전을 세워 들고 있음.</summary>
        (Vector3, Quaternion) Rest()
        {
            var e = eye.transform;
            var pos = e.position + e.forward * 0.32f + e.right * 0.15f - e.up * 0.17f;
            var rot = Quaternion.LookRotation(e.forward, e.up) * Quaternion.Euler(90f, 0, 0); // 동전 면이 눈을 봄
            return (pos, rot);
        }

        (Vector3, Quaternion) RetractedPose()
        {
            var e = eye.transform;
            var pos = e.position + e.forward * 0.32f + e.right * 0.15f - e.up * 0.25f;
            var rot = e.rotation * Quaternion.Euler(10f, -40f, 0f);
            return (pos, rot);
        }

        /// <summary>동전 중심을 coinPos에 두고, 손은 동전 위쪽을 집은 자리에 둔다.</summary>
        void Place(Vector3 coinPos, Quaternion coinRot, Transform slot)
        {
            _coin.SetPositionAndRotation(coinPos, coinRot);
            var e = eye.transform;
            var toEye = Vector3.ProjectOnPlane(e.position - coinPos, slot.up).normalized;
            if (toEye.sqrMagnitude < 0.01f) toEye = -slot.forward;
            var handPos = coinPos + slot.up * 0.03f + toEye * 0.035f;
            _hand.SetPositionAndRotation(handPos, Quaternion.LookRotation(-toEye, slot.up) * Quaternion.Euler(15f, -30f, 0f));
        }

        void OnDestroy()
        {
            if (_hand != null) Destroy(_hand.gameObject);
            foreach (var mesh in _sleeveMeshes) if (mesh != null) Destroy(mesh);
            if (_coin != null) Destroy(_coin.gameObject);
            if (_bill != null) Destroy(_bill.gameObject);
        }
    }
}

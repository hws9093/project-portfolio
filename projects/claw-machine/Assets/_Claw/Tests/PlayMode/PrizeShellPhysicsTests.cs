using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class PrizeShellPhysicsTests
    {
        [UnityTest]
        public IEnumerator PrizeShell_ContactsGlassOnly_AndDoesNotReachDefaultTrigger()
        {
            int shell = ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell);
            int glass = ClawPhysicsLayers.Require(ClawPhysicsLayers.CabinetGlass);
            for (int layer = 0; layer < 32; layer++)
            {
                Assert.That(Physics.GetIgnoreLayerCollision(shell, layer), Is.EqualTo(layer != glass), $"PrizeShell vs layer {layer}");
                Assert.That(Physics.GetIgnoreLayerCollision(glass, layer), Is.False, $"CabinetGlass vs layer {layer}");
            }

            var fixture = new GameObject("Shell contact fixture");
            try
            {
                fixture.transform.position = Vector3.up * 60f;
                var finger = CreateContactProbe(fixture.transform, 0, "Finger", 0);
                var prize = CreateContactProbe(fixture.transform, 4, "Other prize", 0, sphere: true);
                var floor = CreateContactProbe(fixture.transform, 8, "Floor", 0);
                var otherShell = CreateContactProbe(fixture.transform, 12, "Other shell", shell);
                var exit = CreateContactProbe(fixture.transform, 16, "Exit trigger", 0, trigger: true);
                var wall = CreateContactProbe(fixture.transform, 20, "Glass", glass);

                Physics.SyncTransforms();
                for (int step = 0; step < 6; step++) yield return new WaitForFixedUpdate();

                Debug.Log($"[PrizeShell] contacts finger={finger.Contacts} prize={prize.Contacts} floor={floor.Contacts} " +
                    $"shell={otherShell.Contacts} exit={exit.Triggers} glass={wall.Contacts}");
                Assert.That(finger.Contacts, Is.Zero);
                Assert.That(prize.Contacts, Is.Zero);
                Assert.That(floor.Contacts, Is.Zero);
                Assert.That(otherShell.Contacts, Is.Zero);
                Assert.That(exit.Triggers, Is.Zero);
                Assert.That(wall.Contacts, Is.GreaterThan(0), "양성 대조군에서 보완 박스와 유리의 접촉이 필요함");
            }
            finally { Object.Destroy(fixture); }
        }

        [UnityTest]
        public IEnumerator BuiltGlass_BlocksCharacterControllerAndWorldCasts_WhileWorldCastsSkipShell()
        {
            var root = new GameObject("Glass query fixture");
            var tuning = ScriptableObject.CreateInstance<ClawTuning>();
            try
            {
                root.transform.position = Vector3.up * 60f;
                var built = ClawMachineBuilder.Build(root.transform, tuning, root.transform.position, Quaternion.identity, spawnPrizes: false);
                var glass = ClawPhysicsLayers.Require(ClawPhysicsLayers.CabinetGlass);
                foreach (string pane in new[] { "GlassFront", "GlassBack", "GlassLeft", "GlassRight" })
                    Assert.That(built.root.Find("Glass/" + pane).gameObject.layer, Is.EqualTo(glass), pane);

                var shell = Child(root.transform, "Shell in front of pane", new Vector3(0, 1.35f, -0.6f));
                shell.layer = ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell);
                shell.AddComponent<BoxCollider>().size = Vector3.one * 0.08f;
                var approach = root.transform.TransformPoint(new Vector3(0, 1.35f, -0.85f));
                Physics.SyncTransforms();
                Assert.That(Physics.Raycast(approach, Vector3.forward, out var unfiltered, 0.9f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(unfiltered.collider.gameObject, Is.SameAs(shell));
                Assert.That(Physics.SphereCast(approach, 0.04f, Vector3.forward, out var view, 0.9f,
                    ClawPhysicsLayers.WorldQueryMask, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(view.collider.name, Is.EqualTo("GlassFront"));

                // Use the same default layer as the player, and approach the pane at its centre height.
                var player = Child(root.transform, "Controller", new Vector3(0, 1.35f, -0.85f));
                var controller = player.AddComponent<CharacterController>();
                controller.radius = 0.08f;
                controller.height = 0.25f;
                controller.skinWidth = 0.01f;
                Physics.SyncTransforms();
                var flags = controller.Move(Vector3.forward * 0.7f);
                Assert.That((flags & CollisionFlags.Sides) != 0, Is.True);
                Assert.That(built.root.InverseTransformPoint(player.transform.position).z, Is.LessThan(-ClawMachineBuilder.HalfZ));
                yield return null;
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(tuning);
            }
        }

        static PrizeShellContactProbe CreateContactProbe(Transform parent, int offset, string targetName, int targetLayer,
            bool sphere = false, bool trigger = false)
        {
            var root = Child(parent, targetName + " probe", Vector3.forward * offset);
            root.AddComponent<Rigidbody>().useGravity = false;
            Child(root.transform, "Original collider", Vector3.left).AddComponent<SphereCollider>().radius = 0.1f;
            var shell = Child(root.transform, "Shell", Vector3.zero);
            shell.layer = ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell);
            var probe = root.AddComponent<PrizeShellContactProbe>();
            probe.Shell = shell.AddComponent<BoxCollider>();

            // These shapes overlap the shell by 0.25 m before filtering. The original collider is clear.
            var target = Child(root.transform.parent, targetName, Vector3.forward * offset + Vector3.right * 0.75f);
            target.layer = targetLayer;
            Collider collider = sphere ? (Collider)target.AddComponent<SphereCollider>() : target.AddComponent<BoxCollider>();
            collider.isTrigger = trigger;
            return probe;
        }

        static GameObject Child(Transform parent, string name, Vector3 localPosition)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.transform.localPosition = localPosition;
            return child;
        }
    }

    public sealed class PrizeShellContactProbe : MonoBehaviour
    {
        public Collider Shell { get; set; }
        public int Contacts { get; private set; }
        public int Triggers { get; private set; }

        void OnCollisionEnter(Collision collision)
        {
            for (int index = 0; index < collision.contactCount; index++)
                if (collision.GetContact(index).thisCollider == Shell) Contacts++;
        }

        void OnTriggerEnter(Collider other) => Triggers++;
    }
}

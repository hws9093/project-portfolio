using System.Collections.Generic;
using UnityEngine;

namespace Claw
{
    public sealed class ShopClawContact : MonoBehaviour
    {
        readonly Dictionary<Collider, (Prize Prize, Collider Claw)> _contacts = new();

        void OnCollisionEnter(Collision collision) => Record(collision);
        void OnCollisionStay(Collision collision) => Record(collision);

        void Record(Collision collision)
        {
            if (collision.contactCount == 0) return;
            var body = collision.rigidbody;
            if (body == null) return;
            var contact = collision.GetContact(0);
            var other = contact.otherCollider;
            if (other == null) return;
            var claw = contact.thisCollider;
            if (_contacts.TryGetValue(other, out var previous))
            {
                if (previous.Claw != claw) _contacts[other] = (previous.Prize, claw);
                return;
            }
            if (!body.TryGetComponent<Prize>(out var prize)) return;
            _contacts[other] = (prize, claw);
        }

        void OnCollisionExit(Collision collision)
        {
            if (collision.collider != null) _contacts.Remove(collision.collider);
        }
        void OnDisable() => _contacts.Clear();

        internal void Collect(HashSet<Prize> result)
        {
            foreach (var (part, (prize, _)) in _contacts)
                if (IsLive(part, prize)) result.Add(prize);
        }

        internal bool Touches(Prize target)
        {
            foreach (var (part, (prize, _)) in _contacts)
                if (prize == target && IsLive(part, prize)) return true;
            return false;
        }

        internal void Describe(List<string> details, Prize target = null)
        {
            foreach (var (part, (prize, claw)) in _contacts)
                if (claw != null && (target == null || target == prize) && IsLive(part, prize))
                    details.Add($"{prize.Definition.shape}/{part.name}[{LayerMask.LayerToName(part.gameObject.layer)}] ↔ {name}/{claw.name}");
        }

        static bool IsLive(Collider part, Prize prize) => part != null && part.enabled && part.gameObject.activeInHierarchy &&
            prize != null && !prize.Won;
    }
}

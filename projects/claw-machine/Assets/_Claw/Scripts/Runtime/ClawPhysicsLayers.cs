using System;
using UnityEngine;

namespace Claw
{
    public static class ClawPhysicsLayers
    {
        public const string CabinetGlass = "CabinetGlass";
        public const string PrizeShell = "PrizeShell";

        // Physics queries do not use the collision matrix. Leave the new shell out of the existing world queries.
        public static readonly int WorldQueryMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask(PrizeShell);

        public static int Require(string name)
        {
            int layer = LayerMask.NameToLayer(name);
            if (layer < 0)
                throw new InvalidOperationException($"필수 물리 레이어 '{name}'이 없어요. ProjectSettings/TagManager.asset을 확인하세요.");
            return layer;
        }
    }
}

using UnityEngine;

namespace MiniHelldivers
{
    // These triggers follow anatomy and never support a player's weight.
    [DisallowMultipleComponent]
    public sealed class EnemyPartHitbox : MonoBehaviour
    {
        public EnemyPartDamage Owner { get; internal set; }
        public int PartIndex { get; internal set; }
        public EnemyPartKind Kind { get { return Owner.GetPartKind(PartIndex); } }
    }
}

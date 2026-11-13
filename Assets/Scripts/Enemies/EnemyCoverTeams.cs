using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    internal sealed partial class EnemyCombatCoordinator
    {
        private struct PeekLease {internal Vector3 Anchor;internal float Until;}
        private readonly Dictionary<EnemyController,PeekLease> peeking=new Dictionary<EnemyController,PeekLease>();
        private readonly Dictionary<EnemyController,float> peekRest=new Dictionary<EnemyController,float>();
        private readonly List<EnemyController> expiredPeeks=new List<EnemyController>();
        private float nextPeekHandoff;
        internal int ActivePeekSlots {get{PurgePeeks();return peeking.Count;}}
        private void PurgePeeks()
        {
            expiredPeeks.Clear();
            foreach(var pair in peeking)if(pair.Key==null || pair.Key.IsDead || pair.Key.IsStunned || pair.Key.IsSuppressed
                || !pair.Key.gameObject.activeInHierarchy || !pair.Key.HasTacticalCover || pair.Value.Until<=Time.time)expiredPeeks.Add(pair.Key);
            foreach(var enemy in expiredPeeks)peeking.Remove(enemy);
            if(peekRest.Count>128){expiredPeeks.Clear();foreach(var pair in peekRest)if(pair.Key==null || pair.Key.IsDead || pair.Value<Time.time-8)expiredPeeks.Add(pair.Key);foreach(var enemy in expiredPeeks)peekRest.Remove(enemy);}
        }
        internal bool TryBeginCoverPeek(EnemyController enemy,Vector3 anchor,float duration)
        {
            PurgePeeks();
            if(enemy==null || enemy.IsDead || enemy.IsStunned || enemy.IsSuppressed)return false;
            if(peeking.ContainsKey(enemy))return true;
            if(peekRest.TryGetValue(enemy,out float until) && Time.time<until)return false;
            int nearby=0;foreach(var item in peeking)if((item.Value.Anchor-anchor).sqrMagnitude<30f*30f)nearby++;
            // Nearby gunners trade short peeks. The handoff prevents an entire
            // squad stepping out together; firing admission still owns real shots.
            if(nearby>=Mathf.Min(2,FiringSlotLimit) || Time.time<nextPeekHandoff)return false;
            peeking[enemy]=new PeekLease{Anchor=anchor,Until=Time.time+Mathf.Clamp(duration,.5f,2.6f)};
            nextPeekHandoff=Time.time+.65f;return true;
        }
        internal void EndCoverPeek(EnemyController enemy)
        {
            if(ReferenceEquals(enemy,null))return;
            if(peeking.Remove(enemy))peekRest[enemy]=Time.time+1.8f;
        }
        internal bool HasCoverPeek(EnemyController enemy)
        {PurgePeeks();return peeking.ContainsKey(enemy);}
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    internal sealed partial class EnemyCombatCoordinator
    {
        private sealed class SupportPosition
        {internal EnemyController Leader;internal Vector3 Anchor;internal float Until,Retry;}
        private readonly Dictionary<EnemyController,SupportPosition> supportSlots=new Dictionary<EnemyController,SupportPosition>();
        private readonly List<EnemyController> supportNeighbours=new List<EnemyController>(32);
        private readonly List<EnemyController> expiredSupport=new List<EnemyController>(8);
        private float nextSupportPurge;
        internal int ActiveSupportSlots {get {PurgeSupport();int count=0;foreach(var item in supportSlots)if(item.Value.Until>Time.time)count++;return count;}}

        private void PurgeSupport()
        {
            if(Time.time<nextSupportPurge)return;
            nextSupportPurge=Time.time+.5f;expiredSupport.Clear();
            foreach(var item in supportSlots)
                if(item.Key==null || item.Key.IsDead || !item.Key.gameObject.activeInHierarchy
                    || item.Value.Leader==null || item.Value.Leader.IsDead || Time.time>item.Value.Retry+8f)expiredSupport.Add(item.Key);
            foreach(var enemy in expiredSupport)supportSlots.Remove(enemy);
        }
        internal bool TrySupportPosition(EnemyController guard,Vector3 knownTarget,out Vector3 position)
        {
            position=Vector3.zero;PurgeSupport();
            bool shield=guard.Kind==EnemyKind.HiveGuard || guard.Kind==EnemyKind.Devastator;
            bool screen=guard.Kind==EnemyKind.Warrior || guard.Kind==EnemyKind.Berserker;
            if((!shield && !screen) || guard.IsDead || guard.IsStunned
                || (guard.Position-knownTarget).sqrMagnitude<7f*7f)return false;
            if(supportSlots.TryGetValue(guard,out SupportPosition existing))
            {
                if(existing.Leader!=null && !existing.Leader.IsDead && !existing.Leader.IsStunned && Time.time<existing.Until)
                {position=existing.Anchor;return true;}
                if(Time.time<existing.Retry)return false;
            }
            if(ActiveSupportSlots>=6)return false;
            if(existing==null){existing=new SupportPosition{Leader=guard};supportSlots[guard]=existing;}
            existing.Until=0f;existing.Retry=Time.time+.75f;
            owner.GetNeighbours(guard.Position,supportNeighbours,24f);
            EnemyController leader=null;float best=float.MaxValue;
            foreach(var candidate in supportNeighbours)
            {
                if(candidate==null || candidate==guard || candidate.IsDead || candidate.IsStunned || candidate.Faction!=guard.Faction)continue;
                bool calling=candidate.CallingProgress>=0f;
                bool gunner=candidate.IsInCombat && (candidate.Kind==EnemyKind.BileSpewer || candidate.Kind==EnemyKind.RocketDevastator
                    || candidate.Kind==EnemyKind.RocketTrooper);
                if(!(shield&&calling) && !gunner)continue;
                float distance=(candidate.Position-guard.Position).sqrMagnitude;
                if(distance>24f*24f)continue;
                int occupied=0;
                foreach(var item in supportSlots)if(item.Key!=null && item.Key!=guard && !item.Key.IsDead && item.Value.Leader==candidate && Time.time<item.Value.Until)occupied++;
                if(occupied>=2)continue;
                float score=distance+(calling?0:180f);
                if(score<best){best=score;leader=candidate;}
            }
            if(leader==null)return false;
            Vector3 forward=knownTarget-leader.Position;forward.y=0f;
            if(forward.sqrMagnitude<9f)return false;
            forward.Normalize();Vector3 right=Vector3.Cross(Vector3.up,forward);
            int neighbours=0;foreach(var item in supportSlots)if(item.Key!=guard && item.Value.Leader==leader && Time.time<item.Value.Until)neighbours++;
            position=leader.Position+forward*(shield?3.2f:5f)+right*(neighbours==0?-2.1f:2.1f);
            if(MissionBuilder.GetWaterDepth(position)>.65f)return false;
            float ground=MissionBuilder.GetSurfaceHeight(owner.Terrain,position.x,position.z);
            // The anchor is fixed for one short maneuver. Never orbit a moving target.
            position.y=ground;
            existing.Leader=leader;existing.Anchor=position;existing.Until=Time.time+3.8f;existing.Retry=Time.time+6.3f;
            return true;
        }
    }
}

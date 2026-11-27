using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MiniHelldivers
{
    internal sealed partial class LanSession
    {
        private readonly Dictionary<int,PlayerController> playerReplicas = new Dictionary<int,PlayerController>(3);
        private readonly Dictionary<int,EnemyController> enemyReplicas = new Dictionary<int,EnemyController>();
        private readonly Dictionary<int,LanWorldProp> propReplicas = new Dictionary<int,LanWorldProp>();
        private readonly List<int> stale = new List<int>();
        private readonly HashSet<int> visible = new HashSet<int>();
        private readonly List<LanObject> objects = new List<LanObject>();
        private DestructibleCover[] cover;
        private NestObjective[] nests;
        private bool[] nestDestroyed;
        private float effectsBudgetReset;
        private int effectsSent;
        internal IEnumerable<LanWorldProp> WorldProps => propReplicas.Values;
        private int LayoutHash()
        {
            uint hash = 2166136261;
            foreach (var c in cover) if (c != null) MixPosition(ref hash,c.transform.position);
            foreach (var n in nests) if (n != null) MixPosition(ref hash,n.Position);
            foreach (var op in context.Operations) MixPosition(ref hash,op.Position);
            foreach (var bench in context.Expedition.Benches) MixPosition(ref hash,bench.Position);
            return unchecked((int)hash);
        }
        private static void MixPosition(ref uint hash,Vector3 point)
        {
            hash = unchecked((hash ^ (uint)Mathf.RoundToInt(point.x * 20f)) * 16777619);
            hash = unchecked((hash ^ (uint)Mathf.RoundToInt(point.y * 20f)) * 16777619);
            hash = unchecked((hash ^ (uint)Mathf.RoundToInt(point.z * 20f)) * 16777619);
        }
        private void BuildReplicaIndexes()
        {
            cover = context.Root.GetComponentsInChildren<DestructibleCover>(true);
            nests = context.Nests.ToArray(); nestDestroyed = new bool[nests.Length];
        }
        private void ClearReplicas()
        {
            playerReplicas.Clear(); enemyReplicas.Clear(); propReplicas.Clear(); objects.Clear();
            cover = null; nests = null; nestDestroyed = null; effectsSent = 0; effectsBudgetReset = 0f;
        }
        internal void PublishResult() => SendWorld(true);
        private LanWorld CaptureWorld()
        {
            var world = new LanWorld { count = Count, state = (int)game.State };
            int active = 0;
            foreach (var p in soldiers) if (p != null && p.gameObject.activeInHierarchy) active++;
            world.players = new LanSoldier[active];
            int index = 0;
            foreach (var p in soldiers) if (p != null && p.gameObject.activeInHierarchy) p.CaptureLanState(ref world.players[index++]);
            var enemies = EnemyController.Active;
            world.enemies = new LanEnemy[enemies.Count];
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] != null && !enemies[i].IsDead) enemies[i].CaptureLanState(ref world.enemies[i]);
            world.complete = new bool[context.Operations.Count]; world.available = new bool[context.Operations.Count];
            world.operationProgress = new float[context.Operations.Count]; world.operationPositions = new Vector3[context.Operations.Count];
            for (int i = 0; i < world.complete.Length; i++)
            {
                var op = context.Operations[i]; world.complete[i] = op.IsComplete; world.available[i] = op.IsAvailable;
                world.operationProgress[i] = op.Progress; world.operationPositions[i] = op.InteractionPosition;
            }
            for (int i = 0; i < nests.Length && i < 31; i++)
                if (nests[i] == null || nests[i].IsDestroyed) world.destroyedNests |= 1 << i;
            stale.Clear();
            for (int i = 0; i < cover.Length; i++) if (cover[i] == null || cover[i].IsDestroyed) stale.Add(i);
            world.brokenCover = stale.ToArray();
            objects.Clear();
            foreach (var pod in SupplyPod.Active) if (pod != null && !pod.IsDepleted) AddProp(pod,1);
            foreach (var pod in TacticalWeaponPod.Active) if (pod != null && !pod.IsCollected) AddProp(pod,2);
            foreach (var p in soldiers) if (p.Stratagem.LanBeacon != null) AddProp(p.Stratagem.LanBeacon,3);
            foreach (var pickup in context.Expedition.Pickups) if (pickup != null && !pickup.Collected) AddProp(pickup,4);
            var fieldEvent = context.Events?.Current;
            if (fieldEvent != null && !fieldEvent.IsComplete) AddProp(fieldEvent,5);
            world.objects = objects.ToArray();
            context.Mission.CaptureLanState(world);
            return world;
        }
        private void SendCurrentWorld(Peer peer)
            => Send(peer,new LanMessage { type = "sync", world = CaptureWorld() });

        private void SendWorld(bool terminal = false)
        {
            bool hasReceiver = false;
            foreach (var peer in peers) if (peer.ReceivingWorld) { hasReceiver = true; break; }
            if (!hasReceiver) return;
            byte[] packet = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new LanMessage { type = terminal ? "result" : "world", world = CaptureWorld() }));
            foreach (var peer in peers) if (peer.ReceivingWorld) peer.link.Send(packet,!terminal);
        }
        private void AddProp(Component obj, int kind)
        {
            if (obj.gameObject.activeInHierarchy && obj.transform.IsChildOf(context.Root))
                objects.Add(new LanObject { id = obj.GetInstanceID(), kind = kind, position = obj.transform.position });
        }
        private static bool ValidWorld(LanWorld world) => world?.players != null && world.players.Length <= 4
            && world.enemies != null && world.enemies.Length <= 360;

        private void ApplyWorld(LanWorld world, bool catchUp = false)
        {
            if (!ValidWorld(world)) return;
            remoteCount = Mathf.Clamp(world.count,1,4);
            visible.Clear();
            int newSquadmates = catchUp ? 0 : 1;
            var frameBudget = System.Diagnostics.Stopwatch.StartNew();
            foreach (LanSoldier s in world.players)
            {
                if (s.id == LocalId) { context.Player.ApplyLanState(s); continue; }
                if (s.id < 1 || s.id > 4 || !visible.Add(s.id)) continue;
                if (!playerReplicas.TryGetValue(s.id,out var p))
                {
                    if (newSquadmates-- <= 0) continue;
                    p = MissionBuilder.CreateSquadPlayer(context,ToLoadout(s.primary,s.secondary,s.tactical),s.position);
                    p.LanId = s.id; p.ConfigureLanReplica(false);
                    playerReplicas.Add(s.id,p); soldiers.Add(p);
                }
                p.ApplyLanState(s);
            }
            stale.Clear(); foreach (int id in playerReplicas.Keys) if (!visible.Contains(id)) stale.Add(id);
            foreach (int id in stale)
            { var p = playerReplicas[id]; playerReplicas.Remove(id); soldiers.Remove(p); p.gameObject.SetActive(false); Destroy(p.gameObject); }

            // Build a bounded number of rigs per update; prioritize combat close to the local camera.
            visible.Clear();
            int nearBudget = catchUp ? 0 : 2, farBudget = catchUp ? 0 : 1;
            foreach (LanEnemy state in world.enemies)
            {
                if (state.id == 0 || !visible.Add(state.id)) continue;
                if (!enemyReplicas.TryGetValue(state.id,out var enemy))
                {
                    bool near = (state.position - context.Player.transform.position).sqrMagnitude < 80f*80f;
                    if (frameBudget.Elapsed.TotalMilliseconds >= 4d || (near ? nearBudget-- <= 0 : farBudget-- <= 0)) continue;
                    if (!Enum.IsDefined(typeof(EnemyKind),state.kind)) continue;
                    enemy = EnemyController.Spawn(context.Root,state.position,(EnemyKind)state.kind,1f,1f,context.Spawner);
                    enemy.ConfigureLanReplica(); enemyReplicas.Add(state.id,enemy);
                }
                enemy.ApplyLanState(state);
            }
            stale.Clear(); foreach (int id in enemyReplicas.Keys) if (!visible.Contains(id)) stale.Add(id);
            foreach (int id in stale) RemoveEnemy(id,Vector3.zero);
            for (int i = 0; i < nests.Length && i < 31; i++)
                if (!nestDestroyed[i] && (world.destroyedNests & (1 << i)) != 0)
                {
                    nestDestroyed[i] = true;
                    if (nests[i] != null) {
                        if (!catchUp) RuntimeEffects.Explosion(nests[i].transform.position + Vector3.up, nests[i].AccentColor,3.4f);
                        nests[i].gameObject.SetActive(false); Destroy(nests[i].gameObject); }
                }
            if (world.brokenCover != null) foreach (int index in world.brokenCover)
                if (index >= 0 && index < cover.Length && cover[index] != null && !cover[index].IsDestroyed)
                    cover[index].ApplyLanBroken(!catchUp);
            UpdateWorldProps(world.objects);
            context.Mission.ApplyLanState(world);
            game.ApplyLanResult((GameState)world.state);
        }
        private void UpdateWorldProps(LanObject[] state)
        {
            if (state == null || state.Length > 256) return;
            visible.Clear();
            foreach (LanObject obj in state)
            {
                if (!visible.Add(obj.id)) continue;
                if (!propReplicas.TryGetValue(obj.id,out var prop))
                {
                    prop = LanWorldProp.Create(context.Root,obj); propReplicas.Add(obj.id,prop);
                }
                prop.Target = obj.position;
            }
            stale.Clear(); foreach (int id in propReplicas.Keys) if (!visible.Contains(id)) stale.Add(id);
            foreach (int id in stale) { Destroy(propReplicas[id].gameObject); propReplicas.Remove(id); }
        }
        private void RemoveEnemy(int id,Vector3 direction)
        {
            if (!enemyReplicas.TryGetValue(id,out var enemy)) return;
            enemyReplicas.Remove(id); if (enemy != null) enemy.KillLanReplica(direction);
        }
        internal void BroadcastEffect(int kind,int actor,Vector3 start,Vector3 end,int detail = 0)
        {
            if (!Hosting || !begun || peers.Count == 0) return;
            float now = Time.realtimeSinceStartup;
            if (now >= effectsBudgetReset) { effectsBudgetReset = now + .05f; effectsSent = 0; }
            if (kind != 3 && effectsSent++ >= 8) return;
            byte[] packet = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new LanMessage { type = "effect", effect =
                new LanEffect { kind = kind, actor = actor, start = start, end = end, detail = detail } }));
            foreach (var peer in peers) if (peer.ReceivingWorld) peer.link.Send(packet);
        }
        private void PlayEffect(LanEffect fx)
        {
            if (fx.kind == 3) { RemoveEnemy(fx.actor,fx.end); return; }
            if (fx.kind == 4) { RuntimeEffects.Explosion(fx.start,new Color(1f,.56f,.12f),fx.end.x); return; }
            if (fx.end.sqrMagnitude < .001f) return;
            if (fx.kind == 1)
            {
                var player = fx.actor == LocalId ? context.Player : playerReplicas.TryGetValue(fx.actor,out var p) ? p : null;
                if (player == null) return;
                player.Weapon.PlayLanShot(context.Root,fx.start,fx.end,(WeaponType)fx.detail);
            }
            else if (fx.kind == 2 && Enum.IsDefined(typeof(EnemyKind),fx.actor))
            {
                EnemyKind kind = (EnemyKind)fx.actor;
                var style = EnemyAttackEffects.StyleFor(kind);
                Color tint = style == EnemyShotStyle.Acid ? new Color(.55f,1f,.15f) : new Color(1f,.18f,.09f);
                EnemyProjectile.Spawn(context.Root,fx.start,fx.end.normalized,0f,fx.end.magnitude,.15f,tint,null,kind);
            }
        }
    }

    internal sealed class LanWorldProp : MonoBehaviour
    {
        internal Vector3 Target;
        internal int Kind { get; private set; }
        internal static LanWorldProp Create(Transform root,LanObject info)
        {
            Color tint = info.kind == 1 ? new Color(.45f,.85f,.38f) : info.kind == 2 ? new Color(.24f,.61f,1f)
                : info.kind == 3 ? new Color(1f,.26f,.15f) : new Color(.95f,.74f,.27f);
            float scale = info.kind <= 2 ? 1.05f : info.kind == 3 ? .19f : .48f;
            var go = new GameObject("Network world prop " + info.kind); go.transform.SetParent(root,false);
            var visual = RuntimeAssets.ScenePrimitive("Body",info.kind <= 2 ? PrimitiveType.Cylinder : PrimitiveType.Cube,go.transform,
                Vector3.up * (scale*.55f),new Vector3(scale, scale*.95f,scale),RuntimeAssets.GetMaterial("lan_prop_"+info.kind,tint,.5f,.4f,.35f));
            var col=visual.GetComponent<Collider>(); if (col != null) col.enabled = false;
            var prop=go.AddComponent<LanWorldProp>(); prop.Kind=info.kind; prop.Target=go.transform.position=info.position;
            return prop;
        }
        private void Update() => transform.position = Vector3.Lerp(transform.position,Target,1f-Mathf.Exp(-Time.deltaTime*18f));
    }
}

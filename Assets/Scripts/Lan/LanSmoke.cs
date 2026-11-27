#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;

namespace MiniHelldivers
{
    // Run the same Windows build in multiple processes; all actions travel through the real LAN protocol.
    internal sealed class LanSmoke : MonoBehaviour
    {
        internal static bool Running { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!args.Contains("-lanSmokeHost") && !args.Contains("-lanSmokeClient") && !args.Contains("-lanSmokeSolo") && !args.Contains("-lanSmokeLate")) return;
            Running = true;
            var test = new GameObject("LAN smoke test").AddComponent<LanSmoke>();
            test.StartCoroutine(test.Run(args));
        }
        private IEnumerator Run(string[] args)
        {
            Application.targetFrameRate = 35;
            Application.runInBackground = true;
            int size = Argument(args,"-lanSize",2), port = Argument(args,"-lanPort",47808);
            bool host = args.Contains("-lanSmokeHost");
            yield return null;
            var game = GameManager.Instance;
            if (!args.Contains("-lanSmokeLate")) game.Lan.TestRoomKey(port);
            if (args.Contains("-lanSmokeLate")) { yield return RunLate(game,args,port); yield break; }
            if (args.Contains("-lanSmokeSolo")) { yield return RunSolo(game); yield break; }
            if (host)
            {
                ValidateProfiles();
                game.Lan.Host(port);
                yield return Until(() => game.Lan.Count == size,40f,"host lobby size");
                Debug.Log("LAN_TEST_ROOM count="+game.Lan.Count);
                game.OpenMissionSelection();
                game.SelectedDifficulty = 2;
                game.SelectedFaction = args.Contains("-lanBots") ? MissionFaction.Automatons : MissionFaction.Terminids;
                game.OpenDeploymentMap();
                if (!args.Contains("-lanArtStress") || !game.SetSelectedLandingPoint(new Vector2(124,181))) game.SelectRandomLandingPoint();
                game.OpenLoadoutMenu();
                game.ConfirmDeployment();
                Check(game.State == GameState.LoadoutMenu,"host waits for independent guest confirmations");
                yield return Until(() => game.Lan.PreparedCount == size-1,30f,"all guest loadouts are ready");
                game.ConfirmDeployment();
            }
            else
            {
                game.Lan.Join("127.0.0.1",port);
                yield return Until(() => game.State == GameState.DeploymentMap,25f,"host exposes the mission to guests");
                ConfigureGuest(game);
            }
            yield return Until(() => game.State == GameState.Playing,155f,"mission start on both ends");
            yield return Until(() => game.Lan.Soldiers.Count == size,20f,"all soldiers replicated");
            Debug.Log("LAN_TEST_LAYOUT count="+size+" id="+game.Lan.LocalId+" hash="+game.Lan.MapLayout);
            if (host)
            {
                var squad = game.Lan.Soldiers.Where(p=>p != game.Player).ToArray();
                var positions = squad.Select(p=>p.transform.position).ToArray();
                Check(squad.All(p=>p.Loadout.Primary == WeaponType.PrimaryDiligence
                    && p.Loadout.Secondary == WeaponType.SecondarySenator && p.Loadout.Tactical == WeaponType.TacticalAutocannon
                    && p.Stratagem.CurrentStratagem == StratagemType.Eagle500Kg)
                    && game.Player.Loadout.Primary != squad[0].Loadout.Primary,"host honors each guest's chosen weapons and support");
                game.PauseGame();
                Check(game.LanPaused && Time.timeScale == 1f && game.State == GameState.Playing,"LAN menu must not pause mission");
                yield return Until(() => squad.All(p=>p.Weapon.MagazineAmmo < p.Weapon.CurrentSpec.MagazineSize),18f,"client input fires on host");
                yield return Until(() => squad.Select((p,i)=>Vector3.Distance(p.transform.position,positions[i])).All(d=>d > 1.2f),12f,"client movement reaches host");
                game.ResumeGame();
                yield return Until(() => EnemyController.Active.Count > 0,20f,"host enemy population");
                var spawner = game.Mission.GetComponent<EnemySpawner>();
                Check(spawner.MaxAlive == SquadSpawnProfile.Budget(EnemySpawner.PopulationLimit(game.SelectedFaction,2),SquadSpawnProfile.For(size).ActiveLimit),"squad cap");
                Debug.Log("LAN_TEST_POPULATION alive="+spawner.AliveEnemies+" cap="+spawner.MaxAlive+" window="+spawner.WindowLimit);
                if (args.Contains("-lanArtStress")) yield return SampleArtStress(game, spawner);
                foreach (var p in squad) p.TakeDamage(1000f);
                yield return Until(() => squad.All(p=>!p.IsAlive),4f,"host damage");
                var nest = NestObjective.Active.First(n=>!n.IsDestroyed);
                Check(nest.TryDestroyByExplosion(nest.InteractionPosition,12f,500f),"objective damage");
                var cover = DestructibleCover.Active.FirstOrDefault(c=>!c.IsDestroyed);
                if (cover != null) cover.TakeDamage(cover.Health+5f,cover.transform.position);
                yield return Until(() => squad.All(p=>p.LanLife == 1 && p.IsAlive),12f,"shared action preserves mission on respawn");
                yield return new WaitForSecondsRealtime(4f);
                game.CompleteMission();
                Check(game.State == GameState.Evacuated || game.State == GameState.Victory,"host mission results state="+game.State);
                yield return new WaitForSecondsRealtime(5f);
            }
            else
            {
                var local = game.Player;
                float start = Time.realtimeSinceStartup;
                int full = local.Weapon.CurrentSpec.MagazineSize;
                var current = local.transform.position;
                game.TestInput = () => Time.realtimeSinceStartup < start + 8f
                    ? new LanInput { held = (1 << (int)GameAction.Forward) | (1 << (int)GameAction.Fire), down = 1 << (int)GameAction.Fire } : default;
                yield return Until(() => local.Weapon.MagazineAmmo < full,20f,"authoritative ammo replicated");
                yield return Until(() => Vector3.Distance(current,local.transform.position) > 1f,12f,"authoritative movement replicated");
                game.TestInput = null;
                yield return Until(() => EnemyController.Active.Count > 0,20f,"replica enemies");
                int before = NestObjective.Active.Count;
                int coverBefore = DestructibleCover.Active.Count;
                yield return Until(() => !local.IsAlive,20f,"damage replicated");
                yield return Until(() => NestObjective.Active.Count < before,15f,"objective destruction replicated");
                if (coverBefore > 0) yield return Until(() => DestructibleCover.Active.Count < coverBefore,15f,"cover destruction replicated");
                yield return Until(() => local.LanLife == 1 && local.IsAlive,15f,"respawn replicated");
                yield return Until(() => game.State == GameState.Evacuated || game.State == GameState.Victory,15f,"mission result replicated");
            }
            Debug.Log("LAN_TEST_PASS role="+(host?"host":"client")+" count="+size+" id="+game.Lan.LocalId);
            Application.Quit(0);
        }
        private static IEnumerator SampleArtStress(GameManager game, EnemySpawner spawner)
        {
            Check(game.Lan.Count == 4 && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null,
                "Art stress requires four players and graphics on the host");
            int oldSync = QualitySettings.vSyncCount, oldRate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var camera = game.Player.Camera;
            Vector3 origin = game.Player.transform.position;
            Vector3 forward = game.Player.transform.forward, right = game.Player.transform.right;
            var kinds = game.SelectedFaction == MissionFaction.Terminids
                ? new[] { EnemyKind.Scavenger, EnemyKind.Warrior, EnemyKind.Hunter }
                : new[] { EnemyKind.Trooper, EnemyKind.Devastator, EnemyKind.Berserker };
            int injected = 0;
            for (int row = 0; row < 7; row++)
            {
                for (int col = -4; col <= 4; col++)
                {
                    Vector3 p = origin + forward * (12f + row * 4f) + right * (col * 2.2f + (row % 2) * .8f);
                    if (Mathf.Abs(p.x) > MissionBuilder.MapHalfExtent - 5f || Mathf.Abs(p.z) > MissionBuilder.MapHalfExtent - 5f) continue;
                    p.y = MissionBuilder.GetSurfaceHeight(spawner.Terrain, p.x, p.z) + .08f;
                    if (MissionBuilder.GetWaterDepth(p) > .24f) continue;
                    var enemy = EnemyController.Spawn(spawner.transform, p, kinds[injected % kinds.Length], 1f, .001f, spawner);
                    enemy.OrderObjectiveAssault(origin);
                    injected++;
                }
                yield return null;
            }
            Check(injected >= 30, "Art stress could not place 30 hostiles");
            yield return new WaitForSecondsRealtime(1.4f);
            var frameMs = new List<double>(1024);
            double now = Time.realtimeSinceStartupAsDouble, stop = now + 5;
            int leastAlive = int.MaxValue, maxFrustum = 0, maxEngaged = 0;
            do
            {
                yield return null;
                double next = Time.realtimeSinceStartupAsDouble;
                frameMs.Add((next - now) * 1000); now = next;
                if (frameMs.Count % 15 != 1) continue;
                int visible = 0, engaged = 0;
                leastAlive = Mathf.Min(EnemyController.Active.Count, leastAlive);
                foreach (var enemy in EnemyController.Active)
                {
                    Vector3 view = camera.WorldToViewportPoint(enemy.Position + Vector3.up * .6f);
                    if (view.z > 0 && view.z < 55 && view.x > 0 && view.x < 1 && view.y > 0 && view.y < 1) visible++;
                    if (enemy.IsInCombat) engaged++;
                }
                maxFrustum = Mathf.Max(maxFrustum, visible); maxEngaged = Mathf.Max(maxEngaged, engaged);
            } while (now < stop);
            frameMs.Sort();
            Debug.Log($"LAN_ART_STRESS faction={game.SelectedFaction} players={game.Lan.Count} injected={injected}"
                + $" minAlive={leastAlive} peakNearFrustum={maxFrustum} peakEngaged={maxEngaged}"
                + $" frames={frameMs.Count} p50ms={frameMs[frameMs.Count/2]:F2} p95ms={frameMs[(frameMs.Count-1)*95/100]:F2}"
                + $" display={Screen.width}x{Screen.height} gpu={SystemInfo.graphicsDeviceName} cpu={SystemInfo.processorType}");
            Check(maxFrustum >= 10 && maxEngaged >= 10 && frameMs.Count > 30, "Art stress failed to sustain a visible fight");
            QualitySettings.vSyncCount = oldSync;
            Application.targetFrameRate = oldRate;
        }


        private static IEnumerator RunLate(GameManager game,string[] args,int port)
        {
            var lan = game.Lan;
            lan.TestRoomKey(port);
            string coordFile = TextArgument(args,"-lanStage");
            string role = TextArgument(args,"-lanRole");
            if (role == "host")
            {
                lan.Host(port); lan.AllowLateJoin = true;
                game.OpenMissionSelection(); game.SelectedDifficulty = 1;
                game.OpenDeploymentMap(); game.SelectRandomLandingPoint(); game.OpenLoadoutMenu(); game.ConfirmDeployment();
                yield return Until(() => game.State == GameState.Playing,120f,"host deploys alone in a LAN room");
                var mission = game.Mission;
                var spawner = mission.GetComponent<EnemySpawner>();
                var baseCap = EnemySpawner.PopulationLimit(game.SelectedFaction,1);
                Check(lan.Count == 1 && spawner.MaxAlive == baseCap,"LAN host starts with the solo spawn tier");
                lan.AllowLateJoin = false;
                int remaining = NestObjective.Active.Count - 1;
                Check(DestroyNest(),"host destroys a nest before late join");
                File.WriteAllText(coordFile+".nests",remaining.ToString());
                Debug.Log("LATE_GATE_CLOSED");
                yield return Until(() => File.Exists(coordFile+".open"),80f,"fresh client was rejected while gate is closed");
                lan.AllowLateJoin = true;
                Debug.Log("LATE_GATE_OPEN");
                yield return Until(() => lan.TestSynced(2),120f,"late join deploys a second soldier");
                var original = lan.Soldiers.Single(p => p != game.Player);
                var picked = GuestLanding(game,original.LanId);
                Check(Vector2.Distance(new Vector2(original.transform.position.x,original.transform.position.z),picked) < 3f
                    && original.Loadout.Primary == WeaponType.PrimaryDiligence
                    && original.Stratagem.CurrentStratagem == StratagemType.Eagle500Kg
                    && spawner.MaxAlive == SquadSpawnProfile.Budget(baseCap,SquadSpawnProfile.For(2).ActiveLimit)
                    && game.Mission == mission,"independent landing, loadout and two-player spawn tier");
                lan.AllowLateJoin = false;
                yield return Until(() => original.Weapon.MagazineAmmo < original.Weapon.CurrentSpec.MagazineSize,28f,"new soldier can fire after synchronization");
                original.TakeDamage(19f);
                yield return Until(() => lan.TestOffline(original.LanId),30f,"socket drop detected on the host");
                var parked = new LanSoldier(); original.CaptureLanState(ref parked);
                original.TakeDamage(1000f);
                Check(lan.Count == 2 && !original.gameObject.activeSelf && original.Health == parked.health,"disconnect reserves the untouched soldier and spawn tier");
                Check(DestroyNest(),"host destroys a second nest while the client is offline");
                yield return Until(() => lan.TestSynced(original.LanId),28f,"reconnect allowed with fresh joins disabled");
                Check(original.Health == parked.health && original.Weapon.MagazineAmmo == parked.ammo,"first reconnect preserves health and ammunition");
                yield return Until(() => File.Exists(coordFile+".exited") && lan.TestOffline(original.LanId),45f,"host reserves the soldier when the client closes the game");
                original.CaptureLanState(ref parked);
                File.WriteAllText(coordFile+".soldier",JsonUtility.ToJson(parked));
                Debug.Log("LATE_READY_FOR_RESTART");
                yield return Until(() => lan.TestSynced(original.LanId),120f,"reopened game connected to the original seat");
                Check(original.IsAlive && original.LanLife == parked.life && lan.Soldiers.Contains(original) && game.Mission == mission,
                    "same living soldier and mission survive restart");
                yield return Until(() => lan.Count == 1,30f,"confirmed abandon releases the seat");
                Check(game.State == GameState.Playing && game.Mission == mission && spawner.MaxAlive == baseCap,"host keeps playing after teammate abandons");
            }
            else if (role == "probe")
            {
                lan.Join("127.0.0.1",port);
                yield return Until(() => game.State == GameState.MainMenu && !lan.Online && lan.Status.Contains("已关闭中途加入"),18f,"closed late-join gate shows its rejection reason");
            }
            else if (role == "client")
            {
                int expected = int.Parse(File.ReadAllText(coordFile+".nests"));
                lan.Join("127.0.0.1",port);
                yield return Until(() => game.State == GameState.DeploymentMap,20f,"late guest receives the deployment map");
                ConfigureGuest(game);
                yield return Until(() => game.State == GameState.Playing,120f,"new player joins an in-progress match by IP");
                var local = game.Player;
                int id = lan.LocalId;
                Check(id == 2 && lan.Count == 2 && LiveNests() == expected,"first snapshot carries prior nest destruction");
                int full = local.Weapon.CurrentSpec.MagazineSize;
                game.TestInput = () => new LanInput { held = 1 << (int)GameAction.Fire, down = 1 << (int)GameAction.Fire };
                yield return Until(() => local.Weapon.MagazineAmmo < full,12f,"late join can fire and receives ammo updates");
                game.TestInput = null;
                yield return Until(() => local.Health < local.MaxHealth && local.IsAlive,12f,"guest receives partial damage");
                lan.TestDisconnect(6f);
                yield return Until(() => lan.Reconnecting,8f,"client detects the severed network connection");
                yield return Until(() => !lan.Reconnecting && lan.Online && game.State == GameState.Playing,28f,"automatic reconnect returns to gameplay");
                Check(id == lan.LocalId && local == game.Player && local.Weapon.MagazineAmmo < full && lan.HasSavedRoom
                    && LiveNests() == expected - 1,"reconnect keeps original slot, ammo and updates destruction missed offline");
                var mission = game.Mission;
                var layout = lan.MapLayout;
                lan.Suspend();
                Check(lan.Suspended && game.State == GameState.MainMenu && game.Player == local,"return to lobby retains loaded world");
                float start = Time.realtimeSinceStartup;
                lan.ResumeSavedRoom();
                yield return Until(() => game.State == GameState.Playing && !lan.Reconnecting,10f,"return from lobby uses the loaded map");
                Check(game.Player == local && game.Mission == mission && lan.MapLayout == layout && local.Health < local.MaxHealth
                    && local.Weapon.MagazineAmmo < full,"warm resume preserves the injured soldier and ammo");
                Debug.Log("LAN_REJOIN_WARM seconds="+(Time.realtimeSinceStartup-start).ToString("F2"));
                File.WriteAllText(coordFile+".exited","true");
            }
            else if (role == "restart")
            {
                Check(lan.HasSavedRoom,"restart reads the saved room ticket");
                if (args.Contains("-lanViaIp")) lan.Join("127.0.0.1",port);
                else lan.ResumeSavedRoom();
                yield return Until(() => !lan.Reconnecting && lan.Online && game.State == GameState.Playing,120f,"saved resume rebuilds the map and receives a world snapshot");
                Check(lan.LocalId == 2 && lan.Count == 2 && LiveNests() == int.Parse(File.ReadAllText(coordFile+".nests"))-1,
                    "restart restores seat and existing progress");
                var parked = JsonUtility.FromJson<LanSoldier>(File.ReadAllText(coordFile+".soldier"));
                var restored = new LanSoldier(); game.Player.CaptureLanState(ref restored);
                Check(parked.health > 0f && parked.health < game.Player.MaxHealth && restored.health == parked.health
                    && restored.armor == parked.armor && restored.ammo == parked.ammo && restored.reserve == parked.reserve
                    && restored.life == parked.life && restored.primary == parked.primary,
                    "cold reconnect restores exact health, armor, ammo, reserve, life and selected weapon");
                lan.RequestLeave();
                yield return Until(() => game.State == GameState.MainMenu,8f,"abandon returns to the main menu");
                Check(!lan.HasSavedRoom,"abandon clears saved reconnect credentials");
            }
            else Check(false,"unknown scenario role " + role);
            Debug.Log("LAN_LATE_PASS role="+role);
            Application.Quit(0);
        }

        private static Vector2 GuestLanding(GameManager game,int id) => MissionBuilder.GetRandomValidLandingPoint(game.SelectedFaction,
            GameContent.GetDifficulty(game.SelectedDifficulty).ObjectiveCount,7017+id);

        private static void ConfigureGuest(GameManager game)
        {
            Check(game.SetSelectedLandingPoint(GuestLanding(game,game.Lan.LocalId)),"guest chooses a valid personal landing");
            game.OpenLoadoutMenu();
            Check(game.State == GameState.LoadoutMenu,"guest can enter the loadout menu");
            game.SelectedPrimary = WeaponType.PrimaryDiligence;
            game.SelectedSecondary = WeaponType.SecondarySenator;
            game.SelectedTactical = WeaponType.TacticalAutocannon;
            game.SelectedSupports.Clear(); game.SelectedSupports.Add(StratagemType.Eagle500Kg);
            game.ConfirmDeployment();
            Check(game.Lan.KitSubmitted && game.State == GameState.MainMenu,"guest submitted the kit; status="+game.Lan.Status);
        }

        private static int LiveNests() => NestObjective.Active.Count(n => n != null && n.gameObject.activeInHierarchy && !n.IsDestroyed);

        private static bool DestroyNest()
        {
            var nest = NestObjective.Active.FirstOrDefault(n => !n.IsDestroyed);
            return nest != null && nest.TryDestroyByExplosion(nest.InteractionPosition,12f,500f);
        }
        private static string TextArgument(string[] args,string name)
        {
            int i = Array.IndexOf(args,name);
            return i >= 0 && i+1 < args.Length ? args[i+1] : string.Empty;
        }

        private static IEnumerator RunSolo(GameManager game)
        {
            game.OpenMissionSelection(); game.SelectedDifficulty = 2;
            game.OpenDeploymentMap(); game.SelectRandomLandingPoint(); game.OpenLoadoutMenu(); game.ConfirmDeployment();
            yield return Until(() => game.State == GameState.Playing,80f,"offline deployment");
            yield return Until(() => EnemyController.Active.Count > 0,20f,"offline enemy population");
            var mission = game.Mission;
            var spawner = mission.GetComponent<EnemySpawner>();
            Check(!game.Lan.Online && spawner.MaxAlive == EnemySpawner.PopulationLimit(game.SelectedFaction,2),"offline solo profile");
            game.PauseGame(); Check(game.State == GameState.Paused && Time.timeScale == 0f,"offline pause");
            game.ResumeGame(); game.Player.TakeDamage(1000f);
            Check(game.State == GameState.Defeat,"offline defeat");
            game.RedeployPlayer(); Check(game.State == GameState.Playing && game.Player.IsAlive && game.Mission == mission,"offline redeployment");
            Debug.Log("LAN_TEST_PASS role=solo count=1"); Application.Quit(0);
        }
        private static IEnumerator Until(Func<bool> condition,float timeout,string step)
        {
            float end=Time.realtimeSinceStartup+timeout;
            while (!condition() && Time.realtimeSinceStartup<end) yield return null;
            Check(condition(),step);
        }
        private static void Check(bool ok,string step)
        {
            if (ok) { Debug.Log("LAN_TEST_CHECK " + step); return; }
            Debug.LogError("LAN_TEST_FAIL " + step); Application.Quit(2);
            throw new InvalidOperationException(step);
        }
        private static void ValidateProfiles()
        {
            var previous = SquadSpawnProfile.For(1);
            for (int i = 2; i <= 4; i++)
            {
                var current = SquadSpawnProfile.For(i);
                Check(current.PatrolSize > previous.PatrolSize && current.PatrolInterval < previous.PatrolInterval
                    && current.ActiveLimit > previous.ActiveLimit && current.WindowLimit > previous.WindowLimit
                    && current.Reinforcement > previous.Reinforcement,"population increases for " + i);
                previous = current;
            }
        }
        private static int Argument(string[] args,string name,int fallback)
        {
            int index = Array.IndexOf(args,name);
            return index >= 0 && index + 1 < args.Length && int.TryParse(args[index+1],out int parsed) ? parsed : fallback;
        }
    }
}
#endif

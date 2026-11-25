using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed class MissionContext
    {
        internal int? SharedMapSeed;
        public Transform Root;
        public GameManager Game;
        public MissionFaction Faction;
        public MissionType Type;
        public Terrain Terrain;
        public PlayerController Player;
        public MissionManager Mission;
        public EnemySpawner Spawner;
        public FrontierOperation Frontier;
        public FieldEventDirector Events;
        public FieldExpedition Expedition;
        public readonly List<NestObjective> Nests = new List<NestObjective>();
        public readonly List<MissionOperation> Operations = new List<MissionOperation>();
        public Vector3 ExtractionPoint;
        public GameObject ExtractionMarker;
    }
}

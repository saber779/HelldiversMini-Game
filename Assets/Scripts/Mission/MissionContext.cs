using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    public sealed class MissionContext
    {
        public Transform Root;
        public GameManager Game;
        public MissionFaction Faction;
        public Terrain Terrain;
        public PlayerController Player;
        public MissionManager Mission;
        public EnemySpawner Spawner;
        public readonly List<NestObjective> Nests = new List<NestObjective>();
        public Vector3 ExtractionPoint;
        public GameObject ExtractionMarker;
    }
}

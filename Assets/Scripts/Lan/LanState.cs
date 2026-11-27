using System;
using UnityEngine;

namespace MiniHelldivers
{
    [Serializable] internal struct LanInput
    {
        internal const int ActionMask = (1 << 21) - 1;
        public int held, down, arrows;
        public float yaw, pitch, scroll;
        public bool crouchHold, proneHold;
        internal bool Held(GameAction action) => (held & (1 << (int)action)) != 0;
        internal bool Down(GameAction action) => (down & (1 << (int)action)) != 0;
        internal bool Direction(KeyCode key, GameAction action)
            => Down(action) || (arrows & ((key == KeyCode.UpArrow) ? 1 : (key == KeyCode.LeftArrow) ? 2 : (key == KeyCode.DownArrow) ? 4 : 8)) != 0;
        internal void Accumulate(LanInput input)
        {
            held = input.held & ActionMask; down |= input.down & ActionMask; arrows |= input.arrows & 15;
            yaw = Mathf.Clamp(yaw + Finite(input.yaw, 45f), -75f, 75f);
            pitch = Mathf.Clamp(pitch + Finite(input.pitch, 45f), -75f, 75f);
            scroll = Mathf.Clamp(scroll + Finite(input.scroll, 1f), -1f, 1f);
            crouchHold = input.crouchHold; proneHold = input.proneHold;
        }
        internal void ClearEdges() { down = arrows = 0; yaw = pitch = scroll = 0f; }
        internal static float Finite(float value, float limit) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Clamp(value,-limit,limit);
    }

    [Serializable] internal sealed class LanMessage
    {
        public string type, text, ticket;
        public int version, id, count, layout, prepared;
        public bool hasDeployment;
        public LanInput input;
        public LanDeployment deployment;
        public LanKit kit;
        public LanWorld world;
        public LanEffect effect;
    }
    // Client frames never include a world snapshot. Keep the small-packet limit and avoid serializing empty world fields.
    [Serializable] internal sealed class LanClientMessage
    {
        public string type, ticket;
        public int version, layout;
        public LanInput input;
        public LanKit kit;
    }
    [Serializable] internal sealed class LanResumeRoom
    {
        public string address, ticket;
        public int port;
    }
    [Serializable] internal sealed class LanDeployment
    {
        public int seed, difficulty, faction, mission;
        public Vector2 landing;
    }
    [Serializable] internal sealed class LanKit
    {
        public Vector2 landing;
        public int primary, secondary, tactical;
        public int[] supports;
    }
    [Serializable] internal sealed class LanWorld
    {
        public LanSoldier[] players;
        public LanEnemy[] enemies;
        public LanObject[] objects;
        public int destroyedNests, phase, state, count;
        public int[] brokenCover;
        public bool[] complete, available;
        public string objective;
        public Vector3 extraction;
        public bool extractionActive, mainComplete, early;
        public FieldResources resources, banked, leftBehind;
        public bool settled;
        public float[] operationProgress;
        public Vector3[] operationPositions;
    }
    [Serializable] internal struct LanSoldier
    {
        public int id, life, stance, weapon, ammo, reserve, grenade, grenades, stims, stratagem, sequenceIndex;
        public int primary, secondary, tactical;
        public int flags;
        public Vector3 position, velocity;
        public float yaw, pitch, health, armor, stamina, reload, dive, oxygen, cooldown;
        public string sequence, extractionSequence;
    }
    [Serializable] internal struct LanEnemy
    {
        public int id, kind, flags;
        public Vector3 position;
        public float yaw, health, windup;
    }
    [Serializable] internal struct LanObject
    {
        public int id, kind;
        public Vector3 position;
    }
    [Serializable] internal struct LanEffect
    {
        public int kind, actor, detail;
        public Vector3 start, end;
    }

    internal readonly struct SquadSpawnProfile
    {
        internal readonly float PatrolSize, PatrolInterval, ActiveLimit, WindowLimit, Reinforcement;
        private SquadSpawnProfile(float size, float interval, float cap, float window, float reinforcement)
        { PatrolSize = size; PatrolInterval = interval; ActiveLimit = cap; WindowLimit = window; Reinforcement = reinforcement; }
        internal static SquadSpawnProfile For(int size)
        {
            switch (Mathf.Clamp(size,1,4))
            {
                case 2: return new SquadSpawnProfile(1.25f,.88f,1.22f,1.28f,1.15f);
                case 3: return new SquadSpawnProfile(1.50f,.77f,1.44f,1.55f,1.30f);
                case 4: return new SquadSpawnProfile(1.75f,.68f,1.65f,1.82f,1.45f);
                default: return new SquadSpawnProfile(1f,1f,1f,1f,1f);
            }
        }
        internal static int Budget(int baseline, float scale) => Mathf.Max(1, Mathf.RoundToInt(baseline * scale));
    }
}

using UnityEngine;
namespace MiniHelldivers
{
    internal enum EnemyAwarenessState { Patrol, Suspicious, Investigating, Searching, Engaged }
    internal sealed class EnemyAwareness
    {
        internal float Progress {get;private set;}
        internal Vector3 LastSeen {get;private set;}
        internal bool HasLastSeen {get;private set;}
        internal bool Observe(bool clearSight,float distance,float facingDot,float exposure,bool investigating,bool organic,
            Vector3 position,float dt)
        {
            bool visible=clearSight && (distance<6f || facingDot>(organic?-.32f:.05f));
            if(visible)
            {
                LastSeen=position;HasLastSeen=true;
                float reaction=Mathf.Lerp(.32f,1.25f,Mathf.InverseLerp(6f,48f,distance));
                Progress=Mathf.Clamp01(Progress+dt*Mathf.Max(.25f,exposure)*(investigating?1.45f:1f)/reaction);
                if(distance<4.5f)Progress=1f;
            }
            else Progress=Mathf.MoveTowards(Progress,0,dt*.42f);
            return Progress>=1f;
        }
        internal void Remember(Vector3 point){LastSeen=point;HasLastSeen=true;}
        internal void Reset(float value=0){Progress=value;}
    }
}

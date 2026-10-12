using UnityEngine;

namespace MiniHelldivers
{
    internal static class EnemyFiringSockets
    {
        // Authored bore tips, attached in world space to preserve imported bone axes.
        internal static Transform[] Bind(Transform body,EnemyKind kind)
        {
            string joint; Vector3[] tips;
            switch(kind)
            {
                case EnemyKind.BileSpewer: joint="Head Joint"; tips=new[]{new Vector3(0f,.66f,1.406f)}; break;
                case EnemyKind.Trooper: joint="Forearm.R"; tips=new[]{new Vector3(.4816f,.992f,1.11f)}; break;
                case EnemyKind.Devastator: joint="Forearm.R"; tips=new[]{new Vector3(.7264f,1.17f,.88f)}; break;
                case EnemyKind.ScoutStrider: joint="Chest"; tips=new[]{new Vector3(-.22f,1.58f,1.04f),new Vector3(.22f,1.58f,1.04f)}; break;
                case EnemyKind.RocketTrooper: joint="Chest"; tips=new[]{new Vector3(-.4216f,1.69f,.4f),new Vector3(.4216f,1.69f,.4f)}; break;
                case EnemyKind.RocketDevastator: joint="Chest"; tips=new[]{new Vector3(-.6664f,1.84f,.4f),new Vector3(.6664f,1.84f,.4f)}; break;
                case EnemyKind.AnnihilatorTank: joint="Barrel Recoil"; tips=new[]{new Vector3(0f,1.25f,3.02f)}; break;
                case EnemyKind.Gunship: joint="Barrel Recoil"; tips=new[]{new Vector3(-.5f,-.1f,1.1f),new Vector3(.5f,-.1f,1.1f)}; break;
                default: return new Transform[0];
            }
            Transform parent=body;
            foreach(Transform bone in body.GetComponentsInChildren<Transform>()) if(bone.name==joint) {parent=bone; break;}
            var sockets=new Transform[tips.Length];
            for(int i=0;i<tips.Length;i++)
            {
                sockets[i]=new GameObject("Attack Muzzle "+i).transform;
                sockets[i].SetPositionAndRotation(body.TransformPoint(tips[i]),body.rotation); sockets[i].SetParent(parent,true);
            }
            return sockets;
        }
    }
}

using UnityEngine;

namespace MiniHelldivers
{
    internal static class ArsenalExpansion
    {
        private static readonly RaycastHit[] LockHits=new RaycastHit[64];
        internal static bool TryGet(WeaponType type,out WeaponSpec spec)
        {
            spec=default(WeaponSpec);
            switch(type)
            {
                case WeaponType.PrimaryBreaker:
                    spec=Make("SG-225 Breaker","BREAKER","全自动霰弹枪，近距离清群，远处衰减明显。",true,16,.24f,16,112,8,.065f,65,2.5f,.045f,.97f,ArmorClass.Light,new Color(.85f,.55f,.24f));break;
                case WeaponType.PrimarySlugger:
                    spec=Make("SG-8S Slugger","SLUGGER","单头弹，中甲穿透与强单发伤害，无霰弹散布。",false,175,.85f,12,72,1,.004f,140,2.9f,.052f,.96f,ArmorClass.Medium,new Color(.78f,.65f,.38f));break;
                case WeaponType.PrimaryAdjudicator:
                    spec=Make("BR-14 Adjudicator","ADJUDICATOR","中甲战斗步枪，单发较重，弹匣较小。",true,57,.13f,25,175,1,.012f,160,2.4f,.034f,.96f,ArmorClass.Medium,new Color(.58f,.72f,.66f));break;
                case WeaponType.PrimarySickle:
                    spec=Make("LAS-16 Sickle","SICKLE","高速激光脉冲，低后坐；电池耗尽后更换。",true,31,.085f,65,260,1,.006f,145,3.1f,.009f,.98f,ArmorClass.Light,new Color(.9f,.82f,.25f));break;
                case WeaponType.PrimaryEruptor:
                    spec=Make("R-36 Eruptor","ERUPTOR","低射速爆破步枪，4 米爆炸，可破坏巢穴与工厂。",false,210,1.45f,5,35,1,.004f,210,3.2f,.058f,.9f,ArmorClass.Medium,new Color(.83f,.38f,.22f));break;
                case WeaponType.TacticalStalwart:
                    spec=Make("M-105 Stalwart","STALWART","轻甲压制机枪，大弹箱、较轻后坐，适合移动清群。",true,32,.075f,150,450,1,.022f,140,4.6f,.035f,.92f,ArmorClass.Light,new Color(.58f,.68f,.38f));break;
                case WeaponType.TacticalExpendableAT:
                    spec=Make("EAT-17 Anti-Tank","EXPENDABLE AT","单发重甲火箭，无备用弹；补给或重新呼叫武器仓补充。",false,1100,1.8f,1,0,1,.003f,280,3,.04f,.9f,ArmorClass.Heavy,new Color(.72f,.63f,.32f));break;
                case WeaponType.TacticalSpear:
                    spec=Make("FAF-14 Spear","SPEAR","沿准星锁定 180 米内重型目标后发射制导火箭；无锁定不发射。",false,1250,2.2f,1,4,1,.002f,300,5.2f,.042f,.76f,ArmorClass.Heavy,new Color(.64f,.71f,.49f));break;
                case WeaponType.TacticalQuasar:
                    spec=Make("LAS-99 Quasar","QUASAR","按住开火蓄能 1.4 秒，重甲能量炮；每发冷却 5 秒，电池可换。",false,950,5,1,10,1,.002f,280,2.8f,.025f,.84f,ArmorClass.Heavy,new Color(.3f,.78f,.86f));break;
                case WeaponType.TacticalAirburstLauncher:
                    spec=Make("RL-77 Airburst","AIRBURST","火箭在前方 32 米空爆，或撞击提前引爆；10 米破片区。",false,270,1.7f,1,8,1,.005f,150,4.8f,.042f,.82f,ArmorClass.Medium,new Color(.72f,.47f,.26f));break;
                default:return false;
            }
            return true;
        }
        private static WeaponSpec Make(string name,string shortName,string description,bool auto,float damage,float interval,int magazine,int reserve,int pellets,float spread,float range,float reload,float recoil,float move,ArmorClass armor,Color color)
        {
            return new WeaponSpec{Name=name,ShortName=shortName,Description=description,Automatic=auto,Damage=damage,FireInterval=interval,MagazineSize=magazine,ReserveAmmo=reserve,PelletCount=pellets,Spread=spread,Range=range,ReloadTime=reload,Recoil=recoil,MoveSpeedMultiplier=move,Penetration=armor,Accent=color};
        }
        internal static bool IsRocket(WeaponType type)
        {return type==WeaponType.TacticalRecoillessRifle || type==WeaponType.TacticalCommando || type==WeaponType.TacticalExpendableAT || type==WeaponType.TacticalSpear || type==WeaponType.TacticalAirburstLauncher;}
        internal static bool IsEnergy(WeaponType type)
        {return type==WeaponType.PrimaryScorcher || type==WeaponType.PrimarySickle || type==WeaponType.TacticalQuasar || type==WeaponType.TacticalRailgun || type==WeaponType.TacticalLaserCannon || type==WeaponType.TacticalArcThrower;}
        internal static float BlastRadius(WeaponType type)
        {return type==WeaponType.TacticalAirburstLauncher ? 10f : IsRocket(type) ? 6f : type==WeaponType.TacticalQuasar ? 5f : type==WeaponType.PrimaryEruptor ? 4f : type==WeaponType.TacticalAutocannon ? 3.2f : type==WeaponType.PrimaryScorcher ? 1.6f : 0f;}
        internal static EnemyController LockTarget(Vector3 origin,Vector3 forward)
        {
            EnemyController best=null;float score=0;
            foreach(var enemy in EnemyController.Active)
            {
                if(enemy==null || enemy.IsDead || enemy.ArmorTier<ArmorClass.Medium)continue;
                Vector3 offset=enemy.Position+Vector3.up*.8f-origin;float distance=offset.magnitude;
                if(distance<8 || distance>180)continue;
                float dot=Vector3.Dot(forward,offset/distance);if(dot<.975f || dot<=score)continue;
                int count=Physics.RaycastNonAlloc(origin,offset/distance,LockHits,distance,~0,QueryTriggerInteraction.Ignore);
                bool blocked=false;
                for(int i=0;i<count;i++)
                {
                    var collider=LockHits[i].collider;
                    if(collider.GetComponentInParent<PlayerController>()!=null || collider.GetComponentInParent<EnemyController>()==enemy)continue;
                    blocked=true;break;
                }
                if(blocked)continue;
                score=dot;best=enemy;
            }
            return best;
        }
    }
}

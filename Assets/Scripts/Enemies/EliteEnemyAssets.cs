namespace MiniHelldivers
{
    internal static class EliteEnemyAssets
    {
        internal static readonly EnemyKind[] Kinds={EnemyKind.Charger,EnemyKind.Titan,EnemyKind.BileSpewer,EnemyKind.Hulk,EnemyKind.AnnihilatorTank};
        internal static bool Dedicated(EnemyKind kind)
        {foreach(var elite in Kinds)if(elite==kind)return true;return false;}
        internal static bool Special(EnemyKind kind)
        {return kind==EnemyKind.Charger || kind==EnemyKind.Titan || kind==EnemyKind.Hulk;}
    }
}

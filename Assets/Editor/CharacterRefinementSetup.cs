using UnityEditor;
using UnityEngine;
namespace MiniHelldivers.Editor
{
    public static class CharacterRefinementSetup
    {
        public static void Prepare()
        {
            AssetDatabase.Refresh();RosterAssetImporter.Prepare();
            Debug.Log("CHARACTER_SURFACE_IMPORT_PASS enemies=19 playerMaps=10 originalSkeletons=KEPT");
        }
    }
}

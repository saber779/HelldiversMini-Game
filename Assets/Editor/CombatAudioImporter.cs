using UnityEditor;
using UnityEngine;

namespace MiniHelldivers.Editor
{
    internal sealed class CombatAudioImporter : AssetPostprocessor
    {
        private const string Prefix="Assets/Resources/Audio/Combat/";
        private void OnPreprocessAudio()
        {
            if(!assetPath.StartsWith(Prefix)) return;
            Apply((AudioImporter)assetImporter);
        }
        private static void Apply(AudioImporter importer)
        {
            AudioImporterSampleSettings settings=importer.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.compressionFormat=AudioCompressionFormat.PCM;
            settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData=true;
            importer.defaultSampleSettings=settings;importer.loadInBackground=false;
            importer.forceToMono=!importer.assetPath.Contains("/operation_");
        }
        [MenuItem("MiniHelldivers/Audio/Prepare Combat Audio")]
        public static void Prepare()
        {
            int count=0;
            foreach(string guid in AssetDatabase.FindAssets("t:AudioClip",new[]{Prefix.TrimEnd('/')}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);var importer=(AudioImporter)AssetImporter.GetAtPath(path);
                Apply(importer);importer.SaveAndReimport();count++;
            }
            Debug.Log("COMBAT_AUDIO_IMPORT_PASS clips="+count+" spatialCues=MONO music=STEREO pcm=YES preload=YES");
        }
    }
}

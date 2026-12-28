using UnityEditor;
using UnityEngine;

namespace Volleyball.Editor
{
    /// <summary>Songs are read from disk while they play, so they take hardly any memory and don't hold the game up.</summary>
    class Songs : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Music/")) return;
            var song = (AudioImporter)assetImporter;
            song.loadInBackground = true;
            AudioImporterSampleSettings settings = song.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            song.defaultSampleSettings = settings;
        }
    }
}

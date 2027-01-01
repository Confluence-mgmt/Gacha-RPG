using UnityEditor;
using UnityEngine;

namespace Game.Audio.Editor
{
    /// <summary>
    /// How Unity takes in the sounds that a person made (T-233). Music plays from its file: unpacked at once, as Unity does by itself, a track of two minutes takes some 40 MB. A short sound
    /// lies ready in memory, so that it is heard in the moment of the tap. It comes in one channel (drop.py wants it so): Unity changes how loud a sound is when it makes one channel out of two. Source: Unity's manual, audio clip (load type), and its pages on memory on phones.
    /// </summary>
    internal sealed class SoundFiles : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            if (assetPath.Contains("/Resources/Music/"))
            {
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = .7f; // as in tools/sounds/make.py, which says why
            }
            else if (assetPath.Contains("/Resources/Cues/"))
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            else return;
            importer.defaultSampleSettings = settings;
        }

        /// <summary>One higher after every change here: then Unity takes in all sounds again.</summary>
        public override uint GetVersion() => 1;
    }
}

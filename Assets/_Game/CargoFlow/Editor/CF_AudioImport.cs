using UnityEditor;
using UnityEngine;

/// <summary>
/// Import settings for the game's generated audio (Resources/Audio): the music loops stream from disk so three of them
/// can play at once without filling memory; stingers and sound effects are small and decompress when loaded so they
/// start instantly. Everything is Vorbis. Kept in code so a re-encode always imports the same way.
/// </summary>
public sealed class CF_AudioImport : AssetPostprocessor
{
    private const string Root = "Assets/_Game/CargoFlow/Resources/Audio/";

    public override uint GetVersion() { return 1; }

    private void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(Root)) return;
        var importer = (AudioImporter)assetImporter;
        bool loop = assetPath.Contains("/Music/music_");
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = loop ? 0.55f : 0.7f;
        settings.loadType = loop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = loop;
        importer.forceToMono = false;
    }
}

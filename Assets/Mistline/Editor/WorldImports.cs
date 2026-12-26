// Runtime maps are sampled from the linear forward renderer. Normal textures keep their GLSL channel layout.
using System;
using UnityEditor;
using UnityEngine;

namespace Mistline.Editor
{
    sealed class WorldImports : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Mistline/Resources/World/", StringComparison.Ordinal)) return;
            var ti = (TextureImporter)assetImporter;
            bool sky = assetPath.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase);
            bool shade = assetPath.EndsWith("/Canopy.png", StringComparison.Ordinal);
            bool noise = assetPath.EndsWith("/Weather.png", StringComparison.Ordinal);
            bool signs = assetPath.EndsWith("/PassSigns.png", StringComparison.Ordinal);
            bool data = noise || shade || sky || assetPath.Contains("_nor_gl_") || assetPath.Contains("_rough_");
            ti.textureType = TextureImporterType.Default;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.sRGBTexture = !data;
            ti.alphaSource = signs ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 2048;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = sky || noise || shade ? 1 : 8;
            ti.wrapMode = shade || signs ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (sky) ti.wrapModeV = TextureWrapMode.Clamp;
            ti.isReadable = false;
        }
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Mistline/Resources/Audio/", StringComparison.Ordinal)) return;
            var ai = (AudioImporter)assetImporter;
            var settings = ai.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            ai.defaultSampleSettings = settings;
            ai.forceToMono = false;
        }
    }
}

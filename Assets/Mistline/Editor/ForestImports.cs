// The normal maps remain raw linear RGB. Forest.shader handles tangent-space conversion.
using System;
using UnityEditor;
using UnityEngine;

namespace Mistline.Editor
{
    sealed class ForestImports : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Mistline/Resources/Forest/", StringComparison.Ordinal)) return;
            var ti = (TextureImporter)assetImporter;
            bool normal = assetPath.EndsWith("Normal.jpg", StringComparison.Ordinal);
            bool leaf = assetPath.EndsWith(".png", StringComparison.Ordinal);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.alphaSource = leaf ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = leaf;
            ti.mipmapEnabled = true;
            ti.mipMapsPreserveCoverage = leaf;
            if (leaf) ti.alphaTestReferenceValue = .335f;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.maxTextureSize = 2048;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = normal ? 4 : 3;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.isReadable = false;
        }
    }
}

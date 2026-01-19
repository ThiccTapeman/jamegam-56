// Assets/Editor/CreateTexture2DArray.cs
using UnityEditor;
using UnityEngine;

public class CreateTexture2DArray
{
    [MenuItem("Assets/Create/Rendering/Texture2D Array")]
    static void Create()
    {
        Texture2D[] textures = Selection.GetFiltered<Texture2D>(SelectionMode.DeepAssets);
        if (textures.Length == 0)
        {
            Debug.LogError("Select Texture2D assets first.");
            return;
        }

        int w = textures[0].width;
        int h = textures[0].height;
        var format = textures[0].format;
        bool mipmaps = textures[0].mipmapCount > 1;

        var array = new Texture2DArray(w, h, textures.Length, format, mipmaps, false);

        for (int i = 0; i < textures.Length; i++)
            Graphics.CopyTexture(textures[i], 0, 0, array, i, 0);

        array.wrapMode = TextureWrapMode.Clamp;
        array.filterMode = FilterMode.Bilinear;
        array.Apply();

        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/TextureArray.asset");
        AssetDatabase.CreateAsset(array, path);
        AssetDatabase.SaveAssets();

        Debug.Log("Created Texture2DArray at " + path);
    }
}

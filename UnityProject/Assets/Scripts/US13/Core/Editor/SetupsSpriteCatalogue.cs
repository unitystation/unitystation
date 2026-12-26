using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using US13.Core.Sprite_Handler;

public class SetupSpriteCatalogue : IPreprocessBuild
{
	public int callbackOrder
	{
		get { return 6; }
	}

	public static List<T> FindAssetsByType<T>() where T : UnityEngine.Object
	{
		List<T> assets = new List<T>();
		string[] guids = AssetDatabase.FindAssets(string.Format("t:{0}", typeof(T)));
		for (int i = 0; i < guids.Length; i++)
		{
			string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
			T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
			if (asset != null)
			{
				assets.Add(asset);
			}
		}

		return assets;
	}

	public void OnPreprocessBuild(BuildTarget target, string path)
	{
		var catalogues = FindAssetsByType<SpriteCatalogue>();
		if (catalogues.Count == 0) throw new BuildFailedException("No sprite catalogue exists.");
		var catalogue = catalogues[0];
		// Preserve all existing positions, including holes: these positions are network IDs.
		var registered = new HashSet<int>();
		foreach (var reference in catalogue.Catalogue)
			if (reference.isSet) registered.Add(reference.instanceID);
		foreach (var sprite in FindAssetsByType<SpriteDataSO>())
			if (registered.Add(sprite.GetInstanceID())) catalogue.AddToCatalogue(sprite);
		catalogue.GenerateResistantCatalogue();
		EditorUtility.SetDirty(catalogue);
		AssetDatabase.SaveAssets();
	}
}

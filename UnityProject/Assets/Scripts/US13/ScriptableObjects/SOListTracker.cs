using System.Collections.Generic;
using ScriptableObjects;
using UnityEditor;
using UnityEngine;

namespace US13.ScriptableObjects
{
	[CreateAssetMenu(fileName = "SOListTracker", menuName = "Singleton/ScriptableObjectsTracker")]
	public class SOListTracker : SingletonScriptableObject<SOListTracker>
	{
		// Loading the registry must not load every tracked asset and its dependencies in edit mode.
		public List<LazyLoadReference<SOTracker>> SOTrackers = new List<LazyLoadReference<SOTracker>>();

#if UNITY_EDITOR

		[NaughtyAttributes.Button]
		public void FindAllSOTrackers()
		{
			// t: matches derived types, so this picks up every SOTracker subclass automatically
			SOTrackers = FindAssetsByType<SOTracker>()
				.ConvertAll(asset => new LazyLoadReference<SOTracker>(asset));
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

#endif


	}
}

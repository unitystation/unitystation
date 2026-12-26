using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using US13.ScriptableObjects;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace US13.Core.Sprite_Handler
{
	[CreateAssetMenu(fileName = "SpriteCatalogueSingleton", menuName = "Singleton/SpriteCatalogueSingleton")]
	#if UNITY_EDITOR
	[InitializeOnLoad]
	#endif
	public class SpriteCatalogue : SingletonScriptableObject<SpriteCatalogue>
	{
		// Lazy references preserve the serialized asset references and their network IDs,
		// without loading every sprite and texture when a scene references this catalogue.
		public List<LazyLoadReference<SpriteDataSO>> Catalogue = new List<LazyLoadReference<SpriteDataSO>>();

		private static readonly Dictionary<int, int> spriteIDs = new();
		private static readonly LazySpriteLookup resistantCatalogue = new();
		private static bool generated;

		private sealed class LazySpriteLookup : IReadOnlyDictionary<int, SpriteDataSO>
		{
			public readonly Dictionary<int, LazyLoadReference<SpriteDataSO>> References = new();
			private readonly Dictionary<int, SpriteDataSO> loaded = new();
			public int Count => References.Count;
			public IEnumerable<int> Keys => References.Keys;
			public IEnumerable<SpriteDataSO> Values => Keys.Select(key => this[key]);
			public SpriteDataSO this[int id]
			{
				get
				{
					if (loaded.TryGetValue(id, out var sprite) && sprite != null) return sprite;
					sprite = References[id].asset;
					if (sprite != null) loaded[id] = sprite;
					return sprite;
				}
			}
			public bool ContainsKey(int id) => References.ContainsKey(id);
			public bool TryGetValue(int id, out SpriteDataSO sprite)
			{
				sprite = ContainsKey(id) ? this[id] : null;
				return sprite != null;
			}
			public void Clear() { References.Clear(); loaded.Clear(); }
			public IEnumerator<KeyValuePair<int, SpriteDataSO>> GetEnumerator()
			{
				foreach (int id in Keys) yield return new KeyValuePair<int, SpriteDataSO>(id, this[id]);
			}
			IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
		}

#if UNITY_EDITOR
		static SpriteCatalogue()
		{
			SpriteDataSO.CatalogueIDResolver = GetID;
			EditorApplication.playModeStateChanged += state =>
			{
				if (state == PlayModeStateChange.EnteredEditMode) ResetCatalogue();
			};
		}
#endif

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetCatalogue()
		{
			SpriteDataSO.CatalogueIDResolver = GetID;
			resistantCatalogue.Clear();
			spriteIDs.Clear();
			generated = false;
		}

		public static bool HasGenCatalogue => generated;

		public static IReadOnlyDictionary<int, SpriteDataSO> ResistantCatalogue
		{
			get
			{
				if (!generated)
				{
					Instance.GenerateResistantCatalogue();
				}
				return resistantCatalogue;
			}
		}

		public void AddToCatalogue(SpriteDataSO spriteDataSO)
		{
			ResetCatalogue();
			for (int i = 0; i < Catalogue.Count; i++)
			{
				if (!Catalogue[i].isSet)
				{
					Catalogue[i] = spriteDataSO;
					return;
				}
			}
			Catalogue.Add(spriteDataSO);
		}

		public void GenerateResistantCatalogue()
		{
			ResetCatalogue();
			for (int i = 0; i < Catalogue.Count; i++)
			{
				var reference = Catalogue[i];
				if (!reference.isSet) continue;
				// Instance IDs are available without resolving the asset. List positions remain network IDs.
				spriteIDs[reference.instanceID] = i;
				resistantCatalogue.References[i] = reference;
			}
			generated = true;
		}

		public static int GetID(SpriteDataSO sprite)
		{
			if (!generated) Instance.GenerateResistantCatalogue();
			return sprite != null && spriteIDs.TryGetValue(sprite.GetInstanceID(), out int id) ? id : -1;
		}

	}

#if UNITY_EDITOR
	[CustomEditor(typeof(SpriteCatalogue))]
	public class SpriteCatalogueEditor : Editor
	{
		public override void OnInspectorGUI()
		{
			DrawDefaultInspector();

			SpriteCatalogue spriteCatalogue = (SpriteCatalogue)target;

			if (GUILayout.Button("Remove Null Items"))
			{
				RemoveNullItems(spriteCatalogue);
			}
		}

		private void RemoveNullItems(SpriteCatalogue spriteCatalogue)
		{
			for (int i = 0; i < spriteCatalogue.Catalogue.Count; i++)
				if (spriteCatalogue.Catalogue[i].isBroken) spriteCatalogue.Catalogue[i] = default;
			spriteCatalogue.GenerateResistantCatalogue();
			EditorUtility.SetDirty(spriteCatalogue);
		}
	}
#endif
}
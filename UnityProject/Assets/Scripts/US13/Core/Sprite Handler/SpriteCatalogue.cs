using System.Collections.Generic;
using UnityEngine;
using US13.ScriptableObjects;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace US13.Core.Sprite_Handler
{
	[CreateAssetMenu(fileName = "SpriteCatalogueSingleton", menuName = "Singleton/SpriteCatalogueSingleton")]
	public class SpriteCatalogue : SingletonScriptableObject<SpriteCatalogue>
	{
		// Lazy references preserve the serialized asset references and their network IDs,
		// without loading every sprite and texture when a scene references this catalogue.
		public List<LazyLoadReference<SpriteDataSO>> Catalogue = new List<LazyLoadReference<SpriteDataSO>>();

		private static Dictionary<int,SpriteDataSO > resistantCatalogue = new Dictionary<int, SpriteDataSO>();

#if UNITY_EDITOR
		static SpriteCatalogue()
		{
			EditorApplication.playModeStateChanged += state =>
			{
				if (state == PlayModeStateChange.EnteredEditMode) resistantCatalogue.Clear();
			};
		}
#endif

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetCatalogue()
		{
			resistantCatalogue.Clear();
		}

		public static bool HasGenCatalogue => resistantCatalogue.Count > 0;

		public static Dictionary<int,SpriteDataSO> ResistantCatalogue
		{
			get
			{
				if (resistantCatalogue.Count == 0)
				{
					Instance.GenerateResistantCatalogue();
				}
				return resistantCatalogue;
			}
		}

		public void AddToCatalogue(SpriteDataSO spriteDataSO)
		{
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
			// Asset access must happen on Unity's main thread. Keep holes so IDs never shift.
			resistantCatalogue.Clear();
			for (int i = 0; i < Catalogue.Count; i++)
			{
				var Cata = Catalogue[i].asset;

				if (Cata != null)
				{
					Cata.SetID = i;
					resistantCatalogue[Cata.SetID] = Cata;
				}
			}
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
			spriteCatalogue.Catalogue.RemoveAll(item => !item.isSet || item.isBroken);
			EditorUtility.SetDirty(spriteCatalogue);
		}
	}
#endif
}
using System;
using System.Collections;
using System.Linq;
using Shared.Managers;
using UnityEngine;
using US13.Core.Highlight;

namespace US13.Managers
{
	public class GlobalHighlighterManager : SingletonManager<GlobalHighlighterManager>
	{
		[SerializeField] private int maximumSearchIndexesPerFrame = 50;
		[SerializeField] private GameObject highlightObjectWorld;

		public static GameObject HighlightObject => Instance.highlightObjectWorld;

		public static void Highlight(string searchName)
		{
			Instance.StartCoroutine(Instance.Search(searchName.ToLower()));
		}

		private IEnumerator Search(string searchName)
		{
			var index = -1;
			foreach (var possibleTarget in FindObjectsByType<GameObject>(FindObjectsSortMode.InstanceID))
			{
				index++;
				if (index > maximumSearchIndexesPerFrame)
				{
					index = 0;
					yield return WaitFor.EndOfFrame;
				}
				if (possibleTarget.TryGetComponent<IHighlightable>(out var target) == false) continue;
				if (target.SearchableString().Any(foundName => string.Equals(foundName, searchName, StringComparison.CurrentCultureIgnoreCase)))
				{
					target.HighlightObject();
				}
			}
		}
	}
}

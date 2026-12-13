using System;
using System.Collections;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using US13.UI.Core;

namespace US13.Managers.NetworkManagement
{
	/// <summary>
	/// Serialized asset references with lookup metadata that can be read without loading the assets.
	/// </summary>
	[Serializable]
	public sealed class LazyPrefabList : IReadOnlyList<GameObject>
	{
		[Serializable]
		public sealed class Entry
		{
			public LazyLoadReference<GameObject> prefab;
			public string name;
			public string foreverID;
			public uint assetID;
		}

		[SerializeField] private List<Entry> entries = new();
		[NonSerialized] private Dictionary<int, GameObject> loaded = new();
		public int Count => entries.Count;
		public IEnumerable<GameObject> LoadedPrefabs => loaded.Values;
		public Entry GetEntry(int index) => entries[index];

		public GameObject this[int index]
		{
			get
			{
				if (loaded.TryGetValue(index, out var prefab) && prefab != null) return prefab;
				prefab = entries[index].prefab.asset;
				if (prefab != null) loaded[index] = prefab;
				return prefab;
			}
		}

		public int IndexOf(GameObject prefab)
		{
			int instanceID = prefab == null ? 0 : prefab.GetInstanceID();
			return entries.FindIndex(entry => entry.prefab.instanceID == instanceID);
		}

		public bool Contains(GameObject prefab) => IndexOf(prefab) >= 0;
		public bool ContainsName(string name) => entries.Exists(entry => entry.name == name);

		public GameObject GetByName(string name)
		{
			int index = entries.FindIndex(entry => entry.name == name);
			return index < 0 ? null : this[index];
		}

		// Sampling the references avoids enumerating (and loading) the whole catalogue.
		public GameObject PickRandom() => Count == 0 ? null : this[UnityEngine.Random.Range(0, Count)];

		public void Clear()
		{
			entries.Clear();
			loaded.Clear();
		}

#if UNITY_EDITOR
		// Explicit editor/build maintenance may load assets; runtime lookup never calls this.
		public void RefreshMetadata()
		{
			foreach (var entry in entries)
			{
				var prefab = entry.prefab.asset;
				entry.name = prefab == null ? null : prefab.name;
				entry.foreverID = prefab != null && prefab.TryGetComponent<PrefabTracker>(out var tracker) ? tracker.ForeverID : null;
				entry.assetID = prefab != null && prefab.TryGetComponent<NetworkIdentity>(out var identity) ? identity.assetId : 0;
			}
		}

		public void Add(GameObject prefab)
		{
			entries.Add(new Entry
			{
				prefab = prefab,
				name = prefab == null ? null : prefab.name,
				foreverID = prefab != null && prefab.TryGetComponent<PrefabTracker>(out var tracker) ? tracker.ForeverID : null,
				assetID = prefab != null && prefab.TryGetComponent<NetworkIdentity>(out var identity) ? identity.assetId : 0
			});
		}
#endif

		public IEnumerator<GameObject> GetEnumerator()
		{
			for (int i = 0; i < Count; i++) yield return this[i];
		}
		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
	}

	/// <summary>
	/// Indexes permanent IDs without resolving prefab references until a value is requested.
	/// </summary>
	public sealed class LazyPrefabLookup
	{
		private readonly LazyPrefabList prefabs;
		private readonly Dictionary<string, int> indices = new();
		public LazyPrefabLookup(LazyPrefabList prefabs) { this.prefabs = prefabs; }
		public int Count => indices.Count;
		public GameObject this[string id] => prefabs[indices[id]];
		public bool ContainsKey(string id) => indices.ContainsKey(id);
		public void Clear() => indices.Clear();
		public bool TryGetValue(string id, out GameObject prefab)
		{
			prefab = indices.TryGetValue(id, out int index) ? prefabs[index] : null;
			return prefab != null;
		}
		public void Generate()
		{
			indices.Clear();
			for (int i = 0; i < prefabs.Count; i++)
			{
				string id = prefabs.GetEntry(i).foreverID;
				if (!string.IsNullOrEmpty(id)) indices[id] = i;
			}
		}
	}
}

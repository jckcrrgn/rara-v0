using UnityEngine;

/// <summary>
/// Sounds in a Resources folder, by how their names start: "haul" finds haul1, haul2 and so on. The ones with PLACEHOLDER
/// in the name are stand-ins for Jack's recordings. They only play until there's a real one of that kind in the folder.
/// </summary>
public static class StandIn
{
	public static AudioClip[] Clips(string folder, string kind)
	{
		AudioClip[] found = System.Array.FindAll(Resources.LoadAll<AudioClip>(folder), c => c.name.StartsWith(kind));
		System.Array.Sort(found, (a, b) => string.CompareOrdinal(a.name, b.name));
		AudioClip[] real = System.Array.FindAll(found, c => !c.name.Contains("PLACEHOLDER"));
		return real.Length > 0 ? real : found;
	}
}

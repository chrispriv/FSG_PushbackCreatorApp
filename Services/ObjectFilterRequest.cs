namespace FSG_PushbackCreator.Services;

/// <summary>List filter chosen on the filter page and applied when the airport page returns.</summary>
public static class ObjectFilterRequest
{
	public static string Group { get; private set; } = "all";
	public static string Query { get; private set; } = string.Empty;
	public static bool Pending { get; private set; }

	public static void Begin(string group, string query)
	{
		Group = string.IsNullOrEmpty(group) ? "all" : group;
		Query = query ?? string.Empty;
		Pending = false;
	}

	public static void Apply(string group, string query)
	{
		Group = string.IsNullOrEmpty(group) ? "all" : group;
		Query = query ?? string.Empty;
		Pending = true;
	}

	public static bool TryConsume(out string group, out string query)
	{
		group = Group;
		query = Query;
		if (!Pending)
			return false;
		Pending = false;
		return true;
	}
}

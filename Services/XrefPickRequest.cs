namespace FSG_PushbackCreator.Services;

/// <summary>Result of the object picker, read once when the airport page returns.</summary>
public static class XrefPickRequest
{
	public static Guid? ReplaceId { get; private set; }
	public static bool Pending { get; private set; }
	public static string Library { get; private set; } = string.Empty;
	public static string Name { get; private set; } = string.Empty;

	public static void Begin(Guid? replaceId)
	{
		ReplaceId = replaceId;
		Pending = false;
		Library = string.Empty;
		Name = string.Empty;
	}

	public static void Complete(string library, string name)
	{
		Library = library;
		Name = name;
		Pending = true;
	}

	public static bool TryConsume(out string library, out string name, out Guid? replaceId)
	{
		library = Library;
		name = Name;
		replaceId = ReplaceId;
		if (!Pending || string.IsNullOrEmpty(name))
			return false;
		Pending = false;
		ReplaceId = null;
		return true;
	}
}

using System.Globalization;

namespace FSG_PushbackCreator.Services;

/// <summary>Result of the object picker, read once when the airport page returns.</summary>
public static class XrefPickRequest
{
	public static Guid? ReplaceId { get; private set; }
	public static bool Pending { get; private set; }
	public static string Library { get; private set; } = string.Empty;
	public static string Name { get; private set; } = string.Empty;
	public static double? AirportHeight { get; private set; }
	public static bool HeightPending { get; private set; }
	public static string InitialLibrary { get; private set; } = string.Empty;
	public static double? Latitude { get; private set; }
	public static double? Longitude { get; private set; }

	public static void Begin(
		Guid? replaceId,
		double? airportHeight,
		string? library = null,
		double? latitude = null,
		double? longitude = null)
	{
		ReplaceId = replaceId;
		Pending = false;
		Library = string.Empty;
		Name = string.Empty;
		AirportHeight = airportHeight;
		HeightPending = false;
		InitialLibrary = library ?? string.Empty;
		Latitude = latitude;
		Longitude = longitude;
	}

	public static bool TryParseHeight(string? text, out double? height, out string? error)
	{
		height = null;
		error = null;
		if (string.IsNullOrWhiteSpace(text))
			return true;
		if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
		    !double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out value))
		{
			error = "Airport height must be a number. Empty or 0 keeps terrain autoheight.";
			return false;
		}

		height = value == 0 ? null : value;
		return true;
	}

	public static void CommitHeight(double? height)
	{
		AirportHeight = height;
		HeightPending = true;
	}

	public static bool TryConsumeHeight(out double? height)
	{
		height = AirportHeight;
		if (!HeightPending)
			return false;
		HeightPending = false;
		return true;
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

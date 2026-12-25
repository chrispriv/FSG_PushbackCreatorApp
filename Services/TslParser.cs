using System.Globalization;
using System.Text.RegularExpressions;

namespace FSG_PushbackCreator.Services;

/// <summary>Reads the POI anchor and the commented airport-height reference from a TSL.</summary>
public static class TslParser
{
	static readonly Regex HeightComment = new(
		@"//\s*<\[float64\]\[height\]\[([^\]]+)\]>",
		RegexOptions.CultureInvariant);
	static readonly Regex AnchorPosition = new(
		@"\[geometry\]\[pca_anchor\].*?\[vector3_float64\]\[position\]\[([^\]]+)\]",
		RegexOptions.Singleline | RegexOptions.CultureInvariant);

	public static bool TryHeight(string tsl, out double height)
	{
		height = 0;
		var match = HeightComment.Match(tsl);
		return match.Success &&
		       double.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out height) &&
		       height != 0;
	}

	public static bool TryAnchor(string tsl, out double longitude, out double latitude)
	{
		longitude = 0;
		latitude = 0;
		var match = AnchorPosition.Match(tsl);
		if (!match.Success)
			return false;
		var parts = match.Groups[1].Value.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
		return parts.Length >= 2 &&
		       double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out longitude) &&
		       double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out latitude);
	}
}

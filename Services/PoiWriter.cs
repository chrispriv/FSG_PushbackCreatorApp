using System.Globalization;
using System.Reflection;
using System.Text;
using FSG_PushbackCreator.Models;

namespace FSG_PushbackCreator.Services;

/// <summary>
/// XREF objects as a scenery POI so autoheight uses terrain, not airport ground mesh
/// (heliport windsock / dummy helipad / tower dummy, and pushback tower dummy).
/// </summary>
public static class PoiWriter
{
	public const string NameMarker = "pca_";
	public const string AnchorGeometry = "pca_anchor";
	const string AnchorResourceTmb = "poi.pca_anchor.tmb";
	const string AnchorResourceTtxDxt1 = "poi.pca_anchor_dxt1.ttx";
	const string AnchorResourceTtxEtc2 = "poi.pca_anchor_etc2.ttx";

	public static bool ShouldWrite(AirportEntry airport) => airport.WritesToc;

	public static string FolderName(AirportEntry airport)
	{
		if (airport.HelipadLatitude is not { } lat || airport.HelipadLongitude is not { } lon)
			throw new InvalidOperationException($"{airport.TmeCode} POI needs the helipad position.");

		if (airport.IsPoiObjects)
			return $"{GridToken(lat, lon)}_{airport.Name.Trim()}";

		return $"{GridToken(lat, lon)}_{NameMarker}{airport.FolderName}";
	}

	public static string FileStem(AirportEntry airport) =>
		airport.IsPoiObjects ? airport.Name.Trim() : airport.FolderName;

	public static bool TryParseFolder(string folder, out string grid, out string name)
	{
		grid = string.Empty;
		name = string.Empty;
		if (folder.Length < 13 || folder[11] != '_')
			return false;
		grid = folder[..11];
		name = folder[12..];
		return name.Length > 0 && TryGridCenter(grid, out _, out _);
	}

	public static bool TryGridCenter(string grid, out double latitude, out double longitude)
	{
		latitude = 0;
		longitude = 0;
		if (grid.Length != 11)
			return false;
		var lonSign = grid[0] is 'e' or 'E' ? 1 : grid[0] is 'w' or 'W' ? -1 : 0;
		var latSign = grid[6] is 'n' or 'N' ? 1 : grid[6] is 's' or 'S' ? -1 : 0;
		if (lonSign == 0 || latSign == 0)
			return false;
		if (!int.TryParse(grid.AsSpan(1, 5), out var lonCenti) ||
		    !int.TryParse(grid.AsSpan(7, 4), out var latCenti))
			return false;
		longitude = lonSign * lonCenti / 100.0;
		latitude = latSign * latCenti / 100.0;
		return true;
	}

	public static string GridToken(double latitude, double longitude)
	{
		var lonHem = longitude >= 0 ? 'e' : 'w';
		var latHem = latitude >= 0 ? 'n' : 's';
		var lonCenti = (int)Math.Round(Math.Abs(longitude) * 100.0, MidpointRounding.AwayFromZero);
		var latCenti = (int)Math.Round(Math.Abs(latitude) * 100.0, MidpointRounding.AwayFromZero);
		return string.Create(CultureInfo.InvariantCulture, $"{lonHem}{lonCenti:00000}{latHem}{latCenti:0000}");
	}

	/// <param name="etc2Texture">
	/// True for FSG TME (ETC2, OpenGL/Vulkan). False for FS4 ZIP (DXT1, PC/Mac).
	/// The ttx is always written as pca_anchor.ttx; the tmb texture name matches that file.
	/// </param>
	public static IReadOnlyList<(string RelativePath, byte[] Data)> Files(AirportEntry airport, bool etc2Texture)
	{
		if (!ShouldWrite(airport))
			throw new InvalidOperationException($"{airport.TmeCode} does not need a POI.");

		var folder = FolderName(airport);
		var stem = FileStem(airport);
		var ttx = etc2Texture ? AnchorResourceTtxEtc2 : AnchorResourceTtxDxt1;
		return
		[
			($"{folder}/{stem}.toc", Encoding.UTF8.GetBytes(TocWriter.Write(airport))),
			($"{folder}/{stem}.tsl", Encoding.UTF8.GetBytes(WriteTsl(airport, stem))),
			($"{folder}/{AnchorGeometry}.tmb", LoadResource(AnchorResourceTmb)),
			($"{folder}/{AnchorGeometry}.ttx", LoadResource(ttx))
		];
	}

	public static bool IsPoiTocPath(string path)
	{
		var normalized = path.Replace('\\', '/');
		return normalized.Contains("/poi/", StringComparison.OrdinalIgnoreCase);
	}

	static string WriteTsl(AirportEntry airport, string stem)
	{
		if (airport.HelipadLatitude is not { } lat || airport.HelipadLongitude is not { } lon)
			throw new InvalidOperationException($"{airport.TmeCode} POI needs the helipad position.");

		var anchorZ = airport.AirportHeight is { } reference ? reference - 1 : -1;
		var pos = string.Create(CultureInfo.InvariantCulture, $"{lon:0.#######} {lat:0.#######} {anchorZ:0.0###}");
		var sb = new StringBuilder();
		Line(sb, "<[file][][]");
		Line(sb, "    <[tmsimulator_scenery_place_simple][][]");
		Line(sb, "        <[string8u][coordinate_system][lonlat]>");
		Line(sb, airport.UsesAbsoluteObjectHeight
			? "        <[bool][autoheight][false]>"
			: "        <[bool][autoheight][true]>");
		if (airport.AirportHeight is { } referenceHeight)
		{
			var heightText = referenceHeight.ToString("0.###", CultureInfo.InvariantCulture);
			Line(sb, $"        //<[float64][height][{heightText}]>");
		}

		Line(sb, $"        <[string8u][cultivation][{stem}]>");
		Line(sb, "        <[list_tmsimulator_scenery_object][objects][]");
		Line(sb, "            <[tmsimulator_scenery_object][element][0]");
		Line(sb, "                <[string8u][type][object]>");
		Line(sb, $"                <[string8u][geometry][{AnchorGeometry}]>");
		Line(sb, $"                <[vector3_float64][position][{pos}]>");
		Line(sb, airport.UsesAbsoluteObjectHeight
			? "                <[int32][autoheight_override][0]>"
			: "                <[int32][autoheight_override][-1]>");
		Line(sb, "            >");
		Line(sb, "        >");
		Line(sb, "    >");
		Line(sb, ">");
		var text = sb.ToString();
		AeroflySectionBalance.Ensure(text, "TSL");
		return text;
	}

	static byte[] LoadResource(string logicalName)
	{
		var assembly = Assembly.GetExecutingAssembly();
		using var stream = assembly.GetManifestResourceStream(logicalName)
			?? throw new InvalidOperationException($"Missing embedded POI anchor '{logicalName}'.");
		using var copy = new MemoryStream();
		stream.CopyTo(copy);
		return copy.ToArray();
	}

	static void Line(StringBuilder sb, string text) => sb.Append(text).Append("\r\n");

#if DEBUG
	static PoiWriter()
	{
		if (GridToken(46.7397577, 7.6330948) != "e00763n4674")
			throw new InvalidOperationException("POI grid token does not match e00763n4674.");

		var relative = SampleAirport(absolute: false);
		var absolute = SampleAirport(absolute: true);
		var relativeTsl = FileText(relative, ".tsl");
		var absoluteTsl = FileText(absolute, ".tsl");
		var absoluteToc = FileText(absolute, ".toc");
		if (!relativeTsl.Contains("[autoheight][true]", StringComparison.Ordinal) ||
		    !relativeTsl.Contains("[autoheight_override][-1]", StringComparison.Ordinal) ||
		    !absoluteTsl.Contains("[autoheight][false]", StringComparison.Ordinal) ||
		    !absoluteTsl.Contains("[autoheight_override][0]", StringComparison.Ordinal) ||
		    !absoluteTsl.Contains("//<[float64][height][100]>", StringComparison.Ordinal) ||
		    relativeTsl.Contains("[height]", StringComparison.Ordinal) ||
		    !absoluteToc.Contains("7 46 39.5", StringComparison.Ordinal) ||
		    !relativeTsl.Contains("7 46 -1.0", StringComparison.Ordinal) ||
		    !absoluteTsl.Contains("7 46 99.0", StringComparison.Ordinal))
			throw new InvalidOperationException("POI absolute height does not match the airport reference.");
	}

	static AirportEntry SampleAirport(bool absolute) => new()
	{
		Kind = AirportKind.Heliport,
		Icao4 = "ZZZZ",
		HelipadLatitude = 46,
		HelipadLongitude = 7,
		DummyHelipadEnabled = true,
		AirportHeight = absolute ? 100 : null
	};

	static string FileText(AirportEntry airport, string suffix)
	{
		var file = Files(airport, etc2Texture: true)
			.First(item => item.RelativePath.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
		return Encoding.UTF8.GetString(file.Data);
	}
#endif
}

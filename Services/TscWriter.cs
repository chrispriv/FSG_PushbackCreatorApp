using System.Globalization;
using System.Text;
using FSG_PushbackCreator.Models;

namespace FSG_PushbackCreator.Services;

public static class TscWriter
{
	public static string Write(AirportEntry airport)
	{
		if (airport.HelipadLatitude is not { } lat || airport.HelipadLongitude is not { } lon)
			throw new InvalidOperationException($"{airport.TmeCode} needs a helipad position.");

		var icaoField = airport.FileIcao.ToUpperInvariant();
		var sname = string.IsNullOrWhiteSpace(airport.Name)
			? airport.TmeCode.ToUpperInvariant()
			: ProjectValidator.ClampSname(airport.Name);
		var sb = new StringBuilder();
		Line(sb, "<[file][][]");
		Line(sb, "    <[tmsimulator_scenery_place][][]");
		Line(sb, "");
		Line(sb, $"        <[string8][sname][{sname}]>");
		if (airport.Kind == AirportKind.Heliport)
			Line(sb, $"        <[string8][lname][{sname}]>");
		Line(sb, $"        <[string8u][icao][{icaoField}]>");
		Line(sb, "        <[string8u][coordinate_system][flat]>");
		Line(sb, $"        <[vector2_float64][position][{FormatLonLat(lon, lat)}]>");
		if (airport.AirportHeight is { } airportHeight)
			Line(sb, $"        <[float64][height][{FormatNumber(airportHeight)}]>");
		if (airport.HasTowerPosition)
			Line(sb, $"        <[vector2_float64][tower_position][{FormatLonLat(airport.TowerLongitude!.Value, airport.TowerLatitude!.Value)}]>");
		Line(sb, "        <[bool][autoheight][true]>");
		Line(sb, "");
		Line(sb, "        <[list_tmsimulator_helipad][helipads][]");
		Line(sb, "            <[tmsimulator_helipad][element][0]");
		Line(sb, "                <[string8][name][H01]>");
		Line(sb, $"                <[vector2_float64][position][{FormatLonLat(lon, lat)}]>");
		Line(sb, $"                <[float64][radius][{FormatNumber(airport.EffectiveHelipadRadius)}]>");
		Line(sb, $"                <[float64][heading][{FormatNumber(airport.HelipadHeading)}]>");
		Line(sb, "            >");
		Line(sb, "        >");
		Line(sb, "");
		Line(sb, "        <[list_tmsimulator_parking_position][parking_positions][]");
		Line(sb, "");

		for (var i = 0; i < airport.ParkingSlots.Count; i++)
		{
			var slot = airport.ParkingSlots[i];
			if (slot.Latitude is not { } plat || slot.Longitude is not { } plon)
				throw new InvalidOperationException($"{airport.TmeCode} parking '{slot.Name}' needs a position.");

			Line(sb, $"            <[tmsimulator_parking_position][element][{i}]");
			Line(sb, $"                <[vector2_float64][position][{FormatLonLat(plon, plat)}]>");
			Line(sb, $"                <[float64][heading][{FormatNumber(slot.Heading)}]>");
			Line(sb, $"                <[float64][size][{FormatNumber(slot.Size)}]>");
			Line(sb, $"                <[string8][name][{slot.Name}]>");
			Line(sb, "                <[string8u][tags][pushback]>");
			Line(sb, "            >");
		}

		Line(sb, "");
		Line(sb, "        >");
		Line(sb, "");
		if (airport.WritesAirportToc)
		{
			Line(sb, "        <[list_tmsimulator_scenery_cultivation][cultivation_files][]");
			Line(sb, "            <[tmsimulator_scenery_cultivation][element][0]");
			Line(sb, $"                <[string8][filename][{airport.FolderName}]>");
			Line(sb, "                <[string8][building_textures_folder][]>");
			Line(sb, "                <[bool][auto_height][true]>");
			Line(sb, "                <[bool][use_height_offset][true]>");
			Line(sb, "            >");
			Line(sb, "        >");
			Line(sb, "");
		}
		Line(sb, "    >");
		Line(sb, ">");
		var text = sb.ToString();
		AeroflySectionBalance.Ensure(text, "TSC");
		return text;
	}

	static void Line(StringBuilder sb, string text) => sb.Append(text).Append("\r\n");

	static string FormatLonLat(double longitude, double latitude) =>
		string.Create(CultureInfo.InvariantCulture, $"{longitude:0.######} {latitude:0.######}");

	static string FormatNumber(double value) =>
		value.ToString("0.###", CultureInfo.InvariantCulture);

#if DEBUG
	static TscWriter()
	{
		var relative = new AirportEntry
		{
			Kind = AirportKind.Heliport,
			Icao4 = "ZZZZ",
			HelipadLatitude = 46,
			HelipadLongitude = 7
		};
		var absolute = new AirportEntry
		{
			Kind = AirportKind.Heliport,
			Icao4 = "ZZZZ",
			HelipadLatitude = 46,
			HelipadLongitude = 7,
			AirportHeight = 100
		};
		var relativeText = Write(relative);
		var absoluteText = Write(absolute);
		if (relativeText.Contains("[height]", StringComparison.Ordinal) ||
		    !absoluteText.Contains("<[float64][height][100]>", StringComparison.Ordinal) ||
		    absoluteText.IndexOf("[height]", StringComparison.Ordinal) <
		    absoluteText.IndexOf("[position]", StringComparison.Ordinal))
			throw new InvalidOperationException("TSC [height] must follow position and only in absolute mode.");
	}
#endif
}

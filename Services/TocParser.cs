using System.Globalization;
using System.Text.RegularExpressions;
using FSG_PushbackCreator.Models;

namespace FSG_PushbackCreator.Services;

public static class TocParser
{
	static readonly Regex XrefBlock = new(
		@"<\[xref\]\[element\]\[(?<element>\d+)\](?<body>.*?)(?:\n|\r)\s*>",
		RegexOptions.Singleline | RegexOptions.CultureInvariant);
	static readonly Regex NameField = new(@"\[name\]\[([^\]]+)\]", RegexOptions.CultureInvariant);
	static readonly Regex Position3 = new(
		@"\[vector3_float64\]\[position\]\[([^\]]+)\]",
		RegexOptions.CultureInvariant);
	static readonly Regex DirectionField = new(@"\[direction\]\[([^\]]+)\]", RegexOptions.CultureInvariant);
	static readonly Regex ScaleField = new(@"\[scale_factor\]\[([^\]]+)\]", RegexOptions.CultureInvariant);

	public static void Apply(AirportEntry airport, string toc)
	{
		foreach (Match xref in XrefBlock.Matches(toc))
		{
			var body = xref.Groups["body"].Value;
			var name = NameField.Match(body);
			if (!name.Success || !TryPosition(body, out var lon, out var lat, out var height))
				continue;

			height = airport.FromTocHeight(height);
			var xrefName = name.Groups[1].Value;
			if (IsTowerDummyXref(xrefName) && airport.Kind != AirportKind.PoiObjects)
			{
				if (!airport.HasTowerPosition)
				{
					airport.TowerLongitude = lon;
					airport.TowerLatitude = lat;
				}

				airport.TowerHeightAgl = height;
			}
			else if (xrefName.Equals(TocWriter.WindsockXrefName, StringComparison.OrdinalIgnoreCase) &&
			         airport.Kind == AirportKind.Heliport)
			{
				airport.WindsockLongitude = lon;
				airport.WindsockLatitude = lat;
				airport.WindsockHeightOffset = height;
				if (TryNumber(DirectionField.Match(body).Groups[1].Value, out var direction))
					airport.WindsockDirection = direction;
				if (TryNumber(ScaleField.Match(body).Groups[1].Value, out var scale) && scale > 0)
					airport.WindsockScale = scale;
			}
			else if (xrefName.Equals(TocWriter.DummyHelipadXrefName, StringComparison.OrdinalIgnoreCase) &&
			         airport.Kind == AirportKind.Heliport)
			{
				airport.DummyHelipadEnabled = true;
				airport.HelipadHeightOffset = height - AirportEntry.DummyHelipadHeightAgl;
			}
			else
			{
				var sequence = -1;
				if (int.TryParse(xref.Groups["element"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var element))
					sequence = element;
				AddCatalogXref(airport, xrefName, body, lon, lat, height, sequence);
			}
		}

		AssignMissingSequences(airport);
	}

	static void AddCatalogXref(
		AirportEntry airport,
		string xrefName,
		string body,
		double longitude,
		double latitude,
		double height,
		int sequence)
	{
		if (airport.XrefObjects.Any(o =>
			    o.Name.Equals(xrefName, StringComparison.OrdinalIgnoreCase) &&
			    o.Latitude is { } existingLat &&
			    o.Longitude is { } existingLon &&
			    GeoCoordinateParser.SamePosition(existingLat, existingLon, latitude, longitude)))
			return;

		var spec = XrefCatalog.Find(null, xrefName);
		var placed = new XrefObject
		{
			Library = spec?.Library ?? string.Empty,
			Name = xrefName,
			Longitude = longitude,
			Latitude = latitude,
			HeightOffset = height,
			Sequence = sequence
		};
		if (TryNumber(DirectionField.Match(body).Groups[1].Value, out var direction))
			placed.Heading = TocWriter.XrefDirectionToHeading(direction);
		if (TryNumber(ScaleField.Match(body).Groups[1].Value, out var scale) && scale > 0)
			placed.Scale = scale;
		airport.XrefObjects.Add(placed);
	}

	static void AssignMissingSequences(AirportEntry airport)
	{
		var next = airport.NextXrefSequence();
		foreach (var xref in airport.XrefObjects)
		{
			if (xref.Sequence >= 0)
				continue;
			xref.Sequence = next++;
		}
	}

	static bool IsTowerDummyXref(string name) =>
		name.Equals(TocWriter.DummyXrefName, StringComparison.OrdinalIgnoreCase) ||
		name.Equals(TocWriter.LegacyDummyXrefName, StringComparison.OrdinalIgnoreCase);

	static bool TryPosition(string body, out double longitude, out double latitude, out double height)
	{
		longitude = 0;
		latitude = 0;
		height = 0;
		var pos = Position3.Match(body);
		if (!pos.Success)
			return false;

		var parts = pos.Groups[1].Value.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length < 3)
			return false;
		return TryNumber(parts[0], out longitude) &&
		       TryNumber(parts[1], out latitude) &&
		       TryNumber(parts[2], out height);
	}

	static bool TryNumber(string? text, out double value)
	{
		value = 0;
		if (string.IsNullOrWhiteSpace(text))
			return false;
		return double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
	}

#if DEBUG
	static TocParser()
	{
		const string towerSample =
			"""
			<[file][][]
			    <[cultivation][][]
			        <[list_xref][xref_list][]
			            <[xref][element][0]
			                <[string8u][name][container]>
			                <[vector3_float64][position][50.058596 40.459153 200.00]>
			            >
			        >
			    >
			>
			""";
		var tower = new AirportEntry { Kind = AirportKind.DummyPushback, Icao4 = "UBBB" };
		Apply(tower, towerSample);
		if (tower.TowerHeightAgl != 200 ||
		    tower.TowerLongitude is not 50.058596 ||
		    tower.TowerLatitude is not 40.459153)
			throw new InvalidOperationException("TOC parser failed the container sample.");

		const string heliportSample =
			"""
			<[file][][]
			    <[cultivation][][]
			        <[list_xref][xref_list][]
			            <[xref][element][0]
			                <[string8u][name][airportmast03]>
			                <[vector3_float64][position][32.864703 34.943769 -23.5]>
			            >
			            <[xref][element][1]
			                <[string8u][name][airport_windsock_large1]>
			                <[vector3_float64][position][32.864664 34.943618 0]>
			            >
			        >
			    >
			>
			""";
		var pad = new AirportEntry { Kind = AirportKind.Heliport, Icao4 = "GR12" };
		Apply(pad, heliportSample);
		if (!pad.DummyHelipadEnabled ||
		    pad.WindsockLongitude is not 32.864664 ||
		    pad.WindsockLatitude is not 34.943618)
			throw new InvalidOperationException("TOC parser failed the GR12 heliport sample.");

		var elevated = new AirportEntry
		{
			Kind = AirportKind.Heliport,
			Icao4 = "ZZZZ",
			AirportHeight = 100
		};
		Apply(elevated, heliportSample);
		if (!elevated.DummyHelipadEnabled ||
		    elevated.HelipadHeightOffset != -23.5 - AirportEntry.DummyHelipadHeightAgl - 100 ||
		    elevated.WindsockHeightOffset != -100)
			throw new InvalidOperationException("TOC parser failed to subtract the airport height reference.");
	}
#endif
}

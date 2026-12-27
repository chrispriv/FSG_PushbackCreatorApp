using System.IO.Compression;
using System.Text;
using FSG_PushbackCreator.Models;

namespace FSG_PushbackCreator.Services;

public sealed class TmeImportResult
{
	public required TmeProject Project { get; init; }
	public int TscCount { get; init; }
	public int SkippedCount { get; init; }
}

public static class TmeArchiveReader
{
	public static TmeImportResult Read(Stream zipStream)
	{
		using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true, Encoding.UTF8);
		var project = new TmeProject();
		var skipped = 0;
		string? package = null;

		var airportTocByStem = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		var poiFolders = new Dictionary<string, PoiFiles>(StringComparer.OrdinalIgnoreCase);

		foreach (var entry in zip.Entries)
		{
			var path = entry.FullName.Replace('\\', '/');
			if (entry.Length == 0 || path.EndsWith('/'))
				continue;
			if (path.Contains("__MACOSX", StringComparison.OrdinalIgnoreCase) ||
			    Path.GetFileName(path).StartsWith('.'))
			{
				if (path.EndsWith(".tsc", StringComparison.OrdinalIgnoreCase))
					skipped++;
				continue;
			}

			var isTsc = path.EndsWith(".tsc", StringComparison.OrdinalIgnoreCase);
			var isToc = path.EndsWith(".toc", StringComparison.OrdinalIgnoreCase);
			var isTsl = path.EndsWith(".tsl", StringComparison.OrdinalIgnoreCase);
			if (!isTsc && !isToc && !isTsl)
				continue;

			package ??= PackageNameFromPath(path);

			using var reader = new StreamReader(entry.Open(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
			var text = reader.ReadToEnd();
			if (isToc || isTsl)
			{
				if (PoiWriter.IsPoiTocPath(path) || IsPoiPath(path))
				{
					var folder = PoiFolderName(path);
					if (string.IsNullOrEmpty(folder))
					{
						skipped++;
						continue;
					}

					if (!poiFolders.TryGetValue(folder, out var files))
					{
						files = new PoiFiles();
						poiFolders[folder] = files;
					}

					var stem = Path.GetFileNameWithoutExtension(path);
					if (isToc)
					{
						files.Stem = stem;
						files.Toc = text;
					}
					else
						files.Tsl = text;
				}
				else if (isToc)
					airportTocByStem[Path.GetFileNameWithoutExtension(path)] = text;
				continue;
			}

			try
			{
				var airport = TscParser.Parse(text, path);
				project.Airports.Add(airport);
			}
			catch
			{
				skipped++;
			}
		}

		if (!string.IsNullOrWhiteSpace(package))
			project.PackageFolderName = package;

		foreach (var (folder, files) in poiFolders)
		{
			var owner = FindAirportOwner(project, folder, files.Stem);
			if (owner is not null && files.Tsl is not null && TslParser.TryHeight(files.Tsl, out var height))
				owner.AirportHeight = height;
		}

		foreach (var airport in project.Airports)
		{
			if (airportTocByStem.TryGetValue(airport.FolderName, out var airportToc))
				TocParser.Apply(airport, airportToc);
		}

		foreach (var (folder, files) in poiFolders)
		{
			if (string.IsNullOrEmpty(files.Toc))
			{
				skipped++;
				continue;
			}

			var owner = FindAirportOwner(project, folder, files.Stem);
			if (owner is not null)
			{
				TocParser.Apply(owner, files.Toc);
				continue;
			}

			if (!TryReadStandalone(folder, files, out var poi))
			{
				skipped++;
				continue;
			}

			project.Airports.Add(poi);
		}

		if (project.Airports.Count == 0)
			throw new InvalidOperationException("No airport .tsc files or POI folders were found in this archive.");

		return new TmeImportResult
		{
			Project = project,
			TscCount = project.Airports.Count,
			SkippedCount = skipped
		};
	}

	static AirportEntry? FindAirportOwner(TmeProject project, string folder, string? stem)
	{
		foreach (var airport in project.Airports)
		{
			if (airport.IsPoiObjects)
				continue;
			if (!string.IsNullOrEmpty(stem) &&
			    (stem.Equals(airport.FolderName, StringComparison.OrdinalIgnoreCase) ||
			     stem.Equals(airport.TmeCode, StringComparison.OrdinalIgnoreCase)))
				return airport;

			if (PoiWriter.TryParseFolder(folder, out _, out var poiName) &&
			    (poiName.Equals(airport.FolderName, StringComparison.OrdinalIgnoreCase) ||
			     poiName.Equals(airport.TmeCode, StringComparison.OrdinalIgnoreCase) ||
			     poiName.Equals(PoiWriter.NameMarker + airport.FolderName, StringComparison.OrdinalIgnoreCase)))
				return airport;
		}

		return null;
	}

	static bool TryReadStandalone(string folder, PoiFiles files, out AirportEntry poi)
	{
		poi = null!;
		if (!PoiWriter.TryParseFolder(folder, out var grid, out var name))
			return false;
		if (ProjectValidator.NormalizePoiName(name) is null)
			return false;

		double lat;
		double lon;
		if (files.Tsl is not null && TslParser.TryAnchor(files.Tsl, out lon, out lat))
		{
			// Exact center from the anchor. The folder name only stores the 0.01 degree grid.
		}
		else if (!PoiWriter.TryGridCenter(grid, out lat, out lon))
			return false;

		poi = new AirportEntry
		{
			IsNew = false,
			Kind = AirportKind.PoiObjects,
			Name = name,
			HelipadLatitude = lat,
			HelipadLongitude = lon
		};
		if (files.Tsl is not null && TslParser.TryHeight(files.Tsl, out var height))
			poi.AirportHeight = height;
		TocParser.Apply(poi, files.Toc!);
		return true;
	}

	static bool IsPoiPath(string path)
	{
		var normalized = path.Replace('\\', '/');
		return normalized.Contains("/poi/", StringComparison.OrdinalIgnoreCase);
	}

	static string? PoiFolderName(string path)
	{
		var normalized = path.Replace('\\', '/');
		var marker = "/poi/";
		var index = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
		if (index < 0)
			return null;
		var rest = normalized[(index + marker.Length)..];
		var slash = rest.IndexOf('/');
		return slash <= 0 ? null : rest[..slash];
	}

	static string? PackageNameFromPath(string path)
	{
		const string tmeMarker = "/scenery/airports/";
		var tmeIndex = path.IndexOf(tmeMarker, StringComparison.OrdinalIgnoreCase);
		if (tmeIndex > 0)
			return path[..tmeIndex];

		const string tmePoi = "/scenery/poi/";
		var tmePoiIndex = path.IndexOf(tmePoi, StringComparison.OrdinalIgnoreCase);
		if (tmePoiIndex > 0)
			return path[..tmePoiIndex];

		const string fs4Marker = "/airports/";
		var fs4Index = path.IndexOf(fs4Marker, StringComparison.OrdinalIgnoreCase);
		if (fs4Index > 0)
			return path[..fs4Index];

		const string fs4Poi = "/poi/";
		var fs4PoiIndex = path.IndexOf(fs4Poi, StringComparison.OrdinalIgnoreCase);
		if (fs4PoiIndex > 0)
			return path[..fs4PoiIndex];

		return null;
	}

	sealed class PoiFiles
	{
		public string? Stem { get; set; }
		public string? Toc { get; set; }
		public string? Tsl { get; set; }
	}
}

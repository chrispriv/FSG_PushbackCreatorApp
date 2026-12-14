using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FSG_PushbackCreator.Services;

public sealed class XrefSpec
{
	public string Library { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public double SizeX { get; set; }
	public double SizeY { get; set; }
	public double SizeZ { get; set; }
	public double CenterX { get; set; }
	public double CenterY { get; set; }
}

public static class XrefCatalog
{
	public const double FallbackSizeM = 6;

	public static readonly string[] Libraries =
	[
		"xref_aircraft",
		"xref_airport",
		"xref_buildings",
		"xref_generic",
		"xref_misc",
		"xref_tap",
		"xref_vehicles"
	];

	static readonly Dictionary<string, string> Titles = new(StringComparer.OrdinalIgnoreCase)
	{
		["xref_aircraft"] = "Aircraft",
		["xref_airport"] = "Airport",
		["xref_buildings"] = "Buildings",
		["xref_generic"] = "Generic",
		["xref_misc"] = "Misc",
		["xref_tap"] = "TAP",
		["xref_vehicles"] = "Vehicles"
	};

	static readonly JsonSerializerOptions JsonOptions = new()
	{
		PropertyNameCaseInsensitive = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
	};

	static List<XrefSpec> _objects = [];
	static Dictionary<string, XrefSpec> _byKey = new(StringComparer.OrdinalIgnoreCase);
	static Dictionary<string, XrefSpec> _firstByName = new(StringComparer.OrdinalIgnoreCase);
	static readonly Dictionary<string, byte[]> ThumbBytes = new(StringComparer.OrdinalIgnoreCase);
	static bool _loaded;

	public static IReadOnlyList<XrefSpec> Objects
	{
		get
		{
			Ensure();
			return _objects;
		}
	}

	public static string LibraryTitle(string? library) =>
		library is not null && Titles.TryGetValue(library, out var title) ? title : library ?? string.Empty;

	/// <summary>Horizontal size, then height, in metres. Scale multiplies all three axes.</summary>
	public static string FormatSize(XrefSpec? spec, double scale = 1)
	{
		if (spec is null)
			return string.Empty;
		var factor = scale > 0 ? scale : 1;
		return string.Create(
			CultureInfo.InvariantCulture,
			$"{FormatMetres(spec.SizeX * factor)} x {FormatMetres(spec.SizeY * factor)} x {FormatMetres(spec.SizeZ * factor)}m");
	}

	public static string SortKey(string? library, string? name)
	{
		var type = string.IsNullOrWhiteSpace(library) ? "Object" : LibraryTitle(library);
		return type + "-" + (name ?? string.Empty);
	}

	static string FormatMetres(double metres)
	{
		var rounded = Math.Round(metres, 1, MidpointRounding.AwayFromZero);
		if (Math.Abs(rounded - Math.Round(rounded, MidpointRounding.AwayFromZero)) < 0.05)
			return Math.Round(rounded, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
		return rounded.ToString("0.0", CultureInfo.InvariantCulture);
	}

	public static XrefSpec? Find(string? library, string? name)
	{
		Ensure();
		if (string.IsNullOrWhiteSpace(name))
			return null;
		if (!string.IsNullOrWhiteSpace(library) &&
		    _byKey.TryGetValue(Key(library, name), out var exact))
			return exact;
		return _firstByName.TryGetValue(name, out var first) ? first : null;
	}

	public static async Task<ImageSource?> LoadThumbAsync(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
			return null;
		if (!ThumbBytes.TryGetValue(name, out var bytes))
		{
			try
			{
				await using var stream = await FileSystem.OpenAppPackageFileAsync($"xref/thumbs/{name}.jpg");
				using var copy = new MemoryStream();
				await stream.CopyToAsync(copy);
				bytes = copy.ToArray();
				ThumbBytes[name] = bytes;
			}
			catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
			{
				return null;
			}
		}

		var snapshot = bytes;
		return ImageSource.FromStream(() => new MemoryStream(snapshot));
	}

	public static void Ensure()
	{
		if (_loaded)
			return;
		_loaded = true;

		var assembly = Assembly.GetExecutingAssembly();
		using var stream = assembly.GetManifestResourceStream("xref.catalog.json");
		if (stream is null)
			return;

		var file = JsonSerializer.Deserialize<CatalogFile>(stream, JsonOptions);
		if (file?.Objects is null)
			return;

		_objects = file.Objects;
		foreach (var spec in _objects)
		{
			_byKey[Key(spec.Library, spec.Name)] = spec;
			_firstByName.TryAdd(spec.Name, spec);
		}
	}

	static string Key(string library, string name) => library + "\n" + name;

	sealed class CatalogFile
	{
		public List<XrefSpec>? Objects { get; set; }
	}
}

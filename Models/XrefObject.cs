namespace FSG_PushbackCreator.Models;

public sealed class XrefObject : ObservableEntity
{
	string _library = string.Empty;
	string _name = string.Empty;
	double? _latitude;
	double? _longitude;
	double _heading;
	double _scale = DefaultScale;
	double _heightOffset;
	int _sequence = -1;

	public const double DefaultScale = 1;

	public Guid Id { get; } = Guid.NewGuid();

	public bool IsNew { get; set; }

	public string Library
	{
		get => _library;
		set => Set(ref _library, value ?? string.Empty);
	}

	public string Name
	{
		get => _name;
		set => Set(ref _name, value ?? string.Empty);
	}

	public double? Latitude
	{
		get => _latitude;
		set => Set(ref _latitude, value);
	}

	public double? Longitude
	{
		get => _longitude;
		set => Set(ref _longitude, value);
	}

	/// <summary>Map heading in degrees, 0 = north. The .toc stores XREF direction (0 = east).</summary>
	public double Heading
	{
		get => _heading;
		set => Set(ref _heading, value);
	}

	public double Scale
	{
		get => _scale;
		set => Set(ref _scale, value);
	}

	public double EffectiveScale => Scale > 0 ? Scale : DefaultScale;

	public double HeightOffset
	{
		get => _heightOffset;
		set => Set(ref _heightOffset, value);
	}

	/// <summary>
	/// Stable order key. Read from the TOC [element] number, then kept across sort.
	/// −1 means the number is not assigned yet. Export writes a new continuous TOC index.
	/// </summary>
	public int Sequence
	{
		get => _sequence;
		set => Set(ref _sequence, value);
	}

	public bool HasPosition => Latitude is not null && Longitude is not null;

	public string ListTitle => string.IsNullOrWhiteSpace(Name) ? "Object" : Name;

	public void NotifyListSummary() => Raise(nameof(ListTitle));
}

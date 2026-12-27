using System.Collections.ObjectModel;
using System.Globalization;

namespace FSG_PushbackCreator.Models;

public sealed class AirportEntry : ObservableEntity
{
	AirportKind _kind = AirportKind.DummyPushback;
	string _icao4 = string.Empty;
	string _name = string.Empty;
	double? _helipadLatitude;
	double? _helipadLongitude;
	double _helipadRadius = DefaultHelipadRadius;
	double _helipadHeading;
	double? _towerLatitude;
	double? _towerLongitude;
	double _towerHeightAgl;
	double? _windsockLatitude;
	double? _windsockLongitude;
	double _windsockDirection;
	double _windsockScale = DefaultWindsockScale;
	double _windsockHeightOffset;
	bool _dummyHelipadEnabled;
	double _helipadHeightOffset;
	double? _airportHeight;

	public const double DefaultHelipadRadius = 20;
	public const double DummyHelipadHeightAgl = -60.5;
	public const double DummyHelipadScale = 2.5;
	public const double DefaultWindsockScale = 1;

	public Guid Id { get; } = Guid.NewGuid();

	public bool IsNew { get; set; }

	public AirportKind Kind
	{
		get => _kind;
		set
		{
			if (Set(ref _kind, value))
			{
				Raise(nameof(TmeCode));
				Raise(nameof(FileIcao));
				Raise(nameof(KindLabel));
				Raise(nameof(ListSummary));
			}
		}
	}

	public string Icao4
	{
		get => _icao4;
		set
		{
			var next = (value ?? string.Empty).Trim().ToUpperInvariant();
			if (Set(ref _icao4, next))
			{
				Raise(nameof(TmeCode));
				Raise(nameof(FileIcao));
				Raise(nameof(ListSummary));
			}
		}
	}

	/// <summary>4 characters for a heliport, 6 characters (ICAO + 00) for a dummy pushback airport, or the POI name.</summary>
	public string TmeCode => Kind switch
	{
		AirportKind.Heliport => Icao4,
		AirportKind.PoiObjects => Name.Trim(),
		_ => string.IsNullOrEmpty(Icao4) ? string.Empty : Icao4 + "00"
	};

	/// <summary>ICAO written into TSC/WAD. Pushback airports use two trailing spaces instead of 00.</summary>
	public string FileIcao => Kind == AirportKind.Heliport || string.IsNullOrEmpty(Icao4)
		? Icao4
		: Icao4 + "  ";

	public string FolderName => TmeCode.ToLowerInvariant();

	public string Name
	{
		get => _name;
		set
		{
			if (Set(ref _name, value ?? string.Empty))
				Raise(nameof(ListSummary));
		}
	}

	public double? HelipadLatitude
	{
		get => _helipadLatitude;
		set => Set(ref _helipadLatitude, value);
	}

	public double? HelipadLongitude
	{
		get => _helipadLongitude;
		set => Set(ref _helipadLongitude, value);
	}

	public double HelipadRadius
	{
		get => _helipadRadius;
		set => Set(ref _helipadRadius, value);
	}

	public double EffectiveHelipadRadius => HelipadRadius > 0 ? HelipadRadius : DefaultHelipadRadius;

	public double HelipadHeading
	{
		get => _helipadHeading;
		set => Set(ref _helipadHeading, value);
	}

	public double? TowerLatitude
	{
		get => _towerLatitude;
		set
		{
			if (Set(ref _towerLatitude, value))
				Raise(nameof(ListSummary));
		}
	}

	public double? TowerLongitude
	{
		get => _towerLongitude;
		set
		{
			if (Set(ref _towerLongitude, value))
				Raise(nameof(ListSummary));
		}
	}

	/// <summary>Height above ground in metres. 0 skips the tower dummy. Non-zero height is written in the POI .toc (terrain autoheight), not in the airport folder.</summary>
	public double TowerHeightAgl
	{
		get => _towerHeightAgl;
		set
		{
			if (Set(ref _towerHeightAgl, value))
				Raise(nameof(ListSummary));
		}
	}

	public bool HasTowerPosition => TowerLatitude is not null && TowerLongitude is not null;

	public bool WritesTowerDummy => HasTowerPosition && TowerHeightAgl != 0;

	public double? WindsockLatitude
	{
		get => _windsockLatitude;
		set
		{
			if (Set(ref _windsockLatitude, value))
				Raise(nameof(ListSummary));
		}
	}

	public double? WindsockLongitude
	{
		get => _windsockLongitude;
		set
		{
			if (Set(ref _windsockLongitude, value))
				Raise(nameof(ListSummary));
		}
	}

	/// <summary>TOC XREF [direction] in degrees (0 = east). Independent of helipad heading.</summary>
	public double WindsockDirection
	{
		get => _windsockDirection;
		set => Set(ref _windsockDirection, value);
	}

	/// <summary>TOC XREF [scale_factor]. Default 1.</summary>
	public double WindsockScale
	{
		get => _windsockScale;
		set => Set(ref _windsockScale, value);
	}

	public double EffectiveWindsockScale => WindsockScale > 0 ? WindsockScale : DefaultWindsockScale;

	public double WindsockHeightOffset
	{
		get => _windsockHeightOffset;
		set
		{
			if (Set(ref _windsockHeightOffset, value))
				Raise(nameof(ListSummary));
		}
	}

	public bool DummyHelipadEnabled
	{
		get => _dummyHelipadEnabled;
		set
		{
			if (Set(ref _dummyHelipadEnabled, value))
				Raise(nameof(ListSummary));
		}
	}

	public double HelipadHeightOffset
	{
		get => _helipadHeightOffset;
		set
		{
			if (Set(ref _helipadHeightOffset, value))
				Raise(nameof(ListSummary));
		}
	}

	public bool HasWindsock =>
		Kind == AirportKind.Heliport && WindsockLatitude is not null && WindsockLongitude is not null;

	public bool HasDummyHelipad =>
		Kind == AirportKind.Heliport && DummyHelipadEnabled;

	public double WindsockTocHeight => WindsockHeightOffset;

	public double HelipadTocHeight => DummyHelipadHeightAgl + HelipadHeightOffset;

	/// <summary>
	/// Airport elevation in metres. Null keeps terrain autoheight and relative TOC offsets.
	/// Any other value, including a negative elevation, is added to every TOC height on export.
	/// </summary>
	public double? AirportHeight
	{
		get => _airportHeight;
		set => Set(ref _airportHeight, value is null || value.Value == 0 ? null : value);
	}

	public bool UsesAbsoluteObjectHeight => AirportHeight is not null;

	public double ToTocHeight(double relativeMetres) =>
		AirportHeight is { } reference ? reference + relativeMetres : relativeMetres;

	public double FromTocHeight(double tocMetres) =>
		AirportHeight is { } reference ? tocMetres - reference : tocMetres;

	public bool WritesToc =>
		WritesTowerDummy || HasWindsock || HasDummyHelipad || XrefObjects.Any(o => o.HasPosition);

	/// <summary>Airport-folder .toc is unused: XREF objects go to a POI. Kept so Open still reads a legacy airport .toc.</summary>
	public bool WritesAirportToc => false;

	public ObservableCollection<ParkingSlot> ParkingSlots { get; } = [];

	public ObservableCollection<XrefObject> XrefObjects { get; } = [];

	/// <summary>Next catalog-object sequence. Gaps from deleted objects stay unused.</summary>
	public int NextXrefSequence()
	{
		var max = -1;
		foreach (var xref in XrefObjects)
		{
			if (xref.Sequence > max)
				max = xref.Sequence;
		}

		return max + 1;
	}

	public string KindLabel => Kind switch
	{
		AirportKind.Heliport => "Heliport",
		AirportKind.PoiObjects => "POI (objects only)",
		_ => "Pushback airport"
	};

	public bool IsPoiObjects => Kind == AirportKind.PoiObjects;

	public string ListSummary
	{
		get
		{
			var title = string.IsNullOrWhiteSpace(Name) ? KindLabel : Name;
			var line = Kind switch
			{
				AirportKind.Heliport => $"{TmeCode}  ·  {title}",
				AirportKind.PoiObjects => string.IsNullOrWhiteSpace(Name) ? KindLabel : $"{Name}  ·  {KindLabel}",
				_ => $"{TmeCode}  ·  {title}  ·  {ParkingSlots.Count} pushback slot(s)"
			};
			if (HasTowerPosition && TowerHeightAgl != 0)
			{
				var height = TowerHeightAgl.ToString("0.###", CultureInfo.InvariantCulture);
				line += $"  ·  Tower shift ({height}m)";
			}

			if (HasWindsock)
				line += OffsetNote("Windsock", WindsockHeightOffset);
			if (HasDummyHelipad)
				line += OffsetNote("Helipad", HelipadHeightOffset);
			if (XrefObjects.Count > 0)
				line += $"  ·  {XrefObjects.Count} object(s)";

			return line;
		}
	}

	public void NotifyListSummary() => Raise(nameof(ListSummary));

	static string OffsetNote(string label, double offset)
	{
		if (offset == 0)
			return $"  ·  {label}";
		var signed = offset.ToString("+0.###;-0.###", CultureInfo.InvariantCulture);
		return $"  ·  {label} ({signed}m)";
	}
}

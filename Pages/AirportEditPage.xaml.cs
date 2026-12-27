using System.Globalization;
using System.Text.Json;
using FSG_PushbackCreator.Models;
using FSG_PushbackCreator.Services;

namespace FSG_PushbackCreator.Pages;

[QueryProperty(nameof(AirportId), "airportId")]
public partial class AirportEditPage : ContentPage, IShellBackHandler
{
	AirportEntry? _airport;
	AirportSnapshot? _snapshot;
	bool _leaving;
	bool _mapReady;
	bool _wideLayout = true;
	bool _suppressObjectSelection;
	bool _searchBusy;
	bool _highlightOnMap = true;
	bool _ignoreListPan;
	string _selectedId = MapSceneBuilder.HelipadId;
	Guid? _selectedParkingId;
	Guid? _selectedXrefId;
	string _listFilter = "all";
	string _placedFilter = string.Empty;
	List<MapObjectRow> _shownRows = [];
	int _listScrollTicket;

	public string AirportId { get; set; } = string.Empty;

	public bool AllowNavigateAway => _leaving;

	public Task HandleShellBackAsync() => OnCancelAsync();

	public AirportEditPage()
	{
		InitializeComponent();
		ObjectList.HandlerChanged += (_, _) => EnableObjectListNestedScroll();
		SizeChanged += (_, _) =>
		{
			if (Width > 0)
				ApplyLayout(Width >= 720);
		};
	}

	void EnableObjectListNestedScroll()
	{
#if ANDROID
		if (ObjectList.Handler?.PlatformView is AndroidX.RecyclerView.Widget.RecyclerView recycler)
			recycler.NestedScrollingEnabled = true;
#endif
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		var same = _airport is not null &&
		           Guid.TryParse(AirportId, out var id) &&
		           _airport.Id == id;
		if (!same)
			BindAirport();
		ApplyPendingAirportHeight();
		var picked = ApplyPendingXrefPick();
		var filtered = ApplyPendingObjectFilter();
		if (picked || filtered || !same)
			_ = PushSceneAsync(fit: !same && !picked && !filtered);
	}

	protected override bool OnBackButtonPressed()
	{
		_ = OnCancelAsync();
		return true;
	}

	void ApplyLayout(bool wide)
	{
		if (wide == _wideLayout && MainGrid.ColumnDefinitions.Count > 0)
			return;
		_wideLayout = wide;
		MainGrid.ColumnDefinitions.Clear();
		MainGrid.RowDefinitions.Clear();
		if (wide)
		{
			MainGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(380)));
			MainGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			MainGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
			Grid.SetColumn(FormPanel, 0);
			Grid.SetRow(FormPanel, 0);
			Grid.SetColumnSpan(FormPanel, 1);
			Grid.SetRowSpan(FormPanel, 1);
			Grid.SetColumn(MapPanel, 1);
			Grid.SetRow(MapPanel, 0);
			Grid.SetColumnSpan(MapPanel, 1);
			Grid.SetRowSpan(MapPanel, 1);
		}
		else
		{
			MainGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			MainGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
			MainGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
			Grid.SetColumn(FormPanel, 0);
			Grid.SetRow(FormPanel, 0);
			Grid.SetColumnSpan(FormPanel, 1);
			Grid.SetRowSpan(FormPanel, 1);
			Grid.SetColumn(MapPanel, 0);
			Grid.SetRow(MapPanel, 1);
			Grid.SetColumnSpan(MapPanel, 1);
			Grid.SetRowSpan(MapPanel, 1);
		}

		SetTwoColumn(IdentityGrid, IcaoBlock, NameBlock, 1, 1.25);
	}

	static void SetStacked(Grid grid, View first, View second)
	{
		grid.ColumnDefinitions = new ColumnDefinitionCollection { new(GridLength.Star) };
		grid.RowDefinitions = new RowDefinitionCollection { new(GridLength.Auto), new(GridLength.Auto) };
		Grid.SetRow(first, 0);
		Grid.SetColumn(first, 0);
		Grid.SetColumnSpan(first, 1);
		Grid.SetRow(second, 1);
		Grid.SetColumn(second, 0);
		Grid.SetColumnSpan(second, 1);
	}

	static void SetTwoColumn(Grid grid, View first, View second, double starLeft, double starRight)
	{
		grid.ColumnDefinitions = new ColumnDefinitionCollection
		{
			new(new GridLength(starLeft, GridUnitType.Star)),
			new(new GridLength(starRight, GridUnitType.Star))
		};
		grid.RowDefinitions = new RowDefinitionCollection { new(GridLength.Auto) };
		Grid.SetRow(first, 0);
		Grid.SetColumn(first, 0);
		Grid.SetColumnSpan(first, 1);
		Grid.SetRow(second, 0);
		Grid.SetColumn(second, 1);
		Grid.SetColumnSpan(second, 1);
	}

	void BindAirport()
	{
		if (!Guid.TryParse(AirportId, out var id))
			return;

		_airport = ProjectSession.Current.FindAirport(id);
		if (_airport is null)
			return;

		_snapshot = AirportSnapshot.Capture(_airport);
		_selectedId = MapSceneBuilder.HelipadId;
		_selectedParkingId = null;
		_selectedXrefId = null;
		KindLabel.Text = _airport.KindLabel;
		var isHeliport = _airport.Kind == AirportKind.Heliport;
		var isPoi = _airport.IsPoiObjects;
		HeliportObjectsSection.IsVisible = isHeliport;
		IcaoBlock.IsVisible = !isPoi;
		Grid.SetColumn(NameBlock, isPoi ? 0 : 1);
		Grid.SetColumnSpan(NameBlock, isPoi ? 2 : 1);
		NameCaptionLabel.Text = isPoi
			? "POI name"
			: isHeliport
				? "Optional"
				: "Airport name (shown in map)";
		NameEntry.Placeholder = isPoi ? "e.g. hangar_west" : "Optional. Empty uses the TME code.";
		HelipadPositionCaption.Text = isPoi
			? "POI center (tap map, drag, or paste decimal)"
			: "Helipad position (tap map, drag, or paste decimal)";
		HelipadRadiusCaption.IsVisible = !isPoi;
		HelipadRadiusEntry.IsVisible = !isPoi;
		HelipadHeadingCaption.IsVisible = !isPoi;
		HelipadHeadingEntry.IsVisible = !isPoi;
		IcaoEntry.Text = _airport.Icao4;
		UpdateTmeCodeLabel();
		NameEntry.Text = _airport.Name;
		HelipadPositionEntry.Text = GeoCoordinateParser.Format(_airport.HelipadLatitude, _airport.HelipadLongitude);
		HelipadRadiusEntry.Text = _airport.EffectiveHelipadRadius.ToString("0.###", CultureInfo.InvariantCulture);
		HelipadHeadingEntry.Text = _airport.HelipadHeading.ToString("0.###", CultureInfo.InvariantCulture);
		var isPushback = _airport.Kind == AirportKind.DummyPushback;
		TowerPositionEntry.Text = GeoCoordinateParser.Format(_airport.TowerLatitude, _airport.TowerLongitude);
		TowerHeightEntry.Text = _airport.TowerHeightAgl.ToString("0.###", CultureInfo.InvariantCulture);
		WindsockPositionEntry.Text = isPushback
			? string.Empty
			: GeoCoordinateParser.Format(_airport.WindsockLatitude, _airport.WindsockLongitude);
		DummyHelipadCheck.IsChecked = !isPushback && _airport.DummyHelipadEnabled;
		WindsockDirectionEntry.Text = isPushback
			? "0"
			: _airport.WindsockDirection.ToString("0.###", CultureInfo.InvariantCulture);
		WindsockScaleEntry.Text = isPushback
			? "1"
			: _airport.EffectiveWindsockScale.ToString("0.###", CultureInfo.InvariantCulture);
		WindsockHeightEntry.Text = isPushback
			? "0"
			: _airport.WindsockHeightOffset.ToString("0.###", CultureInfo.InvariantCulture);
		HelipadHeightOffsetEntry.Text = isPushback
			? "0"
			: _airport.HelipadHeightOffset.ToString("0.###", CultureInfo.InvariantCulture);
		RefreshObjectList();
		ShowInspector();
		UpdateLocationLock();
	}

	bool HasAirportLocation() =>
		_airport?.HelipadLatitude is not null && _airport.HelipadLongitude is not null;

	void UpdateLocationLock()
	{
		if (_airport is null)
			return;

		var located = HasAirportLocation();
		var isHeliport = _airport.Kind == AirportKind.Heliport;
		var isPoi = _airport.IsPoiObjects;
		SearchPanel.IsVisible = !located;
		if (located)
		{
			SearchList.IsVisible = false;
			SearchList.SelectedItem = null;
		}
		else
			SearchStatusLabel.Text = isPoi
				? "No POI center yet. Search for the place, then tap the map to set the POI center."
				: "No helipad yet. Search for the airport, then tap the map to set the airport location.";

		ObjectToolbar.IsVisible = located;
		AddParkingButton.IsVisible = !isHeliport && !isPoi;
		AddParkingButton.IsEnabled = !isHeliport && !isPoi && located;
		AddObjectButton.IsEnabled = located;
		SortButton.IsEnabled = located;
		ObjectToolbar.ColumnDefinitions.Clear();
		if (isHeliport || isPoi)
		{
			ObjectToolbar.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(0)));
			ObjectToolbar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			ObjectToolbar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		}
		else
		{
			ObjectToolbar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			ObjectToolbar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			ObjectToolbar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		}

		UpdateFilterButton();
		ParkingHintLabel.Text = !located
			? isPoi
				? "Place the POI center first. Objects stay unavailable until then."
				: "Place the helipad (airport location) first. Other objects stay unavailable until then."
			: isPoi
				? "Add object places a catalog XREF. The folder name uses the POI center and the POI name."
				: isHeliport
					? "Add object places a catalog XREF. Drag the footprint. Drag the diamond to set heading (0 = north)."
					: "Add parking or objects, then drag them on the map. Drag the diamond on the arrow to set heading.";
	}

	void RefreshObjectList()
	{
		if (_airport is null)
			return;
		if (!HasAirportLocation())
			_selectedId = MapSceneBuilder.HelipadId;

		var rows = new List<MapObjectRow>
		{
			new()
			{
				Id = MapSceneBuilder.HelipadId,
				Title = TitleFor(_airport.IsPoiObjects ? "POI center" : "Helipad", _airport.HelipadLatitude is not null),
				Group = "airport"
			}
		};
		if (HasAirportLocation() && !_airport.IsPoiObjects)
		{
			rows.Add(new MapObjectRow
			{
				Id = MapSceneBuilder.TowerId,
				Title = TitleFor("Tower", _airport.HasTowerPosition),
				Group = "airport"
			});
			if (_airport.Kind == AirportKind.DummyPushback)
			{
				foreach (var slot in _airport.ParkingSlots)
				{
					rows.Add(new MapObjectRow
					{
						Id = MapSceneBuilder.ParkingId(slot.Id),
						Title = TitleFor(slot.Name, slot.Latitude is not null),
						Group = "airport"
					});
				}
			}
			else if (_airport.Kind == AirportKind.Heliport)
			{
				rows.Add(new MapObjectRow
				{
					Id = MapSceneBuilder.WindsockId,
					Title = TitleFor("Windsock", _airport.HasWindsock),
					Group = "airport"
				});
			}
		}

		if (HasAirportLocation())
		{
			foreach (var xref in _airport.XrefObjects)
			{
				rows.Add(new MapObjectRow
				{
					Id = MapSceneBuilder.XrefId(xref.Id),
					Title = TitleFor(xref.ListTitle, xref.HasPosition),
					Group = "object"
				});
			}
		}

		if (_listFilter != "all")
			rows = rows.Where(r => r.Group == (_listFilter == "objects" ? "object" : "airport")).ToList();
		if (!string.IsNullOrWhiteSpace(_placedFilter))
		{
			rows = rows.Where(r => r.Title.Contains(_placedFilter.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
		}

		var selectedIndex = rows.FindIndex(r => r.Id == _selectedId);
		var previousId = (ObjectList.SelectedItem as MapObjectRow)?.Id;
		var replaced = !RowsMatch(_shownRows, rows);
		_suppressObjectSelection = true;
		if (replaced)
		{
			_shownRows = rows;
			ObjectList.ItemsSource = _shownRows;
		}

		ObjectList.SelectedItem = selectedIndex >= 0 ? _shownRows[selectedIndex] : null;
		_suppressObjectSelection = false;
		if (selectedIndex >= 0 && (replaced || previousId != _selectedId))
			QueueScrollToRow(selectedIndex);
		if (MapSceneBuilder.TryParseParkingId(_selectedId, out var selectedParkingId))
			_selectedParkingId = selectedParkingId;
		else
			_selectedParkingId = null;
		if (MapSceneBuilder.TryParseXrefId(_selectedId, out var selectedXrefId))
			_selectedXrefId = selectedXrefId;
		else
			_selectedXrefId = null;
		BindSelectedParkingFields();
		BindSelectedXrefFields();
	}

	static string TitleFor(string name, bool placed) =>
		placed ? name : $"{name}  ·  not placed";

	static bool RowsMatch(List<MapObjectRow> current, List<MapObjectRow> next)
	{
		if (current.Count != next.Count)
			return false;
		for (var i = 0; i < current.Count; i++)
		{
			if (current[i].Id != next[i].Id || current[i].Title != next[i].Title || current[i].Group != next[i].Group)
				return false;
		}

		return true;
	}

	void QueueScrollToRow(int index)
	{
		var ticket = ++_listScrollTicket;
		var formY = FormScroll.ScrollY;
		Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(50), () =>
		{
			if (ticket != _listScrollTicket || ObjectList.Handler is null)
				return;
			if (ObjectList.ItemsSource is not System.Collections.ICollection source || index < 0 || index >= source.Count)
				return;
			try
			{
				ObjectList.ScrollTo(index, position: ScrollToPosition.Center, animate: false);
			}
			catch (InvalidOperationException)
			{
				return;
			}
			catch (ArgumentOutOfRangeException)
			{
				return;
			}

			// The list sits inside the form ScrollView. Keep the form where it was
			// so only the object list moves to the selected row.
			if (Math.Abs(FormScroll.ScrollY - formY) > 1)
				_ = FormScroll.ScrollToAsync(0, formY, false);
		});
	}

	void ShowInspector()
	{
		HelipadInspector.IsVisible = _selectedId == MapSceneBuilder.HelipadId;
		TowerInspector.IsVisible = _selectedId == MapSceneBuilder.TowerId;
		WindsockInspector.IsVisible = _selectedId == MapSceneBuilder.WindsockId;
		ParkingInspector.IsVisible = MapSceneBuilder.TryParseParkingId(_selectedId, out var parkingId);
		_selectedParkingId = ParkingInspector.IsVisible ? parkingId : null;
		XrefInspector.IsVisible = MapSceneBuilder.TryParseXrefId(_selectedId, out var xrefId);
		_selectedXrefId = XrefInspector.IsVisible ? xrefId : null;
		BindSelectedParkingFields();
		BindSelectedXrefFields();
	}

	void BindSelectedParkingFields()
	{
		if (_airport is null || _selectedParkingId is not { } id)
			return;
		var slot = _airport.ParkingSlots.FirstOrDefault(s => s.Id == id);
		if (slot is null)
			return;
		ParkingNameEntry.Text = slot.Name;
		ParkingPositionEntry.Text = GeoCoordinateParser.Format(slot.Latitude, slot.Longitude);
		ParkingHeadingEntry.Text = slot.Heading.ToString("0.###", CultureInfo.InvariantCulture);
		ParkingSizeEntry.Text = slot.Size.ToString("0.###", CultureInfo.InvariantCulture);
	}

	void BindSelectedXrefFields()
	{
		if (_airport is null || _selectedXrefId is not { } id || !XrefInspector.IsVisible)
			return;
		var xref = _airport.XrefObjects.FirstOrDefault(s => s.Id == id);
		if (xref is null)
			return;
		XrefNameLabel.Text = xref.ListTitle;
		var typeName = string.IsNullOrEmpty(xref.Library) ? "Object" : XrefCatalog.LibraryTitle(xref.Library);
		var sizeText = XrefCatalog.FormatSize(XrefCatalog.Find(xref.Library, xref.Name), xref.EffectiveScale);
		XrefLibraryLabel.Text = string.IsNullOrEmpty(sizeText) ? typeName : $"{typeName} ({sizeText})";
		XrefPositionEntry.Text = GeoCoordinateParser.Format(xref.Latitude, xref.Longitude);
		XrefHeadingEntry.Text = xref.Heading.ToString("0.###", CultureInfo.InvariantCulture);
		XrefScaleEntry.Text = xref.EffectiveScale.ToString("0.###", CultureInfo.InvariantCulture);
		XrefHeightEntry.Text = xref.HeightOffset.ToString("0.###", CultureInfo.InvariantCulture);
		_ = LoadXrefThumbAsync(xref.Name);
	}

	async Task LoadXrefThumbAsync(string name)
	{
		var thumb = await XrefCatalog.LoadThumbAsync(name);
		if (_selectedXrefId is null || XrefNameLabel.Text != name)
			return;
		XrefThumb.Source = thumb;
		XrefInitial.IsVisible = thumb is null;
		XrefInitial.Text = string.IsNullOrEmpty(name) ? "?" : name[..1].ToUpperInvariant();
	}

	void OnObjectSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (_suppressObjectSelection)
			return;
		if (ObjectList.SelectedItem is not MapObjectRow row)
			return;
		ApplyLooseFields();
		_highlightOnMap = true;
		_selectedId = row.Id;
		ShowInspector();
		if (_ignoreListPan)
		{
			_ignoreListPan = false;
			return;
		}

		_ = PushSceneAsync(fit: false, PanToSelected());
	}

	MapViewState? PanToSelected()
	{
		if (_airport is null)
			return null;
		double? lat = null;
		double? lon = null;
		if (_selectedId == MapSceneBuilder.HelipadId)
		{
			lat = _airport.HelipadLatitude;
			lon = _airport.HelipadLongitude;
		}
		else if (_selectedId == MapSceneBuilder.TowerId)
		{
			lat = _airport.TowerLatitude;
			lon = _airport.TowerLongitude;
		}
		else if (_selectedId == MapSceneBuilder.WindsockId)
		{
			lat = _airport.WindsockLatitude;
			lon = _airport.WindsockLongitude;
		}
		else if (MapSceneBuilder.TryParseParkingId(_selectedId, out var parkingId))
		{
			var slot = _airport.ParkingSlots.FirstOrDefault(s => s.Id == parkingId);
			lat = slot?.Latitude;
			lon = slot?.Longitude;
		}
		else if (MapSceneBuilder.TryParseXrefId(_selectedId, out var xrefId))
		{
			var xref = _airport.XrefObjects.FirstOrDefault(s => s.Id == xrefId);
			lat = xref?.Latitude;
			lon = xref?.Longitude;
		}

		if (lat is not { } plat || lon is not { } plon)
			return null;
		return new MapViewState { Lat = plat, Lon = plon, PanOnly = true };
	}

	void OnMapMessage(object? sender, HybridWebViewRawMessageReceivedEventArgs e)
	{
		var raw = e.Message;
		if (string.IsNullOrWhiteSpace(raw))
			return;
		if (raw.StartsWith("__RawMessage|", StringComparison.Ordinal))
			raw = raw["__RawMessage|".Length..];

		MapJsMessage? msg;
		try
		{
			msg = JsonSerializer.Deserialize<MapJsMessage>(raw, MapSceneBuilder.JsonOptions);
		}
		catch (JsonException)
		{
			return;
		}

		if (msg?.Type is null)
			return;

		MainThread.BeginInvokeOnMainThread(() => HandleMapMessage(msg));
	}

	void HandleMapMessage(MapJsMessage msg)
	{
		switch (msg.Type)
		{
			case "ready":
				_mapReady = true;
				_ = PushSceneAsync(fit: true);
				break;
			case "select":
				if (!string.IsNullOrEmpty(msg.Id) && HasAirportLocation())
				{
					_highlightOnMap = true;
					_ignoreListPan = true;
					_selectedId = msg.Id;
					RevealIfFilteredOut(msg.Id);
					RefreshObjectList();
					ShowInspector();
				}
				break;
			case "moved":
			case "mapclick":
				ApplyMapCoordinates(msg.Id, msg.Lat, msg.Lon, msg.Type == "mapclick");
				break;
			case "heading":
				ApplyMapHeading(msg.Id, msg.Heading);
				break;
			case "deselect":
				_highlightOnMap = false;
				break;
		}
	}

	bool TargetHasPosition(string target)
	{
		if (_airport is null)
			return false;
		if (target == MapSceneBuilder.HelipadId)
			return _airport.HelipadLatitude is not null && _airport.HelipadLongitude is not null;
		if (target == MapSceneBuilder.TowerId)
			return _airport.HasTowerPosition;
		if (target == MapSceneBuilder.WindsockId)
			return _airport.HasWindsock;
		if (MapSceneBuilder.TryParseParkingId(target, out var parkingId))
		{
			var slot = _airport.ParkingSlots.FirstOrDefault(s => s.Id == parkingId);
			return slot?.Latitude is not null && slot.Longitude is not null;
		}

		if (MapSceneBuilder.TryParseXrefId(target, out var xrefId))
		{
			var xref = _airport.XrefObjects.FirstOrDefault(s => s.Id == xrefId);
			return xref?.HasPosition == true;
		}

		return false;
	}

	void ApplyMapCoordinates(string? id, double lat, double lon, bool fromClick)
	{
		if (_airport is null)
			return;
		var target = fromClick ? (string.IsNullOrEmpty(id) ? _selectedId : id) : id;
		if (string.IsNullOrEmpty(target))
			target = _selectedId;
		if (!HasAirportLocation())
			target = MapSceneBuilder.HelipadId;
		if (fromClick && TargetHasPosition(target))
			return;
		RevealIfFilteredOut(target);
		_highlightOnMap = true;

		if (target == MapSceneBuilder.HelipadId)
		{
			_airport.HelipadLatitude = lat;
			_airport.HelipadLongitude = lon;
			HelipadPositionEntry.Text = GeoCoordinateParser.Format(lat, lon);
		}
		else if (target == MapSceneBuilder.TowerId)
		{
			_airport.TowerLatitude = lat;
			_airport.TowerLongitude = lon;
			TowerPositionEntry.Text = GeoCoordinateParser.Format(lat, lon);
		}
		else if (target == MapSceneBuilder.WindsockId)
		{
			_airport.WindsockLatitude = lat;
			_airport.WindsockLongitude = lon;
			WindsockPositionEntry.Text = GeoCoordinateParser.Format(lat, lon);
		}
		else if (MapSceneBuilder.TryParseParkingId(target, out var parkingId))
		{
			var slot = _airport.ParkingSlots.FirstOrDefault(s => s.Id == parkingId);
			if (slot is null)
				return;
			slot.Latitude = lat;
			slot.Longitude = lon;
			slot.NotifyListSummary();
			if (_selectedParkingId == parkingId)
				ParkingPositionEntry.Text = GeoCoordinateParser.Format(lat, lon);
		}
		else if (MapSceneBuilder.TryParseXrefId(target, out var xrefId))
		{
			var xref = _airport.XrefObjects.FirstOrDefault(s => s.Id == xrefId);
			if (xref is null)
				return;
			xref.Latitude = lat;
			xref.Longitude = lon;
			xref.NotifyListSummary();
			if (_selectedXrefId == xrefId)
				XrefPositionEntry.Text = GeoCoordinateParser.Format(lat, lon);
		}
		else
			return;

		_airport.NotifyListSummary();
		UpdateLocationLock();
		RefreshObjectList();
		_ = PushSceneAsync(fit: false);
	}

	void ApplyMapHeading(string? id, double heading)
	{
		if (_airport is null)
			return;
		heading = (heading % 360 + 360) % 360;
		var target = string.IsNullOrEmpty(id) ? _selectedId : id;
		RevealIfFilteredOut(target);
		if (target == MapSceneBuilder.HelipadId)
		{
			_airport.HelipadHeading = heading;
			HelipadHeadingEntry.Text = heading.ToString("0.###", CultureInfo.InvariantCulture);
		}
		else if (target == MapSceneBuilder.WindsockId)
		{
			_airport.WindsockDirection = TocWriter.HeadingToXrefDirection(heading);
			WindsockDirectionEntry.Text = _airport.WindsockDirection.ToString("0.###", CultureInfo.InvariantCulture);
		}
		else if (MapSceneBuilder.TryParseParkingId(target, out var parkingId))
		{
			var slot = _airport.ParkingSlots.FirstOrDefault(s => s.Id == parkingId);
			if (slot is null)
				return;
			slot.Heading = heading;
			slot.NotifyListSummary();
			if (_selectedParkingId == parkingId)
				ParkingHeadingEntry.Text = heading.ToString("0.###", CultureInfo.InvariantCulture);
		}
		else if (MapSceneBuilder.TryParseXrefId(target, out var xrefId))
		{
			var xref = _airport.XrefObjects.FirstOrDefault(s => s.Id == xrefId);
			if (xref is null)
				return;
			xref.Heading = heading;
			xref.NotifyListSummary();
			if (_selectedXrefId == xrefId)
				XrefHeadingEntry.Text = heading.ToString("0.###", CultureInfo.InvariantCulture);
		}
		else
			return;

		_airport.NotifyListSummary();
		_ = PushSceneAsync(fit: false);
	}

	async void OnSearchClicked(object? sender, EventArgs e) => await SearchOsmAsync();

	async void OnSearchCompleted(object? sender, EventArgs e) => await SearchOsmAsync();

	async void OnSearchSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (SearchList.SelectedItem is not NominatimHit hit)
			return;
		if (!hit.TryCoordinates(out var lat, out var lon))
			return;
		await PushSceneAsync(fit: false, new MapViewState { Lat = lat, Lon = lon, Zoom = 16 });
		SearchStatusLabel.Text = "Map moved. Tap to place the selected object.";
	}

	async Task SearchOsmAsync()
	{
		if (_searchBusy)
			return;
		var query = SearchEntry.Text;
		if (string.IsNullOrWhiteSpace(query))
		{
			SearchStatusLabel.Text = "Enter an airport name or ICAO code.";
			return;
		}

		_searchBusy = true;
		SearchStatusLabel.Text = "Searching OpenStreetMap…";
		try
		{
			var hits = await NominatimClient.SearchAsync(query);
			SearchList.ItemsSource = hits;
			SearchList.IsVisible = hits.Count > 0;
			SearchStatusLabel.Text = hits.Count == 0
				? "No OSM results. Try the ICAO code or a nearby city."
				: $"{hits.Count} result(s). Pick one to jump the map.";
		}
		catch (Exception ex)
		{
			SearchList.IsVisible = false;
			SearchStatusLabel.Text = "OSM search failed. Check the internet connection.";
			System.Diagnostics.Debug.WriteLine(ex);
		}
		finally
		{
			_searchBusy = false;
		}
	}

	async Task PushSceneAsync(bool fit, MapViewState? view = null)
	{
		if (!_mapReady || _airport is null)
			return;
		ApplyLooseFields();
		var json = MapSceneBuilder.ToJson(MapSceneBuilder.FromAirport(
			_airport, _highlightOnMap ? _selectedId : null, fit, view));
		await EvalMapAsync($"applyScene({json})");
	}

	async Task EvalMapAsync(string script)
	{
		if (!_mapReady)
			return;
		try
		{
			await MapView.EvaluateJavaScriptAsync(script);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine(ex);
		}
	}

	void OnHelipadFieldsChanged(object? sender, EventArgs e)
	{
		ApplyLooseFields();
		UpdateLocationLock();
		RefreshObjectList();
		_ = PushSceneAsync(fit: false);
	}

	void OnTowerFieldsChanged(object? sender, EventArgs e)
	{
		ApplyLooseFields();
		_ = PushSceneAsync(fit: false);
	}

	void OnWindsockFieldsChanged(object? sender, EventArgs e)
	{
		ApplyLooseFields();
		_ = PushSceneAsync(fit: false);
	}

	void OnParkingFieldsChanged(object? sender, EventArgs e)
	{
		if (!ParkingInspector.IsVisible)
			return;
		ApplyLooseParking();
		RefreshObjectList();
		_ = PushSceneAsync(fit: false);
	}

	void ApplyLooseFields()
	{
		if (_airport is null)
			return;
		if (GeoCoordinateParser.TryParse(HelipadPositionEntry.Text, out var hLat, out var hLon))
		{
			_airport.HelipadLatitude = hLat;
			_airport.HelipadLongitude = hLon;
		}

		if (TryParseDouble(HelipadRadiusEntry.Text, out var radius) && radius > 0)
			_airport.HelipadRadius = radius;

		if (TryParseDouble(HelipadHeadingEntry.Text, out var heading))
			_airport.HelipadHeading = heading;

		if (string.IsNullOrWhiteSpace(TowerPositionEntry.Text))
		{
			_airport.TowerLatitude = null;
			_airport.TowerLongitude = null;
		}
		else if (GeoCoordinateParser.TryParse(TowerPositionEntry.Text, out var tLat, out var tLon))
		{
			_airport.TowerLatitude = tLat;
			_airport.TowerLongitude = tLon;
		}

		if (string.IsNullOrWhiteSpace(WindsockPositionEntry.Text))
		{
			_airport.WindsockLatitude = null;
			_airport.WindsockLongitude = null;
		}
		else if (GeoCoordinateParser.TryParse(WindsockPositionEntry.Text, out var wLat, out var wLon))
		{
			_airport.WindsockLatitude = wLat;
			_airport.WindsockLongitude = wLon;
		}

		if (TryParseDouble(WindsockDirectionEntry.Text, out var windsockDirection))
			_airport.WindsockDirection = windsockDirection;
		if (TryParseDouble(WindsockScaleEntry.Text, out var windsockScale) && windsockScale > 0)
			_airport.WindsockScale = windsockScale;

		ApplyLooseParking();
		ApplyLooseXref();
	}

	void ApplyLooseParking()
	{
		if (_airport is null || _selectedParkingId is not { } id)
			return;
		var slot = _airport.ParkingSlots.FirstOrDefault(s => s.Id == id);
		if (slot is null)
			return;
		var name = (ParkingNameEntry.Text ?? string.Empty).Trim();
		if (!string.IsNullOrWhiteSpace(name))
			slot.Name = name;
		if (GeoCoordinateParser.TryParse(ParkingPositionEntry.Text, out var lat, out var lon))
		{
			slot.Latitude = lat;
			slot.Longitude = lon;
		}

		if (TryParseDouble(ParkingHeadingEntry.Text, out var heading))
			slot.Heading = heading;
		if (TryParseDouble(ParkingSizeEntry.Text, out var size) && size > 0)
			slot.Size = size;
		slot.NotifyListSummary();
	}

	void OnXrefFieldsChanged(object? sender, EventArgs e)
	{
		if (!XrefInspector.IsVisible)
			return;
		ApplyLooseXref();
		RefreshObjectList();
		_ = PushSceneAsync(fit: false);
	}

	void ApplyLooseXref()
	{
		if (_airport is null || _selectedXrefId is not { } id)
			return;
		var xref = _airport.XrefObjects.FirstOrDefault(s => s.Id == id);
		if (xref is null)
			return;
		if (GeoCoordinateParser.TryParse(XrefPositionEntry.Text, out var lat, out var lon))
		{
			xref.Latitude = lat;
			xref.Longitude = lon;
		}

		if (TryParseDouble(XrefHeadingEntry.Text, out var heading))
			xref.Heading = heading;
		if (TryParseDouble(XrefScaleEntry.Text, out var scale) && scale > 0)
			xref.Scale = scale;
		if (TryParseDouble(XrefHeightEntry.Text, out var height))
			xref.HeightOffset = height;
		xref.NotifyListSummary();
	}

	bool TryApplyFields(out string? error)
	{
		error = null;
		if (_airport is null)
		{
			error = "Airport is missing.";
			return false;
		}

		ApplyLooseFields();

		if (_airport.IsPoiObjects)
			return TryApplyPoiFields(out error);

		var icao = IcaoEntry.Text ?? string.Empty;
		if (!ProjectValidator.IsIcao4(icao))
		{
			error = "ICAO must be exactly 4 letters or digits.";
			return false;
		}

		var positionText = HelipadPositionEntry.Text;
		if (string.IsNullOrWhiteSpace(positionText) ||
		    !GeoCoordinateParser.TryParse(positionText, out var lat, out var lon))
		{
			error = "Helipad position is required. Search OSM or tap the map, or paste decimal lat, lon.";
			return false;
		}

		HelipadPositionEntry.Text = GeoCoordinateParser.Format(lat, lon);

		if (!TryParseDouble(HelipadRadiusEntry.Text, out var helipadRadius) || helipadRadius <= 0)
		{
			error = "Helipad radius must be greater than 0.";
			return false;
		}

		if (!TryParseDouble(HelipadHeadingEntry.Text, out var heading))
		{
			error = "Helipad heading must be a number.";
			return false;
		}

		var previousIcao = _airport.Icao4;
		_airport.Icao4 = icao.Trim().ToUpperInvariant();
		var duplicate = ProjectValidator.DuplicateCode(ProjectSession.Current, _airport);
		if (duplicate is not null)
		{
			_airport.Icao4 = previousIcao;
			error = duplicate;
			return false;
		}

		double? towerLat = null;
		double? towerLon = null;
		var towerHeight = 0d;
		var towerText = TowerPositionEntry.Text;
		if (!string.IsNullOrWhiteSpace(towerText))
		{
			if (!GeoCoordinateParser.TryParse(towerText, out var parsedTowerLat, out var parsedTowerLon))
			{
				error = "Tower position is optional. Tap the map, paste decimal lat, lon, or leave the field empty.";
				return false;
			}

			towerLat = parsedTowerLat;
			towerLon = parsedTowerLon;
			TowerPositionEntry.Text = GeoCoordinateParser.Format(towerLat, towerLon);
		}

		var heightText = TowerHeightEntry.Text;
		if (string.IsNullOrWhiteSpace(heightText))
			towerHeight = 0;
		else if (!TryParseDouble(heightText, out towerHeight))
		{
			error = "Tower height AGL must be a number (0 = default).";
			return false;
		}

		error = ProjectValidator.TowerPlacement(
			_airport, towerLat, towerLon, towerHeight, lat, lon);
		if (error is not null)
			return false;

		if (_airport.Kind != AirportKind.Heliport)
		{
			foreach (var slot in _airport.ParkingSlots)
			{
				if (string.IsNullOrWhiteSpace(slot.Name))
				{
					error = "Each parking slot needs a name (for example A1).";
					return false;
				}

				if (slot.Latitude is not { } sLat || slot.Longitude is not { } sLon)
				{
					error = $"Parking '{slot.Name}' needs a position. Select it and tap the map.";
					return false;
				}

				error = ProjectValidator.ParkingMatchesTower(_airport, sLat, sLon);
				if (error is not null)
					return false;
				if (slot.Size <= 0)
				{
					error = $"Parking '{slot.Name}' size must be greater than 0.";
					return false;
				}
			}
		}

		foreach (var xref in _airport.XrefObjects)
		{
			if (string.IsNullOrWhiteSpace(xref.Name))
			{
				error = "Each object needs a catalog name.";
				return false;
			}

			if (!xref.HasPosition)
			{
				error = $"Object '{xref.Name}' needs a position. Select it and tap the map.";
				return false;
			}

			if (xref.Scale <= 0)
			{
				error = $"Object '{xref.Name}' scale must be greater than 0.";
				return false;
			}
		}

		double? windsockLat = null;
		double? windsockLon = null;
		var dummyHelipad = false;
		var windsockDirection = 0d;
		var windsockScale = AirportEntry.DefaultWindsockScale;
		var windsockOffset = 0d;
		var helipadOffset = 0d;
		if (_airport.Kind == AirportKind.Heliport)
		{
			if (!TryParseOptionalPosition(
				    WindsockPositionEntry,
				    "Windsock is optional. Tap the map, paste decimal lat, lon, or leave the field empty.",
				    out windsockLat,
				    out windsockLon,
				    out error))
				return false;
			if (!TryParseOptionalOffset(WindsockDirectionEntry.Text, "Windsock direction must be a number (0 = east).", out windsockDirection, out error))
				return false;
			if (string.IsNullOrWhiteSpace(WindsockScaleEntry.Text))
				windsockScale = AirportEntry.DefaultWindsockScale;
			else if (!TryParseDouble(WindsockScaleEntry.Text, out windsockScale) || windsockScale <= 0)
			{
				error = "Windsock scale factor must be greater than 0.";
				return false;
			}

			if (!TryParseOptionalOffset(WindsockHeightEntry.Text, "Windsock height offset must be a number (0 = default).", out windsockOffset, out error))
				return false;
			dummyHelipad = DummyHelipadCheck.IsChecked;
			if (!TryParseOptionalOffset(HelipadHeightOffsetEntry.Text, "Helipad height offset must be a number (0 = default).", out helipadOffset, out error))
				return false;
		}

		_airport.Name = ProjectValidator.ClampSname(NameEntry.Text);
		_airport.HelipadLatitude = lat;
		_airport.HelipadLongitude = lon;
		_airport.HelipadRadius = helipadRadius;
		_airport.HelipadHeading = heading;
		_airport.TowerLatitude = towerLat;
		_airport.TowerLongitude = towerLon;
		_airport.TowerHeightAgl = towerHeight;
		_airport.WindsockLatitude = windsockLat;
		_airport.WindsockLongitude = windsockLon;
		_airport.DummyHelipadEnabled = dummyHelipad;
		_airport.WindsockDirection = WadCoordinateConverter.NormalizeHeading(windsockDirection);
		_airport.WindsockScale = windsockScale;
		_airport.WindsockHeightOffset = windsockOffset;
		_airport.HelipadHeightOffset = helipadOffset;
		UpdateTmeCodeLabel();
		return true;
	}

	bool TryApplyPoiFields(out string? error)
	{
		error = null;
		if (_airport is null)
		{
			error = "POI is missing.";
			return false;
		}

		var name = ProjectValidator.NormalizePoiName(NameEntry.Text);
		if (name is null)
		{
			error = "Enter a POI name with letters, digits, underscore, or hyphen. It must not start with pca_.";
			return false;
		}

		var positionText = HelipadPositionEntry.Text;
		if (string.IsNullOrWhiteSpace(positionText) ||
		    !GeoCoordinateParser.TryParse(positionText, out var lat, out var lon))
		{
			error = "POI center is required. Search OSM or tap the map, or paste decimal lat, lon.";
			return false;
		}

		if (!_airport.XrefObjects.Any(o => o.HasPosition))
		{
			error = "Add at least one object and tap the map to place it.";
			return false;
		}

		foreach (var xref in _airport.XrefObjects)
		{
			if (string.IsNullOrWhiteSpace(xref.Name) || !xref.HasPosition || xref.Scale <= 0)
			{
				error = $"Object '{xref.Name}' needs a catalog name, a position, and a scale greater than 0.";
				return false;
			}
		}

		var previousName = _airport.Name;
		_airport.Name = name;
		var duplicate = ProjectValidator.DuplicateCode(ProjectSession.Current, _airport);
		if (duplicate is not null)
		{
			_airport.Name = previousName;
			error = duplicate;
			return false;
		}

		HelipadPositionEntry.Text = GeoCoordinateParser.Format(lat, lon);
		_airport.HelipadLatitude = lat;
		_airport.HelipadLongitude = lon;
		return true;
	}

	static bool TryParseOptionalPosition(
		Entry entry,
		string invalidMessage,
		out double? latitude,
		out double? longitude,
		out string? error)
	{
		latitude = null;
		longitude = null;
		error = null;
		var text = entry.Text;
		if (string.IsNullOrWhiteSpace(text))
			return true;
		if (!GeoCoordinateParser.TryParse(text, out var lat, out var lon))
		{
			error = invalidMessage;
			return false;
		}

		latitude = lat;
		longitude = lon;
		entry.Text = GeoCoordinateParser.Format(lat, lon);
		return true;
	}

	static bool TryParseOptionalOffset(string? text, string invalidMessage, out double value, out string? error)
	{
		value = 0;
		error = null;
		if (string.IsNullOrWhiteSpace(text))
			return true;
		if (TryParseDouble(text, out value))
			return true;
		error = invalidMessage;
		return false;
	}

	static bool TryParseDouble(string? text, out double value)
	{
		return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
		       double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
	}

	bool IsPageDirty()
	{
		if (_airport is null || _snapshot is null)
			return false;
		ApplyLooseFields();
		return !_snapshot.MatchesForm(
			       IcaoEntry.Text,
			       NameEntry.Text,
			       HelipadPositionEntry.Text,
			       HelipadRadiusEntry.Text,
			       HelipadHeadingEntry.Text,
			       TowerPositionEntry.Text,
			       TowerHeightEntry.Text,
			       WindsockPositionEntry.Text,
			       WindsockDirectionEntry.Text,
			       WindsockScaleEntry.Text,
			       WindsockHeightEntry.Text,
			       DummyHelipadCheck.IsChecked,
			       HelipadHeightOffsetEntry.Text) ||
		       !_snapshot.MatchesParking(_airport) ||
		       !_snapshot.MatchesXref(_airport) ||
		       _airport.AirportHeight != _snapshot.AirportHeight;
	}

	void OnIcaoChanged(object? sender, TextChangedEventArgs e) => UpdateTmeCodeLabel();

	void UpdateTmeCodeLabel()
	{
		if (_airport is null)
			return;

		var icao = (IcaoEntry.Text ?? string.Empty).Trim().ToUpperInvariant();
		if (!ProjectValidator.IsIcao4(icao))
		{
			IcaoCaptionLabel.Text = "ICAO (4 chars)";
			return;
		}

		IcaoCaptionLabel.Text = _airport.Kind == AirportKind.Heliport
			? $"ICAO → {icao}"
			: $"ICAO → {icao}00";
	}

	async void OnSave(object? sender, EventArgs e)
	{
		if (!TryApplyFields(out var error))
		{
			await DisplayAlert("Airport", error, "OK");
			return;
		}

		if (_airport is null)
			return;

		var wasNew = _airport.IsNew;
		_airport.IsNew = false;
		foreach (var slot in _airport.ParkingSlots)
			slot.IsNew = false;
		foreach (var xref in _airport.XrefObjects)
			xref.IsNew = false;
		if (wasNew || _snapshot is null || !_snapshot.MatchesAirport(_airport) || !_snapshot.MatchesParking(_airport) || !_snapshot.MatchesXref(_airport))
			ProjectSession.MarkDirty();

		_leaving = true;
		await Shell.Current.GoToAsync("..");
	}

	async void OnCancel(object? sender, EventArgs e) => await OnCancelAsync();

	async Task OnCancelAsync()
	{
		if (_leaving)
			return;

		if (IsPageDirty() && !await UnsavedChanges.ConfirmDiscardPageAsync(this))
			return;

		if (_airport is not null)
		{
			if (_airport.IsNew)
				ProjectSession.Current.Airports.Remove(_airport);
			else
				_snapshot?.Restore(_airport);
		}

		_leaving = true;
		await Shell.Current.GoToAsync("..");
	}

	async void OnSortList(object? sender, EventArgs e)
	{
		if (_airport is null)
			return;

		ApplyLooseFields();
		var slots = _airport.Kind == AirportKind.Heliport
			? []
			: _airport.ParkingSlots
				.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
				.ThenBy(s => s.Id)
				.ToList();
		var objects = _airport.XrefObjects
			.OrderBy(s => XrefCatalog.SortKey(s.Library, s.Name), StringComparer.OrdinalIgnoreCase)
			.ThenBy(s => s.Sequence)
			.ThenBy(s => s.Id)
			.ToList();
		var parkingSame = _airport.Kind != AirportKind.DummyPushback ||
		                  _airport.ParkingSlots.Select(s => s.Id).SequenceEqual(slots.Select(s => s.Id));
		var objectsSame = _airport.XrefObjects.Select(s => s.Id).SequenceEqual(objects.Select(s => s.Id));
		if (_airport.ParkingSlots.Count == 0 && _airport.XrefObjects.Count == 0)
		{
			await DisplayAlert("Sort A–Z", "Nothing to sort yet.", "OK");
			return;
		}

		if (parkingSame && objectsSame)
		{
			await DisplayAlert("Sort A–Z", "Parking and objects are already in order.", "OK");
			return;
		}

		if (!await DisplayAlert(
			    "Sort A–Z",
			    "Sort parking by name, and objects by type then name (Aircraft-name)? Objects with the same type and name keep their creation order. Helipad and tower stay at the top. The order is kept for the next export.",
			    "Sort",
			    "Cancel"))
			return;

		if (_airport.Kind == AirportKind.DummyPushback)
		{
			_airport.ParkingSlots.Clear();
			foreach (var slot in slots)
				_airport.ParkingSlots.Add(slot);
		}

		_airport.XrefObjects.Clear();
		foreach (var xref in objects)
			_airport.XrefObjects.Add(xref);

		_airport.NotifyListSummary();
		RefreshObjectList();
		_ = PushSceneAsync(fit: false);
	}

	async void OnNewParking(object? sender, EventArgs e)
	{
		if (_airport is null)
			return;
		if (_airport.Kind != AirportKind.DummyPushback)
			return;
		if (!HasAirportLocation())
		{
			await DisplayAlert("Airport", "Place the helipad (airport location) first.", "OK");
			return;
		}

		ApplyLooseFields();
		var slot = new ParkingSlot
		{
			IsNew = true,
			Name = $"A{_airport.ParkingSlots.Count + 1}"
		};
		_airport.ParkingSlots.Add(slot);
		_highlightOnMap = true;
		_selectedId = MapSceneBuilder.ParkingId(slot.Id);
		_selectedParkingId = slot.Id;
		_airport.NotifyListSummary();
		RevealIfFilteredOut(_selectedId);
		ShowInspector();
		RefreshObjectList();
		_ = PushSceneAsync(fit: false);
	}

	async void OnDeleteSelectedParking(object? sender, EventArgs e)
	{
		if (_airport is null || _selectedParkingId is not { } id)
			return;
		var slot = _airport.ParkingSlots.FirstOrDefault(s => s.Id == id);
		if (slot is null)
			return;
		if (!await DisplayAlert("Delete parking", $"Remove {slot.Name}?", "Delete", "Cancel"))
			return;

		_airport.ParkingSlots.Remove(slot);
		_airport.NotifyListSummary();
		_selectedId = MapSceneBuilder.HelipadId;
		_selectedXrefId = null;
		RefreshObjectList();
		ShowInspector();
		_ = PushSceneAsync(fit: false);
	}

	async void OnNewObject(object? sender, EventArgs e)
	{
		if (_airport is null || !HasAirportLocation())
		{
			await DisplayAlert(
				"Airport",
				_airport?.IsPoiObjects == true
					? "Place the POI center first."
					: "Place the helipad (airport location) first.",
				"OK");
			return;
		}

		ApplyLooseFields();
		XrefPickRequest.Begin(null, _airport.AirportHeight, latitude: _airport.HelipadLatitude, longitude: _airport.HelipadLongitude);
		await Shell.Current.GoToAsync("xref");
	}

	void OnDuplicateObject(object? sender, EventArgs e)
	{
		if (_airport is null || _selectedXrefId is not { } id)
			return;
		var source = _airport.XrefObjects.FirstOrDefault(s => s.Id == id);
		if (source is null)
			return;

		ApplyLooseFields();
		var copy = new XrefObject
		{
			IsNew = true,
			Library = source.Library,
			Name = source.Name,
			Heading = source.Heading,
			Scale = source.Scale,
			HeightOffset = source.HeightOffset,
			Sequence = _airport.NextXrefSequence()
		};
		if (TryChainDuplicate(source, out var chainLat, out var chainLon, out var chainHeading))
		{
			copy.Latitude = chainLat;
			copy.Longitude = chainLon;
			copy.Heading = chainHeading;
		}
		else if (source.Latitude is { } lat && source.Longitude is { } lon)
		{
			var spec = XrefCatalog.Find(source.Library, source.Name);
			var metres = Math.Max(8, (spec?.SizeX ?? XrefCatalog.FallbackSizeM) * source.EffectiveScale);
			var heading = source.Heading * Math.PI / 180.0;
			var north = metres * Math.Cos(heading);
			var east = metres * Math.Sin(heading);
			copy.Latitude = lat + north / 111320.0;
			var cosLat = Math.Cos(lat * Math.PI / 180.0);
			copy.Longitude = lon + east / (111320.0 * (Math.Abs(cosLat) < 0.01 ? 0.01 : cosLat));
		}

		_airport.XrefObjects.Add(copy);
		_selectedId = MapSceneBuilder.XrefId(copy.Id);
		_selectedXrefId = copy.Id;
		_airport.NotifyListSummary();
		RevealIfFilteredOut(_selectedId);
		_highlightOnMap = true;
		ShowInspector();
		RefreshObjectList();
		_ = PushSceneAsync(fit: false);
	}

	bool TryChainDuplicate(XrefObject source, out double latitude, out double longitude, out double heading)
	{
		latitude = 0;
		longitude = 0;
		heading = source.Heading;
		if (_airport is null || _airport.XrefObjects.Count < 2)
			return false;

		var last = _airport.XrefObjects[^1];
		var previous = _airport.XrefObjects[^2];
		if (!SameObjectType(last, source) || !SameObjectType(previous, source))
			return false;
		if (last.Latitude is not { } lastLat || last.Longitude is not { } lastLon ||
		    previous.Latitude is not { } previousLat || previous.Longitude is not { } previousLon)
			return false;

		var metres = DistanceMetres(previousLat, previousLon, lastLat, lastLon);
		heading = WadCoordinateConverter.NormalizeHeading(last.Heading + (last.Heading - previous.Heading));
		OffsetAlongHeading(lastLat, lastLon, last.Heading, metres, out latitude, out longitude);
		return true;
	}

	static double DistanceMetres(double lat1, double lon1, double lat2, double lon2)
	{
		var north = (lat2 - lat1) * 111320.0;
		var cosLat = Math.Cos(lat1 * Math.PI / 180.0);
		var east = (lon2 - lon1) * 111320.0 * (Math.Abs(cosLat) < 0.01 ? 0.01 : cosLat);
		return Math.Sqrt(north * north + east * east);
	}

	static void OffsetAlongHeading(
		double latitude,
		double longitude,
		double headingDegrees,
		double metres,
		out double nextLatitude,
		out double nextLongitude)
	{
		var heading = headingDegrees * Math.PI / 180.0;
		var north = metres * Math.Cos(heading);
		var east = metres * Math.Sin(heading);
		nextLatitude = latitude + north / 111320.0;
		var cosLat = Math.Cos(latitude * Math.PI / 180.0);
		nextLongitude = longitude + east / (111320.0 * (Math.Abs(cosLat) < 0.01 ? 0.01 : cosLat));
	}

	static bool SameObjectType(XrefObject left, XrefObject right) =>
		left.Library.Equals(right.Library, StringComparison.OrdinalIgnoreCase) &&
		left.Name.Equals(right.Name, StringComparison.OrdinalIgnoreCase);

	async void OnChangeObject(object? sender, EventArgs e)
	{
		if (_airport is null || _selectedXrefId is not { } id)
			return;
		ApplyLooseFields();
		var library = _airport.XrefObjects.FirstOrDefault(s => s.Id == id)?.Library;
		XrefPickRequest.Begin(id, _airport.AirportHeight, library, _airport.HelipadLatitude, _airport.HelipadLongitude);
		await Shell.Current.GoToAsync("xref");
	}

	async void OnDeleteSelectedXref(object? sender, EventArgs e)
	{
		if (_airport is null || _selectedXrefId is not { } id)
			return;
		var xref = _airport.XrefObjects.FirstOrDefault(s => s.Id == id);
		if (xref is null)
			return;
		if (!await DisplayAlert("Delete object", $"Remove {xref.ListTitle}?", "Delete", "Cancel"))
			return;

		_airport.XrefObjects.Remove(xref);
		_airport.NotifyListSummary();
		_selectedId = MapSceneBuilder.HelipadId;
		_selectedXrefId = null;
		RefreshObjectList();
		ShowInspector();
		_ = PushSceneAsync(fit: false);
	}

	async void OnFilterClicked(object? sender, EventArgs e)
	{
		if (IsFilterActive())
		{
			ClearFilter();
			RefreshObjectList();
			return;
		}

		ObjectFilterRequest.Begin(_listFilter, _placedFilter);
		await Shell.Current.GoToAsync("filter");
	}

	bool IsFilterActive() =>
		_listFilter != "all" || !string.IsNullOrWhiteSpace(_placedFilter);

	void ClearFilter()
	{
		_listFilter = "all";
		_placedFilter = string.Empty;
		UpdateFilterButton();
	}

	void UpdateFilterButton() =>
		FilterButton.Text = IsFilterActive() ? "Filter off" : "Filter on";

	void RevealIfFilteredOut(string? id)
	{
		if (string.IsNullOrEmpty(id) || RowMatchesFilter(id))
			return;
		ClearFilter();
	}

	bool RowMatchesFilter(string id)
	{
		var group = MapSceneBuilder.TryParseXrefId(id, out _) ? "object" : "airport";
		if (_listFilter == "airport" && group != "airport")
			return false;
		if (_listFilter == "objects" && group != "object")
			return false;
		if (string.IsNullOrWhiteSpace(_placedFilter))
			return true;
		return RowTitle(id).Contains(_placedFilter.Trim(), StringComparison.OrdinalIgnoreCase);
	}

	string RowTitle(string id)
	{
		if (_airport is null)
			return string.Empty;
		if (id == MapSceneBuilder.HelipadId)
			return "Helipad";
		if (id == MapSceneBuilder.TowerId)
			return "Tower";
		if (id == MapSceneBuilder.WindsockId)
			return "Windsock";
		if (MapSceneBuilder.TryParseParkingId(id, out var parkingId))
			return _airport.ParkingSlots.FirstOrDefault(s => s.Id == parkingId)?.Name ?? string.Empty;
		if (MapSceneBuilder.TryParseXrefId(id, out var xrefId))
			return _airport.XrefObjects.FirstOrDefault(s => s.Id == xrefId)?.ListTitle ?? string.Empty;
		return string.Empty;
	}

	bool ApplyPendingObjectFilter()
	{
		if (!ObjectFilterRequest.TryConsume(out var group, out var query))
			return false;
		_listFilter = group is "airport" or "objects" ? group : "all";
		_placedFilter = query.Trim();
		UpdateFilterButton();
		RefreshObjectList();
		return true;
	}

	void ApplyPendingAirportHeight()
	{
		if (_airport is null || !XrefPickRequest.TryConsumeHeight(out var height))
			return;
		_airport.AirportHeight = height;
	}

	bool ApplyPendingXrefPick()
	{
		if (_airport is null || !XrefPickRequest.TryConsume(out var library, out var name, out var replaceId))
			return false;

		if (replaceId is { } id)
		{
			var existing = _airport.XrefObjects.FirstOrDefault(s => s.Id == id);
			if (existing is null)
				return false;
			existing.Library = library;
			existing.Name = name;
			existing.NotifyListSummary();
			_selectedId = MapSceneBuilder.XrefId(existing.Id);
		}
		else
		{
			var created = new XrefObject
			{
				IsNew = true,
				Library = library,
				Name = name,
				Sequence = _airport.NextXrefSequence()
			};
			_airport.XrefObjects.Add(created);
			_selectedId = MapSceneBuilder.XrefId(created.Id);
		}

		RevealIfFilteredOut(_selectedId);
		_airport.NotifyListSummary();
		_highlightOnMap = true;
		UpdateFilterButton();
		ShowInspector();
		RefreshObjectList();
		return true;
	}

	sealed record ParkingSnap(
		Guid Id,
		string Name,
		double? Latitude,
		double? Longitude,
		double Heading,
		double Size)
	{
		public static ParkingSnap Capture(ParkingSlot slot) =>
			new(slot.Id, slot.Name, slot.Latitude, slot.Longitude, slot.Heading, slot.Size);

		public void Restore(ParkingSlot slot)
		{
			slot.Name = Name;
			slot.Latitude = Latitude;
			slot.Longitude = Longitude;
			slot.Heading = Heading;
			slot.Size = Size;
			slot.IsNew = false;
			slot.NotifyListSummary();
		}

		public bool Matches(ParkingSlot slot) =>
			Id == slot.Id &&
			Name == slot.Name &&
			Latitude == slot.Latitude &&
			Longitude == slot.Longitude &&
			Heading == slot.Heading &&
			Size == slot.Size;
	}

	sealed record XrefSnap(
		Guid Id,
		string Library,
		string Name,
		double? Latitude,
		double? Longitude,
		double Heading,
		double Scale,
		double HeightOffset,
		int Sequence)
	{
		public static XrefSnap Capture(XrefObject xref) =>
			new(xref.Id, xref.Library, xref.Name, xref.Latitude, xref.Longitude, xref.Heading, xref.Scale, xref.HeightOffset, xref.Sequence);

		public void Restore(XrefObject xref)
		{
			xref.Library = Library;
			xref.Name = Name;
			xref.Latitude = Latitude;
			xref.Longitude = Longitude;
			xref.Heading = Heading;
			xref.Scale = Scale;
			xref.HeightOffset = HeightOffset;
			xref.Sequence = Sequence;
			xref.IsNew = false;
			xref.NotifyListSummary();
		}

		public bool Matches(XrefObject xref) =>
			Id == xref.Id &&
			Library == xref.Library &&
			Name == xref.Name &&
			Latitude == xref.Latitude &&
			Longitude == xref.Longitude &&
			Heading == xref.Heading &&
			Scale == xref.Scale &&
			HeightOffset == xref.HeightOffset &&
			Sequence == xref.Sequence;
	}

	sealed record AirportSnapshot(
		string Icao4,
		string Name,
		double? HelipadLatitude,
		double? HelipadLongitude,
		double HelipadRadius,
		double HelipadHeading,
		double? TowerLatitude,
		double? TowerLongitude,
		double TowerHeightAgl,
		double? WindsockLatitude,
		double? WindsockLongitude,
		double WindsockDirection,
		double WindsockScale,
		double WindsockHeightOffset,
		bool DummyHelipadEnabled,
		double HelipadHeightOffset,
		double? AirportHeight,
		ParkingSnap[] Parking,
		XrefSnap[] Xrefs)
	{
		public static AirportSnapshot Capture(AirportEntry airport) => new(
			airport.Icao4,
			airport.Name,
			airport.HelipadLatitude,
			airport.HelipadLongitude,
			airport.HelipadRadius,
			airport.HelipadHeading,
			airport.TowerLatitude,
			airport.TowerLongitude,
			airport.TowerHeightAgl,
			airport.WindsockLatitude,
			airport.WindsockLongitude,
			airport.WindsockDirection,
			airport.WindsockScale,
			airport.WindsockHeightOffset,
			airport.DummyHelipadEnabled,
			airport.HelipadHeightOffset,
			airport.AirportHeight,
			airport.ParkingSlots.Select(ParkingSnap.Capture).ToArray(),
			airport.XrefObjects.Select(XrefSnap.Capture).ToArray());

		public void Restore(AirportEntry airport)
		{
			airport.Icao4 = Icao4;
			airport.Name = Name;
			airport.HelipadLatitude = HelipadLatitude;
			airport.HelipadLongitude = HelipadLongitude;
			airport.HelipadRadius = HelipadRadius;
			airport.HelipadHeading = HelipadHeading;
			airport.TowerLatitude = TowerLatitude;
			airport.TowerLongitude = TowerLongitude;
			airport.TowerHeightAgl = TowerHeightAgl;
			airport.WindsockLatitude = WindsockLatitude;
			airport.WindsockLongitude = WindsockLongitude;
			airport.WindsockDirection = WindsockDirection;
			airport.WindsockScale = WindsockScale;
			airport.WindsockHeightOffset = WindsockHeightOffset;
			airport.DummyHelipadEnabled = DummyHelipadEnabled;
			airport.HelipadHeightOffset = HelipadHeightOffset;
			airport.AirportHeight = AirportHeight;
			RestoreParking(airport);
			RestoreXrefs(airport);
		}

		public bool MatchesAirport(AirportEntry airport) =>
			Icao4 == airport.Icao4 &&
			Name == airport.Name &&
			HelipadLatitude == airport.HelipadLatitude &&
			HelipadLongitude == airport.HelipadLongitude &&
			HelipadRadius == airport.HelipadRadius &&
			HelipadHeading == airport.HelipadHeading &&
			TowerLatitude == airport.TowerLatitude &&
			TowerLongitude == airport.TowerLongitude &&
			TowerHeightAgl == airport.TowerHeightAgl &&
			WindsockLatitude == airport.WindsockLatitude &&
			WindsockLongitude == airport.WindsockLongitude &&
			WindsockDirection == airport.WindsockDirection &&
			WindsockScale == airport.WindsockScale &&
			WindsockHeightOffset == airport.WindsockHeightOffset &&
			DummyHelipadEnabled == airport.DummyHelipadEnabled &&
			HelipadHeightOffset == airport.HelipadHeightOffset &&
			AirportHeight == airport.AirportHeight;

		public bool MatchesParking(AirportEntry airport) =>
			Parking.Length == airport.ParkingSlots.Count &&
			Parking.Zip(airport.ParkingSlots, (snap, slot) => snap.Matches(slot)).All(x => x);

		public bool MatchesXref(AirportEntry airport) =>
			Xrefs.Length == airport.XrefObjects.Count &&
			Xrefs.Zip(airport.XrefObjects, (snap, xref) => snap.Matches(xref)).All(x => x);

		public bool MatchesForm(
			string? icao, string? name, string? position, string? radiusText, string? headingText,
			string? towerPosition, string? towerHeightText,
			string? windsockPosition, string? windsockDirectionText, string? windsockScaleText, string? windsockHeightText,
			bool dummyHelipadChecked, string? helipadHeightText)
		{
			var icaoNorm = (icao ?? string.Empty).Trim().ToUpperInvariant();
			var nameNorm = ProjectValidator.ClampSname(name);
			if (Icao4 != icaoNorm || Name != nameNorm)
				return false;

			if (!SameOptionalPosition(position, HelipadLatitude, HelipadLongitude))
				return false;
			if (!SameOptionalPosition(towerPosition, TowerLatitude, TowerLongitude))
				return false;
			if (!SameOptionalPosition(windsockPosition, WindsockLatitude, WindsockLongitude))
				return false;
			if (!SameOptionalNumber(windsockDirectionText, WindsockDirection))
				return false;
			if (!SameOptionalNumber(windsockScaleText, WindsockScale))
				return false;
			if (!SameOptionalNumber(windsockHeightText, WindsockHeightOffset))
				return false;
			if (dummyHelipadChecked != DummyHelipadEnabled)
				return false;
			if (!SameOptionalNumber(helipadHeightText, HelipadHeightOffset))
				return false;
			if (!SameOptionalNumber(radiusText, HelipadRadius))
				return false;

			if (!double.TryParse(headingText, NumberStyles.Float, CultureInfo.InvariantCulture, out var heading) &&
			    !double.TryParse(headingText, NumberStyles.Float, CultureInfo.CurrentCulture, out heading))
				return false;
			if (heading != HelipadHeading)
				return false;

			if (string.IsNullOrWhiteSpace(towerHeightText))
				return TowerHeightAgl == 0;

			if (!double.TryParse(towerHeightText, NumberStyles.Float, CultureInfo.InvariantCulture, out var towerHeight) &&
			    !double.TryParse(towerHeightText, NumberStyles.Float, CultureInfo.CurrentCulture, out towerHeight))
				return false;

			return towerHeight == TowerHeightAgl;
		}

		void RestoreParking(AirportEntry airport)
		{
			var remaining = airport.ParkingSlots.ToDictionary(s => s.Id);
			var next = new List<ParkingSlot>();
			foreach (var snap in Parking)
			{
				if (!remaining.Remove(snap.Id, out var slot))
					continue;
				snap.Restore(slot);
				next.Add(slot);
			}

			airport.ParkingSlots.Clear();
			foreach (var slot in next)
				airport.ParkingSlots.Add(slot);
		}

		void RestoreXrefs(AirportEntry airport)
		{
			var remaining = airport.XrefObjects.ToDictionary(s => s.Id);
			var next = new List<XrefObject>();
			foreach (var snap in Xrefs)
			{
				if (!remaining.Remove(snap.Id, out var xref))
					continue;
				snap.Restore(xref);
				next.Add(xref);
			}

			airport.XrefObjects.Clear();
			foreach (var xref in next)
				airport.XrefObjects.Add(xref);
		}

		static bool SameOptionalPosition(string? text, double? latitude, double? longitude)
		{
			if (string.IsNullOrWhiteSpace(text))
				return latitude is null && longitude is null;
			return GeoCoordinateParser.TryParse(text, out var parsedLat, out var parsedLon) &&
			       parsedLat == latitude && parsedLon == longitude;
		}

		static bool SameOptionalNumber(string? text, double expected)
		{
			if (string.IsNullOrWhiteSpace(text))
				return expected == 0;
			return (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
			        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)) &&
			       value == expected;
		}
	}
}

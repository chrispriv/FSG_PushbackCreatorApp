using System.Globalization;
using FSG_PushbackCreator.Models;
using FSG_PushbackCreator.Services;

namespace FSG_PushbackCreator.Pages;

public partial class XrefPickerPage : ContentPage
{
	string _library = string.Empty;
	string _query = string.Empty;
	int _thumbGeneration;
	bool _heightLoaded;
	readonly List<Button> _categoryButtons = [];

	public XrefPickerPage()
	{
		InitializeComponent();
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		TitleLabel.Text = XrefPickRequest.ReplaceId is null ? "Choose object" : "Change object";
		if (!_heightLoaded)
		{
			HeightEntry.Text = XrefPickRequest.AirportHeight is { } height
				? height.ToString("0.###", CultureInfo.InvariantCulture)
				: string.Empty;
			_heightLoaded = true;
		}

		_library = MatchingLibrary(XrefPickRequest.InitialLibrary);
		_query = string.Empty;
		SearchEntry.Text = string.Empty;
		if (_categoryButtons.Count == 0)
			BuildCategories();
		else
			PaintCategories();
		ShowLibrary(_library);
		ScrollCategoryIntoView();
	}

	protected override void OnDisappearing()
	{
		base.OnDisappearing();
		_heightLoaded = false;
	}

	protected override bool OnBackButtonPressed()
	{
		_ = LeaveAsync(useSelection: false);
		return true;
	}

	static string MatchingLibrary(string? library)
	{
		if (string.IsNullOrWhiteSpace(library))
			return string.Empty;
		return XrefCatalog.Libraries.FirstOrDefault(item =>
			item.Equals(library, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
	}

	void ScrollCategoryIntoView()
	{
		var index = 0;
		if (!string.IsNullOrEmpty(_library))
		{
			var found = Array.IndexOf(XrefCatalog.Libraries, _library);
			if (found < 0)
				found = Array.FindIndex(
					XrefCatalog.Libraries,
					item => item.Equals(_library, StringComparison.OrdinalIgnoreCase));
			if (found >= 0)
				index = found + 1;
		}

		if (index < 0 || index >= _categoryButtons.Count)
			return;
		var button = _categoryButtons[index];
		Dispatcher.Dispatch(() => CategoryScroll.ScrollToAsync(button, ScrollToPosition.MakeVisible, false));
	}

	void BuildCategories()
	{
		AddCategoryButton("All", string.Empty);
		foreach (var library in XrefCatalog.Libraries)
			AddCategoryButton(XrefCatalog.LibraryTitle(library), library);
		PaintCategories();
	}

	void AddCategoryButton(string title, string library)
	{
		var button = new Button
		{
			Text = title,
			Style = (Style)Application.Current!.Resources["QuietButton"],
			Padding = new Thickness(12, 8)
		};
		button.Clicked += (_, _) =>
		{
			_library = library;
			PaintCategories();
			ShowLibrary(_library);
		};
		_categoryButtons.Add(button);
		CategoryBar.Add(button);
	}

	void PaintCategories()
	{
		for (var i = 0; i < _categoryButtons.Count; i++)
		{
			var library = i == 0 ? string.Empty : XrefCatalog.Libraries[i - 1];
			var on = string.Equals(library, _library, StringComparison.OrdinalIgnoreCase);
			_categoryButtons[i].BackgroundColor = on ? Color.FromArgb("#0066CC") : Color.FromArgb("#1A1A1A");
			_categoryButtons[i].TextColor = Colors.White;
		}
	}

	void OnSearchChanged(object? sender, TextChangedEventArgs e)
	{
		_query = e.NewTextValue ?? string.Empty;
		ShowLibrary(_library);
	}

	void ShowLibrary(string library)
	{
		XrefCatalog.Ensure();
		var query = _query.Trim();
		var rows = XrefCatalog.Objects
			.Where(o => string.IsNullOrEmpty(library) ||
			            o.Library.Equals(library, StringComparison.OrdinalIgnoreCase))
			.Where(o => query.Length == 0 ||
			            o.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
			.Select(o => new XrefPickRow
			{
				Library = o.Library,
				Name = o.Name,
				LibraryTitle = XrefCatalog.LibraryTitle(o.Library),
				SizeText = XrefCatalog.FormatSize(o)
			})
			.ToList();
		ThumbGrid.ItemsSource = rows;
		UseButton.IsEnabled = false;
		UseButton.Text = "Use this object";
		_ = LoadThumbsAsync(rows, ++_thumbGeneration);
	}

	async Task LoadThumbsAsync(List<XrefPickRow> rows, int generation)
	{
		foreach (var row in rows)
		{
			if (generation != _thumbGeneration)
				return;
			var thumb = await XrefCatalog.LoadThumbAsync(row.Name);
			if (generation != _thumbGeneration || thumb is null)
				continue;
			row.Thumb = thumb;
			row.NotifyThumb();
		}
	}

	void OnThumbSelected(object? sender, SelectionChangedEventArgs e)
	{
		if (ThumbGrid.SelectedItem is not XrefPickRow row)
		{
			UseButton.IsEnabled = false;
			UseButton.Text = "Use this object";
			return;
		}

		if (ThumbGrid.ItemsSource is IEnumerable<XrefPickRow> rows)
		{
			foreach (var item in rows)
				item.Stroke = ReferenceEquals(item, row) ? "#FFFFFF" : "#333333";
		}

		UseButton.IsEnabled = true;
		UseButton.Text = $"Use {row.Name}";
	}

	async void OnGetHeight(object? sender, EventArgs e)
	{
		if (XrefPickRequest.Latitude is not { } latitude || XrefPickRequest.Longitude is not { } longitude)
		{
			await DisplayAlert("Get height", "Place the helipad or POI center first.", "OK");
			return;
		}

		GetHeightButton.IsEnabled = false;
		try
		{
			var metres = await OpenTopoElevationClient.GetMetresAsync(latitude, longitude);
			HeightEntry.Text = metres.ToString("0.###", CultureInfo.InvariantCulture);
		}
		catch (Exception ex)
		{
			await DisplayAlert("Get height", ex.Message, "OK");
		}
		finally
		{
			GetHeightButton.IsEnabled = true;
		}
	}

	async void OnUse(object? sender, EventArgs e) => await LeaveAsync(useSelection: true);

	async void OnCancel(object? sender, EventArgs e) => await LeaveAsync(useSelection: false);

	async Task LeaveAsync(bool useSelection)
	{
		if (!XrefPickRequest.TryParseHeight(HeightEntry.Text, out var height, out var error))
		{
			await DisplayAlert("Airport height", error, "OK");
			return;
		}

		XrefPickRequest.CommitHeight(height);
		if (useSelection)
		{
			if (ThumbGrid.SelectedItem is not XrefPickRow row)
				return;
			XrefPickRequest.Complete(row.Library, row.Name);
		}

		await Shell.Current.GoToAsync("..");
	}
}

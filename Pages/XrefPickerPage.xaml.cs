using FSG_PushbackCreator.Models;
using FSG_PushbackCreator.Services;

namespace FSG_PushbackCreator.Pages;

public partial class XrefPickerPage : ContentPage
{
	string _library = string.Empty;
	string _query = string.Empty;
	int _thumbGeneration;
	readonly List<Button> _categoryButtons = [];

	public XrefPickerPage()
	{
		InitializeComponent();
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		TitleLabel.Text = XrefPickRequest.ReplaceId is null ? "Choose object" : "Change object";
		if (_categoryButtons.Count == 0)
			BuildCategories();
		ShowLibrary(_library);
	}

	protected override bool OnBackButtonPressed()
	{
		_ = Shell.Current.GoToAsync("..");
		return true;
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

	async void OnUse(object? sender, EventArgs e)
	{
		if (ThumbGrid.SelectedItem is not XrefPickRow row)
			return;
		XrefPickRequest.Complete(row.Library, row.Name);
		await Shell.Current.GoToAsync("..");
	}

	async void OnCancel(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}

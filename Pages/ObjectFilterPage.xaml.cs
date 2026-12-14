using FSG_PushbackCreator.Services;

namespace FSG_PushbackCreator.Pages;

public partial class ObjectFilterPage : ContentPage
{
	string _group = "all";

	public ObjectFilterPage()
	{
		InitializeComponent();
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		_group = ObjectFilterRequest.Group;
		QueryEntry.Text = ObjectFilterRequest.Query;
		Paint();
	}

	protected override bool OnBackButtonPressed()
	{
		_ = Shell.Current.GoToAsync("..");
		return true;
	}

	void OnAll(object? sender, EventArgs e)
	{
		_group = "all";
		Paint();
	}

	void OnAirport(object? sender, EventArgs e)
	{
		_group = "airport";
		Paint();
	}

	void OnObjects(object? sender, EventArgs e)
	{
		_group = "objects";
		Paint();
	}

	void Paint()
	{
		PaintButton(AllButton, _group == "all");
		PaintButton(AirportButton, _group == "airport");
		PaintButton(ObjectsButton, _group == "objects");
	}

	static void PaintButton(Button button, bool on)
	{
		button.BackgroundColor = on ? Color.FromArgb("#0066CC") : Color.FromArgb("#1A1A1A");
		button.TextColor = Colors.White;
	}

	async void OnApply(object? sender, EventArgs e)
	{
		ObjectFilterRequest.Apply(_group, QueryEntry.Text ?? string.Empty);
		await Shell.Current.GoToAsync("..");
	}

	async void OnCancel(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}

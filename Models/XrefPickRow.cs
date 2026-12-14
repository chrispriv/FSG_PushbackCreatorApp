namespace FSG_PushbackCreator.Models;

public sealed class XrefPickRow : ObservableEntity
{
	ImageSource? _thumb;
	string _stroke = "#333333";

	public required string Library { get; init; }
	public required string Name { get; init; }
	public string LibraryTitle { get; init; } = string.Empty;
	public string SizeText { get; init; } = string.Empty;

	public ImageSource? Thumb
	{
		get => _thumb;
		set => Set(ref _thumb, value);
	}

	public bool ShowInitial => Thumb is null;

	public string Initial => string.IsNullOrEmpty(Name) ? "?" : Name[..1].ToUpperInvariant();

	public string Stroke
	{
		get => _stroke;
		set => Set(ref _stroke, value);
	}

	public void NotifyThumb() => Raise(nameof(ShowInitial));
}
